# Developer guide

## Structure

| Folder | Content |
|---|---|
| `src/GrammarMaster.Core` | Content model, pack validation, grading, spaced repetition, mastery, placement. No dependencies |
| `src/GrammarMaster.Data` | SQLite: migrations, importer, content store, user store, backup, recovery, log |
| `src/GrammarMaster.Engine` | Tokenizer, tagger, parser, analyzer, corrector, question generator, morphology, local model bridge |
| `src/GrammarMaster.Content` | `gmcontent` command: compiles lessons, trains and evaluates the language models |
| `src/GrammarMaster.App` | WPF app (MVVM, dependency injection) |
| `src/GrammarMaster.Mobile.Ui` | The phone interface (Razor components). It compiles the view models of `GrammarMaster.App` and `Services/Shared.cs` directly; what only Windows has is inside `#if WINDOWS` |
| `src/GrammarMaster.Android` | The Android app: a .NET MAUI frame around the phone interface, with files, voices, and the Back button. Not in the solution, because it needs the Android workload |
| `content/source` | The lessons, as text. **Edit these** |
| `content/json`, `database` | Generated from the source by `gmcontent build` |
| `tests` | `GrammarMaster.Tests` (xUnit) and `GrammarMaster.UiTests` (drives the real app) |
| `installer`, `scripts` | NSIS script and release build |

## Build and test

You need the .NET 10 SDK. The solution also compiles on Linux and macOS, but the app runs only on Windows.

```bash
dotnet build GrammarMaster.slnx
dotnet test tests/GrammarMaster.Tests
```

The UI tests open real windows, so run them in a signed-in Windows session. They use a temporary data folder. Arguments: output folder, and part `1`, `2`, or `3` (omit it to run all).

```bash
dotnet run --project tests/GrammarMaster.UiTests -- TestResults
```

The phone interface can run in a browser, so you can work on it without a phone. Start the test host, and open http://127.0.0.1:5077 in a browser or run the test script (needs Node.js and Playwright):

```bash
dotnet run --project tests/GrammarMaster.MobileTests -c Release -- . /tmp/phone-data
```

```bash
node tests/GrammarMaster.MobileTests/test.js http://127.0.0.1:5077 TestResults/phone
```

`tests/GrammarMaster.MobileTests/emulator.sh` tests the real app on a running emulator; the build with `-p:UiTest=true` is only for that. The Android app needs `dotnet workload install maui-android`, a JDK, and the Android SDK:

```bash
scripts/build-android.sh
```

Android accepts an update only if it has the same signature as the installed app. The real key is not in the repository; the script explains how to use it. Raise `ApplicationVersion` in `GrammarMaster.Android.csproj` for every release.

Windows release files (needs NSIS and `zip`):

```bash
scripts/build-release.sh
```

## Content commands

```bash
dotnet run --project src/GrammarMaster.Content -- build .
```

`build` compiles and validates the lessons and writes the JSON, the database, and `COVERAGE.md`. It fails if anything is invalid. Other commands: `check` (corrector statistics), `gen` (samples from every question template), `dump "sentence"`, `train`, `eval`, and `bands` (see `NLP.md`). The file format is described in `CONTENT-FORMAT.md`.

## Data design

- **Two databases.** `content.db` is replaceable: when the app ships a new build of the lessons, the copy in the data folder is replaced and imported packs are applied again. `user.db` belongs to the learner and is only ever migrated. That is why a content update cannot overwrite progress. Results store a full copy of each question, so history stays readable even if a question is later removed.
- **Learners.** `learners.json` lists them. The first learner uses the data folder itself, others use `learners/pN`; each has a `user.db` and backups. Switching rebuilds all services (`App.ReopenAsync`), so no page can keep another learner's data.
- **Own lessons** are an ordinary content pack with the ID `my-lessons`.
- **Start options.** `--remind` shows the reminder if the goal is open; `--remove-reminder` deletes the scheduled task and is used by the uninstaller.
- **Unfinished tests** (`UnfinishedTests`) hold the whole test as JSON, including its questions, and are saved after every answer, when the page is left, and when the phone app is paused. The questions are stored once (`Body`), the answers each time (`State`). Connections are not pooled, so the test page holds one open with `KeepOpen`; otherwise every save would also wait for SQLite to remove its journal. `SaveSession` removes the entry in the same transaction that stores the result. An entry that cannot be read is removed when it is opened.
- **Practice for me**: `PracticePlan` (Core) divides 15 questions among due topics, mistakes, weak topics, and new topics; `TestBuilder` (App) finds the questions.
- **Flashcards** use the same scheduler as the lessons. Card ids are the term id, or `verb-` and the base form; never change them.
- **Migrations** are numbered SQL files in `src/GrammarMaster.Data/Migrations/{content,user}`. Each runs in a transaction and sets `PRAGMA user_version`. Never edit a released migration; add a new one. A file from a newer version is refused.
- **IDs** are permanent, because progress refers to them. Add at the end; never renumber or reuse.
- **Security.** All SQL values are parameters. Packs are limited to 64 MB, validated in full, and applied in one transaction. The only network code is `LocalModel.cs`, which accepts loopback IP addresses only; a test enforces this.

## Conventions

Nullable reference types are on and warnings are errors. Database and language work runs off the UI thread. UI tests fail on any WPF binding error.

## Release checklist

1. Raise `Version` in `Directory.Build.props` and update `CHANGELOG.md`.
2. Run the unit tests and UI tests.
3. Commit, and then run `scripts/build-release.sh`.
4. Install over the previous version and check that progress is still there.

The files for learners are in the `downloads` branch, apart from the source code. After a release, replace them there and change the links in `README.md`.
