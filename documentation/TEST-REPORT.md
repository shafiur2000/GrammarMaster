# Test report, version 1.0.0

Every result below comes from a run that was carried out. The raw output is in [`test-results`](test-results).

| Suite | Environment | Result |
|---|---|---|
| Unit and integration (`tests/GrammarMaster.Tests`) | Linux, .NET 10.0.16 | 164 passed, 0 failed |
| User interface (`tests/GrammarMaster.UiTests`) | Wine 9.0 reporting Windows 10.0.19043, software rendering, **with no network interface available** | 67 passed, 0 failed (56 in part 1, 11 in part 2; two checks run in both parts) |
| Installer (`tests/installer/test-installer.sh`) | Wine 9.0, new prefix | 19 passed, 0 failed |

**Not tested: real Windows 11.** No Windows computer was available. Wine runs the same program files but is not Windows, so rendering, high-DPI behavior, Narrator, SmartScreen, and performance on Windows are unverified. The GitHub Actions workflow is supplied but has not been run.

## By area

| Area | How it was tested |
|---|---|
| A. Unit tests | Grading, scheduling, mastery, placement, word forms, generator (26 templates × 200 seeds) |
| B. Integration | Importer, stores, and data folder together; the app started with real databases |
| C. Database | Foreign keys, integrity, literal storage of hostile text, 60 parallel writes |
| D. User interface | All screens, all question types, dark theme, 175% text in a small window; any binding error fails the run |
| E. Navigation | Sidebar, Back, links, Tab order |
| F. Content validation | No errors or warnings in the shipped pack; the validator catches seeded faults; all 214 lessons render |
| G. CEFR classification | Every question matches its lesson's level; no prerequisite is above its lesson; no cycles. This checks consistency, not whether a level is pedagogically right |
| H. Answers | Every key is accepted and every wrong choice is rejected, for all 1,314 questions |
| I. Progress | Results, reviews, and settings survive a restart |
| J. Backup and restore | Round trip, damaged and foreign files, failed backup, daily limit |
| K. Performance | See below |
| L. Memory | Managed memory stayed level after 96 page openings (19.5 MB, then 19.4 MB). Process: about 411 MB under Wine |
| M. Offline | The UI suite ran in a network namespace without any network. A test confirms that only the local model bridge can open connections, and only to this computer |
| N. Security | Hostile search text, oversized answers, malformed packs, non-loopback addresses |
| O. Installer | Silent install, start, refusal while the app is open, uninstall that keeps progress |
| P. Upgrade and migration | Installed over an older version with an old progress file: notes and bookmarks kept, backup made, lessons updated, obsolete file removed. A failed migration rolls back |

The older version in P was built for the test, because no earlier release exists. The installer was tested in silent mode; its pages were not clicked through.

## Measurements

These come from the build machine and are not a forecast for your computer.

| Action | Time |
|---|---|
| First start until the welcome page (Wine) | 1.2 to 2.5 s |
| Data: first start, later start | 107 ms, 40 ms |
| One search (average of 200) | 3.3 ms |
| Statistics over 10,000 answers | 88 ms |

## Problems that testing found and that were fixed

- Very short sentences ("Dogs bark.") were analyzed without a verb.
- "Because it was late, we went home" was called a simple sentence.
- Twenty specialized lessons had no common mistakes.
- Generated questions did not name the rule they practice, and five templates had a level that differed from their lesson.
- A correction could need two passes ("a informations problem").
- A backup to a file name with accented letters failed under Wine; backups are now written to a temporary file first.
- At 175% text size, a small window was unusable.
