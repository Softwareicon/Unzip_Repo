# Installing ZIPMASTER

## Requirements

- Windows 10 version 1809 or later, or Windows 11, 64-bit (x64)
- About 200 MB of free disk space
- **No .NET installation is required.** ZIPMASTER is self-contained.

## Option A: Installer (recommended)

1. Run **`ZIPMASTER_Setup.exe`**.
2. Windows SmartScreen may show "Windows protected your PC" because the installer is not code-signed. Click **More info → Run anyway**. Code signing is recommended before public distribution (see the README).
3. Choose to install **for all users** (needs administrator rights) or **only for me**.
4. Accept the license, choose the folder (default `C:\Program Files\ZIPMASTER`), and select the options:

   | Option | Default | Effect |
   |---|---|---|
   | Create a desktop shortcut | on | Desktop icon |
   | Add ZIPMASTER to the File Explorer right-click menu | on | ZIPMASTER submenu for files and folders |
   | Add "ZIPMASTER - Add to ZIP" to the Send to menu | on | Send to entry |
   | Open archive files with ZIPMASTER | **off** | Makes ZIPMASTER the default program for .zip, .rar, .7z, .tar, .gz, .tgz, .bz2, .xz. This changes your defaults, so it only happens if you tick it. |

5. Click **Install**, then **Finish** to start ZIPMASTER.

Start menu entries: **ZIPMASTER**, **ZIPMASTER User Manual** and **Uninstall ZIPMASTER**.

## Option B: Portable

Copy **`ZIPMASTER.exe`** anywhere and run it. Everything is inside the single file. To add the right-click menu without the installer, open **Settings → Windows Explorer integration → Enable for my account**.

## Silent installation (IT administrators)

```
ZIPMASTER_Setup.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /TASKS="contextmenu,sendto"
ZIPMASTER_Setup.exe /VERYSILENT /TASKS="contextmenu,sendto,associate,desktopicon"
"C:\Program Files\ZIPMASTER\unins000.exe" /VERYSILENT
```

## Uninstalling

Use **Settings → Apps → Installed apps → ZIPMASTER → Uninstall**, or the Start menu entry **Uninstall ZIPMASTER**. This removes the program, shortcuts, right-click menu, Send to entry and file associations, and restores the previous defaults. User settings in `%AppData%\ZIPMASTER` are kept.

## Upgrading

Run a newer `ZIPMASTER_Setup.exe` over the existing installation. Settings and history are preserved. Setup closes ZIPMASTER automatically if it is running.

## Building from source

See [README.md](../README.md#building). In short, double-click **`BUILD.cmd`** in the source folder. It installs the .NET 8 SDK if needed (after asking you), builds, runs all tests, publishes `ZIPMASTER.exe`, runs the UI self-test, and compiles `ZIPMASTER_Setup.exe` into the `artifacts` folder.
