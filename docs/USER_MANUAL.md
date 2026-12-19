# ZIPMASTER User Manual

Version 1.0.0 · ZIPMASTER Software

ZIPMASTER creates, opens, extracts and manages archives on Windows 10 and Windows 11. It works with ZIP, RAR, 7Z, TAR, GZ, BZ2 and XZ files. It protects ZIP archives with AES-256 encryption and blocks unsafe archive contents automatically.

---

## 1. Getting started

Start ZIPMASTER from the Start menu or the desktop shortcut. The **dashboard** shows:

- **Four main actions:** Create New Archive, Extract Archive, Compress Files and Open Archive.
- **Statistics:** archives created and extracted, files processed and the total space you have saved.
- **Recent archives** and **recently extracted** folders. Click an entry to open it.
- **Quick settings:** your default compression level, theme and how existing files are handled.

The **sidebar** on the left takes you to every page: Home, Create Archive, Compress Files, Extract Archive, Open Archive, Recent Files, Compression History, Settings, Help and About ZIPMASTER. The sun/moon button at the bottom switches between the light and dark themes.

> **Tip:** Drag files or an archive onto the ZIPMASTER window. A single archive opens in the archive browser; anything else goes to **Create Archive**.

---

## 2. Creating an archive

1. Open **Create Archive** (or press **Ctrl + N**).
2. Add content with **Add files**, **Add folder**, or by dragging files and folders into the list. Any file type works: documents, spreadsheets, presentations, PDFs, photos, videos, music, programs and more.
3. Choose the **archive name** and the **Save to** folder.
4. Pick the **format**:
   - **ZIP**: opens everywhere and supports passwords. This is the recommended format.
   - **TAR.GZ**: common on Linux and macOS.
   - **TAR**: packages files without compression.
5. Choose the **compression level**:

   | Level | What it does |
   |---|---|
   | Store | Packages files without compressing them. Fastest. |
   | Fastest | Light compression, very quick. |
   | Fast | Good compression, quick. |
   | Normal | Balanced. Recommended for most files. |
   | Maximum | Smallest archive, slowest. |

6. Keep **Preserve folder structure** switched on to keep sub-folders. Switched off, every file is stored at the top level of the archive.
7. Optional: turn on **Protect with password** (see section 6).
8. Click **Create Archive**. A progress window shows the current file, the number of completed files, sizes, elapsed time, estimated time remaining and speed. You can **Cancel** at any time.

When the archive is finished, the progress window shows the original size, compressed size, space saved, compression percentage, compression ratio and processing time.

**Your original files are never changed.** ZIPMASTER only reads them. The archive is written to a temporary file first and renamed only after it is complete. A cancelled or failed operation never leaves a broken archive behind.

### Adding to or updating an existing ZIP archive

On the Create Archive page, switch on **Add to an existing ZIP archive**, choose the archive, and pick a mode:

- **Add and replace files**: adds everything. Files with the same name are replaced.
- **Update (newer files only)**: adds new files and replaces files only when your copy is newer.

You can also add files from the archive browser (section 5).

---

## 3. Compress Files (with a savings report)

**Compress Files** is the quickest way to shrink files and see exactly how much space you save.

- Before you start, the **Expected compression** column shows how well each file will compress (High, Medium or Low).
- Some files are **already compressed** internally: JPG, PNG, MP4, MP3, DOCX, XLSX, PPTX, PDF and ZIP files. ZIPMASTER packages them safely without changing them, but the archive will be only slightly smaller (typically 0–5%). The page tells you when this applies.
- After compressing, the report shows the original size, compressed size, space saved, compression percentage, ratio and time, plus a per-file table.

The archive is saved next to your files, or in another folder you choose. It gets the file's name, or the folder name when several items are compressed. An existing archive is never overwritten. ZIPMASTER uses a new name such as `Report (2).zip`.

---

## 4. Extracting archives

1. Open **Extract Archive** (or press **Ctrl + E**) and choose an archive, or drop one onto the page.
2. ZIPMASTER shows the archive's format, number of files and folders, and sizes.
3. Choose the destination:
   - **Extract to a new folder** named after the archive (recommended).
   - **Extract here**: the folder that contains the archive.
   - **Extract to another folder** of your choice.
4. Choose what happens **if a file already exists**:
   - **Ask me each time**: you choose Replace, Skip or Keep both for each file. You can also apply your answer to all remaining files.
   - **Replace existing files**
   - **Skip existing files**
   - **Keep both**: the new file is saved as `name (2).ext`.
5. For password-protected archives, enter the password.
6. Click **Extract**.

