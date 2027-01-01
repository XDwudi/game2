# Independent review, round 1: V1.2 (rules p1.2.0, save structure 14)

Range: `3b565a737..e4a92f41d` on `codex/v1.2`. HEAD was `e4a92f41d` during the whole review.
Method: reading only. No test, build, Unity, dotnet or Python run was made, and nothing in the repository was changed.
Paths below are relative to `E:\agent_workspace\gpt\game2`. `Game/` stands for `DicePrototype/Assets/Game/`.

## Verdicts

| Question | Verdict |
| --- | --- |
| Conforms to the spec | **Has defects, minor only.** I found no difference between the rule sentences and the rules code, the configuration or the save handling. The one deviation is a text of 6-b (F5). |
| Quality of the implementation | **Has defects.** No blocker. Five PlayMode tests still expect the old rules and must fail (F1). Three changed cards lost the colour of their number, two of them also the right picture (F2). |

No wrong score, broken save or crash was found by reading.

## Findings, by severity

### F1. Should fix before the release gate: five PlayMode tests still expect the p1.1.7 rules

These files were not changed in the range, and the uncommitted edits (T-228, T-229) do not touch these places. `TEST_CHANGES.md` says that PlayMode has not been run, so nobody has seen these failures yet. The product code is right in every case; the tests are stale.

