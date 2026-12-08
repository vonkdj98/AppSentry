using System.IO;
using System.ServiceProcess;
using System.Windows;
using AppSentry.Core.Backend;
using AppSentry.Core.Service;
using AppSentry.Core.Util;
using AppSentry.Demo;
using AppSentry.Services;

namespace AppSentry;

internal static class Program
{
    private const string MutexName = "AppSentry_SingleInstance_Mutex";

    /// <summary>
    /// AppSentry.exe                       tray app (connects to the service if it's running, else monitors in-process)
    /// AppSentry.exe --minimized           same, starting hidden in the tray
    /// AppSentry.exe --autostart           same, from the sign-in task; exits at once if this user turned "Start with Windows" off
    /// AppSentry.exe --service             run as the Windows service (started by the Service Control Manager)
    /// AppSentry.exe --install-service     copy to Program Files, register and start the service (UAC prompt)
    /// AppSentry.exe --uninstall-service   stop and remove the service; history is kept
    /// AppSentry.exe --register-autostart  start the tray app at every user's sign-in (installer; elevated)
    /// AppSentry.exe --unregister-autostart  undo that
    /// AppSentry.exe --data-dir &lt;path&gt;     monitor in-process against another folder (testing, portable use)
    /// AppSentry.exe --demo [--synthetic]  sample data, no monitoring (design review); --synthetic = no data from this PC
    /// AppSentry.exe --screenshots &lt;dir&gt;   render every page with sample data to PNGs, then exit (--theme, --synthetic, --size 1280x800)
    /// AppSentry.exe --export-icon &lt;path&gt;  write the app icon (.ico)
    /// </summary>
    [STAThread]
    static int Main(string[] args)
    {
        if (Has(args, "--service"))
        {
            ServiceBase.Run(new AppSentryWindowsService());
            return 0;
        }
        if (Has(args, "--install-service")) return RunServiceCommand("--install-service", ServiceInstaller.Install);
        if (Has(args, "--uninstall-service")) return RunServiceCommand("--uninstall-service", ServiceInstaller.Uninstall);
        if (Has(args, "--register-autostart")) return RunServiceCommand("--register-autostart", TrayAutostart.Register);
        if (Has(args, "--unregister-autostart")) return RunServiceCommand("--unregister-autostart", TrayAutostart.Unregister);
        if (Value(args, "--export-icon") is { } iconPath)
        {
            BrandIcon.WriteIco(Path.GetFullPath(iconPath));
            return 0;
        }
        if (Value(args, "--screenshots") is { } shotDir)
        {
            UiSettingsStore.InMemoryOnly = true;
            var size = (Value(args, "--size") ?? "1360x860").Split('x');
            return ScreenshotRunner.Run(Path.GetFullPath(shotDir), Value(args, "--theme") ?? "Light", Has(args, "--synthetic"),
                int.Parse(size[0]), int.Parse(size[1]));
        }

        // Restarting after a service install/uninstall: wait for the old window to exit first.
        if (Value(args, "--after-exit") is { } pidText && int.TryParse(pidText, out var pid))
        {
            try { System.Diagnostics.Process.GetProcessById(pid).WaitForExit(15_000); }
            catch (ArgumentException) { } // already gone
        }

        var autostart = Has(args, TrayAutostart.Argument);
        if (autostart && !StartupRegistration.WantedByThisUser()) return 0;
        var minimized = autostart || Has(args, "--minimized");

        var demo = Has(args, "--demo");
        UiSettingsStore.InMemoryOnly = demo;
        var dataDir = Value(args, "--data-dir") is { } d ? Path.GetFullPath(d) : null;
        var instance = demo ? "demo" : dataDir?.ToLowerInvariant() ?? "";
        var suffix = instance.Length == 0
            ? ""
            : "_" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(instance)))[..16];

        // One instance per data folder. A second launch just brings the running window forward.
        using var mutex = new Mutex(initiallyOwned: true, MutexName + suffix, out var createdNew);
        using var showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, "AppSentry_Show" + suffix);
        if (!createdNew)
        {
            // Started at sign-in while already running (an old startup entry too): stay out of sight.
            if (!minimized) showSignal.Set();
            return 0;
        }
        if (!demo && dataDir == null) StartupRegistration.RemoveLegacyEntry();
        NativeLibraryPin.PinExtractedLibraries();

        IMonitorBackend backend = demo
            ? new DemoBackend(Has(args, "--synthetic"))
            : dataDir != null
                ? new LocalBackend(dataDir)
                : ConnectToService(waitForStart: autostart) ?? (IMonitorBackend)new LocalBackend(LocalBackend.DefaultDataDir);

        var app = new App();
        app.InitializeComponent();
        return app.RunTray(backend, startMinimized: minimized, showSignal);
    }

    /// <summary>
    /// The service starts delayed, a minute or two after sign-in, so the sign-in start used to find no service, fall
    /// back to local mode (no Guard) and stay there until restarted. Started at sign-in, the app waits for a service
    /// that is set to start.
    /// </summary>
    private static IMonitorBackend? ConnectToService(bool waitForStart)
    {
        if (PipeBackend.TryConnect(TimeSpan.FromMilliseconds(700)) is { } backend) return backend;
        if (!waitForStart || !ServiceWillStart()) return null;
        TrayLog.Write("Waiting for the AppSentry service to start");
        var deadline = DateTime.UtcNow + TimeSpan.FromMinutes(5);
        while (DateTime.UtcNow < deadline)
        {
            if (PipeBackend.TryConnect(TimeSpan.FromSeconds(2)) is { } connected) return connected;
            Thread.Sleep(TimeSpan.FromSeconds(3));
        }
        TrayLog.Write("The service didn't start within 5 minutes; monitoring in-process");
        return null;
    }

    private static bool ServiceWillStart()
    {
        try
        {
            using var sc = new ServiceController(AppSentryWindowsService.Name);
            return sc.Status is ServiceControllerStatus.Running or ServiceControllerStatus.StartPending
                   || sc.StartType == ServiceStartMode.Automatic;
        }
        catch (InvalidOperationException)
        {
            return false; // not installed
        }
    }

    private static bool Has(string[] args, string flag) => args.Contains(flag, StringComparer.OrdinalIgnoreCase);

    private static string? Value(string[] args, string flag)
    {
        var i = Array.FindIndex(args, a => a.Equals(flag, StringComparison.OrdinalIgnoreCase));
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    private static int RunServiceCommand(string argument, Func<Action<string>, int> command)
    {
        if (!ServiceInstaller.IsElevated())
            return ServiceInstaller.RunElevated(argument);

        var lines = new List<string>();
        var code = command(lines.Add);
        foreach (var line in lines) EngineLog.Info($"{argument}: {line}");
        // --quiet: from an installer or a script, which has no one to click OK; the exit code and the engine log tell.
        if (!Has(Environment.GetCommandLineArgs(), "--quiet"))
            MessageBox.Show(string.Join(Environment.NewLine, lines), "AppSentry service",
                MessageBoxButton.OK, code == 0 ? MessageBoxImage.Information : MessageBoxImage.Warning);
        return code;
    }
}
