# Independent review of V1.1.9: commit 34c88b70d against 0da8f2df8

I read the commit, not the working tree. HEAD was still 34c88b70d at the end. I ran no tests, no Unity and no game. "Verified" below means I followed the code by reading, unless I say otherwise. I changed nothing in the repository; my only files are snapshots in the scratchpad.

**Summary**
- I found no defect in persistence and session.
- The main code defects are two wrong hovers for hand and colour upgrades.
- At least five existing PlayMode tests cannot pass on this commit, and I found no PlayMode report for this version.

## Findings

### High

**H1. Five existing PlayMode tests cannot pass on this commit (verified by reading, not run).** They were not adapted to the new pages. Paths are under `DicePrototype/Assets/Game/Tests/PlayMode/`.

| Test | Why it fails |
|---|---|
| `V117FlatFacePlayModeTests.cs:59` | Calls `Art07PipTile` by reflection with 7 arguments, and it now has 9 parameters. Optional parameters do not help reflection, so it throws `TargetParameterCountException`. Line 92 also expects `OctagonFace117` on examples 7 and 8, which are now `Die119` pictures. |
| `V115ReviewRound6PlayModeTests.cs:171` | Needs tiles with a child named `ExampleFace`. Nothing in the UI code creates one any more, so it reports "no small pip tile is shown". |
| `V117FixesPlayModeTests.cs:359` | Expects the item hover's `State` label to be the refusal or "现在能用". That text is now in `Standing119`. |
| `V112BossPlayModeTests.cs:733` | Expects "升到 1 级 · 牌型倍率 +1 → +2" in one label. `Change119` splits it into three. |
| `V24ContentTextPlayModeTests.cs:171` | Expects the rule line that M1 loses. This test is right and the code is wrong. |

- **Now empty checks:** "no ExampleFace" in `Art073PlayModeTests.cs:59` and `:165` and in `Art07DiceDetailsPlayModeTests.cs:160` can no longer fail.
- **Fix:** adapt the first four to the new labels and pictures, fix M1 for the fifth, then run the whole PlayMode suite. I searched by changed labels and signatures, so there may be more.

### Medium

**M1. The hover of a hand or colour upgrade in the shop loses its rule line (verified).** `UI/GameApp.Info119.cs:378-380` with `HandHover119` at 402-408.
- **Input:** shop offer "一对" at level 2. The tip is `升到 3 级 · ×4.5 → ×5.5`, then `整局有效。每升 1 级，牌型倍率 +1，最高 12 级。`
- **What happens:** `HandHover119` returns `at + 2` = 2. `Skip(1)` leaves the rule at index 0, and the loop starts at 1, so it is never drawn.
- **For colours,** the lost line is the one saying when the colour counts. V1.1.8 showed both; now they are only on the detail page.
- **Fix:** `lines.Skip(hand - 2)`, which keeps the last line already said at index 0.

**M2. The hover of the boss loot "牌型精研" (L3) shows the upgrade as forbidden (verified).** `UI/GameApp.Loot15.cs:256-258` and 265, with `UI/GameApp.Info119.cs:404-406`.
- **Input:** an L3 offer. Its text is `升到 2 级\n倍率 ×4 → ×5`.
- **What happens:** `HandHover119` treats every line before the one with "×" as a reason it cannot be used now. "升到 2 级" becomes a red, bold row with a prohibition sign. After claiming, "已升到 2 级" looks the same. Colours are affected too.
- **Tests:** none covers this hover.
- **Fix:** join the two lines with " · " for the hover, as the shop does. Or mark a line as "not now" only when it is the `HandNotPlayableText113` reason.

**M3. A player cannot open "我的构筑" during a run (verified).**
- `ShowControllerOrder` has four callers. Three need more than 10 cards (`GameApp.Play11.cs:278`, `GameApp.Shop14.cs:510`, `GameApp.Art07.cs:98`), and the configuration caps cards at 10. The fourth is "查看构筑" on the result page (`GameApp.Art07Results.cs:152`), where the order can no longer change.
- The release notes say "能调顺序的时候可以直接拖" about this page, and plan item V2 asks for it. No player can do it there; dragging in the shop row still works.
- `V119PlayModeTests.cs:193` calls `app.ShowControllerOrder()` directly, so the test hides this.
- **Fix:** remove that sentence from the notes, or add an entry button. A new button is the user's decision.

### Low

**L1. Neutral states are painted as prohibitions (verified).** `InfoIcon119.State` (`Runtime/Presentation/EffectParts119.cs:182-190`) returns "ban" for any text it does not know, and `StateRow119` makes it red and bold. Cases:
- "−2 金" on the roll button's hover under 过路费, even when the player can pay (`GameApp.Boss112.cs:84`).
- "本关只算最高一手" (`GameApp.Boss112.cs:116`).
- C115's "本手不计分，关卡结算时改造骰面" (`GameApp.Cards114.cs:701`), although the card works.
- **Fix:** add cases for these three and make the default neutral ("info").

