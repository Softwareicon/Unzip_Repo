# ZIPMASTER: Manual Test Checklist (Windows)

The automated test suite (`tests/ZipMaster.Core.Tests`) covers the compression engine on any OS. The UI self-test (`ZIPMASTER.exe --self-test`, run by `build\build.ps1`) loads every window, page and dialog in both themes and performs a real encrypted compress/extract cycle inside the packaged app.

The checks below need a real Windows desktop and File Explorer. Record the result and date for each release.

| # | Area | Steps | Expected |
|---|---|---|---|
| M1 | Install | Run `ZIPMASTER_Setup.exe`, all users, all tasks except "associate" | Installs to `C:\Program Files\ZIPMASTER`. Start menu shows 3 entries. Desktop icon present. |
| M2 | First start | Launch from the Start menu | Splash screen, then the dashboard in light theme. No .NET prompt. |
| M3 | Dark mode | Click the moon icon, visit every page | Every page readable. Title bar turns dark. |
| M4 | Create (UI) | Create Archive → drag 3 files + 1 folder → Normal → Create | Progress window, then results with sizes, saving, ratio and time. Archive opens in 7-Zip/WinRAR. |
| M5 | Encrypted ZIP | Create with password, AES-256 | 7-Zip asks for the password and extracts. Explorer shows names but cannot extract (expected for AES). |
| M6 | ZipCrypto | Create with password, ZipCrypto | Windows Explorer can extract with the password. |
| M7 | Compress Files | Add `.txt`, `.jpg`, `.mp4`, `.docx` → Compress | Advisory about already-compressed files. Per-file table. JPG/MP4 show small savings. |
| M8 | Extract (UI) | Extract Archive → each destination mode → "Ask me" with an existing file | Conflict dialog with Replace / Skip / Keep both / apply to all. |
| M9 | Browser | Open a ZIP with sub-folders: navigate, search, sort by each column, Select all, Extract selected | Works. Folders stay on top. Status bar shows the selection size. |
| M10 | Browser edit | Add files, Rename (F2), Delete (Del), Test | Archive updates. Test reports no errors. |
| M11 | Read-only formats | Open `.rar`, `.7z`, `.tar.gz` | Browse, extract and test work. Edit buttons disabled. Read-only badge shown. |
| M12 | Cancel | Start compressing a 2 GB file → Cancel | Stops within a second. No `.zip` or `.zmtmp` file left. |
| M13 | Right-click: files | Right-click a file → Show more options → ZIPMASTER → Add to ZIP | `file.zip` appears next to it. Progress window closes automatically. |
| M14 | Right-click: multi-select | Select 5 files → ZIPMASTER → Add to ZIP | **One** archive named after the folder containing all 5 files. |
| M15 | Right-click: folder | Right-click a folder → ZIPMASTER → Compress with ZIPMASTER… | ZIPMASTER opens Compress Files with the folder. |
| M16 | Right-click: archive | Right-click a `.zip` → Extract Here / Extract to New Folder / Open / Test | Each works. Extract items appear only for archives. |
| M17 | Send to | Select files → Send to → ZIPMASTER - Add to ZIP | One archive containing all the files. |
| M18 | Locked file | Open an `.xlsx` in Excel, compress its folder | The workbook is skipped with an "open in another program" warning. The others are compressed. |
| M19 | Associations off | After M1, double-click a `.zip` | Opens in the previous default (Explorer). ZIPMASTER is listed under "Open with". |
| M20 | Associations on | Settings → Enable for my account with "Also open…" ticked, or reinstall with the task | Double-clicking `.zip` opens ZIPMASTER (or Windows asks once → choose ZIPMASTER). Archives show the ZIPMASTER icon. |
| M21 | Long paths / Unicode | Extract an archive with Hindi/Chinese names and paths > 260 characters | Names correct. With the Windows long-path policy enabled, long paths work. |
| M22 | Uninstall | Uninstall from Settings → Apps | Program folder, shortcuts, right-click menu, Send to and associations removed. Previous `.zip` default restored. |
| M23 | Upgrade | Install again over an existing installation | Settings and history kept. |