Every extracted file is verified against the checksum (CRC-32) stored in the archive. Files are written under a temporary name and renamed only after they pass the check. ZIPMASTER **never opens or runs extracted files**. The optional setting "Open the destination folder after extraction" only opens the folder in File Explorer.

---

## 5. The archive browser (Open Archive)

Open an archive with **Open Archive** (or **Ctrl + O**), from **Recent Files**, by double-clicking an associated archive, or with **Open with ZIPMASTER** in File Explorer.

| You want to… | Do this |
|---|---|
| Open a folder | Double-click it or press **Enter** |
| Go up one level | **Backspace** or the ↑ button. Use the path bar to jump to any level. |
| Search | Type in **Search in archive** (or press **Ctrl + F**). Results come from the whole archive. |
| Sort | Click a column header, or use **Sort by** and the direction button. Folders stay on top. |
| Select everything | **Select all** or **Ctrl + A** |
| Extract | **Extract all** or **Extract selected**. Selected items keep their paths relative to the current folder. |
| Add files or folders | **Add files** / **Add folder**, or drag them onto the browser. They go into the current folder. |
| Delete | Select items and click **Delete** (or press **Delete**). |
| Rename | Select one item and click **Rename** (or press **F2**). |
| Check for damage | **Test** decompresses everything in memory and verifies every checksum. Nothing is written to disk. |

The columns show the name, type, original size, compressed size, space saved and date modified. A lock icon marks encrypted files.

**Editing (add, delete, rename) is available for ZIP archives.** RAR, 7Z and TAR archives are read-only in ZIPMASTER: you can browse, search, extract and test them.

---

## 6. Passwords and encryption

When creating a ZIP archive, switch on **Protect with password**, then enter and confirm the password. Choose the encryption method:

- **AES-256 (recommended):** strong encryption. Opens in ZIPMASTER, 7-Zip, WinRAR, WinZip and most modern tools. *Windows Explorer's built-in ZIP viewer cannot open AES archives.*
- **ZipCrypto (legacy):** weak, but opens almost everywhere, including Windows Explorer. Use it only when the recipient has no other tool.

Important:

- ZIP encryption protects the **contents** of files. File **names** remain visible in every ZIP archive.
- There is no way to recover a forgotten password. Keep it safe.
- When you add files to an encrypted archive, the new files are encrypted with the same password. Renaming entries re-encrypts them with AES-256.
- ZIPMASTER extracts password-protected ZIP (AES and ZipCrypto), 7Z and RAR archives. If the password is wrong, ZIPMASTER tells you, and no partial files are left behind.

---

## 7. Windows File Explorer integration

When you install ZIPMASTER with the "right-click menu" option, or enable it in **Settings → Windows Explorer integration**, right-clicking files and folders shows a **ZIPMASTER** submenu:

| Command | What it does |
|---|---|
| Add to ZIP (same name) | Creates `name.zip` next to the item at once. With several items selected, they all go into one archive named after the folder. |
| Compress with ZIPMASTER… | Opens Compress Files with the selection. |
| Create ZIP Archive… | Opens Create Archive with the selection, so you can choose all the options. |
| Extract Here | Extracts the archive into its own folder (archives only). |
| Extract to New Folder | Extracts into a new folder named after the archive (archives only). |
| Open with ZIPMASTER | Opens the archive browser (archives only). |
| Test Archive | Checks the archive for damage (archives only). |

**Windows 11:** classic menu commands appear under **Show more options** (or press **Shift + F10**).

The installer also adds **Send to → ZIPMASTER - Add to ZIP**. It is handy for very large selections.

### Opening archives by double-click

During setup, tick **Open archive files … with ZIPMASTER**, or use **Settings → Also open .zip, .rar, … files with ZIPMASTER**. Windows may keep its own choice for some file types. In that case, open **Settings → Apps → Default apps**, find ZIPMASTER, and choose it for `.zip`. ZIPMASTER never changes associations without your consent. Uninstalling restores the previous associations.

---

## 8. Settings

All settings are saved automatically in `%AppData%\ZIPMASTER\settings.json`.

| Setting | Purpose |
|---|---|
| Theme | Light (default), Dark, or follow Windows |
| Show splash screen | Splash screen at start-up |
| Default compression level / format / encryption | Used for new archives and for "Add to ZIP" |
| Default location for new archives | Empty = next to the files |
| Preserve folder structure by default | |
| Default extraction location | Empty = next to the archive |
| When a file already exists | Ask, Replace, Skip or Keep both |
| Confirm before overwriting | Asks before replacing existing files or archives |
| Open the destination folder after extraction | Opens File Explorer only. Files are never run. |
| Remember recent archives | Turn off for more privacy |
| Clear application history | Removes recent lists, history and statistics |
| Windows Explorer integration | Turn the right-click menu on or off for your account |
| Diagnostics | Location of log files for troubleshooting |