**L2. The example dice of C80 天生一对 are wrong (verified).** `EffectParts119.cs:213` has `"b1* r6* | b2* r5*"`. The `|` draws the separator for dice that stay in the pool, but `ScoreCalculator` pairs submitted dice only. Fix: `"b1* r6* b2* r5*"`.

**L3. The seed paragraph in `docs/PLAYER_README_V119.txt` is untrue (verified).** It says that with the same seed, set and difficulty "开局、商店和首领就和那一局一样", and mentions the same choices only for the rolled numbers.
- Every shop draws from one stream, and each refresh moves it on (`GameSession.Shop.cs:346`, 375, 587-588).
- The candidates also depend on the cards, levels and dice held.
- One extra refresh in shop 1 can therefore change shop 2.
- **Fix:** "做同样的选择，商店和掷出的点数也一样". The plan (section F) already words it this way.

**L4. "29 个词" is wrong (verified).** `Terms119.All` has 30, plus the current boss as an extra entry. It is wrong in `RELEASE_NOTES.md` and in `DEV_PLAN.md` section D.

**L5. The term 临时骰 says "最多 3 颗" (verified).** `Terms119.cs:67`. With a diamond C136 the limit is 4 (`ControllerRules.cs:375-378`). The unchanged text of I02 also says 3. Fix: add "有些卡牌能提高" to the term.

**L6. Missing files (verified).**
- `docs/specs/v119/TEST_CHANGES.md` is linked from `docs/STATE.md` and cited in `tests/test_v118_delivery.py`, but it is not in the commit. I found no other record of the changed tests.
- `tools/v119_dice_sprites.py` is named in `V118Tour.cs:186` as the tool that cuts the example dice. It is not in the commit either, so those pictures cannot be made again from it.

**L7. The plan and the page differ (verified).** `DEV_PLAN.md` B2 puts "返回构筑" at the top left. It is at the top right beside the cross (`GameApp.Build119.cs:23`). The release notes do not repeat this.

**L8. One new test has a gap (verified).** The B1 test in `V119PlayModeTests` exempts the shop from "no 全部 N 张 button". Its count of ten drawn cards still protects the shop, so the risk is small.

## Checked, no defect found

**Persistence and session (by reading)**
- A loaded save is fully checked again; the "already checked" mark is never written to the file.
- The shortcut skips only the per-receipt check. Ids, order, gold chain, purchases, highest hand and last submission are still checked every time.
- The mark holds only for the same configuration object, run and trait.
- Cached history is rewritten in full unless every kept receipt is the same committed object. This covers undo, restore, load, debug workspace and switching runs.
- Retry after a failed save is safe, and a file changed after reading is checked again and quarantined.
- `StateView` returns its own copy with shared read-only receipts. The presentation, backdrop and score drawer do not modify them.

**Rules and data**
- The configuration, card texts and golden data have no difference from the base.
- The 64 SHA-256 constants are correct.

**Player texts**
- The terms for seal, cultivation, merge and growth, slots and interest agree with the code or configuration.
- "目标 ×1.5" is right; it is a fixed rule in `ConfigValidation.cs:39`.

**Layout**
- Ten cards beside a trait are all drawn, on the table and in the shop.
- The way back from detail and term pages is set and cleared correctly.
- Theme change with the build page open redraws it.

**Test evidence I read (existing reports; I ran nothing)**

| Report | Result |
|---|---|
| `evidence/v118/unity/nunit-20261228-211016.xml` (full EditMode) | 9804 tests, 2 failed: `V119_C_PartsKeepEveryWordOfEveryEffect`, `V119_D_TermsOfAText` |
| `evidence/v119/unity/nunit-20261228-212633.xml` | 70 tests, 1 failed (`DiamondChange`, C159) |
| `evidence/v119/unity/nunit-20261228-212849.xml` | 19 of 19 passed (`Info119Tests`, `SaveHistory119Tests`) |

I found no complete EditMode run after those fixes.

## Verdicts

- **Conformance to the plan: not finished.** V1, V2, V4 and V6 need PlayMode runs that I could not find. For V7 (speed) and V8 (nine replays) I found no evidence in the commit beyond the plan's own figures and the copied recordings. V2 also has defect M3.
- **Quality of the work: has defects.** Fix M1, M2 and H1 before release. L1 to L5 are small. The persistence work is sound by reading.

## What I did not look at

- The game running: no picture, overflow, contrast, theme or window size was seen.
- The 2.2 s to 0.05 s and 13.6 MB to 8.4 MB figures in the notes: not measured.
- The new images themselves. I only counted the 49 icons.
- `tools/v119_info_art.py`, and the contents of `evidence/v119/balance`.
- Whether the Python tests pass. I read `test_v118_delivery.py` and `test_v119_delivery.py` but did not run them.
- Every unchanged PlayMode test. I read those that use the changed labels, tiles or signatures.
- The macOS build, packaging and publishing.
- The user's own saves, as instructed.
