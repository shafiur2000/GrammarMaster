# Known limitations

## Not verified on a Windows 11 desktop

The unit, UI, and installer tests run on GitHub's Windows Server machine; see `TEST-REPORT.md`. Its screenshots have not been reviewed by a person. Still to check on a Windows 11 PC: SmartScreen and Smart App Control, which can block unsigned programs, a real printer, a real microphone, display scaling on high-DPI and mixed-DPI monitors, Narrator, contrast themes, and ClearType text.

## Content

- **No independent review.** The lessons were written with AI assistance and passed automated checks. No linguist or teacher has reviewed them. They cite no specific reference works, because none were consulted.
- **"Every rule of English" does not exist as a closed list.** Coverage is measured against the project's own index of 1,088 entries: 1,086 are covered and 2 partially (see `COVERAGE.md`). "Covered" means that a linked lesson discusses the terms of the entry, not that it exhausts the subject.
- CEFR levels are editorial judgments. The CEFR describes what learners can do; it does not assign grammar points officially.
- The placement test is a guide and has not been validated with learners.
- The teacher review in the app is a tool for such a review. It starts empty.
- **The Bangla explanations have not been checked by a fluent speaker or teacher.** They were written with AI assistance. Automated tests check that nothing is missing, not that the wording is right or natural. Where Bangla and English disagree, trust the English.
- The Bangla is an explanation, not a full translation: example sentences, questions, objectives, tables, and model answers stay in English. Questions that the app generates show what their lesson is about. Lessons that you write or import have no Bangla.
- The notes in Spanish and Chinese have not been checked by fluent speakers either. They cover 45 grammar words, not whole lessons.
- Exam practice uses common question types. It has not been compared with real exams, and its scores do not predict a result.
- Computer voices do not always stress words as a person would.

## Sentence tools

- The analyzer and corrector make mistakes. See `NLP.md` for the figures.
- The corrector covers common learner errors and finds about three quarters of the mistakes in the lessons' own examples, which also guided its rules, so expect less on other text. It does not check general spelling or facts.
- Free-text answers are compared with a list of accepted answers. A correct answer can be rejected; the learner can overrule this.

## Android app

- The full tests ran on emulators and in a browser at phone size. On a real phone, there is only one report that it works; see `TEST-REPORT.md`. The sound of the voices was not listened to.
- Speaking practice, printing, worksheets, the lesson editor, teacher review, and the daily reminder exist only on Windows.
- Emulators of Android 15 and 16 with Google's services froze during the tests; see [TEST-REPORT.md](TEST-REPORT.md).
- It is not in the Play Store, so Android shows a warning when you install it, and it does not update by itself.
- There is no synchronization with the Windows app. Restoring a backup replaces the progress on the device.
- There is no iPhone version.

## App

- The clock of a timed exam stops when the exam is left or the phone ends the app. On a phone, it goes on while the app only waits in the background. An exam that you pause is therefore not like a real one.
- An unfinished test keeps its questions as they were, even after an update of the lessons. Only the latest ten are kept.
- Backups from 1.3.0 do not open in older versions.
- Verb forms shows American forms first, no passive, and does not know whether a sentence makes sense ("It has rained" and "I have rained" look alike). Verbs that are not in its list are treated as regular and marked.
- In flashcards, you judge yourself. The ratings do not count in your accuracy or mastery.

- Speaking practice is experimental. It shows what Windows recognized, not how good your pronunciation is, and it needs Windows speech recognition for English.
- Menus and buttons are in English only; the Bangla panel explains each page.
- The installer is not digitally signed, so Windows shows a warning.
- With text at 175% in the smallest window, the notebook's text box is hidden. Enlarge the window or reduce the text size.
- Learners on the same Windows account can open each other's data; there are no passwords. There is no synchronization between computers.
- A backup does not include lessons from the lesson editor. Save them with Share my lessons.
- Memory use was about 250 MB in the UI tests on Windows Server 2025 (about 410 MB under Wine).
- The optional Ollama connection was tested against a simulated server and with no server, not with a real model.
