# Test report, version 1.3.0

Every result below comes from a run that was carried out. The raw output is in [`test-results`](test-results).

| Suite | Environment | Result |
|---|---|---|
| Unit and integration (`tests/GrammarMaster.Tests`) | Linux, .NET 10.0.16 | 305 passed, 0 failed |
| Unit and integration | [Windows Server 2025, build 26100](https://github.com/shafiur2000/GrammarMaster/actions/runs/52597643213) | 305 passed, 0 failed |
| User interface (`tests/GrammarMaster.UiTests`) | [Windows Server 2025, build 26100](https://github.com/shafiur2000/GrammarMaster/actions/runs/52597643213) | 103 passed, 0 failed |
| User interface | Wine 9.0, software rendering | 107 passed, 0 failed (three parts; two checks run in every part) |
| Installer (`tests/installer/test-installer.sh`) | Wine 9.0, new prefix | 23 passed, 0 failed, with 1.2.0 as the earlier release |
| Installer (`tests/installer/test-installer.ps1`) | [Windows Server 2025](https://github.com/shafiur2000/GrammarMaster/actions/runs/52595460241) | 17 passed, 0 failed, each with 1.0.0, 1.1.0, and 1.2.0 as the earlier release |

**Not tested: a Windows 11 desktop PC.** The Windows runs used GitHub's server edition, which shares its build number with Windows 11 24H2. Also not tested: SmartScreen, a real printer, a real microphone and human speech, high-DPI monitors, Narrator, and whether the Bangla explanations and the Spanish and Chinese notes are well worded: no fluent speaker has read them.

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
| L. Memory | Managed memory stayed level after 138 more page openings. Process: about 413 MB under Wine, 258 MB on Windows Server 2025 |
| M. Offline | In 1.2.0, the UI suite ran in a network namespace without any network; this was not repeated for 1.3.0, which adds no connection. A test confirms that only the local model bridge can open connections, and only to this computer |
| N. Security | Hostile search text, oversized answers, malformed packs, non-loopback addresses |
| O. Installer | Silent install, start, refusal while the app is open, uninstall that keeps progress |
| P. Upgrade and migration | From the released 1.0.0, 1.1.0, and 1.2.0, on Windows and under Wine: opens, keeps progress, makes a backup, has the new lessons. Under Wine also: Installed over an older version with an old progress file: notes and bookmarks kept, backup made, lessons updated, obsolete file removed. A failed migration rolls back |
| Q. Speech | On Windows, a built-in voice spoke a sentence into a sound file, and Windows recognized every word of it. The pages themselves were tested with a stand-in for voice and microphone |
| R. Printing | Every lesson was laid out for paper. Lessons, worksheets, and reports were drawn as pictures and looked at. No printer was used |
| S. Reminder | On Windows, the app created the task, Task Scheduler opened the reminder window, closing it did not open the app, and uninstalling removed the task |
| U. Bangla | Every lesson, rule, sub-rule, exception, mistake, stored question, dictionary term, comparison, section, and checker message has a text. The button works on every page, is remembered in the settings, and explains an exam only at the end. On Windows, Nirmala UI has all 66 Bangla characters used and joins them; three screenshots from Windows were looked at. Under Wine the letters appear as boxes, so only the layout could be checked there |
| T. Learners | Two learners with separate progress; switching back and removing one |

The Wine script uses silent mode; the Windows script clicks through the pages.

## Android app

| Tests | Where | Result |
|---|---|---|
| Phone interface (`tests/GrammarMaster.MobileTests/test.js`) | Chrome, at the sizes of a small phone, a phone, a phone held sideways, and a tablet; dark theme; 175% text | 572 checks: 570 passed and 2 failed in the last complete run, because the test read the page too early; after that correction, the group passed six times |
| The app on emulators | Android 14, with Google's services | Run in progress when this was written. Earlier builds of 1.3.0 failed 2 checks: a tense in Verb forms did not open its lesson |
| | Android 15, without Google's services | 394 passed, 0 failed (the build before the double tap fix) |
| | Android 16, without Google's services | 393 passed, 0 failed (the build before the double tap fix) |
| ARM build, the kind that people install | Emulators with Android 14, 15, and 16 and Google's services, which translate ARM code (15 and 16: an earlier build of the same version) | Starts and shows the first page |
| Emulators with Android 10 and 12, whose WebView was never updated | | The app cannot run there and says how to update the WebView |

The tests on emulators install the release build with the network switched off, start it several times as new, and then operate a test build of the same code: lessons, all 14 question types, exams, reading, listening, writing, notes, the Back button, dark theme, and a backup saved and restored through Android's own file windows. The final package has no permission to use the internet.

Progress made by the phone interface was opened in the Windows app under Wine: the completed lesson and the last lesson were there.

These tests found, and led to fixes for, a start that failed when Android created the screen twice, and unreadable status bar icons on Android 14 and older.

**Emulators with Google's services on Android 15 and 16** froze as a whole during the tests, every time, usually on the practice page. The same emulators did not freeze without the app, and the same tests pass on Android 15 and 16 without Google's services. The new emulators were overloaded by their own startup work, and their home screen stopped responding, but the exact cause is not known. A fault in the app that only shows there cannot be ruled out until it has been tried on real phones.

**On a real phone,** the owner of the project installed the app and reported that it works. The phone model and Android version were not recorded, and the tests above were not run on it. Not tested: the sound of the voices, TalkBack, phones with changed Android versions from their makers, and Android 8, 9, 11, and 13.

## Measurements

One save of an unfinished exam with 50 questions, on Windows Server 2025: 152 ms if the file is opened each time, 8 ms the way the app does it. With 60,000 stored answers, the data for the Home page loads in less than 3 seconds; this is the limit of the test, not a measurement.

The last three rows were measured for 1.0.0. These figures come from the build machine and are not a forecast for your computer.

| Action | Time |
|---|---|
| First start until the welcome page | 1.7 to 4.5 s on Windows Server 2025 (it varies between runs); 1 to 3 s under Wine |
| Data: first start, later start | 107 ms, 40 ms |
| One search (average of 200) | 3.3 ms |
| Statistics over 10,000 answers | 88 ms |

## Problems that testing found and that were fixed

In 1.3.0:

- **A word tapped twice quickly in a "Word order" question stopped the page on the phone.** The fault was already in 1.2.0. It appeared as a rare failure under load and was first mistaken for a slow test. A deliberate double tap now runs in every test.
- Saving after every answer took 84 to 90 ms on Windows. A first fix, based on a wrong explanation, changed nothing; keeping the file open did.

In 1.2.0:

- Hand-written questions were explained in Bangla by a rule that did not always fit; each now has its own explanation.
- The memory test failed when other tests ran at the same time; it now runs alone.
- The installer test expected a special backup for every upgrade. The app makes it only when the format of the progress file changes, which it does from 1.0.0 but not from 1.1.0.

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