**Restore defaults** resets every setting.

---

## 9. Recent Files and Compression History

- **Recent Files** lists recently used archives (open, extract, show in folder, remove from list) and the folders you extracted to.
- **Compression History** lists every operation with its date, operation, archive, number of files, original and compressed size, saving, duration and result. Double-click an entry to show the archive in File Explorer. The totals at the top show your overall savings.

---

## 10. Supported formats

| Format | Open | Extract | Create | Edit | Passwords |
|---|---|---|---|---|---|
| ZIP / ZIPX | ✔ | ✔ | ✔ | ✔ | AES-256, ZipCrypto (create and extract) |
| RAR 4 / RAR 5 | ✔ | ✔ | — | — | extract |
| 7Z | ✔ | ✔ | — | — | extract (including encrypted file lists) |
| TAR | ✔ | ✔ | ✔ | — | — |
| TAR.GZ / TGZ | ✔ | ✔ | ✔ | — | — |
| TAR.BZ2 / TAR.XZ | ✔ | ✔ | — | — | — |
| GZ / BZ2 / XZ (single file) | ✔ | ✔ | — | — | — |

**Why can't ZIPMASTER create RAR files?** RAR is a proprietary format. Only RARLAB (the makers of WinRAR) may create RAR archives, and no open-source library offers RAR creation. ZIPMASTER extracts RAR archives with the open-source SharpCompress library. For maximum compatibility, ZIP is the best choice for sharing.

---

## 11. Safety features

- **Zip Slip protection:** entries such as `../../Windows/file` or `C:\Windows\file` are blocked and reported. Nothing is ever written outside the destination folder you chose.
- **Links are never extracted:** symbolic and hard links inside TAR archives are skipped.
- **Unsafe names are fixed:** names Windows cannot store (for example `CON`, `a:b`, or names ending with a dot) are renamed safely.
- **Checksums:** every extracted file is verified. Damaged files are reported and removed.
- **No overwriting by surprise:** existing files are only replaced if you choose to.
- **Atomic writes:** archives are written to a temporary file and moved into place only when complete. When you edit an archive, the original stays untouched until the new version is finished.
- **Locked files:** files open in another program (for example an open Excel workbook) are skipped with a clear message. The rest of the operation continues.
- **Disk space:** ZIPMASTER checks free space before extracting and stops cleanly if the disk fills up.
- **Nothing runs automatically:** extracted files are never opened or executed.

---

## 12. Keyboard shortcuts

| Keys | Action |
|---|---|
| Ctrl + N | Create Archive |
| Ctrl + O | Open Archive |
| Ctrl + E | Extract Archive |
| Ctrl + , | Settings |
| F1 | Help |
| Ctrl + A | Select all (archive browser) |
| Enter / Backspace | Open folder / go up (archive browser) |
| Delete / F2 | Delete / rename (ZIP archives) |
| Ctrl + F | Search in the archive |

---

## 13. Troubleshooting

| Problem | Solution |
|---|---|
| "Incorrect password" | Check Caps Lock and the keyboard language. Passwords are case-sensitive. |
| "The archive could not be read" | The file may be incomplete (for example an interrupted download). Download it again, then use **Test**. |
| "…is open in another program" | Close the program that is using the file and try again. |
| "Not enough disk space" | Free up space or choose another destination. Nothing was left half-written. |
| A ZIP will not open in Windows Explorer | It is probably AES-encrypted. Open it with ZIPMASTER, or create it with ZipCrypto for Explorer compatibility. |
| The ZIPMASTER menu is missing in Windows 11 | Choose **Show more options** in the right-click menu, or check Settings → Windows Explorer integration. |
| The archive got only slightly smaller | The files were already compressed (photos, video, music, Office files, PDFs). This is normal. |

Diagnostic logs are stored in `%LocalAppData%\ZIPMASTER\Logs` (Settings → Diagnostics → Open log folder). The command `ZIPMASTER.exe --self-test` checks every window and runs a full compress/extract cycle. It writes a report to the same folder.

---

## 14. Uninstalling

Use **Settings → Apps → Installed apps → ZIPMASTER → Uninstall**, or **Start menu → ZIPMASTER → Uninstall ZIPMASTER**. Uninstalling removes the program, its shortcuts, the right-click menu and its file associations, and restores the previous associations. Your settings in `%AppData%\ZIPMASTER` are kept. Delete that folder if you no longer need them.
