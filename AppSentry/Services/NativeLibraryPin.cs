using System.IO;
using System.Runtime.InteropServices;

namespace AppSentry.Services;

/// <summary>
/// Keeps the native libraries the single-file exe unpacks (to %TEMP%\.net\AppSentry\...) from being deleted while it
/// runs. Windows' temp cleanup (Storage Sense, Disk Cleanup) removes every file there it can, and only the libraries
/// already loaded are locked against it. WPF loads its pen and touch library on the first device change (a dock, a
/// USB device, a monitor waking), so an app running for weeks found it gone and showed "Dll was not found" each time.
/// Loading every unpacked library at start locks them all; the next start unpacks any that are missing again.
/// </summary>
public static class NativeLibraryPin
{
    public static void PinExtractedLibraries()
    {
        // Only a single-file app unpacks anything; a normal build runs its libraries from its own folder.
        if (!string.IsNullOrEmpty(typeof(NativeLibraryPin).Assembly.Location)) return;
        try
        {
            var appDir = Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
            var dirs = (AppContext.GetData("NATIVE_DLL_SEARCH_DIRECTORIES") as string ?? "")
                .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
                .Select(Path.TrimEndingDirectorySeparator)
                .Where(d => !d.Equals(appDir, StringComparison.OrdinalIgnoreCase) && Directory.Exists(d));
            var pinned = 0;
            foreach (var dir in dirs)
            {
                foreach (var dll in Directory.EnumerateFiles(dir, "*.dll"))
                {
                    if (NativeLibrary.TryLoad(dll, out _)) pinned++;
                    else TrayLog.Write($"Couldn't load {Path.GetFileName(dll)} to keep it");
                }
            }
            TrayLog.Write($"Kept {pinned} unpacked libraries loaded");
        }
        catch (Exception ex)
        {
            TrayLog.Write($"Couldn't pin the unpacked libraries: {ex.Message}");
        }
    }
}
