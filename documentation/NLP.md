# Language analysis: method and measured quality

## Method

1. A rule-based tokenizer splits sentences and words.
2. A greedy averaged-perceptron tagger assigns Penn Treebank tags.
3. A greedy transition-based parser (arc-hybrid, averaged perceptron) assigns Universal Dependencies heads and labels.
4. A few rules repair known slips, such as missing verbs in very short sentences (`Repairs.cs`).
5. The analyzer turns the result into clauses, phrases, and functions. The corrector applies handwritten rules to it.

The models were trained on the training section of UD_English-EWT (CC BY-SA 4.0). Everything runs locally and needs no graphics card.

## Accuracy

Measured with `gmcontent eval`, from gold tokens; punctuation is excluded from the attachment scores.

| Section | Part of speech | Head (UAS) | Head and label (LAS) |
|---|---|---|---|
| Dev | 93.86% | 83.30% | 79.04% |
| Test | 93.77% | 84.05% | 80.05% |

This is clearly below large neural parsers. It was chosen because it is small, fast, and offline.

## Confidence levels

Each word is rated by the distance between the best and second-best decision. The limits were chosen on the dev section and then measured once on the test section. A word counts as right only if its tag, head, and function are all right.

| Level | Share of words (test) | Right (test) |
|---|---|---|
| High | 50.7% | 93.4% |
| Medium | 32.3% | 68.5% |
| Low | 17.1% | 47.1% |

## Corrector

| Measurement | Result |
|---|---|
| Correct lesson sentences flagged as errors | 1 of 1,534 |
| Incorrect lesson sentences in which something was found | 186 of 351 (53%) |
| Corrected exactly as the lesson does | 177 of 351 (50%) |
| UD test-section web sentences with an error finding | 103 of 1,032 (10.0%) |

**Read the first three with care.** The rules were developed with these same sentences in view, so results on new text will be worse. The web sentences contain many real errors (missing capitals, comma splices); on reading, most findings were justified, but no formal precision was measured.
