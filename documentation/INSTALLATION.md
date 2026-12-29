# Installation

This page is about Windows. For a phone, see [ANDROID.md](ANDROID.md).

## What you need

- Windows 11, 64-bit (x64). Windows 10 (64-bit) should also work but is not the target.
- About 200 MB of disk space and 4 GB of memory.
- No internet connection, administrator rights, .NET installation, or account.

## Install

1. Run `GrammarMaster-1.3.0-win-x64-setup.exe`.
2. The installer is **not digitally signed**, because a signing certificate costs money. Windows SmartScreen may therefore show "Windows protected your PC." To check that you have the original file first, compare its hash with `SHA256SUMS.txt`:

   ```powershell
   Get-FileHash .\GrammarMaster-1.3.0-win-x64-setup.exe
   ```

   If it matches, select **More info**, and then **Run anyway**.
3. Follow the steps. GrammarMaster is installed for your Windows account only, in `%LocalAppData%\Programs\GrammarMaster`.

**Without installing:** unzip `GrammarMaster-1.3.0-win-x64-portable.zip` and run `GrammarMaster.exe`. Your progress is still kept in `%LocalAppData%\GrammarMaster`. To keep it elsewhere, such as on a USB drive, set the environment variable `GRAMMARMASTER_DATA` to a folder before you start the app.

**Silent installation:** run the setup file with `/S`, and add `/D=C:\Path` as the last option to choose a folder.

## Update

Close GrammarMaster and run the newer setup file. It replaces the program and the lessons. Your progress, notes, settings, and imported packs stay, and a backup is made before your progress file is upgraded.

## Speech (optional)

Listening needs an English voice, and speaking practice needs English speech recognition. Many Windows computers already have both. If GrammarMaster says that one is missing, open Windows Settings > Time & language > Language & region > English (United States) > Language options, and install the speech features. Windows downloads them once; afterward they work offline.

## Uninstall

Use **Settings > Apps > Installed apps > GrammarMaster > Uninstall**. The uninstaller asks whether to delete your progress as well; the default is to keep it. It also removes the daily reminder. If you use the portable version, turn the reminder off in Settings before you delete the folder.

## If something goes wrong

| Problem | What to do |
|---|---|
| Setup says that GrammarMaster is open | Close the app, and then select Retry |
| The app doesn't start | Look at the newest file in `%LocalAppData%\GrammarMaster\logs` |
| A blank or flickering window | Set the environment variable `GRAMMARMASTER_SOFTWARE_RENDER` to `1` to turn off graphics acceleration |
| A message says that the progress file was damaged | The app has already restored the latest good backup and kept the damaged file beside it |
