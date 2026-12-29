# Test report, version 1.0.0

Every result below comes from a run that was carried out. The raw output is in [`test-results`](test-results).

| Suite | Environment | Result |
|---|---|---|
| Unit and integration (`tests/GrammarMaster.Tests`) | Linux, .NET 10.0.16 | 164 passed, 0 failed |
| User interface (`tests/GrammarMaster.UiTests`) | Wine 9.0 reporting Windows 10.0.19043, software rendering, **with no network interface available** | 67 passed, 0 failed (56 in part 1, 11 in part 2; two checks run in both parts) |
| Unit and integration | [Windows Server 2025, build 26100](https://github.com/shafiur2000/GrammarMaster/actions/runs/52508319710) | 164 passed, 0 failed |
| User interface | [Windows Server 2025, build 26100](https://github.com/shafiur2000/GrammarMaster/actions/runs/52508319710) | 65 passed, 0 failed (all checks in one run) |
| Installer (`tests/installer/test-installer.sh`) | Wine 9.0, new prefix | 19 passed, 0 failed |

**Not tested: a Windows 11 desktop PC.** The Windows run used GitHub's server edition, which shares its build number with Windows 11 24H2. Upgrading from an older version was tested only under Wine. High-DPI monitors, Narrator, and SmartScreen are unverified.

The installer also passed 9 of 9 checks on [Windows Server 2025](https://github.com/shafiur2000/GrammarMaster/actions/runs/52510164905), including clicking through its pages.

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
| L. Memory | Managed memory stayed level after 96 page openings (19.5 MB, then 19.4 MB). Process: about 411 MB under Wine, 222 MB on Windows Server 2025 |
| M. Offline | The UI suite ran in a network namespace without any network. A test confirms that only the local model bridge can open connections, and only to this computer |
| N. Security | Hostile search text, oversized answers, malformed packs, non-loopback addresses |
| O. Installer | Silent install, start, refusal while the app is open, uninstall that keeps progress |
| P. Upgrade and migration | Installed over an older version with an old progress file: notes and bookmarks kept, backup made, lessons updated, obsolete file removed. A failed migration rolls back |

The older version in P was built for the test, because no earlier release exists. The Wine script uses silent mode; the Windows script clicks through the pages.

## Measurements

These come from the build machine and are not a forecast for your computer.

| Action | Time |
|---|---|
| First start until the welcome page | 1.7 s on Windows Server 2025; 1.2 to 2.5 s under Wine |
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
