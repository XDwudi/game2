# V1.2: independent review, second look

Reviewed: the uncommitted working tree of `codex/v1.2` against HEAD `e4a92f41d`, as it stood on 2026-12-31. I read only. I ran no Unity, dotnet, Python test, simulator or build. I changed nothing in the repository.

## Verdicts

| Question | Verdict |
| --- | --- |
| Conforms to the spec | **Pass.** I found no difference between RULES_DELTA and the code, the numbers, the card texts or the simulator. The eight-sided set and the recordings are still open, as you said. |
| Quality of the implementation | **Has defects.** All are of low severity. They are in release notes, test records and comments. None is in a rule, a score, a text on screen or the simulator. |

"Confirmed" means confirmed by reading.

## Findings, by severity

### 1. The release notes do not say that numbers and card slots went down (low; confirmed)

Where: `docs/specs/v12/RELEASE_NOTES.md:16-26`, `:47`, `:49-64`.

- Lines 16-26 say that six cards now add to one die. They do not say that each number was cut: 排头兵 ×6 to ×2, 板凳深度 9 to 3, 稳稳分数 30 to 10, 越挫越勇 15 to 5, 数字多多 12 to 6, 对穿肠 20 for each paired pip to 4 on each of the two dice (8 together).
- Line 47 (客串明星) names only the better star pip. The bonus for each star die went from +2 to +1.
- Lines 49-52 name only the slot the ladder set lost. Three more sets lost slots: elite 3→5 is now 2→4, pairs 4→6 is now 3→5, gold 3→5 is now 2→5. A reader sees only the new numbers in the table.

Scenario: a player of V1.1.9 starts the gold set and has 2 slots, not 3. Or they buy 稳稳分数 and see +10, not +30. The notes do not explain it, so it looks like a bug. `DEV_PLAN.md:72` also asks that cards pulled back from the plan are listed for the lead. These notes are not that list, so CALIBRATION.md must have it.

Fix:
- Under the table of the six cards add: "因为能重复计，每次加的数字比以前小：排头兵 6→2 倍，板凳深度 9→3，稳稳分数 30→10，越挫越勇 15→5，数字多多 12→6，对穿肠每种成对点数 20→前两颗各 4。"
- In the line of 客串明星 add: "每颗的加成从 +2 改成 +1。"
- In 骰组 add: "精兵、成双、黄金开局都少 1 个卡牌栏位；精兵和成双的上限也少 1 个。"

### 2. Some test edits are not recorded in TEST_CHANGES.md (low; confirmed)

- `tests/test_v12_config.py:102`: the minimum length of a shop list was lowered from 5 to 4. This is the only assertion that got looser. The new value is right: RULES_DELTA 7-b and `ConfigValidation.cs` both say 4. But no row records it.
- The shorter shop lists (`LISTS` in `test_v12_config.py:35-38`, the set table and shop cases of `tools/v12_golden.py`) have no row. T-235 covers slots only and names no Python file.
- `Tests/PlayMode/V10PlayModeTests.cs:174-176`: the expected scores changed (now 6561 and 2187). I recomputed both and they are right. The code cites T-234, but T-234 names only the rules, session and presentation tests, not PlayMode.
- Section 3 (new tests) does not list `Session/V12ReleaseTraceTests`, `tests/test_v12_replay.py`, `tests/test_v12_delivery.py`, `Info119Tests.V12_ANumberThatLiesOnDiceLooksLikeOne`. The row of `V12SetSessionTests` does not mention the new endless test.

Scenario: someone checks later whether an assertion was loosened to make the calibration pass. The record says nothing, so it looks hidden.

Fix: add a row T-236 for the lists and the 5 to 4 change, with its rule (7-b). Add PlayMode `V10PlayModeTests` to T-234. Add the missing rows to section 3.

### 3. TEST_CHANGES.md uses wrong card names (low; confirmed)

I compared the names with `displayName` in P0Config.json. The three wrong names belong to no card in the game.

| Line | Written | Right |
| --- | --- | --- |
| 16 (T-206), 37, 39 | 精雕细琢 | 越挫越勇 (C76) |
| 36 | 鹤立鸡群 | 稳稳分数 (C50) |
| 25 (T-234), 76 (T-233) | 越战越红 | 红火 (C57) |

Scenario: a reader looks for the card and does not find it. Fix: replace the names.

### 4. One claim in TEST_CHANGES.md is not proven by a test (low; suspected)

Where: `docs/specs/v12/TEST_CHANGES.md:51`. It says that the steps of the old recordings that are no longer compared are covered, because V1.2's own recordings use the same cards.

`V12ReleaseTraceTests.EveryRouteShowsWhatItIsRecordedFor` (`:59`) checks traits, dice, slots, diamond merges, endless mode and eight-sided dice. It does not check that any of the 23 changed cards is held or scores.

Scenario: the nine new runs happen to hold few of the 23 cards. All tests pass, and the sentence is still wrong. The hand tests and the reference cases do cover all 23, so the risk is small.

Fix: after recording, count which of the 23 cards are held and which score in the nine runs. Write that number in line 51, or assert a minimum in the test.

