# Test report, version 1.1.0

Every result below comes from a run that was carried out. The raw output is in [`test-results`](test-results).

| Suite | Environment | Result |
|---|---|---|
| Unit and integration (`tests/GrammarMaster.Tests`) | Linux, .NET 10.0.16 | 223 passed, 0 failed |
| Unit and integration | [Windows Server 2025, build 26100](https://github.com/shafiur2000/GrammarMaster/actions/runs/52517578355) | 223 passed, 0 failed |
| User interface (`tests/GrammarMaster.UiTests`) | [Windows Server 2025, build 26100](https://github.com/shafiur2000/GrammarMaster/actions/runs/52517578355) | 89 passed, 0 failed |
| User interface | Wine 9.0, software rendering, **with no network interface available** | 93 passed, 0 failed (three parts; two checks run in every part) |
| Installer (`tests/installer/test-installer.sh`) | Wine 9.0, new prefix | 23 passed, 0 failed |
| Installer (`tests/installer/test-installer.ps1`) | [Windows Server 2025](https://github.com/shafiur2000/GrammarMaster/actions/runs/52516461526) | 17 passed, 0 failed |

**Not tested: a Windows 11 desktop PC.** The Windows runs used GitHub's server edition, which shares its build number with Windows 11 24H2. Also not tested: SmartScreen, a real printer, a real microphone and human speech, high-DPI monitors, Narrator, and the text of the Spanish, Bangla, and Chinese notes.

## By area

| Area | How it was tested |
|---|---|
| A. Unit tests | Grading, scheduling, mastery, placement, word forms, generator (26 templates × 200 seeds) |
| B. Integration | Importer, stores, and data folder together; the app started with real databases |
| C. Database | Foreign keys, integrity, literal storage of hostile text, 60 parallel writes |
| D. User interface | All screens, all question types, dark theme, 175% text in a small window; any binding error fails the run |
| E. Navigation | Sidebar, Back, links, Tab order |
| F. Content validation | No errors or warnings in the shipped pack; the validator catches seeded faults; all 226 lessons render and can be laid out for printing |
| G. CEFR classification | Every question matches its lesson's level; no prerequisite is above its lesson; no cycles. This checks consistency, not whether a level is pedagogically right |
| H. Answers | Every key is accepted and every wrong choice is rejected, for all 2,388 questions |
| I. Progress | Results, reviews, and settings survive a restart |
| J. Backup and restore | Round trip, damaged and foreign files, failed backup, daily limit |
| K. Performance | See below |
| L. Memory | Managed memory stayed level after 138 more page openings. Process: about 413 MB under Wine, 251 MB on Windows Server 2025 |
| M. Offline | The UI suite ran in a network namespace without any network. A test confirms that only the local model bridge can open connections, and only to this computer |
| N. Security | Hostile search text, oversized answers, malformed packs, non-loopback addresses |
| O. Installer | Silent install, start, refusal while the app is open, uninstall that keeps progress |
| P. Upgrade and migration | From the released 1.0.0, on Windows and under Wine: opens, keeps progress, makes a backup, has the new lessons. Under Wine also: Installed over an older version with an old progress file: notes and bookmarks kept, backup made, lessons updated, obsolete file removed. A failed migration rolls back |
| Q. Speech | On Windows, a built-in voice spoke a sentence into a sound file, and Windows recognized every word of it. The pages themselves were tested with a stand-in for voice and microphone |
| R. Printing | Every lesson was laid out for paper. Lessons, worksheets, and reports were drawn as pictures and looked at. No printer was used |
| S. Reminder | On Windows, the app created the task, Task Scheduler opened the reminder window, closing it did not open the app, and uninstalling removed the task |
| T. Learners | Two learners with separate progress; switching back and removing one |

The Wine script uses silent mode; the Windows script clicks through the pages.

## Measurements

The last three rows were measured for 1.0.0. These figures come from the build machine and are not a forecast for your computer.

| Action | Time |
|---|---|
| First start until the welcome page | 1.8 s on Windows Server 2025; about 1 s under Wine |
| Data: first start, later start | 107 ms, 40 ms |
| One search (average of 200) | 3.3 ms |
| Statistics over 10,000 answers | 88 ms |

## Problems that testing found and that were fixed

In 1.1.0:

- Speaking practice gave 50% for a perfect sentence, because Windows wrote "nine in the morning" as "9:00 AM."
- A shared lesson pack could not be imported.
- Messages at the top of a long page could be out of sight.
- The installer test matched any window whose title began with the app's name; it now needs the exact title.

In 1.0.0:

- Very short sentences ("Dogs bark.") were analyzed without a verb.
- "Because it was late, we went home" was called a simple sentence.
- Twenty specialized lessons had no common mistakes.
- Generated questions did not name the rule they practice, and five templates had a level that differed from their lesson.
- A correction could need two passes ("a informations problem").
- A backup to a file name with accented letters failed under Wine; backups are now written to a temporary file first.
- At 175% text size, a small window was unusable.
