# W9A brief: rewrite the rule-host unit tests that pin p1.1.4 values (Codex)

Owner: Codex. Coordinator and reviewer: Claude. Branch `codex/v1.1.5` at HEAD. Read this whole file first.

## Background

V1.1.5 changes the scoring rules (`docs/specs/v115/RULES_DELTA.md`). The game code already implements them
(`DicePrototype/Assets/Game/Core/Rules/*.cs`). 138 hand-written unit tests in `DicePrototype/Assets/Game/Tests/EditMode/Rules/`
still assert p1.1.4 numbers or p1.1.4 behaviour. They are listed with their failure messages in
`artifacts/cache/v115/w9a/FAILING.md`. The session tests were rewritten the same way already: see
`docs/specs/v115/TEST_CHANGES.md` (entries T-001 to T-013) and commit `c142d5e9` for the style expected.

The main rule changes you will meet (all in RULES_DELTA):

- The colour (all blue / all red) is no longer an additive bonus: it is a term of the **hand multiplier**
  (blue +1 and +1 per level, red +1.5 and +1.5 per level). The additive zone has no `color` entry any more.
- `scatter` is a configured hand (x1 at level 0, +2 per level); a submission with no hand uses it, so a single blue 6 now
  scores 6 x (scatter 1 + blue 1) = 12.
- Hand table: pair 2.5 (+1/level), two pair 4 (+2), trips 5 (+1.5), full house +3.5/level, three pair +4.5, two trips +6,
  straight +6, four pair 14 (+9).
- 50 cards changed and 3 are new (RULES_DELTA 4, 5); several additive cards became growth cards or multipliers.
- Config version p1.1.5, save schema 11, 153 cards, 187 content items, stage targets moved to `difficulties`.

## What to do

For every test in `FAILING.md`, except those listed under "Not yours" below:

1. Read the test, then work out **by hand from RULES_DELTA** what the assertion must be under p1.1.5. Write the
   arithmetic in a comment next to the assertion (the existing tests already do this; keep that style).
2. Compare your hand result with what the test run reports as the actual value.
   - If they agree, change the expected value (and the comment) to it.
   - If they disagree, **do not change the test to the actual value**. Leave that assertion as it is and record the case
     in your report under "Disagreements" with your arithmetic: it may be a bug in the game code.
3. When a test's subject no longer exists in p1.1.5 (for example "the colour is an additive bonus by level"), rewrite it
   to test the p1.1.5 rule that replaced it (the colour as a hand-multiplier term by level), keep the same inputs where
   that makes sense, and rename the test with a `V115_` prefix. Never delete a test and never weaken an assertion (no
   wider ranges, no removed checks). If a case can no longer be expressed, explain it in the report instead of deleting.
4. Pinned counts and versions (184 -> 187 content items, p1.1.4 -> p1.1.5, 13 -> 14 hand rows, probability vectors of
   C34 / C35 at +25 points instead of +15) are updated with a comment naming the RULES_DELTA section.
5. Re-run the rules host and iterate until every test you own passes or is listed as a disagreement:
   `dotnet run --project DicePrototype/Assets/Game/Core/Rules/Validation~/RulesNUnitValidation.csproj -c Release -- <out.json>`
   (about one minute; it prints `TOTAL n PASSED n FAILED n`). The host rewrites the tracked file
   `evidence/v05/rules/nunit-managed-report.json`: restore it with `git checkout -- evidence/v05/rules/nunit-managed-report.json`
   when you are done.
6. Record every rewritten or renamed assertion in a new file `docs/specs/v115/TEST_CHANGES_RULES.md`, as a table with
   the columns 编号 (R-001, R-002, ...), 测试（文件）, 原断言, 新断言, 依据 (RULES_DELTA section), in Chinese, one row per
   test (several assertions of one test may share a row). Do not edit `docs/specs/v115/TEST_CHANGES.md` itself.

## Not yours (do not touch)

- Tests that replay golden files: `V09GoldenTests`, `V10GoldenTests`, `V11GoldenTests`, `V113GoldenTests`, the `GOLD-*`
  cases of `RulesTests`, the `TRACE-G*` cases and `Trace_EveryOtherP112GoldenInputAlsoRebuildsStepByStep` of
  `ScoreExplanationTests`. They are switched to the new independent golden file by the coordinator.
- Any file outside `DicePrototype/Assets/Game/Tests/EditMode/Rules/` and your `TEST_CHANGES_RULES.md`. In particular
  never edit game code (`Core/**`, `UI/**`, `Runtime/**`), the configuration, tools, or other test folders. Another agent
  writes `tools/v115_golden.py`, `GoldenScoresV115.json` and `tests/test_v115_golden.py` in the same checkout.

## Rules

- Do not commit and do not run git commands that change the repository (apart from the one `git checkout --` above).
- No Unity, no balance simulator, no image generation.
- Keep the existing code style (comments in English, assertion messages as they are).
- Report at the end in English: tests rewritten (count), tests renamed, disagreements (each with your arithmetic and the
  actual value), anything you could not express, final `TOTAL/PASSED/FAILED` of the rules host and how many of the
  remaining failures are the golden-replay tests listed under "Not yours". Write the report to
  `artifacts/cache/v115/w9a/REPORT.md` as well.