### 5. The host counts in TEST_CHANGES.md are probably old (low; suspected)

Where: `docs/specs/v12/TEST_CHANGES.md:102`: "会话宿主 928/930", with 2 tests waiting for recordings. `V12ReleaseTraceTests` now has 11 cases that need recordings even without the player replay cases (1 + 9 + 1). I could not run the host, so I do not know the real numbers.

Fix: write the counts again after the final run.

### 6. Old wording in tests and comments (very low; confirmed)

- `tests/test_v12_golden.py:175`: the docstring says "the numbers did not change … the score is the one of p1.1.7". This is no longer true. The test scores the old rule and the new rule, both with the new numbers. It proves only that moving the add to one die keeps the total. Fix: "3.1-a: with the same numbers, the old rule and the new rule give the same score."
- `Runtime/Presentation/EffectParts119.cs:117`: the comment still gives "+12", "+9", "+15", "+30". Fix: "+6", "+3", "+5", "+10".
- `tests/test_v12_config.py:200`: the comment says "每次多涨 0.4". Fix: 0.2.

These two comments are the only places in code where I found a number of the plan shown as a current one.

### 7. Note: one shop test now checks less in practice (very low; confirmed)

Where: `Tests/EditMode/Session/V12SetSessionTests.cs:108-115`. The elite list is shorter and has only one unique card now (C74). So the case "a held unique card cannot be drawn" is tested with one card, where it was tested with three. The test is still valid, because it compares the exact set of candidates. Optional fix: use a set with more unique cards on its list.

## Answers to the five questions

**1. F1 to F8.** All eight are fixed, each in the right place. I found nothing new that a fix broke.

| Item | Result |
| --- | --- |
| F1 | The PlayMode expectations are those of p1.2.0. The values are right. Recorded as T-230 to T-232. |
| F2 | `InfoIcon119.OnDice` is used by both the icon and the badge tint of the card. A new test covers it. |
| F3 | The player replay test was moved word for word. The PlayMode tests open V1.2 recordings. "翻" is in the bold characters. |
| F4 | C57 is out of `GrowsWhenScored`. The comment and a test case say so. |
| F5 | RULES_DELTA 6-b records what was really done. |
| F6 | The lean is tested in endless mode for all sets. |
| F7 | "计分" and "各计分" are known words. The handbook explains them, and the extra cell of the ladder set. |
| F8 | The comment is reworded. The new test replays nine full runs, compares every state hash and ties the recordings to the live config. |

**2. Calibrated numbers.** They agree in `tools/v12_rules.py`, P0Config.json, `tools/v12_text.py`, CardText114.json, RULES_DELTA.md, PLAYER_README_V12.txt, the set table of RELEASE_NOTES.md, `tools/v12_golden.py` and the tests. The texts in Runtime and UI show no number of the plan. The leftovers are in finding 6. The list of the eight-sided set differs between files right now, as you said.

**3. Test edits.** No failing test was deleted. One assertion got looser (5 to 4, finding 2), and it matches the rule. No test became true by construction. The changed expected values are written as literals; I recomputed many of them by hand and found no error.

**4. Simulator.** I found no difference from the rules:
- the per-die adds, the retriggers, the red group multipliers, the long straight, and the growth of C57, C46 and C161;
- the extra submit cell: the set's delta reaches every capacity call in `Fast.cs`, `Combos.cs` and `Runner.cs`;
- the star pip of C137: same dice, same tie rule, same order as `GameSession.MostPrintedPips`;
- the leaning shop slot: the simulator uses the game's own shop code, not a copy;
- `ConfigValidationRelaxed.cs`: its changed checks equal those of `ConfigValidation.cs`;
- the key of the new memo contains everything the score depends on.

**5. What a player would notice.** I read the texts of all 23 cards, one star and diamond, against the rules. Each sentence says what the rule does. Only the release notes leave something out (finding 1).

## Also checked and right

- The SHA-256 values in `G1_NOTES.md` section 9 matched the files when I computed them. They must be made again after the eight-sided set is final.
- "相邻" is not used any more in Runtime, UI, Core or the data files, so taking it out of the line-break words is right.
- Your last EditMode report (`evidence/v12/unity/nunit-20261231-123221.xml`): 10,004 tests, 9,982 passed, 22 failed. The 22 are the known ones: 2 for the build identity and 20 for the missing recordings. I read this report; I did not run the tests.

## Could not check

- Anything that needs a run: Unity, dotnet hosts, Python tests, the simulator's `verify`. PlayMode has not been run after these changes, says `TEST_CHANGES.md:105`.
- The nine V1.2 recordings. They do not exist yet. I read the recorder only in part, so check the file names (`p120_<route>.json` in `evidence/v12/balance`) when it first runs.
- CALIBRATION.md, so also whether the calibration meets the pass lines A1 to A5.
- The final eight-sided set. When it settles, change these together: `tools/v12_rules.py`, P0Config.json, `RULES_DELTA.md:117`, `tests/test_v12_config.py:38`, `tools/v12_golden.py`, and the hashes in G1_NOTES.
- How the screens look (overflow, line breaks, the six styles).
