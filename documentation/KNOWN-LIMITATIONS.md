# Known limitations

## Not verified on a Windows 11 desktop

The unit tests and the UI tests pass on real Windows: [GitHub's Windows Server 2025 machine](https://github.com/shafiur2000/GrammarMaster/actions/runs/52508319710), which has the same build number (26100) as Windows 11 24H2. Its screenshots have not been reviewed by a person. The installer [passes there too](https://github.com/shafiur2000/GrammarMaster/actions/runs/52510164905); upgrading from an older version was tested only under Wine. Still to check on a Windows 11 PC: SmartScreen and Smart App Control, which can block unsigned programs, display scaling on real high-DPI and mixed-DPI monitors, Narrator, contrast themes, and ClearType text.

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
- Memory use was about 220 MB in the UI tests on Windows Server 2025 (about 410 MB under Wine).
- The optional Ollama connection was tested against a simulated server and with no server, not with a real model.
