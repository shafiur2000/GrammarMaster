# Feature record

## New in 1.3.0

The app was examined for work that learners lose, repeat, or cannot do. These four gaps were the most important ones.

### 1. Unfinished tests are saved

| | |
|---|---|
| Purpose | Leaving a test, a phone call, or a closed app lost every answer |
| Benefit | Long exams can be done in parts; nothing is lost |
| How it works | The test is stored after every answer and when the app goes to the background. Home lists it. The clock, the current question, checked answers, and overruled answers come back |
| Files | `Core/Practice.cs`, `Data/UserStore.cs`, migration `004`, `TestPage` and `HomePage` with their views |
| Tests | All 14 question types, each as practice and as exam: answer, leave, continue, finish with 100%. Damaged entries, ten-entry limit, backup, reset, 450 saves in a row; on the phone, the app is ended in the middle of an exam |
| Limits | The clock stops while an exam is closed |

### 2. Practice for me

| | |
|---|---|
| Purpose | Quick practice chose at random and ignored the learner's results |
| Benefit | One button for what helps most, with the reason shown |
| How it works | 15 questions: 6 due, 4 missed, 3 weak, 2 new; unused places go to the next group |
| Files | `Core/Practice.cs`, `Services/Shared.cs`, Home |
| Tests | 3,000 random situations; in the app, missed questions come back and no question appears twice; 60,000 stored answers |
| Limits | The shares are a judgment, not the result of a study |

### 3. Flashcards

| | |
|---|---|
| Purpose | Terms and irregular verbs must be memorized, and the app had only a list |
| Benefit | Short daily rounds; known cards come back less and less often |
| How it works | 143 terms in the order of the levels, and every irregular verb in the app's table. Same schedule as the lessons |
| Files | `ViewModels/StudyPages.cs`, `Views/Study.xaml`, `FlashcardsView.razor`, migration `004` |
| Tests | Order of a round, repeat of forgotten cards, dates, storage, reading aloud |
| Limits | The learner judges the answer |

### 4. Verb forms

| | |
|---|---|
| Purpose | There was no place to look up the forms of a verb |
| Benefit | Any verb, in any form, in 12 tenses, with negative, question, and short forms |
| How it works | Rules and a table, no language model |
| Files | `Engine/Conjugator.cs`, `ViewModels/StudyPages.cs`, `Views/Study.xaml`, `VerbFormsView.razor` |
| Tests | Every irregular verb in every tense, person, and form; forms of 99 common regular verbs lead back to the verb; the app's own checker finds no mistake in the sentences |
| Limits | No passive; unknown verbs are treated as regular and marked |

### Found on the way

A word that was tapped twice very quickly in a "Word order" question was added twice. On Android, this stopped the page. The fault was already in 1.2.0 and is fixed on both systems.

None of them adds a library, a setting, a permission, a paid service, or a connection.

## Existing before 1.3.0

Lessons, library, encyclopedia, dictionary, comparisons, search; exercises, exams, exam practice, placement test, review schedule, mistakes, weak topics; reading, listening, writing, and (Windows) speaking; sentence analyzer and correction; bookmarks, notebook, progress; Bangla panel; learners, backups, content packs; and, on Windows, printing, worksheets, lesson editor, teacher review, daily reminder, and an optional local model. All of them remain.

## Planned

- Daily reminder on Android. It needs permission to send notifications, so the owner should decide.
- Backup of lessons from the lesson editor. Today they are saved with Share my lessons.
- Passive forms in Verb forms.
- Speaking on Android. It needs the microphone, and many phones send speech to a server, so the owner should decide.

## Decided against

| Idea | Reason |
|---|---|
| Online AI teacher | Needs a paid service and sends the learner's text away; the app promises to be offline |
| Synchronization between devices | Needs accounts and a server. Backups move progress instead |
| Points, medals, and rankings | Decoration; goal, streak, and mastery already show progress |
| A pronunciation score | The speech recognition of the system cannot give an honest one |
| Another redesign of the menu | The two new pages fit into the existing groups |
