# Known limitations

## Not verified on real Windows 11

GrammarMaster was built and tested on Linux. The installer and the app were run under Wine 9, a Windows compatibility layer, with software rendering. They have **not** been run on a real Windows 11 computer. Please check these there first: installation and SmartScreen, display scaling on real high-DPI and mixed-DPI monitors, Narrator, contrast themes, and ClearType text. `.github/workflows/build.yml` runs the tests on Windows, but it has not been executed yet.

## Content

- **No independent review.** The lessons were written with AI assistance and passed automated checks. No linguist or teacher has reviewed them. They cite no specific reference works, because none were consulted.
- **"Every rule of English" does not exist as a closed list.** Coverage is measured against the project's own index of 1,068 entries: 854 are covered and 214 partially (see `COVERAGE.md`). "Covered" means that a linked lesson discusses the terms of the entry, not that it exhausts the subject.
- CEFR levels are editorial judgments. The CEFR describes what learners can do; it does not assign grammar points officially.
- The placement test is a guide and has not been validated with learners.
- A few lessons, mainly specialized ones, have only one or two stored questions.
- Lessons are text only. There is no audio, so intonation and pronunciation are described but not heard.

## Sentence tools

- The analyzer and corrector make mistakes. See `NLP.md` for the figures.
- The corrector covers common learner errors and finds about half of the mistakes in the lessons' own examples. It does not check general spelling or facts.
- Free-text answers are compared with a list of accepted answers. A correct answer can be rejected; the learner can overrule this.

## App

- The interface is in English only.
- The installer is not digitally signed, so Windows shows a warning.
- With text at 175% in the smallest window, the notebook's text box is hidden. Enlarge the window or reduce the text size.
- One user per Windows account; there is no synchronization between computers.
- Memory use was about 420 MB in the UI tests under Wine. It may differ on Windows.
- The optional Ollama connection was tested against a simulated server and with no server, not with a real model.
