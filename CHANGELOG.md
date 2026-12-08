# Changelog

## 2.2.2

- **No more "Dll was not found" after AppSentry has run for a while**: the single-file exe unpacks its native
  libraries to `%TEMP%\.net\AppSentry`, and Windows' temp cleanup deleted the ones not yet in use. WPF loads its pen
  and touch library on the first device change (docking, a USB device, a monitor waking), found it gone, and showed
  the error every time. The tray app now loads every unpacked library at start, which keeps them from being deleted.

## 2.2.1

- **No more "Cannot access a disposed object. Object name: 'Icon'" every 30 seconds**: 2.1.8's tray icon rebuild
  handed the new icon the image the old one had just disposed along with itself, so every rebuild failed and showed
  the error again. Each tray icon now gets its own image, and a failed rebuild is logged instead of shown.

## 2.2.0

- **An MSI installer, with its source in this repo**: `installer\AppSentry.wxs` and `installer\build-installer.ps1`
  build **AppSentry-x64.msi** — Program Files for every user, a Start menu shortcut, and the background service and
  sign-in task registered through the exe's own switches, so they are configured one way however AppSentry was
  installed. Uninstalling keeps the history. Silent install without the service:
  `msiexec /i AppSentry-x64.msi /qn INSTALLSERVICE=0`. Releases carry the MSI beside the single-file exe, and the exe
  stays for anyone who just wants to run one file.
- **The license page this installer shows is the MIT license** (`installer\EULA.txt`, plus
  `THIRD-PARTY-NOTICES.txt` installed beside the exe). The Guard add-on builds its installer from this same .wxs with
  its own EULA, and the two share an upgrade code on purpose: they are one product with different features, so one
  replaces the other instead of sitting beside it.

## 2.1.9

- **History loads in a window, not all at once**: the window used to page the entire history into memory at
  start-up and then re-filter all of it on every change, every keystroke and every review click. It keeps the
  most recent 20,000 changes now, Activity says when it stopped there, and **Export CSV** still writes everything —
  so a history several years old opens as quickly as a young one.
- **"Needs a look" is decided once per change**: the flagging rules ran over the whole list again on every
  refresh (each change's name against the security-product list, among other things). The answer is now
  remembered per change and worked out again when the history is reloaded.
- **CI**: every push and pull request builds the solution on a Windows runner and runs all 94 tests, including
  the integration tests that scan the machine and use the named pipe, then publishes the single-file exe — so a
  pull request shows whether the release build works, not just whether it compiles.
- **A release is published from a tag**: pushing a tag named `v<version>` (as in `v2.1.9`) builds AppSentry.exe
  and creates the GitHub release with its SHA-256 checksum, using that version's CHANGELOG section as the notes.
- **The release recipe is in the repo**: `publish.ps1` holds the publish flags that used to live only in the
  README, and CI runs that same script, so the published exe cannot drift from what the docs describe.

## 2.1.8

- **No more stacks of "UpdateToolTip failed" boxes**: when Windows lost the tray icon (Explorer restarting, or the icon
  going up before the taskbar was ready at sign-in), every tooltip refresh threw, and with Guard refreshing every 3
  seconds the error boxes piled up. Tray updates now never fail out: the problem is logged and the icon rebuilt.
- An error that repeats now shows one box at a time.

## 2.1.7

- **Mark reviewed stays in one place**: the button now sits in a fixed bar at the top of the details pane, above the
  scrolling content, instead of below the title and warning, where it moved whenever either wrapped to another line.
  Clicking through a run of alerts no longer means finding it again each time.
- **No false "account changed" on scheduled tasks**: a task saved with an account's SID and later with its name (the
  Firefox updater does this) was reported as moved to another account. Accounts are now compared by identity.

## 2.1.6

- **Connects to the service after a restart**: the service starts delayed, a minute or two after sign-in, and the app
  started at sign-in gave up on it after under a second, so it ran in local mode (no Guard) until reopened. Started at
  sign-in, it now waits up to 5 minutes for a service that is set to start.

## 2.1.5

- **Starts at sign-in again**: the installer now registers a Task Scheduler task that starts the tray app for each
  user who signs in, in place of the per-user Run key. On a test PC Explorer never ran that entry, so after every
  restart the app stayed off until opened by hand. "Start with Windows" in Settings is now a per-user choice the task
  respects, and the old Run entry is removed so the app can't start twice. Uninstalling removes the task.
- A second copy started at sign-in no longer pops the window open; it just exits.

## 2.1.4

- **Installer**: an upgrade no longer stalls for several minutes. Where Group Policy turns off automatic application
  shutdown (common on managed PCs), Windows Installer scans every running program for files it is about to replace with
  an old, slow method, which took 3 to 5 minutes of CPU on a test PC. The installer now stops the service and closes the
  tray app, then moves the old files aside before that check (they are deleted when the install succeeds and put back if
  it fails), so an upgrade takes about 10 seconds. Fresh installs and uninstalls were already quick. Upgrading from 2.1.3
  or earlier can still wait: those packages do not have this.

## 2.1.3

- **Diagnostics**: the tray app now keeps its own small log (`%LOCALAPPDATA%\AppSentry	ray.log`): when it starts, why
  its window hides or the app exits, Windows sign-out, and any exception nothing handled. When the tray app talked to the
  service it wrote no log at all, so an app that closed by itself left no trace.

## 2.1.2

- **Installer**: upgrading, reinstalling or uninstalling while AppSentry is running no longer stalls for about five
  minutes (twice) on PCs where Windows' automatic application shutdown is disabled by policy: the installer now stops the
  service and closes the tray app itself before Windows Installer checks for files in use.

## 2.1.1

- **Filter chips**: a chip that is on shows a check mark, a mouse click no longer leaves a focus outline that looked like
  a third state, a tooltip says what a chip does, and the line under the chips says what is filtering ("Showing 8 of 12
  changes · only Installed, Updated").

## 2.1.0

A redesign, plus the fixes since 2.0.2.

- **New look**: AppSentry's own indigo accent replaces the Windows accent color (check boxes, toggles, chips, links and
  buttons included), tuned for light and dark. The selected page is tinted in the navigation. Apps without an icon get a
  colored letter tile instead of an identical grey box. Search boxes have a clear button, and filters sit on two tidy
  rows. The window opens 1360 px wide (never larger than the screen) and won't go below 1200.
- **Settings**: an About section with the version and a *Copy support info* button (version, Windows version and scan
  status; nothing about your apps or files).
- **Security**: the service unpacks its native libraries into an admin-only folder instead of `C:\Windows\Temp`; the
  pipe caps request size and connections, refuses to serve under a name another process grabbed, and throttles scans by
  standard users; Chocolatey and Scoop files are read with DTDs off and a size cap; the installer copies only the exe
  and won't adopt a data folder someone else created.
- **Fixes**: the service keeps its own identity after a tray client connects; Activity no longer folds an *All users*
  entry into a per-profile one, and counts and copies per row; the tray tooltip keeps what needs a look when an
  edition adds long lines; the installer waits for a locked file instead of giving up; `--install-service --quiet`
  for installers and scripts.

## 2.0.2 and earlier

See the [releases](https://github.com/vonkdj98/AppSentry/releases).
