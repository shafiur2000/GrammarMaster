# Content format

## Lesson source (`content/source/s*.txt`)

Each line starts with one character and a space. Fields are separated by ` | `.

| Line | Meaning |
|---|---|
| `# id \| section \| category \| title \| level \| difficulty \| prerequisites` | Starts a lesson. Level is A1 to C2 or SP (Specialized); difficulty is 1 to 5 |
| `i`, `o`, `a` | Introduction; objectives, separated by `;`; applications |
| `r title \| status \| statement` | Rule. Status: strict, convention, style, register, regional, debated |
| `f`, `g`, `v` | Pattern; formal and informal use; regional differences |
| `@ n` | The lines that follow belong to rule number n of this lesson |
| `u`, `e` | Sub-rule; exception |
| `+`, `-`, `?`, `~` | Example: positive, negative, question, pattern. Add ` // note` for a note |
| `x wrong => right \| why` | Error. ` / ` separates several correct versions. Creates practice questions |
| `s wrong => right \| why` | Style advice |
| `n belief => fact \| why` | Misconception about grammar |
| `m`, `c`, `k`, `y` | Choice question: general, in context, clauses, parts of speech. `prompt \| *right \| wrong \| … \| why` |
| `b`, `w`, `t`, `p`, `z` | Written answer: blank, verb form, transformation, punctuation, sentence completion. `prompt \| answer / answer \| why` |

Other files: `master-index.txt` (the original 80 sections), `extra-index.txt` (section 81; `P` part, `S` section, `I` entry), `master-index-map.txt` (which lessons treat each entry), the dictionary, and the comparisons.

These files hold everything else:

| File | Format |
|---|---|
| `passages.txt` | `# id \| reading or cloze \| level \| title`, then `>` for each paragraph, then question lines with a lesson ID first. In a cloze, the text has `(1) ____` and the prompt is `Gap (1)` |
| `writing.txt` | `# id \| level \| category \| title \| fewest words \| most words \| lessons`, then `p` prompt, `c` checklist, `h` helpful phrases, `z` model answer |
| `glossary.txt` | `term\|Spanish name\|note\|Bangla name\|note\|Chinese name\|note` |

Each lesson needs an introduction, objectives, applications, at least one rule, five examples, one mistake, and ten questions. `gmcontent build` reports what is missing. Write everything yourself. Do not copy from published grammars or courses.

## Bangla explanations (`content/source/bangla`)

One explanation per line: a key, a space, and the text.

| File | Keys |
|---|---|
| `lessons-*.txt` | `#lesson-id title`, then `i` introduction, `2` rule 2, `2u1` its first sub-rule, `2x1` exception, `2m1` reason for its first mistake |
| `questions-*.txt` | `#lesson-id` or `#passage-id`, then the number of the question. Questions made from a rule's mistakes and examples use the text of the rule |
| `help.txt` | `page:`, `section:`, `status:`, `compare:`, `writing:`, and `passage:` keys; `/1` marks the first side or checklist line |
| `issues.txt` | `issue:` and the code of a message of the sentence checker |
| `terms.txt` | `term\|Bangla name\|note`, for terms that are not in `glossary.txt` |

The unit tests fail if a lesson, question, term, or checker message has no Bangla. In a JSON pack the texts are in `explanations`; a pack may leave them out.

## Content packs (JSON)

A pack that users can import has the same structure as `content/json/grammarmaster-core.json`. Give it its own `packId`, and give its lessons IDs that no other pack uses. A pack may put lessons in the existing 81 sections and use the existing sources without repeating them. Any error rejects the entire pack, and the app lists the reasons. Importing the same `packId` again replaces that pack.
