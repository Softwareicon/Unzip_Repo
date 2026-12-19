# ZIPMASTER

**ZIPMASTER** is a Windows desktop application for creating, opening, extracting and managing archives, in the spirit of WinRAR and 7-Zip.

- **Platform:** Windows 10 (1809+) and Windows 11, 64-bit
- **Stack:** C# · .NET 8 · WPF · MVVM (CommunityToolkit.Mvvm) · SharpCompress · SharpZipLib · System.IO.Compression · Inno Setup

## Features

| Area | What is implemented |
|---|---|
| Create | ZIP, TAR, TAR.GZ from files, multiple files and folders (drag & drop); custom name and destination; 5 compression levels (Store, Fastest, Fast, Normal, Maximum); preserve or flatten folder structure; AES-256 or ZipCrypto passwords; add to / update existing ZIP |
| Compress Files | Per-file compressibility analysis before compressing ("already compressed" advisory for JPG, MP4, DOCX…); report with original size, compressed size, space saved, %, ratio, time and per-file results |
| Extract | Full or selected entries; to the archive's folder, a new folder or any folder; overwrite / skip / keep both / ask (with "apply to all"); password-protected ZIP, 7Z, RAR; CRC verification of every file; progress and cancellation |
| Archive browser | Folder navigation, breadcrumb, search across the archive, sort by name/type/size/compressed size/date, select all, extract selected, add files/folders, delete, rename, integrity test; shell icons and type names; context menu and keyboard shortcuts |
| Formats (read) | ZIP/ZIPX (Deflate, Deflate64, LZMA, BZip2, PPMd, AES, ZipCrypto), RAR 4/5, 7Z (incl. encrypted headers), TAR, TAR.GZ, TAR.BZ2, TAR.XZ, GZ, BZ2, XZ |
| Progress window | Operation, current file, files done/total, %, bar, total and processed size, elapsed, remaining, speed, Cancel; results summary afterwards |
| Explorer integration | ZIPMASTER submenu: Add to ZIP (same name), Compress with ZIPMASTER…, Create ZIP Archive…, Extract Here, Extract to New Folder, Open with ZIPMASTER, Test Archive; multi-selection merged into one archive; Send to; file associations only with consent; clean uninstall |
| Security | Zip Slip / path traversal protection, no links extracted, Windows-reserved/invalid names sanitised, CRC/size verification, atomic writes (temp file + rename), never overwrites without consent, locked-file and disk-full handling, extracted files never executed |
| UI | Windows 11-inspired light (default) and dark themes, dashboard with statistics and recent items, sidebar navigation, splash screen, About page, themed dialogs, dark title bar |
| Settings | Default extract/archive location, compression level, format, encryption, overwrite behaviour, theme, confirm before overwriting, open destination after extraction, remember recent archives, clear history, Explorer integration toggle; saved to `%AppData%\ZIPMASTER\settings.json` |

## Solution layout

```
ZIPMASTER/
├── BUILD.cmd                         Double-click: build + test + publish + self-test + installer
├── ZIPMASTER.sln                     Visual Studio 2022 solution
├── Directory.Build.props             Version 1.0.1, company, shared settings
├── src/
│   ├── ZipMaster.Core/               Engine (cross-platform, no UI)
│   │   ├── Archives/                 ArchiveCreator, ArchiveExtractor, ArchiveTester, ZipEditor, ArchiveSource, SourcePlanner
│   │   ├── Models/                   Requests, results, enums, exceptions, format detection
│   │   ├── Persistence/              Settings and history (JSON)
│   │   ├── Services/                 ArchiveService (public async API), CompressibilityAdvisor, AppLog
│   │   ├── Shell/                    Command line, Explorer multi-select merging, menu layout
│   │   └── Utilities/                PathSafety (Zip Slip), CRC-32, progress tracking, naming, I/O errors
│   └── ZipMaster.App/                WPF application → ZIPMASTER.exe
│       ├── Views/ + Dialogs/         XAML pages and windows
│       ├── ViewModels/               MVVM view models
│       ├── Services/                 Dialogs, themes, progress runner, workflows, Explorer registration, self-test
│       ├── Themes/                   Light.xaml, Dark.xaml, Styles.xaml (all control templates)
│       ├── Assets/                   Logo and icons
│       └── Docs/                     HTML user manual (installed with the app)
├── tests/ZipMaster.Core.Tests/       xUnit tests + fixtures made with 7-Zip, RAR, tar, gzip, bzip2, xz, Info-ZIP
├── installer/ZIPMASTER.iss           Inno Setup script (+ wizard artwork, license)
├── tools/InnoSetup/                  Portable Inno Setup 6.3.1 compiler (unmodified, see license.txt)
├── build/                            build.ps1 (Windows), build.sh (CI), asset/fixture/manual generators
└── docs/                             User manual, installation guide, manual test checklist, test report
```

### Architecture

