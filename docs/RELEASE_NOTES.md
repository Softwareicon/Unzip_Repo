ZIPMASTER for Windows 10 (1809+) and Windows 11, 64-bit.

- **ZIPMASTER_Setup.exe**: installer (Start menu, desktop shortcut, right-click menu, Send to).
- **ZIPMASTER.exe**: portable single-file app, runs without installing.

## Fixed in 1.0.1

- **RAR archives** (RAR 4 and RAR 5, with or without a password) open, list, extract and test correctly. Before, every RAR file was reported as damaged.
- **Password-protected 7z archives** open and extract, with or without encrypted file names (7-Zip "Encrypt file names"). Before, they were reported as unsupported.
- **ZipCrypto passwords with non-English characters** (for example ä, ñ, हिंदी) work. ZIPMASTER writes them as UTF-8, and opens ZipCrypto archives from other tools that used UTF-8 or the Windows code page.
- **Cancel** while creating an archive, or while adding files to one, stops cleanly with no error message and leaves no temporary files. The original archive stays unchanged.
- **Damaged or incomplete .tar.gz, .tar.bz2, .tar.xz and .gz files** are reported as damaged by Test and Extract, instead of silently giving shortened files. Multi-part .gz files are read completely.
- **Path safety:** entries stored with an absolute path (such as "/name.txt" or "C:\Windows\...") are now blocked during extraction, like entries that use "..".
- **Duplicate names** that differ only in letter case get a "(2)" copy that keeps the existing folder's spelling.

Every build is checked automatically before release: 162 engine tests, the in-app UI self-test, and a silent install, self-test and uninstall of the installer.

The files are not code-signed, so Windows SmartScreen may warn on first run: click "More info" and then "Run anyway".
