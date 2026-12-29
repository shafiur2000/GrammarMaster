# Content format

## Lesson source (`content/source/s*.txt`)

Each line starts with one character and a space. Fields are separated by ` | `.

| Line | Meaning |
|---|---|
| `# id \| section \| category \| title \| level \| difficulty \| prerequisites` | Starts a lesson. Level is A1 to C2 or SP (Specialized); difficulty is 1 to 5 |
| `i`, `o`, `a` | Introduction; objectives, separated by `;`; applications |
| `r title \| status \| statement` | Rule. Status: strict, convention, style, register, regional, debated |
| `f`, `g`, `v` | Pattern; formal and informal use; regional differences |
| `u`, `e` | Sub-rule; exception |
| `+`, `-`, `?`, `~` | Example: positive, negative, question, pattern. Add ` // note` for a note |
| `x wrong => right \| why` | Error. ` / ` separates several correct versions. Creates practice questions |
| `s wrong => right \| why` | Style advice |
| `n belief => fact \| why` | Misconception about grammar |
| `m`, `c`, `k`, `y` | Choice question: general, in context, clauses, parts of speech. `prompt \| *right \| wrong \| … \| why` |
| `b`, `w`, `t`, `p`, `z` | Written answer: blank, verb form, transformation, punctuation, sentence completion. `prompt \| answer / answer \| why` |

Other files: `master-index.txt` (the 80 sections), `master-index-map.txt` (which lessons treat each entry), the dictionary, and the comparisons.

Each lesson needs an introduction, objectives, applications, at least one rule, five examples, one mistake, and one question. `gmcontent build` reports what is missing. Write everything yourself. Do not copy from published grammars or courses.

## Content packs (JSON)

A pack that users can import has the same structure as `content/json/grammarmaster-core.json`. Give it its own `packId`, and give its lessons IDs that no other pack uses. A pack may put lessons in the existing 80 sections and use the existing sources without repeating them. Any error rejects the entire pack, and the app lists the reasons. Importing the same `packId` again replaces that pack.
