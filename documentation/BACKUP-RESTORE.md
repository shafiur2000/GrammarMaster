# Backup and restore

## What a backup holds

One `.gmbackup` file holds your progress, test results, answers, notes, bookmarks, review dates, study time, and settings. It does not hold the lessons, which come with the app, or imported content packs. Keep the original pack files if you use them.

Lessons that you wrote in the lesson editor are not in the backup either. Save them with **Share my lessons**. Each learner has separate backups; a backup holds the learner who is active when you make it.

## Automatic backups

GrammarMaster makes a backup on the first start of each day, before an upgrade of the progress file, and before a restore. The files are in `%LocalAppData%\GrammarMaster\backups`. The newest seven are kept. They are on the same disk as your data, so also save a copy somewhere else now and then.

## Save a backup

Settings > Backup and restore > **Save a backup**. Choose a location, such as a USB drive.

## Restore

Settings > Backup and restore > **Restore a backup**. The file is checked first; a damaged file, or one that isn't a GrammarMaster backup, is refused and nothing changes. Your current data is backed up before it is replaced.

## Move to another computer

Install GrammarMaster on the new computer, copy your `.gmbackup` file to it, and restore it there. The new computer needs the same version of the app or a newer one.

## Between a phone and a computer

The Windows app and the Android app use the same backup file, so the steps are the same. On the phone, uninstalling the app also deletes its automatic backups.

## After damage

At each start the app checks its databases. If the progress file is damaged, the app puts the newest good backup in its place, keeps the damaged file as `user-damaged-….db`, and tells you. If the lesson database is damaged, the app reinstalls it from the program folder.