- **MVVM:** each page is a view model (`ViewModels/`) shown through a `DataTemplate` (`App.xaml`). Views contain only view-specific code, such as grid selection and keyboard shortcuts in the archive browser.
- **Engine:** `ArchiveService` exposes async operations (`CreateAsync`, `ExtractAsync`, `ListAsync`, `AddAsync`, `DeleteAsync`, `RenameAsync`, `TestAsync`). Each runs on a worker thread with `IProgress<OperationProgress>` and a `CancellationToken`, so the UI never freezes. Progress reports are throttled to about 15 per second.
- **Reading** all formats: SharpCompress (random access for ZIP/RAR/7Z/TAR, forward-only for compressed TARs). Plain `.gz` uses System.IO.Compression.
- **Writing ZIP:** SharpZipLib, because neither SharpCompress nor System.IO.Compression can write encrypted ZIP files. **TAR/TAR.GZ:** System.Formats.Tar + System.IO.Compression.
- **Editing ZIP:** deleting entries copies the remaining entries byte-for-byte (SharpZipLib update). Add, update and rename rebuild the archive into a temporary file and replace the original only after success.

## Building

### Windows (complete build, recommended)

Double-click **`BUILD.cmd`**, or run:

```powershell
powershell -ExecutionPolicy Bypass -File build\build.ps1
```

The script:

1. Checks for the .NET 8 SDK. If it is missing, it offers `winget install Microsoft.DotNet.SDK.8`.
2. Restores packages and builds `ZIPMASTER.sln` in Release mode.
3. Runs the automated tests (`artifacts\test-results`).
4. Publishes a self-contained single-file `ZIPMASTER.exe` for win-x64 (`artifacts\publish\win-x64`).
5. Runs `ZIPMASTER.exe --self-test`, which opens every window, page and dialog in both themes and performs an AES-256 compress/extract round trip inside the packaged app.
6. Compiles `ZIPMASTER_Setup.exe` with `tools\InnoSetup\ISCC.exe`.

Results: `artifacts\ZIPMASTER.exe`, `artifacts\ZIPMASTER_Setup.exe`, `artifacts\build.log`, `artifacts\selftest.txt`.

### Visual Studio 2022

Open `ZIPMASTER.sln` (requires the ".NET desktop development" workload), set **ZipMaster.App** as the startup project and press F5. Run the tests from Test Explorer.

### Command line

```bash
dotnet test tests/ZipMaster.Core.Tests -c Release
dotnet publish src/ZipMaster.App -c Release -r win-x64 -o artifacts/publish/win-x64
tools\InnoSetup\ISCC.exe /DPublishDir=%CD%\artifacts\publish\win-x64 installer\ZIPMASTER.iss
```

## Command-line interface (used by Explorer integration)

```
ZIPMASTER.exe [archive]                 open an archive in the browser (or start Create Archive for other files)
ZIPMASTER.exe --open <archive>
ZIPMASTER.exe --add-to-zip <paths…>     create <name>.zip next to the items (multi-selection merged)
ZIPMASTER.exe --compress <paths…>       open Compress Files with the items
ZIPMASTER.exe --create <paths…>         open Create Archive with the items
ZIPMASTER.exe --extract-here <archive>  extract next to the archive
ZIPMASTER.exe --extract-folder <archive> extract into a new folder named after the archive
ZIPMASTER.exe --test <archive>          integrity test
ZIPMASTER.exe --register-shell [--associate]   per-user right-click menu (and associations)
ZIPMASTER.exe --unregister-shell        remove the per-user registration
ZIPMASTER.exe --self-test [report.txt]  UI and engine self-test (exit code 0 = passed)
```

## Known limitations

- **RAR creation is not possible.** RAR is proprietary. Only RARLAB's own tools may create RAR archives, and no open-source library supports it. RAR (v4/v5) archives are opened, extracted and tested with SharpCompress. 7Z creation is not supported by SharpCompress either. 7Z, RAR, TAR.BZ2/XZ and GZ/BZ2/XZ archives are read-only. ZIP is fully editable; TAR and TAR.GZ can be created.
- **Windows 11 compact context menu:** classic registry-based commands appear under "Show more options". Adding entries to the new compact menu requires a signed MSIX-packaged COM extension.
- **Multi-selection limit:** Explorer runs a registry command for up to 15 selected items. ZIPMASTER merges them into one archive. For larger selections, use **Send to → ZIPMASTER - Add to ZIP**, drag and drop, or the Create Archive page.
- **Editing performance:** adding files to, or renaming entries in, a ZIP rebuilds the archive. Existing entries are decompressed and recompressed, so the time is proportional to the archive size. Deleting entries is fast (byte copy).
- **ZIP encryption** protects file contents, not file names (this is how the ZIP format works). AES-256 archives cannot be opened by Windows Explorer's built-in ZIP viewer. Use ZipCrypto (weaker) for compatibility.
- **Encrypted entries edited** in ZIPMASTER are re-encrypted with AES-256, including entries that were originally ZipCrypto.
- **Multi-volume (split) archives** are not supported in 1.0.
- **Code signing:** the build is not code-signed, so Windows SmartScreen may warn on first run. Sign `ZIPMASTER.exe` and `ZIPMASTER_Setup.exe` with a code-signing certificate (`signtool sign /fd SHA256 /tr http://timestamp.digicert.com /td SHA256 …`) before public distribution.

## License

Copyright © 2026 ZIPMASTER Software. Third-party components (MIT): .NET, SharpCompress, SharpZipLib, CommunityToolkit.Mvvm. Inno Setup is © Jordan Russell and Martijn Laan (see `tools/InnoSetup/license.txt`).