| # | Place (`Game/Tests/PlayMode/`) | What it expects | What p1.2.0 gives |
| --- | --- | --- | --- |
| a | `V09PlayModeTests.cs:108`, `PLAY_V09_HandScreenShowsGrowthPoolSummaryAndTheNewHandbookPage` | `controllerBaseAdds.Single(a => a.abilityId == "C70")` is 45 | C70 is no whole-hand add any more (`Core/Rules/ScoreCalculator.cs:296-315` has no case for it; it is a die's add in `ScoreExplanation.cs:65`). `Single` finds nothing and throws. The same change was made for the EditMode twin as T-226. |
| b | `V114Cp1PairPlayModeTests.cs:274`, `PLAY_V114_FOURTEEN_...` (every style) | C146 shows "有红组时，红组按多 1 颗算。" | The sheet shows "红组按多 1 颗算" and "有 6 颗以上时" + "得分 ×1.5". The old line is reported as missing. |
| c | `V117TraitPlayModeTests.cs:27` (ladder row of `TraitHands117`), used by `PLAY_V117_N1_TheTraitIsNamedInTheScoreDetailsAndThePerformance` (line 106 on) | Faces `{1,1,1,1,1}` trigger C83 | Those are face places, not pips. With the old dice they gave 1-2-3-4-5. With the new dice (1/6, 2/3, 2/3, 4/5, 4/5) they give 1-2-2-4-4: no straight, C83 does not trigger, so `triggeredSourceIds.Contains(T)` is false where true is expected. |
| d | Same row, used by `PLAY_V117_N1_TheTraitCardActsAsTheLeftmostCard` (line 429 on) | An event of the trait | None. |
| e | Same row, used by `V117ReviewPlayModeTests.cs:41`, `PLAY_V117_Q1_ASavedSettlementShowsTheTraitAsTheHandMetIt` | "the hand made it grow" | C83 does not grow, so `met` equals `grown`. |

Proposed fix: (a) read the add of the first die; (b) use the new first sentence; (c-e) one change of the ladder row, for example faces `{1,1,4,1,4}` = 1-2-3-4-5. The current "miss" row gives 1-2-3-5-5 and still does not trigger. Record the changes in `TEST_CHANGES.md` (T-220 covers only the EditMode twin). I found these by searching for the changed card ids, the ladder set and old literals; a full PlayMode run may show more.

### F2. Should fix: badges that start with "首颗" or "中间" lose their colour, and two get a wrong picture

- `Game/UI/GameApp.Cards114.cs:100` (`BadgeTint114`) gives blue only to "每颗", "基础分" and "末颗". "首颗" and "中间" fall through to `UiKit.Muted` (grey).
- `Game/Runtime/Presentation/EffectParts119.cs:123` (`InfoIcon119.Value`) knows "计分", "每颗", "末颗". "首颗 +9" and "中间 +15" match nothing and end at the default "star", the picture used for "得分 ×".
- Spec 3.1 makes these cards add score points to a die, as C06, C27 and C50 do, and those three are shown in blue.

Scenario: open a shop with 板凳深度 (C70). Its badge "首颗 +9" is grey, and its sheet has the star. C76 "中间 +15" is the same. C108 "首颗 +点数×6" is grey, but its picture is right because it contains "点". The diamonds behave the same way. In V1.1.9 all three read "基础分 +N" in blue.
Fix: add the two words in both places and one test over all card face values. No current test covers it. Confirmed by reading; not seen on screen.

### F3. Known, already being fixed: committed tests that feed p1.1.7 recordings to p1.2.0

At `e4a92f41d` these cannot pass: `V117ReleaseTraceTests.ThePlayersReplayCodeAcceptsTheTrace` (EditMode, Unity only), and in PlayMode `V115DifficultyPlayModeTests` (about line 148), `V117ReleaseReplaySmokePlayModeTests` (about line 35), `V15SettlementPlayModeTests` (about line 56). The uncommitted edits T-228 and T-229 handle them. They need the p1.2.0 recordings, so commit both together.
Also in this group: `Fonts/Themes/bold_chars.txt` lacks "翻" (C69 face text), so `tests/test_v21_title_chars.py` would fail at this commit. The uncommitted edit adds it. The bold font itself already contains the character (checked: U+7FFB is in `DiceChineseBold.asset`), so players see no missing glyph.

### F4. Minor, latent: C57 is still allowed as a set trait but would fail the save check

`Game/Core/Rules/ControllerRules.cs` (`CanBeTrait` / `GrowsWhenScored`, about lines 31-34) still accepts C57. In V1.2 it grows by 80, plus 40 for each red die above three. `Game/Core/Session/GameSession.Trait.cs:47-48` requires the trait's growth to be a multiple of `growthEvent` (80).
Scenario: a set with trait C57 submits 4 red dice; growth is 120; the next state validation rejects the run. No shipped set uses C57 as its trait, so this cannot happen in the released configuration. Fix: exclude C57 from `CanBeTrait`, or relax the check for it.

### F5. Minor, deviation from 6-b: the shop sentence is not in each set's description

6-b asks for "打完首领关，商店有 1 格只卖这套骰组用得上的卡。" in the description of each of the six sets. It is said once for all of them ("除标准骰组外，…"): `NewRunView116.cs:225-227`, `GameApp.NewRunSets116.cs:43`, `CardFaceView116.cs:155`, `Terms119.cs:100`. During a run only the handbook word "商店" says it for the current set. The meaning is right. The choice is recorded as T-219 in `TEST_CHANGES.md` but not in `RULES_DELTA.md`; either change the texts or write the decision into the spec.

### F6. Minor, missing test: the leaning shop slot in endless mode

5-a: "无尽模式里同样每个首领关后一家". `V12SetSessionTests.V12_OnlyTheLastCardAfterABossComesFromTheList` plays stages 1 to 6 only. The shop on entering endless mode after stage 24, and shops after endless bosses, have no test. The code reads correct (`GameSession.Shop.cs:321`, `GameSession.Endless.cs:56`).

### F7. Very minor: display and wording

- Card sheets of C06, C27, C50, C70, C76 say the number twice. "计分" without "这颗" or "每颗" is not in `EffectParts119.Kinds` (lines 36-40), so the sentence stays whole beside the block with the number, and the diamond line repeats the whole sentence. Nothing is wrong or lost.
- Handbook word "tray" in a ladder run: "开局 6 格，最多 8 格。" followed by "阶梯骰组多 1 格。" (`Terms119.cs:69, 112`) can be read as 7 cells.
- Handbook word "base" (`Terms119.cs:40`) speaks only of "基础分 +X", while several cards now say "计分 +X".

### F8. Very minor: old recordings now prove less than a comment says

- The comment in `V117ReleaseTraceTests.EveryRouteShowsWhatItIsRecordedFor` ("the state hashes above prove it happened") is no longer true after the step where the comparison stops.
- The V1.1.6 crowd recording is compared for 1 of 33 commands, because that set holds C70 from the start.
- Until the p1.2.0 recordings exist, no test ties a complete run to the active configuration. This is planned after calibration.

## What was checked and found right

1. **Rules code**, sentence by sentence: the four set cards, the six per-die adds, the retriggers (C49, C153, C148, C105, C91, C19), C102/C104/C63, C137 with its draw and ties, C135 with used-up items, C46 doubling and mimics, C161, diamonds and several copies, once-per-hand multipliers, sealed dice, halving bosses, 0/1/2 and 8 dice, eight-sided dice, the ladder set with its sixth cell and the cap of 8, the leaning slot (5-a to 5-i), save structure 14, refusal of older saves, state hash.
2. **Presentation**: preview, breakdown lines, attribution to dice, halved marks, card texts against numbers, set descriptions, handbook, release notes and player readme. No old version string was left in the texts I read.
3. **Data**: `P0Config.json` against spec section 7 and the sets; `ConfigValidation.cs`.
4. **Tests changed in the range**: every changed number I checked follows from a rule sentence. No assertion was weakened and no case was dropped. Old golden files are kept and only the cases of changed cards are replaced. The helper `P116Recordings` removes only fields that V1.2 added or deleted and still compares with the old recorded hashes.
5. **New tests**: R-2 to R-13 are covered well, except F6.

## Not covered

- Nothing was run and nothing was seen on screen: layout, overflow, colours and fonts are judged from code only. macOS was not looked at.
- The strength of the 23 cards (out of scope by the brief).
- R-15: the comparison of 36,000 random hands is stated in `TEST_CHANGES.md`, but its output is not in the repository, so I cannot confirm it. The simulator in `tools/balance_sim` was not reviewed.
- `tools/v12_golden.py` (2,839 lines), `tools/v12_config.py`, `v12_text.py`, `v12_rules.py` and the release tools were read only through their tests. `FormalRecordStore` was not checked in detail.
- Unchanged PlayMode tests were searched, not read one by one (see F1).
- Uncommitted edits were only looked at where they touch a finding.

## Note for after calibration (not a defect)

Changing a card number touches several places that must be regenerated together: `P0Config.json`, `CardText114.json`, the three `Golden*V12.json` files, the values written out in `V12ScoreTests.cs`, and `rules.TUNED` used by `tests/test_v12_config.py`.
