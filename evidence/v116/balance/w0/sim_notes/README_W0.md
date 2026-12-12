# sim116w0 — W0 trial simulator (V1.1.6 candidate rules)

Scratch only, not for the repository. Task: `docs/specs/v116/briefs/W0A_TRIAL_SIM.md` (W0A). Plan: `docs/specs/v116/DEV_PLAN.md`
§2.1, §2.4, §4, §8; numbers `docs/specs/v116/DIAMOND_TABLE.md` and `artifacts/cache/v116/w0/diamond_overlay_k4.json`.
Source: branch `codex/v1.1.6`, config `P0Config.json` SHA-256 `3f9df7c1842c2140c9869ee7290f5ed03fca8772122b2e67d9ac3ce48bbe3650`.
Nothing outside `artifacts/cache/v116/sim116w0/` was written (the repository build for A1 compiles the repository sources from
`repo_build/BalanceSimRepo.csproj` with its obj/bin in this folder).

## Layout

| path | what |
| --- | --- |
| `orig/` | the copied files exactly as taken (tools/balance_sim/*.cs + csproj, Core/Rules/*.cs except ConfigValidation.cs, Core/Session/*.cs) |
| `src/` | the working copy: same files changed behind `W0`, plus `W0Check.cs`, `W0Diamond.cs`, `Core/Rules/W0.cs`, `Core/Session/GameSession.W0.cs`; `BalanceSim.csproj` compiles the local Core copy |
| `src/run.ps1` | launcher (one process, BelowNormal, ≤ 8 threads, repo root as working dir, outputs to `results/`) |
| `src/accept.ps1` | the A1–A6 runs of this report, in order |
| `src/a1cmp.py`, `src/a45check.py` | A1 run-by-run comparison; A4 / A5 checks |
| `src/overlay_vs_k.py`, `src/mkdiff.py` | which overlay numbers "K one-star sources" does not reproduce (`notes/overlay_vs_k4.txt`); the diff `notes/w0.diff` |
| `repo_build/` | csproj that builds the unchanged repository simulator into `bin_repo/` (A1 reference) |
| `bin1/` | the build of this report (`bin2/` = same sources, development build) |
| `notes/w0.params.txt` | the default parameters (= the brief's defaults) |
| `results/` | every output of this report (`a1_*` … `a6_*`), and `dev_*` development smoke outputs |

## Build and run

```powershell
cd E:\agent_workspace\gpt\game2\artifacts\cache\v116\sim116w0
dotnet build src\BalanceSim.csproj -c Release -o bin1 -nologo -v q
cd src
.\run.ps1 -Mode w0check -Tag w0check                                   # the 18 hand cases (exit 0 = all agree)
.\run.ps1 -Mode verify  -Tag verify_w0 -N 100000                       # fast scorer vs Core with diamonds
.\run.ps1 -Mode run     -Tag run_w0_D3 -First 5000 -Seeds 300 -Threads 8 -Difficulty D3
.\run.ps1 -Mode run     -Tag base_D3 -W0 0 -First 5000 -Seeds 300 -Threads 8 -Difficulty D3     # today's rules, same binary
```

`run.ps1` parameters: `-Mode -Tag -W0 (1|0) -Ovr "k=v;k=v" -ParamsFile -First -Seeds -Threads -Difficulty -Bin -Hands -N -Extra "<more args>" -Grant -Priority`.
Relative paths inside `-Extra` are taken from `src/`. Outputs: `results/<Tag>.log / .json / .stdout.txt / .stderr.txt`.
**Priority**: the brief asks for Idle / below-normal. On this machine an Idle process got about 0.2 cores (measured 2026-12-12:
1.9 CPU-seconds in 10 s); BelowNormal got 6.7 cores. `run.ps1` therefore defaults to `BelowNormal` (`-Priority Idle` still works).
Switch by hand (without run.ps1): environment `W0=1`, `W0_FILE=<params>` (default `artifacts/cache/v116/sim116w0/notes/w0.params.txt`
relative to the repo root), `W0_OVR="k=v;k=v"`. The effective parameters are printed at the top of every log (`W0 on: ...`) and written to the
run JSON (`w0` at top level).

## Parameters

All of the brief's §3 keys, same defaults; one key added (marked). An unknown key in the file or in `W0_OVR` stops the run.

| key | default | meaning |
| --- | --- | --- |
| `diamond.k` | 4 | a non-unique diamond emits K one-star sources (1..6; the fast scorer holds at most 64 sources) |
| `diamond.perDie` | 30 | per-die factor of a C45 / C93 diamond (one source) |
| `diamond.overlay` | `artifacts/cache/v116/w0/diamond_overlay_k4.json` | diamond parameters of the unique cards (`cls` U entries, `set` only) |
| `unique.add` | `C74,C82,C86,C149` | appended to `shop.uniqueControllerIds` after loading |
| `merge.auto` | 1 | auto merge |
| `merge.fullSlotBuy` | 1 | a card that completes a merge is bought / claimed whatever the slots and the card total |
| `shop.ownedWeight100` | 150 | shelf weight × this / 100 for a card held as one-star non-unique |
| **`shop.ownedWeightLoot`** (added) | 1 | 1 = L2 loot draws with the same weights (brief 4.6); 0 = loot never weighted (DEV_PLAN §4.4 says "首领奖励的候选不加权") |
| `loot.l7.mode` | `guarantee` | `off` / `weight` / `guarantee` / `exact` |
| `loot.l7.weight` | 15 | L7 weight (the six others sum to 100) |
| `loot.l7.firstCycle` | 3 | first cycle (1-based) that may draw L7 |
| `loot.l7.max` | 2 | at most this many L7 per run (weight draws; the guarantee never goes above it) |
| `loot.l7.count` | 1 | `exact` mode: this many L7 |

## What the rules do here (readings)

**Stars and sources (brief 4.1, 4.2).** `ControllerInstance.star` (1 / 2) and `extraEnchantIds` (the enchantments beyond the first; distinct,
never "none"); `Clone` copies both. `ControllerRules.ResolveSources`: a diamond of a non-unique card (not C45 / C93) emits `diamond.k`
sources, same emitter, same state (each its own clone), `copy` 0..K-1, enchantments only on copy 0. A diamond of a unique card, of C45 or
of C93 emits one source with `star = 2`; `W0.Prm(cfg, source)` returns its diamond parameter copy (overlay `set`, C45 / C93 `perDie`) at
every per-source parameter read of `ScoreCalculator` (trigger, retrigger, base add, additive, factor loops) and `ScoreExplanation.DescribeDie`.
Mimic: a chain of mimics copies the real star only when every mimic on it is a diamond, otherwise the one-star ability (one source).
**Card counts** (C47, C151, C152, slots, total) count instances, so a diamond is one card; **growth** is planned per instance (one entry per
card per event, C161 counts instances) and read K times through the K sources. **C49** halves once per emitter (copy 0 only).
**C141** K sources read K × (initial − cleared × decay), the countdown is the instance's. **C97** pays K × gold, still 2 times a stage.
**Unique growth multipliers** C54 / C58 / C100 / C125: factor (3g − 100) / 200 = 1 + 1.5 × (g / 100 − 1). **C53** diamond owner draws from
`factorUnits2 = [2,2,2,3,4,4,6,6,8]` (session draw, Preview min / max, fast scorer expectation); a mimic shares its owner's draw.
**Enchantments**: base10 / mult2 count once per triggered source that carries them (copy 0), roll1 / submit1 / slotless are counted from the
lists of the instances in the budget and slot functions (`RollBudget`, `SubmissionBudget`, `FreeCultivationInstanceId`, `OrdinaryUsed`,
the session's stage / hand bonus lists). `SalePrice`: list price = 3 × base price for a diamond + every enchantment premium once.
`AltarGrowthStep` (C100 on a sale) uses 3 × base price for a sold diamond. `ValidateInstances` checks star and the extra list.
C137's stage-start star pip is drawn once per emitter (not once per source).

**Merge (4.3).** `GameSession.W0MergeState` after every card added by `Buy` (shelf, L1 / L2 loot): three alive one-star copies of a
non-unique card → the leftmost keeps its place and id, star 2; the other two leave (also from the shop's acquired / paid lists). State: the
copy with the highest reading (growth value; C141 the fewest cleared stages; otherwise all equal → the leftmost), sale bonus (C99) and fund
(C52) of the three added, the largest cultivation count. Enchantments left to right, each kind once; a repeated kind refunds
`buyPremium / controllerSellDivisor` (rounded down: base10 1, mult2 2, slotless 2, submit1 2, roll1 1) as gold (effect `W0MergeGold`,
which the receipt check counts like loot gold). Effects `W0Merged` (detail `kept:removed1,removed2`). No random draw.
`ValidatePurchase`: with `merge.fullSlotBuy`, a card that completes a merge skips the slot / total check.

**L7 (4.5).** With `loot.l7.mode != off` the loot kind `L7` (weight `loot.l7.weight`, 1 pick) is appended to `cfg.lootKinds` at load.
`BuildCyclePlan`: weight draws exclude L7 before `firstCycle`, after `max` and in `exact`; `guarantee` (when cycles 4–7 hold none and the
run has fewer than `max`) turns one of cycles 4–7 whose neighbours are not L7 into L7 with one more stage-stream ticket; `exact` places
`count` L7 in cycles `firstCycle`..7 (no two adjacent) with tickets. `AddLoot("L7")`: one offer per alive one-star card in row order
(category `diamond`, content = instance id, free) + the gold option; no draw. Claim: the card becomes star 2.

**Unique list and shelf weight (4.6).** `unique.add` is appended to `shop.uniqueControllerIds` (the relaxed config validation pins nothing
here). Shelf draw (`AppendControllers`) and, with `shop.ownedWeightLoot`, L2: weight = offerWeight × (one-star non-unique copy held ?
ownedWeight100 : 100). With `ownedWeight100 = 100` the plain weights are used (same tickets as today).

**Bot (4.7).** `WithController` (every "what if I buy it") runs the session's merge on the copy, so the third copy is valued as the
diamond (gold refund included). An offer that completes a merge is a direct buy even with full slots / at the card cap (`merge.fullSlotBuy`).
`Evaluate` values an L7 option as the power gain of the build with that card made a diamond (+ economy gain); `TakeGift` compares it with
the gold option as before. The power cache key includes star and extra enchantments. Nothing else changed.

## Commands and outputs added (brief 5)

- `run --dump-states <dir>`: every won run writes `state_<seed>.json` = `{seed, difficulty, w0, state}` with the session's `RunState` as it
  entered the last stage (StagePreview of stage 24). Command receipts and last effects are left out (size: ~26 KB a state); the state passes
  `GameSession` validation without them (checked by `diamond`, which loads every state through `new GameSession(cfg, store, state)`).
- `run --seedfile <txt>`: plays exactly the listed seeds (one per line, `#` comments).
- `diamond --states <dir> --out <x.jsonl> [--hands 300] [--limit N] [--pairs "C158,C68;C158,C64"]`: one line per (state, card):
  `seed, difficulty, position, id, name, cls (A/B/U/X from the overlay), unique, alreadyDiamond, enchants, base, up, three, upOverBase,
  diamondVsThree, hands, diamondK, diamondPerDie`. Power = the bot's `PowerOfState` machinery (`Runner.W0Power`: same simulated hands, no
  cache, no mimic re-ordering, no growth projection), **mean stage total of the last stage without its boss modifier**, the same seed for
  every comparison of one state (`0xD1A40000 + seed`). `up` is null for a card that is already a diamond; `three` (non-unique cards only)
  = the card as one-star plus two one-star copies right of it (same state, no enchantment on the copies, slot limits ignored).
  `--pairs`: per state and pair, every one-star / diamond combination of the listed cards replaces the cards whose removal costs the least
  power (copies of the listed cards already held are taken out first); one line per combination with `handMean, handMedian, handP90,
  handMax` (single hands), `stageMean`, `replaced`. `--hands` up to 4096 (the bot's hand buffer was raised from 256 to 4096).
- `run` JSON: top-level `w0` (effective parameters) and `seedList`; `logs[]`: `merges` [{stage, id}], `l7` [{cycle, stage, pick (card id or
  GOLD), unique, options}], `diamondsFinal`, `lootPlan` (the run's eight loot kinds); `CardSnap`: `diamond` (0/1), `enchants` (list);
  `summary.w0`: `wonRunsWithMergePct, runsWithMergePct, mergesPerRun, topMerged (10), l7Decisions, l7UniquePicks, l7Gold, l7Picks,
  l7PerRun, l7ByCycle, diamondsFinalInWonRuns`. All of these are null without W0.
- `w0check`: brief §6 (below).
- `verify` with W0: one card in five is a diamond (mimics too), an enchanted card one time in three gets one or two more legal enchantments;
  C53 diamond owners draw from the diamond table; a "W0 coverage" table (any 0 = gap = failure). Without W0 nothing of this runs (same random
  stream as the repository).

## Files changed (function by function)

`notes/w0.diff` is the full unified diff `orig/` → `src/`.

| file | change |
| --- | --- |
| `Core/Rules/W0.cs` (new) | switch, parameters, unique list / L7 into the config, diamond parameter copies (`Prm`, `DiamondPrm`, `DiamondCfg`), enchantment list helpers |
| `Core/Rules/Models.cs` | `ControllerInstance.star`, `.extraEnchantIds`, `Clone`; `AbilitySource.star`, `.copy`, `.extraEnchantIds` |
| `Core/Rules/ControllerRules.cs` | `ResolveSources` (K sources / star-2 source / mimic star); `RollBudget`, `SubmissionBudget`, `FreeCultivationInstanceId`, `OrdinaryUsed` (enchantment lists); `SalePrice` (×3 base, extra premiums); `AltarGrowthStep` (sold star); `ValidateInstances` (star, extra list) |
| `Core/Rules/ScoreCalculator.cs` | `Preview` (C53 table per owner); `Evaluate`: per-source parameters via `W0.Prm`, enchantment counts via lists, C49 once per emitter, diamond growth multiplier; `Validate` (C53 units of either table) |
| `Core/Rules/ScoreExplanation.cs` | `DescribeDie` (W0.Prm, C45 / C93 per-die factor of the source); `Build` / `CheckedAdditiveEntries` tolerate K sources of one emitter |
| `Core/Session/GameSession.W0.cs` (new) | shelf weight, would-merge, merge, L7 loot draw / placement, `LootPool` (the two loot filters, moved), test hooks for w0check |
| `Core/Session/GameSession.Shop.cs` | `AppendControllers` / L2 weights; `AddLoot` (L7, `LootPool`); `ValidatePurchase` (full-slot merge, `diamond`); `Buy` (merge, `diamond`); `Sell` / `GrowAltars` (sold star) |
| `Core/Session/GameSession.cs` | `BuildCyclePlan` (L7); stage / hand enchantment lists; `OrdinaryControllerSlotsUsed`; C137 star pip once per emitter |
| `Core/Session/GameSession.Submission.cs` | C53 draw table per owner; debug-scene enchantment lists |
| `Core/Session/GameSession.Validation.cs` | receipt gold check counts `W0MergeGold`; shop offer category `diamond` |
| `Fast.cs` | `Params.D` (the diamond Params); `Build`: `cnt2`, `c49once`, C45 diamond counts, `m138`, enchantment bits, diamond growth multipliers, C53 owner tables; `Score`: every unique factor / add split into one-star and star-2 sources, C45 / C93 diamond per-die factor, C138 per-source factors, C49 once |
| `Runner.cs` | `CardSnap.diamond / enchants`; `RunLog.merges / l7 / diamondsFinal / lootPlan`; `Send` (W0 logs); `WithController` (merge); `Evaluate` (full-slot merge buy, `diamond` loot option); power cache key; slotless checks via lists; `--dump-states`; `W0Power`, `W0ShopHook`; hand buffer 4096 |
| `Program.cs` | `W0.Init` after loading; modes `w0check`, `diamond`; `run --dump-states / --seedfile`; `verify` diamonds and W0 coverage; run JSON `w0`, `summary.w0` (`W0Summary`) |
| `W0Check.cs`, `W0Diamond.cs` (new) | the two new modes |
| `BalanceSim.csproj` | compiles the local Core copy |

## Differences from the brief and from the plan

### Deliberate simplifications (brief allows or asks for them)

1. Overlay entries with `code` on non-unique cards are **not implemented** (brief 4.2): such a diamond is K one-star copies (switch cards =
   one copy). List: `notes/overlay_vs_k4.txt` — C07, C12, C15, C21 (+5 per die), C22 (+10 per die), C25, C26, C29 (+3.00 on a straight),
   C36 / C37 (all dice), C38, C73, C94 (4 × opposite pip), C112, C117, C118, C119, C120, C121, C122, C123, C124, C126, C127, C131, C136
   (temp cap 4), C140 (+3 gold), C146 (+4: today's code adds +1 once however many sources, so the diamond stays at +1 — see doubts).
   C45 / C93 are the brief's own case (one source, `diamond.perDie`).
2. Non-unique overlay `set` values that K one-star sources do not reproduce (same file): C21 capacity +4 (overlay +3; the cap 8 cuts it),
   C22 +8 (overlay +3; cap), C29 length −4 (overlay −3; floor 2 cuts it), C36 / C37 ±4 on the first three dice (overlay ±3 on all dice),
   C111 / C113 still 3 choices (overlay 4; picks = 4 but at most the 3 offered), C119 still 2 faces (overlay 5; K sources rewrite the same faces).
3. C131, C52, C140 diamonds act like one-star cards (brief): the leftmost C131 still leaves after one boss; C52's fund grows once per emitter;
   C140 is a switch.
4. C47 106.5 → 107, C151 187.5 → 188 and 132.5 → 133 (half away from zero).
5. Merge details the brief leaves open: non-growth cards keep the leftmost state; C99 sale bonus and C52 fund of the three are added (plan
   §4.1 "成长基金、聚宝盆累计的卖价相加"); cultivation count = the largest of the three (the sum could exceed the cap 24); refund = buyPremium /
   controllerSellDivisor rounded down.
6. Diamond sale price: base price × 3, each enchantment premium once (not × 3); resale = that list price / 2 (C140: in full).
7. A one-star mimic of a diamond C53 shares its owner's draw (made from the diamond table) — the draw is per owner today.
8. L7 placement uses extra stage-stream tickets (`LootL7Guarantee`, `LootL7Exact`); the guarantee never exceeds `loot.l7.max` and never
   places L7 next to another L7; with `exact` the weight draws never give L7.
9. C137's star pip at stage start is drawn once per emitter (K sources would otherwise draw K tickets).
10. `diamond` power: mean stage total, last stage, no boss modifier, no growth projection (the bot's shop valuation projects growth; the
    states are end states). Cards that only rewrite faces (C117–C127, …) are worth nothing in a power estimate today — their `up` equals
    `base`; `three` can still differ (two more cards change card counts read by C47 / C151 / C152 and the like).
11. `shop.ownedWeightLoot` added (brief 4.6 vs plan §4.4).
12. run.ps1 priority BelowNormal (Idle starved on this machine, see above); `run.ps1` passes `--out <Tag>.json` only when `-Extra` has no `--out`.

### Not achieved

Nothing of the brief's required behaviour is missing; see "Not achieved / open" after the acceptance section for the notes (A1's
20000-case coverage gap of the repository simulator, the long runs not run, the dump / power scope).

## Rule doubts found (for W1; nothing in the tables was changed)

1. **C146 锦上添红**: DIAMOND_TABLE "三张分开时 = 按多3颗", but `ScoreCalculator` (and the fast scorer) add +1 to the red count **once**,
   however many sources (`redBonus = has("C146") && submittedRed > 0 ? 1 : 0`). Three copies give +1 today, so the table's comparison
   column and the diamond's "+4" rest on a stacking that does not exist. W0's diamond C146 is +1.
2. **C154 回心转意**: DIAMOND_TABLE "三张分开时 = 每手三次", but the session gives one free unlock per hand shared by every source
   ("copies and mimics share the one allowance", `GameSession.QuoteUnlock`). Three copies give one; W0's diamond gives one.
3. **C111 / C113 杂货郎 / 铁匠铺**: picks = giftPicks × sources but the group only offers `giftChoices` (3) items, so three copies =
   "三选三" as the table says, while K = 4 sources cannot reach the overlay's "4 items" without the overlay's giftChoices 4 (not applied).
4. **C36 / C37 不断成长 / 缩小射线**: with "K one-star sources" the diamond changes the first three dice by ±4; the overlay's diamond is ±3
   on all dice. So "K copies" is not a lower bound for these two on the dice it touches (it is stronger on dice 1–3, weaker on 4+).
5. **C49 千年老二**: brief K05 and plan agree (×0.5 once); note that three one-star copies without a 5 are ×0.125, so for this card "钻石
   强于三张" holds trivially when no 5 is submitted.
6. **Plan §4.4 vs brief §4.6**: the plan says loot candidates are not weighted by ownership; the brief applies the weight to L2.
   Followed the brief, switch `shop.ownedWeightLoot=0` gives the plan's reading.
7. **C47 / C151 diamond values** have halves (106.5, 187.5, 132.5); the card text "×1.065" cannot be an integer hundredths factor.
8. **One-star mimic of a diamond C53**: brief 4.2 says a one-star mimic copies the one-star ability, but the C53 draw is per owner
   (shared by its mimics); W0 lets the mimic use the owner's diamond-table draw.
9. **D12 "钻石强于三张" vs card-count readers**: with 控制欲 C47 (×1.05 and +0.60 per card), 草根逆袭 C152 (common cards) or the card
   total in the build, three separate copies get two more counted cards that a diamond (counted as 1, Q13) does not. A6 already shows one
   A-class card (C62 in a C47 build) whose diamond is 6 % weaker than three copies. T1's "钻石不强于三张的卡清单（应为空）" will not be empty
   for that reason alone unless the comparison holds the card count fixed; the merge also frees two slots, which `three` ignores (slot
   limits are ignored there).
10. **The bot's L7 choices**: 10 of 10 picks in the smoke went to non-unique cards (K = 4 sources vs a unique card's ×1.33). Expected from
    the rules, mentioned because T2 asks whether unique cards gain less.

## Acceptance (bin1, built 2026-12-12 00:39, BalanceSim.dll SHA-256 E536EBF1…7CC9E61A; bin2 = the same bytes)

Commands: `src/accept.ps1` (outputs `results/a*`). bin_repo = the repository simulator built unchanged from `repo_build/`.

**A1 — W0 off equals the repository simulator: PASSED.**
`run --first 5000 --seeds 8 --threads 8 --difficulty D3` on bin_repo (`a1_repo_D3`) and on bin1 with W0 unset (`a1_w0off_D3`);
`python src/a1cmp.py results/a1_repo_D3.json results/a1_w0off_D3.json`: every run SAME in won, reached, failStage, fail, every stage's
score and every stage's purchases — `A1 compare: 8 runs, 0 differing` (2 wins; seeds 5000 and 5003; deaths at 9, 15, 15, 18, 20, 24).
`verify --n 20000`: mismatches 0 on both, and the two logs are line-for-line identical after the header line — but both exit 1 with the
coverage gap `C87 duplicate` (C87 present 566 / triggered 32 cases, never two copies triggering together in 20000 cases): a sample-size gap
of the repository simulator itself, not of the copy. With `--n 100000` (`a1_verify_w0off_100k` on bin2 = same bytes, `a1_verify_repo_100k`):
mismatches 0, max relative error 4.19e-15, `coverage: OK`, exit 0 on both, logs identical after the header.

**A2 — w0check: PASSED** (`a2_w0check.log`, exit 0): 68 checks (the 18 cases, several checks each, + one extra X01 for the shelf
weight), 0 failed. Output:

```
w0check: brief section 6, K01-K18 (expected values from the rules; Core = local ScoreCalculator.Evaluate, fast = Build.Score)
OK   K01 additive total, diamond C46 (hundredths): expected 800 | actual 800
OK   K01 additive total, one-star C46: expected 200 | actual 200
OK   K01 score / score without a card: expected 9 | actual 9
OK   K01 Core and fast scorer agree: expected agree | actual agree
OK   K01 Core and fast scorer agree: expected agree | actual agree
OK   K01 Core and fast scorer agree: expected agree | actual agree
OK   K02 additive total, three one-star C46: expected 600 | actual 600
OK   K02 K01 score > K02 score: expected true | actual true
OK   K02 Core and fast scorer agree: expected agree | actual agree
OK   K03 C31 factor, diamond: expected 4/1 | actual 4/1
OK   K03 C31 factor, one-star: expected 3/1 | actual 3/1
OK   K03 score / score without a card: expected 4 | actual 4
OK   K03 Core and fast scorer agree: expected agree | actual agree
OK   K03 Core and fast scorer agree: expected agree | actual agree
OK   K03 Core and fast scorer agree: expected agree | actual agree
OK   K04 retriggers of the first die: expected 8 | actual 8
OK   K04 score / score without a card: expected 3.3529411764705883 | actual 3.3529411764705883
OK   K04 Core and fast scorer agree: expected agree | actual agree
OK   K04 Core and fast scorer agree: expected agree | actual agree
OK   K05 score / score without a card, no 5: expected 0.5 | actual 0.5
OK   K05 C49 factors listed, no 5: expected 1/2 | actual 1/2
OK   K05 C49 additive with one 5 (hundredths): expected 600 | actual 600
OK   K05 score / score without a card, one 5: expected 7 | actual 7
OK   K05 Core and fast scorer agree: expected agree | actual agree
OK   K05 Core and fast scorer agree: expected agree | actual agree
OK   K05 Core and fast scorer agree: expected agree | actual agree
OK   K05 Core and fast scorer agree: expected agree | actual agree
OK   K06 C08 additive (hundredths): expected 1040 | actual 1040
OK   K06 C08 growth after the submission (one entry): expected 90 | actual 90
OK   K06 Core and fast scorer agree: expected agree | actual agree
OK   K07 C87 factor: expected 1089/400 | actual 1089/400
OK   K07 score / score without a card: expected 2.7225 | actual 2.7225
OK   K07 Core and fast scorer agree: expected agree | actual agree
OK   K07 Core and fast scorer agree: expected agree | actual agree
OK   K08 C158 factor: expected 529/400 | actual 529/400
OK   K08 Core and fast scorer agree: expected agree | actual agree
OK   K09 C147 additive, 2 pool dice (hundredths): expected 960 | actual 960
OK   K09 retriggers of the first die: expected 8 | actual 8
OK   K09 Core and fast scorer agree: expected agree | actual agree
OK   K10 die contributions (C45 red, colours rbbbb): expected 30,2,3,5,6 | actual 30,2,3,5,6
OK   K10 Core and fast scorer agree: expected agree | actual agree
OK   K11 additive total (hundredths): expected 1000 | actual 1000
OK   K11 Core and fast scorer agree: expected agree | actual agree
OK   K12 card product: expected 12/1 | actual 12/1
OK   K12 Core and fast scorer agree: expected agree | actual agree
OK   K13 base enchantments counted / base added: expected 1 / 15 | actual 1 / 15
OK   K13 additive enchantments counted / additive total: expected 1 / 950 | actual 1 / 950
OK   K13 Core and fast scorer agree: expected agree | actual agree
OK   K14 C47 additive (hundredths): expected 180 | actual 180
OK   K14 C47 factor: expected 9261/8000 | actual 9261/8000
OK   K14 Core and fast scorer agree: expected agree | actual agree
OK   K15 slots full before the purchase: expected 5 of 5 | actual 5 of 5
OK   K15 purchase accepted: expected accepted | actual accepted
OK   K15 C50 left: one diamond at the left one's place: expected 1 x C50* at 0 (ITEM_00005) | actual 1 x C50* at 0 (ITEM_00005)
OK   K15 enchantments: expected base10+mult2 | actual base10+mult2
OK   K15 gold (100 - price + refund): expected 95 | actual 95
OK   K15 cards: one fewer than before: expected 4 | actual 4
     row after: C50*[base10+mult2] C46[] C01[] C13[]
OK   K16 purchase accepted: expected accepted | actual accepted
OK   K16 C50 cards: expected 2 diamonds: ITEM_00005[roll1] at 0, ITEM_00006 at 1 | actual ITEM_00005*[roll1] at 0, ITEM_00006*[] at 1
OK   K17 C82 is on the unique list: expected true | actual true
OK   K17 shelf candidates / L2 pool contain C82 while held: expected no / no | actual no / no
OK   K17 buying C82 again: expected refused: 已持有同名的乘法卡，卖掉原卡后才能再取得。 | actual refused: 已持有同名的乘法卡，卖掉原卡后才能再取得。
OK   K17 control: not held, C82 is a shelf candidate: expected yes | actual yes
OK   K18 L7 offers (one per one-star card + cash): expected diamond x3 + gold | actual diamond diamond diamond gold
OK   K18 claim accepted: expected accepted | actual accepted
OK   K18 C31 star / place / enchantment; the rest unchanged: expected 2 / 1 / mult2 / yes | actual 2 / 1 / mult2 / yes
OK   K18 gold unchanged (a free claim): expected 50 | actual 50
OK   X01 shelf weights C46 (held) / C50 (diamond only) / C13 (not held): expected 600 / 600 / 600 | actual 600 / 600 / 600

w0check: 68 checks, 0 failed
```

**A3 — verify with diamonds: PASSED** (`a3_verify_w0`, W0=1, `--n 100000`): mismatches 0, max relative error 8.15e-15, C53 expectations
891 outcomes 0 mismatches, `coverage: OK` (all the repository's coverage lines plus the W0 table). Snapshots: with a diamond 75,299 (a
diamond source triggered in 48,361); non-unique diamond 63,757; unique diamond 19,705; C45 / C93 diamond 1,444; multi-enchantment card
85,106 (on a diamond 31,756; an extra base10 / mult2 on a triggered card 39,516); a `unique.add` card 16,530 (as a diamond 3,949); a
diamond copied by a one-star mimic 7,636, by a diamond mimic 1,856.

**A4 — whole-run smoke: PASSED** (`a4_run_w0_D3`, W0=1 defaults, `run --first 5000 --seeds 8 --threads 8 --difficulty D3
--dump-states results/a4_states_D3`; `python src/a45check.py a4 results/a4_run_w0_D3.json` → `RESULT PASS`): 8 runs, 0 errors, 5 wins,
planner self-check 223 predicted / 0 mispredicted, 0 refused optional or shop commands. `w0` (top level), `logs[].merges / l7 / diamondsFinal /
lootPlan`, `CardSnap.diamond / enchants` and `summary.w0` present. Every plan has 1–2 L7 in cycles 3–7 with at least one in 4–7, and each
run that left the shop after stage 21 took exactly that many L7 decisions (seeds 5000 2/2, 5001 2/2, 5003 2/2, 5004 1/1, 5007 1/1; 5006
died at 19 after taking both of its L7; 5002 and 5005 died before their L7). Smoke numbers (8 seeds, no conclusion): wins 5/8 vs 2/8 for
today's rules on the same seeds; 4 of 5 won runs merged at least once (C18 ×2, C20 ×2, C01, C62, C96); 10 L7 decisions, all on
non-unique cards (C20 ×2, C95 ×2, C129, C133, C27, C43, C62, C93), never gold.

**A5 — switches independent: PASSED** (`a5_unique_only_D3`, `-Ovr "merge.auto=0;loot.l7.mode=off;shop.ownedWeight100=100"`, 8 seeds D3;
`python src/a45check.py a5 …` → `RESULT PASS`): 8 runs, 0 errors, 4 wins, 0 refused commands; no merge, no L7 decision, no L7 in any
plan, no diamond at the end (`summary.w0`: all zero); the log's `W0 on:` line shows `unique=29 cards`.

**A6 — dump and `diamond`: PASSED.** A4 wrote 5 states (`results/a4_states_D3/state_5000|5001|5003|5004|5007.json`, 19–27 KB each);
`diamond --states results/a4_states_D3 --out results/a6_diamond.jsonl --hands 100 --limit 3` → 30 lines (3 states, every card), 0 errors,
7 s. Hand check of one A-class line: seed 5000, position 2, C132 高压锅 (A, one-star): base 528,147,580 < three 1,148,643,887 < up
1,263,414,210 (up / base 2.392, up / three 1.100) — `up > three > base` holds. Other A lines of the file: C44 (5001) 2.125 / 1.214, C57
(5001) 1.307 / 1.085, C57 (5003) 3.378 / 1.281; but **C62 熟能生巧 (5000, position 9): up / three = 0.938** — the same build holds 控制欲
C47, which reads the card count, so the two extra copies of "three" are worth ×1.05² and +1.20 by themselves (see doubt 9). Face-changing
cards (C115, C119, C122, C146 here) have up = base (no value in a power estimate).

## Not achieved / open

- Every acceptance item passed. Two notes rather than failures: A1's `verify --n 20000` exits 1 on **both** builds with the same coverage
  gap (`C87 duplicate`, a sample-size property of the repository simulator); at `--n 100000` both pass. The overlay effects that need code
  (list above) are deliberately not implemented, as the brief says.
- The long runs T1–T4, T9–T11 were not run (coordinator's job); the 8-seed numbers above are smoke only.
- The dumps leave out the command receipts (size); the `diamond` command's power uses the last stage without its boss modifier and without
  growth projection (see simplification 10). If T1 needs the boss modifier, give `StageCtx` the modifier id in `W0Diamond.Run` (one line).
- Observation for T3: in the 8-seed smoke 4 of 5 won runs merged (plan B09 target 15–30 % of won runs). Too few runs to judge, but the bot
  values every third copy as the diamond and buys it even with full slots, so T3's merge share may come out high.

## Commands for the long simulations (coordinator)

From `artifacts\cache\v116\sim116w0\src`; one process at a time per build folder (lock file `run.bin1.lock`). A run of 300 seeds at
8 threads takes roughly the time of the repository simulator (8 seeds took 3–4 minutes here at BelowNormal).

```powershell
# today's rules on the same binary (baseline; or use the V1.1.5 r4 calibration runs)
.\run.ps1 -Mode run -Tag base_D3 -W0 0 -First 5000 -Seeds 300 -Threads 8 -Difficulty D3
# T3: shelf weight x1 / x1.25 / x1.5 / x2 (everything else default)
.\run.ps1 -Mode run -Tag T3_w100_D3 -First 5000 -Seeds 300 -Threads 8 -Difficulty D3 -Ovr "shop.ownedWeight100=100"
.\run.ps1 -Mode run -Tag T3_w125_D3 -First 5000 -Seeds 300 -Threads 8 -Difficulty D3 -Ovr "shop.ownedWeight100=125"
.\run.ps1 -Mode run -Tag T3_w150_D3 -First 5000 -Seeds 300 -Threads 8 -Difficulty D3
.\run.ps1 -Mode run -Tag T3_w200_D3 -First 5000 -Seeds 300 -Threads 8 -Difficulty D3 -Ovr "shop.ownedWeight100=200"
# T4: L7 exactly once / exactly twice / none (per tier D1..D5)
.\run.ps1 -Mode run -Tag T4_l7x1_D3 -First 5000 -Seeds 300 -Threads 8 -Difficulty D3 -Ovr "loot.l7.mode=exact;loot.l7.count=1"
.\run.ps1 -Mode run -Tag T4_l7x2_D3 -First 5000 -Seeds 300 -Threads 8 -Difficulty D3 -Ovr "loot.l7.mode=exact;loot.l7.count=2"
.\run.ps1 -Mode run -Tag T4_l7off_D3 -First 5000 -Seeds 300 -Threads 8 -Difficulty D3 -Ovr "loot.l7.mode=off"
# T9: only the unique list (no merge, no L7, no weight), D1..D5
.\run.ps1 -Mode run -Tag T9_D1 -First 5000 -Seeds 300 -Threads 8 -Difficulty D1 -Ovr "merge.auto=0;loot.l7.mode=off;shop.ownedWeight100=100"
# T1 / T2 / T11 states: won runs of the unique-only rules (builds like V1.1.5's, the new unique list), dumped at stage 24
.\run.ps1 -Mode run -Tag T1_states_D3 -First 5000 -Seeds 1500 -Threads 8 -Difficulty D3 -Ovr "merge.auto=0;loot.l7.mode=off;shop.ownedWeight100=100" -Extra "--dump-states ..\results\states_D3"
# T1 / T2: every card of every state made a diamond, K = 3 / 4 / 5 (same states; only diamond.k changes)
.\run.ps1 -Mode diamond -Tag T1_k4 -Hands 500 -Extra "--states ..\results\states_D3 --out ..\results\T1_k4.jsonl"
.\run.ps1 -Mode diamond -Tag T1_k3 -Hands 500 -Ovr "diamond.k=3" -Extra "--states ..\results\states_D3 --out ..\results\T1_k3.jsonl"
.\run.ps1 -Mode diamond -Tag T1_k5 -Hands 500 -Ovr "diamond.k=5" -Extra "--states ..\results\states_D3 --out ..\results\T1_k5.jsonl"
# T10: retrigger diamonds with C158 / C160 (one-star and diamond combinations)
.\run.ps1 -Mode diamond -Tag T10 -Hands 500 -Extra "--states ..\results\states_D3 --out ..\results\T10.jsonl --pairs C158,C68;C158,C64;C158,C65;C158,C147;C158,C69;C160,C68;C160,C64"
# T11: C45 / C93 one, two, three copies (all star combinations), per-die candidates x9 / x27 / x30; and as unique with x4
.\run.ps1 -Mode diamond -Tag T11_p30 -Hands 500 -Extra "--states ..\results\states_D3 --out ..\results\T11_p30.jsonl --pairs C45;C45,C45;C45,C45,C45;C93;C93,C93;C93,C93,C93"
.\run.ps1 -Mode diamond -Tag T11_p9  -Hands 500 -Ovr "diamond.perDie=9"  -Extra "--states ..\results\states_D3 --out ..\results\T11_p9.jsonl --pairs C45;C45,C45;C45,C45,C45;C93;C93,C93;C93,C93,C93"
```

Notes for these: `-Extra` paths are relative to `src`; a `;` inside `-Extra` is fine (it is passed as one argument). The diamond command
loads every state through `GameSession` validation under the parameters of that call: a `unique.add` that makes a held pair of cards
unique (for instance `C45,C93` on states with two C45) rejects that state (an `error` line). For the "C45 / C93 as unique, ×4" variant use
`-Ovr "unique.add=C74,C82,C86,C149,C45,C93;diamond.perDie=4"` with `--pairs C45;C93` on states that hold at most one of each.

---

# W0C — starting dice sets and endless mode (brief `docs/specs/v116/briefs/W0C_SETS_ENDLESS.md`, plan §5, §6, §8 T5 / T7 / T8)

Done 2026-12-12 by a sub-agent on top of the W0A copy. `src_w0a/` = `src/` as W0A delivered it (copied before any change);
`notes/w0c.diff` = the full diff `src_w0a/` → `src/` (`python src/mkdiff_w0c.py`). Build: **`bin3/`** (BalanceSim.dll SHA-256
`85EC20EF3EEC7708A387C8BDF918795DB9B764934D9E5C753279B6FBAE88C9FE`); `bin4/`, `bin5/` were development builds (not used for any result
below). `bin1/`, `bin2/`, `runq/` were not touched. All W0C outputs are `results/c_*`.

## Switches (all off by default; W0 itself must be on, `W0=1`)

New keys of `notes/w0.params.txt` (appended with their "off" values; the old keys and values are unchanged). **A key that is absent
takes its default**, so the queue's `runq/w0.params.txt` works unchanged with `bin3`. The other way round does not: the W0A builds
(`bin1`, `bin2`, `runq/binA`, `runq/binB`) reject unknown keys, so they need the old file — kept as `notes/w0a.params.txt`.

| key | default | meaning |
| --- | --- | --- |
| `set.id` | `std` | `std` / `red` / `blue` / `ladder` / `elite` / `crowd` (brief 3 table) |
| `set.red.pips` | `1,4,6` | red set: the red pips |
| `set.blue.level` | 2 | blue set: start level of all_blue |
| `set.ladder.variant` | `a` | `b` = 3 standard dice + 1-2-3-1-2-3 + 4-5-6-4-5-6 |
| `set.cards` | `default` | `default` = the set's own card (ladder C83, elite C103, others none); empty = none; or a list `C83,C29` (any set) |
| `set.cards.slotless` | 0 | 1 = the start cards carry "slotless" (any set) |
| `set.gold` | `default` | start gold (`default` = configured, 0) |
| `set.slots.initial` / `set.slots.max` | 4 / 6 | crowd only: start slots / most that can be bought |
| `set.rolls` / `set.submits` | 0 / 0 | rolls per hand / submissions per stage + n (any set) |
| `set.handLevel` | empty | `id:level[,id:level]`, hand or colour ids (`pair:2,all_blue:1`); applied after the blue set's level |
| `endless.on` | 0 | 1 = endless after stage 24 |
| `endless.maxGroups` | 30 | safety cap (runs that reach it are `capped`, counted in the summary) |
| `endless.g` / `endless.q` | 8 / 1.25 | B(c) = B(c-1) × g × q^(c-1) (exact decimals) |
| `endless.normalRatio` / `endless.pressureRatio` | 0.40 / 0.75 | stage targets of a group relative to B(c) |
| `endless.l7.every` | 3 | an L7 at least once every n endless bosses (0 = no guarantee) |
| `endless.enchantCap` | 5 | enchantments per card in endless |
| **`endless.measureHands`** (added) | 300 | hands of the offline "power without enchantments" measure at the stop (0 = off) |

`run.ps1`: new `-Set red` (= `-Ovr "set.id=red"`, put in front of `-Ovr`); **default `-Bin` is now `..\bin3`**; endless and the
knobs go through `-Ovr`. `verify --w0c` (with `-Extra "--w0c"`): 2–5 enchantments per enchanted card and set dice (C5); without it
the verify stream is the W0A one.

## What the rules do here (readings)

**Sets (brief 3).** `GameSession.W0ApplySet` (called from `CreateRun` only with W0 on; nothing happens for `std` with default knobs, no
random draw) re-faces the standard die: red set colours = `set.red.pips`; blue set all blue; every other die (standard and ladder dice)
coloured by pip like the standard die (1 and 4 red). The listed faces go on F01..F06 in the order written (`1-1-2-2-3-3`: F01 = 1,
F06 = 3), which fixes the opposite faces (F01/F06, F02/F05, F03/F04) for U11 and the "opposite pip" cards. Ladder order: the four ladder
dice first, the standard die last (variant b: three standard dice, then 1-2-3, then 4-5-6). Start cards: one-star, no grown part, no
catch-up, enchantment none (or slotless), appended in order; a C45 draws its colour from the effect stream like any acquisition. New dice
from the shop, loot, C116 still use `DiceFactory.CreateStandard` (unchanged). C157 still reads `cfg.initialDiceCount` = 5 (unchanged;
fast scorer `Params.initialDice` = 5). Crowd: `controllerSlots` starts at `set.slots.initial`; O08 legality and the state check use
`set.slots.max` (`W0InitialSlots` / `W0MaxSlots`). `set.rolls` / `set.submits` are added to the base in `ControllerRules.RollBudget` /
`SubmissionBudget` (so the session, the bot and the fast scorer all see them); under B32 RollsFixed the fixed value wins, as it does for
the roll enchantment. The run JSON's top-level `w0` holds every set key; `summary.set` = the set, its dice, knobs, "failed before
stage 8" and per start card "held at the end of the main line" (`logs[].setCards` per run, by instance id: a merged start card keeps
its id and counts as held, `diamondAtEnd`).

**Endless (brief 4).** With `endless.on=1`, `W0.Init` extends the process configuration (`W0.MakeEndlessCfg`): `maxGroups` × 3 more
stages, copies of stages 22 / 23 / 24 (normal / pressure / boss, their rewards: the cycle-8 values) with ids STAGE_25 …, and every
difficulty's targets extended. `GameConfig.W0MainStages` (24) marks it; everything that means "the main line" reads `cfg.W0MainCount`
(cycle plan: 8 cycles; boss windows; the summaries), everything that means "the last stage" keeps `cfg.stages.Length - 1` — so stage 24
is no longer last: its C112 / C114 / C116 act (brief 4.5), it settles into a shop, and `RunWon` only happens at the cap. Config
validation is skipped for the extended copy (the main config was validated before).
- **Targets** (`W0.EndlessGroupTargets`): exact rational B(c) = B24 × g^c × q^(c(c−1)/2) (never a rounded B carried on), each stage =
  B(c) × its ratio (boss 1), then two significant digits, half up (`W0.Round2Even`; ≥ 100 that is a multiple of 10, so even; below 100
  an odd result goes up by 1). BigInteger strings — no overflow (D5 group 30 has 78 digits). Pressure ×1.5 and B31 ×2.5 stay whole.
- **Plan of a group** (`W0EndlessPlanAfterBoss`, stage stream): drawn when the boss before it is settled (stage 24 for group 1), not at
  run creation. At stage 24 it first draws the loot kind of the stage-24 shop (cycle 8 had none). Modifier: from the pool tier 4 (B31–B39)
  + B19 半吊子 + B29 凡人 = 11, ordinal, without the ones drawn in the current round of 11 groups; group 12 starts a fresh round. Loot:
  main weights (L7 included when `loot.l7.mode` ≠ off, weight `loot.l7.weight`; the main line's firstCycle / max do not apply), never
  the previous kind; guarantee: the last group of every block of `endless.l7.every` endless bosses gets L7 without a ticket if the block
  has none (this alone may break "not the previous kind", only possible with every = 1). O09 in front of an endless boss rerolls from
  the round's remaining deck (whole pool minus the current one when the round is used up).
- **Enchantments** (`InEndless`, `W0EnchantRandomEndless`): from the settlement of stage 24 on (the shop after it and every endless
  stage). O11 legality and O11 / C114 targets: cards with fewer than `endless.enchantCap` enchantments that still miss an allowed kind
  (weights > 0 of `DrawControllerEnchantment`, so a non-scoring card never gets base10 / mult2); one ticket for the card (row order), one
  for the kind among the missing ones; the first enchantment goes to `enchantmentId`, the next ones to `extraEnchantIds`. Table price
  unchanged (+3 per purchase). Shelf and loot cards keep at most 1. Main line unchanged (the old code path).
- **Bot**: until stage 24 is won it plans exactly as without endless (its horizon is stage 24 — `Runner.End`), so the main-line results
  of an endless run equal those of the same run without endless. After that its horizon is the whole extended list (an open-ended run:
  growth, economy, O08 / O10 valued as early in a run). Endless play is the main-line play otherwise. **O11 valuation: the existing
  heuristic** (constant gain 0.14, +0.11 with full slots, at least three cards); "a card that can still be enchanted" comes from the
  session's endless-aware O11 legality (the shop only offers / sells it when some card is not full).
- **Bookkeeping**: an endless run is a main-line win (`won`, `reached` = 24, `fail` null), and its main-line fields (`finalBuild`,
  `finalCopies`, `finalLevels`, `diamondsFinal`, `highestHand`, set cards, the `--dump-states` dump) come from the state at the stage-24
  win; endless stages, merges and L7 decisions of the shops from stage 24 on go to `logs[].endless`, so every main-line summary is
  unchanged in meaning. `logs[].endless`: `mainWon, capped, groupsCleared, stopStage` (endless stage, 1-based), `stopGroup, stopKind,
  stopModifier, stopTarget, goldAtStop, enchantsAtStop` (per card, row order), `buildAtStop, powerOverTarget` (per endless stage, the
  StageLog's power / target: after an I08 lift without the modifier), `stages` (full StageLogs), `entryShop` (the shop after stage 24),
  `modifiers, lootKinds, merges, l7, highestHand`, and the offline measure `powerWithEnchants, powerWithoutEnchants, enchantPowerRatio`
  = power of the state that entered the stopping stage with every enchantment removed / as it was (`endless.measureHands` hands, fixed
  seed per run, no boss modifier, the stage's normal target; computed after the run, it does not influence it). `summary.endless`:
  stop-group distribution (median, p90, max, histogram), per group reached % (of main wins) and pass % (of reached), stop kinds,
  enchantments-per-card histogram and mean at the stop, enchant power ratio (median, p10, p90), gold at the stop, power / target per
  group and kind, endless L7 and merges, modifiers and loot kinds met, the parameters.

## Functions changed or added (W0C)

| file | change |
| --- | --- |
| `Core/Rules/W0.cs` | 25 keys; `ReadSetAndEndless`; `GameConfig.W0MainStages / W0MainCount`; `EndlessPool`, `Frac`, `Round2Even`, `EndlessGroupTargets`, `MakeEndlessCfg`; `Init` extends the config with endless on |
| `Core/Session/GameSession.W0C.cs` (new) | `W0ApplySet`, `W0SetDiceTable`, slot limits; `InEndless`, enchant cap (`W0MissingEnchants`, `W0CanEnchantEndless`, `W0EnchantRandomEndless`); `W0EndlessPlanAfterBoss`, `W0DrawEndlessModifier`, `W0DrawEndlessLoot`, O09 reroll pool; test hooks `W0EndlessPlansForTest`, `W0EnchantForTest` |
| `Core/Session/GameSession.cs` | `CreateRun` calls `W0ApplySet`; `BuildCyclePlan` plans the 8 main cycles |
| `Core/Session/GameSession.Submission.cs` | `FinalizeStage` calls `W0EndlessPlanAfterBoss` before the settlement |
| `Core/Session/GameSession.Shop.cs` | `ServiceLegal` O08 (crowd max), O09 (endless group), O11 (endless cap); O09 purchase (endless reroll); `EnchantRandomController` (endless path) |
| `Core/Session/GameSession.Validation.cs` | slot check (crowd); `ValidateCycles` (endless plan entries, stage-24 loot) |
| `Core/Rules/ControllerRules.cs` | `RollBudget` / `SubmissionBudget` + set knobs; `WindowCandidates` on the main cycles |
| `ConfigValidationRelaxed.cs` | `Validate` skipped for the extended copy |
| `Runner.cs` | `End` / `MainEnd` horizons; `EndlessAfterSettlement`, `EndlessMeasure`, `WriteDump`; endless / set logs; endless guard 60000 actions |
| `Program.cs` | `MainLen` in the run summary; `W0SetSummary`, `W0EndlessSummary`; `verify --w0c` and its coverage lines |
| `W0Check.cs` | S01, S02, E01–E04 (`W0CCases`); `Score` takes a start state; refuses to run without the W0C defaults |
| `run.ps1`, `accept_w0c.ps1`, `c1cmp.py`, `c34check.py`, `mkdiff_w0c.py` | launcher (`-Set`, bin3); acceptance; checks; diff |

## Differences from the brief and the plan

1. **Group plan drawn one step early**: a group's boss modifier and loot kind are drawn when the boss before it is settled, not when
   its first stage is entered (still lazily, never at run creation, one draw at a time — E02 holds). Reason: the shop before the group
   then shows its boss like the main line's cycle panel, and O09 (贿赂首领, brief 4.3 / plan 6.1.5 "照常有效") has a modifier to reroll.
2. The stage-24 loot kind is drawn at stage 24's settlement (main weights, not cycle 7's kind) and is outside the L7 guarantee blocks
   (the guarantee counts endless bosses only).
3. Endless modifiers do not exclude the main line's cycle-8 modifier (the pool contains the whole final pool); a round = 11 groups.
4. L7 in endless: main weights without the main line's firstCycle / max limits; the guarantee is placed without a ticket on the last
   group of each block and may repeat the previous kind only with every = 1. With `loot.l7.mode=off` there is no L7 in endless either.
5. "Entering endless" for the enchantment cap = from stage 24's settlement on; the C114 of stage 24's own settlement still uses the
   main-line cap (the player has not chosen endless yet at that moment).
6. Endless stages are copies of stages 22 / 23 / 24 (rewards 5 / 5 or 10 / 5, pressure allowed), i.e. "过关金币与主线相同" read as
   cycle 8's values; shop cycle = 8 for every per-cycle value (enchant chance, catch-up) — the existing `min(8, …)` cap.
7. Targets from the exact B(c), rounded half up (see doubt 1 for the plan table).
8. `set.cards.slotless`, `set.cards`, `set.gold`, `set.rolls`, `set.submits`, `set.handLevel` work for every set; `set.slots.*` only for
   crowd (brief table). `set.handLevel` may name a colour.
9. The bot's main line in an endless run is the no-endless main line (horizon 24); its horizon in endless is the extended list.
10. The offline measure is computed inside `run` after each endless run ends (state that entered the stopping stage, no modifier), not
    as a separate command; key `endless.measureHands` added. `powerOverTarget` per endless stage = the StageLog's final power / target.
11. `verify --w0c` is a flag (the W0A verify stream stays as it was); "2–5 enchantments" = 1–4 extra on a card that has one (fewer when
    fewer kinds are allowed: at most 3 on a non-scoring card).
12. Main-line summaries of endless runs use the state at the stage-24 win (see bookkeeping).

## Rule doubts found (nothing decided here)

1. **Plan §6.2 table vs brief 4.2 rounding**: by the brief's formula (exact B(c) × 0.75, two significant digits) D1 group 1 / 2
   pressure = 2.88亿 → **2.9亿** and 28.8亿 → **29亿**; the plan's table says 2.8亿 and 28亿 (it seems to take 0.75 × the *rounded*
   3.8亿 = 2.85亿 and round half down / to even). E01 uses the brief's reading. The two readings differ only at a 5 in the third digit.
2. **B31 天堑 (target ×2.5) in the endless pool** on top of g = 8: a B31 group's boss is ×20 the previous boss; with the round of 11 it
   comes once every 11 groups, but which group gets it is luck. Same for B33 (−2 submissions) and B34 (best hand only).
3. **O09 in front of an endless group** needs the group's modifier before the group is entered — the plan's "进入每一组时才抽" and "贿赂
   首领照常有效" conflict unless the draw happens at the boss before (difference 1).
4. **Enchant cap 5 = all five kinds**: with five kinds and "no kind twice", the cap only binds when it is set below 5; a non-scoring
   card can never exceed 3 (slotless, submit1, roll1). The plan's "5 个不同附魔" is therefore "every kind", not a choice.
5. **Stage-24 settlement**: C112 / C114 / C116 now act at stage 24 in endless runs, but in the real game the player chooses endless
   *after* the settlement (plan 6.1.1) — the settlement would have to know whether the player will continue. W0C makes it depend on
   `endless.on` (the bot always continues).
6. **Main-line win counted before endless**: an endless run is a win however early it stops; "止步第 N 关" is in addition (plan 6.1.8),
   consistent — noted because the endless stop never counts as a failure in any main-line number here.

## Acceptance (bin3, 2026-12-12; my runs ≤ 4 threads while the coordinator's queues ran)

Script `src/accept_w0c.ps1` (parts `c125`, `c4`, `c3`); checks `src/c1cmp.py`, `src/c34check.py`, `src/c4main.py`. Outputs
`results/c_C*`, console summaries `results/c_accept_*.out.txt`.

**C1 — switches off = W0A run by run: PASSED.** `c_C1_w0a_D3` (bin1, `notes/w0a.params.txt`) vs `c_C1_w0c_D3` (bin3,
`notes/w0.params.txt` with the W0C keys at their defaults), W0=1, D3, seeds 5000–5007, 4 threads (459 s): `c1cmp.py` → `8 runs, 0
differing` (won / reached / failStage / fail, every stage's score, purchases, loot, gifts, gold, risk, target and entering build,
merges, L7, loot plan, final build, levels, copies; no `setCards` / `endless` field). 5 wins (5000, 5001, 5003, 5004, 5007), deaths at 9,
13, 19 — the W0A A4 seeds. Extra: **endless on does not change the main line** — `c4main.py` on D1 seeds 5000–5007, endless off
(`c_C3_std_D1_0/1`) vs on (`c_C4_endless_D1_0/1/2`): `8 runs, 0 differing` (final builds equal too).

**C2 — w0check: PASSED** (`c_C2_w0check.log`, exit 0): `101 checks, 0 failed` — the W0A 68 plus S01 (11: six sets, ladder b,
elite slotless, std + cards + gold, blue + handLevel, crowd slot limits), S02 (5: C157 ×3 with elite's 4 dice, C103 ×3, C157 ×2 with
5 dice, Core = fast twice), E01 (5: D1 groups 1–3 = 150 000 000 / 290 000 000 / 380 000 000, 1.5 / 2.9 / 3.8 ×10⁹, 19 / 36 / 48 ×10⁹;
pressure ×1.5 = 435 000 000 / 4 350 000 000 / 54 000 000 000; all tiers × 30 groups even, rising, exact), E02 (4: pool of 11, 8 cycles
at creation, groups 1–11 and 12–22 each the whole pool, an L7 in every block of 3), E03 (4: main line 0 added and the table illegal;
endless cap 5: C46 gets all 5 kinds, C05 slotless + submit1 + roll1 only, 6 steps then illegal; cap 3: 4 steps; one plain card in the
main line: 1), E04 (4: base +15 once, additive 2.00 + 1.50 once, submissions 4 / rolls 4 / 0 slots, Core = fast).

**C3 — six sets, 8 runs each at D1: PASSED.** Two processes of 4 seeds per set (5000–5003, 5004–5007), `c34check.py c3`: 0 errors,
the set's dice count, slots and start card at stage 1 in every run. Wins (smoke only, no conclusion): std 6/8, red 5/8, blue 7/8,
ladder 6/8, elite 6/8, crowd 3/8; no run failed before stage 8; start card held at the end of the main line: C83 2 of 8 runs
(50 % / 0 %), C103 6 of 8. Times 32–417 s per process.

**C4 — endless smoke, 16 runs at D1: PASSED, with `endless.maxGroups=6`** (to keep processes short; it also exercised the cap).
Seeds 5000–5015 in seven processes (`c_C4_endless_D1_0` … `_6`), `c34check.py c4` on each: 0 errors; 11 main-line wins, every one
went on to a stop or the cap; fields complete, no negative / non-finite number, targets rising. Groups cleared: 2, 1, 4, 0, 0, 1, 1, 6
(capped), 1, 1, 2 (stop stages 7, 5, 13, 3, 2, 4, 5, cap, 4, 5, 9). Process `_0` (4 seeds) took 988 s — **over the 10-minute limit**
beside the queues; the other six (2 seeds each) took 70–654 s (`_4` holds the capped run). A first attempt (8 endless seeds per
process at the default cap of 30) passed 17 minutes and was stopped, its partial files deleted. In `_0`: enchantments per card at
the stop mean 0.97; power without enchantments / with: median 0.52 (3 states).

**C5 — verify with 2–5 enchantments and set dice: PASSED** (`c_C5_verify`, `verify --n 100000 --w0c`, 29 s): mismatches 0, max
relative error 8.32e-15, C53 891 outcomes 0 mismatches, `coverage: OK`. W0C lines: cards with 3 / 4 / 5 enchantments in 44 936 /
34 509 / 34 441 snapshots; triggered card with 3+ incl. base10 and mult2 35 036; dice of each set 4 682–4 874 (ladder b 4 716);
set-specific face submitted 14 465.

Not achieved / open: nothing of C1–C5 failed. The 10-minute limit was exceeded by one smoke process (988 s) and by the stopped
first C4 attempt; the long runs T5 / T7 / T8 were not run (coordinator).

## Commands for the long runs (coordinator)

From `artifacts\cache\v116\sim116w0\src`, build `bin3` (the default of `run.ps1`). One process per build folder at a time (lock
`run.bin3.lock`); for parallel queues copy `bin3` to another folder (as `runq/binA`) and pass `-Bin`. Parameters: the commands below
use `..\notes\w0.params.txt` (W0 defaults, `shop.ownedWeightLoot=1`); to match the queue's T3 / T4 / W0 runs add
`-ParamsFile ..\runq\w0.params.txt` (it has `shop.ownedWeightLoot=0`; absent W0C keys take their defaults).

```powershell
# T5: six sets x D1 / D3, 300 seeds each (12 runs)
foreach ($s in 'std','red','blue','ladder','elite','crowd') { foreach ($d in 'D1','D3') {
  .\run.ps1 -Mode run -Tag ("T5_" + $s + "_" + $d) -Set $s -First 5000 -Seeds 300 -Threads 8 -Difficulty $d } }
# T5 compensation variants (examples; any knob combines with any set)
.\run.ps1 -Mode run -Tag T5_blue_L1_D3        -Set blue   -Ovr "set.blue.level=1"         -First 5000 -Seeds 300 -Threads 8 -Difficulty D3
.\run.ps1 -Mode run -Tag T5_red_124_D3        -Set red    -Ovr "set.red.pips=1,2,4"       -First 5000 -Seeds 300 -Threads 8 -Difficulty D3
.\run.ps1 -Mode run -Tag T5_elite_slotless_D3 -Set elite  -Ovr "set.cards.slotless=1"     -First 5000 -Seeds 300 -Threads 8 -Difficulty D3
.\run.ps1 -Mode run -Tag T5_elite_nocard_D3   -Set elite  -Ovr "set.cards=;set.submits=1" -First 5000 -Seeds 300 -Threads 8 -Difficulty D3
.\run.ps1 -Mode run -Tag T5_ladder_C29_D3     -Set ladder -Ovr "set.cards=C83,C29"        -First 5000 -Seeds 300 -Threads 8 -Difficulty D3
.\run.ps1 -Mode run -Tag T5_ladderb_D3        -Set ladder -Ovr "set.ladder.variant=b"     -First 5000 -Seeds 300 -Threads 8 -Difficulty D3
.\run.ps1 -Mode run -Tag T5_crowd_5slots_D3   -Set crowd  -Ovr "set.slots.initial=5"      -First 5000 -Seeds 300 -Threads 8 -Difficulty D3
# T7 / T8: endless at D1 and D3 (main line identical to the same seeds without endless; only the main-line wins go on)
.\run.ps1 -Mode run -Tag T7_endless_D1 -Ovr "endless.on=1" -First 5000 -Seeds 300 -Threads 8 -Difficulty D1
.\run.ps1 -Mode run -Tag T7_endless_D3 -Ovr "endless.on=1" -First 5000 -Seeds 300 -Threads 8 -Difficulty D3
# T7 curve variants, e.g.
.\run.ps1 -Mode run -Tag T7_g6q120_D3  -Ovr "endless.on=1;endless.g=6;endless.q=1.20"  -First 5000 -Seeds 300 -Threads 8 -Difficulty D3
.\run.ps1 -Mode run -Tag T7_g10q130_D3 -Ovr "endless.on=1;endless.g=10;endless.q=1.30" -First 5000 -Seeds 300 -Threads 8 -Difficulty D3
```

Notes: 300 seeds give only the main-line wins of those seeds as endless samples (plan T7 asks 300 won runs: use about 300 / win rate
seeds, or `-Extra "--seedfile <file>"` with the won seeds of an earlier run made with the same parameter file — the main line of an
endless run is the main line of the run without endless). Endless runs are long: in the smoke an endless run at D1 took several
times a main-line run (one process of 8 endless seeds at 4 threads, beside the 16-thread queues, was still running after 17 minutes).
The summary prints `W0C endless: ...` lines; everything is in `summary.endless` and `logs[].endless`.

---

# W0D — cap on C158 回旋镖's repeated scorings (brief `docs/specs/v116/briefs/W0D_BOOMERANG_CAP.md`)

Done 2026-12-12 by a sub-agent on top of the W0C copy. `src_w0c/` = `src/` as W0C left it (copied before any change);
`notes/w0d.diff` = the diff `src_w0c/` → `src/` (`python src/mkdiff_w0d.py`). Build: **`bin5/`** (BalanceSim.dll SHA-256
`1B7D2FC8F80271E961090A11D5B7020977ADC961E00A4A7AFA896D22CBFC58ED`; the old W0C development `bin5` no longer existed). `bin1`–`bin4`,
`runq/` and other agents' results were not touched. All W0D outputs are `results/d_*` and `results/d_c158stats.jsonl`.

**Switch.** `c158.maxRepeats` (default 0 = no cap = today's rule; absent from the params file = 0, so `notes/w0.params.txt` and
`runq/w0.params.txt` work unchanged with `bin5`; do not add the key to a file that `bin3` or older builds read — they reject it).
With a cap > 0 every C158 source (one-star, star 2, a mimic's copy) multiplies by echo^min(repeated, cap). `run.ps1`'s default `-Bin`
is still `..\bin3`: pass `-Bin ..\bin5` for anything that uses the cap or `--c158stats`.

| file | change |
| --- | --- |
| `Core/Rules/W0.cs` | key `c158.maxRepeats`, `W0.C158MaxRepeats`, `W0.C158Exponent(repeated)` |
| `Core/Rules/ScoreCalculator.cs` | `Evaluate`, C158 factor: exponent `W0.C158Exponent(repeatedScores)` (the score explanation never printed the count) |
| `Fast.cs` | `Build.Score`: C158 exponent capped; `Build.lastRepeated` (count of the last Score, output only); `Cheap.keptRepeated` (count of the kept / played submission, set in `Keep` and at the end of `FinalEval`) |
| `Runner.cs` | `W0RepeatedOut` (per simulated hand of `Power`, output only) |
| `Program.cs` | `verify`: W0D coverage lines (only with a cap > 0; any 0 is a gap) |
| `W0Check.cs` | `W0DCases`: R01, R02 |
| `W0Diamond.cs` | `diamond --c158stats` (`C158Stats`) |
| `src/c158sum.py`, `src/mkdiff_w0d.py` | summary of the stats file; the diff |

**`diamond --c158stats`** (`--states <dir> --out <x.jsonl> --hands N`): no per-card lines; per state, the build as it is, the
same simulated hands and seed as `diamond`'s power (`0xD1A40000 + seed`, last stage, boss ctx without modifier); per hand the
repeated-scoring count of the submission played (0 if nothing submitted). One line per state: `seed, difficulty, hasC158,
c158Stars, mimics, hands, mean, median, p90, p99, max, ge{8,12,16,20,24}` (shares of hands), `hist`, `stageMean`, `c158MaxRepeats`,
`build`. States without C158 get the same line with `hasC158=false`. Quantiles as in `--pairs` (sorted, a[n/2], a[n×0.9], a[n×0.99]).

## Acceptance (bin5, ≤ 4 threads)

- **D1 — cap 0 = bin3 run by run: PASSED.** `d_D1_bin5_D3` (bin5, `notes/w0.params.txt`, W0=1, D3, seeds 5000–5007, 4 threads, 465 s)
  vs W0C's `c_C1_w0c_D3` (bin3, same params file, unchanged since, bin3 hash unchanged `85EC20EF…`): `python src/c1cmp.py
  results/c_C1_w0c_D3.json results/d_D1_bin5_D3.json` → `8 runs, 0 differing` (wins 5000, 5001, 5003, 5004, 5007; deaths 13, 9, 19).
- **D2 — w0check: PASSED** (`d_D2_w0check`, exit 0): `111 checks, 0 failed` = W0C's 101 + R01 / R02 (5 checks each: 5 repeated
  scorings; C158 factor 614656/390625 = 1.12⁴ with cap 4, 17210368/9765625 = 1.12⁵ with cap 0; score ratio with / without C158
  1.57351936 / 1.7623416832; Core = fast twice). Build: one-star C158 + C65 + C64 on pips 5,2,3,6,1.
- **D3 — verify with cap 8: PASSED** (`d_D3_verify_cap8`, `verify --n 100000 --w0c`, `-Ovr "c158.maxRepeats=8"`, 31 s): mismatches 0,
  max relative error 3.37e-15, C53 891 outcomes 0 mismatches, `coverage: OK`. W0D lines: C158 multiplied with repeated > 8 in **185**
  snapshots (42 with a star-2 C158 source triggered, 12 with a mimic copying C158); with 1..8: 1146.
- **D4 — `--c158stats` on `results/states_D3`: PASSED** (`d_D4_c158stats`, `--hands 300`, default params, 38 s): 167 lines, 0 errors →
  `results/d_c158stats.jsonl`; summary `results/d_c158stats_summary.txt` (`python src/c158sum.py results/d_c158stats.jsonl`).
  15 states hold C158 (all one-star); per-hand repeated count across them: median of per-state medians 10 (min 3, p10 4, p90 23,
  max 28); per-state p90 and max the same figures (min 3, median 10, p90 23, max 28) — within one state the count barely varies
  (it follows the retrigger cards held). Per state median / max: 5008 11/11, 5010 9/9, 5026 5/5, 5159 11/11, 5184 28/28, 5223 15/15,
  5232 4/4, 5350 23/23, 5361 10/10, 5395 9/10, 5428 14/14, 5435 3/3, 5483 13/15, 5490 4/4, 5495 8/8. Hands ≥ 8 in 11 of 15 states,
  ≥ 12 in 5, ≥ 16 / 20 in 2, ≥ 24 in 1. The 152 states without C158: per-state median 0 / 2 / 8 / 20 (p10 / median / p90 / max),
  max per state up to 28; ≥ 8 in 21 states, ≥ 12 in 9, ≥ 16 in 5, ≥ 24 in 1.

Commands to re-run T10 with a cap (from `src`, `bin5`; same states and pairs as the T10 line above):

```powershell
.\run.ps1 -Mode diamond -Tag T10_cap8 -Bin ..\bin5 -Hands 500 -Ovr "c158.maxRepeats=8" -Extra "--states ..\results\states_D3 --out ..\results\T10_cap8.jsonl --pairs C158,C68;C158,C64;C158,C65;C158,C147;C158,C69;C160,C68;C160,C64"
.\run.ps1 -Mode diamond -Tag c158stats -Bin ..\bin5 -Hands 300 -Extra "--states ..\results\states_D3 --out ..\results\c158stats.jsonl --c158stats"
```


---

# W0E — endless boss-modifier pool switches

Done 2026-12-12 by a sub-agent on top of the W0D source. `src_w0d/` = `src/` as W0D left it (copied before any change);
`notes/w0e.diff` = the diff `src_w0d/` -> `src/` (`python src/mkdiff_w0e.py`). Build: **`bin6/`** (BalanceSim.dll SHA-256
`960BB4B33F57F2950340D731A3DE03E4DF99312B029CCA66996B750F6E0A6C8C`). `bin1`-`bin5`, `runq/` and other agents' results untouched;
all W0E outputs are `results/e_*`.

| key | default | meaning |
| --- | --- | --- |
| `endless.pool` | `final` | `final` = today's pool (tier 4 + B19 + B29 = 11); `all` = every modifier the main line can draw (minCycle within the 8 main cycles: with today's config all **31**: tier 1 x8, tier 2 x12, tier 3 x2, tier 4 x9); `none` = endless bosses carry no modifier (no stage-stream ticket drawn for it; O09 illegal in front of an endless group) |
| `endless.pool.exclude` | empty | comma list of modifier ids removed from the pool in use (unknown id or an emptied pool stops the run) |

Same rules as before for any pool: ordinal pool, drawn without repeats within a round of N = pool size groups, then a new round;
O09 rerolls from the round's remaining deck. **Do not put the keys into a params file read by bin5 or older** (they reject
unknown keys): pass them with `-Ovr` / `W0_OVR`; absent = default. `run.ps1` still defaults to `-Bin ..\bin3`: pass `-Bin ..\bin6`.
`summary.endless` gains `stopsByModifier` (per id of the pool in use plus any met; `none` = a boss without modifier: `faced` =
endless boss stages that carried it, `stopped` = runs that ended on such a stage) and `pool` (mode, exclude, ids); `stopKinds`
unchanged. The console prints a `W0E endless pool ...; stopsByModifier (faced/stopped): ...` line.
Changed: `W0.cs` (keys, `EndlessPool`, checks), `GameSession.W0C.cs` (empty pool -> no modifier; reroll pool), `GameSession.Validation.cs`
(empty modifier legal when the pool is empty), `Program.cs` (summary), `W0Check.cs` (E05; refuses to run unless pool=final, no exclude).

## Acceptance (bin6, <= 4 threads)

- **(a) defaults = bin5: PASSED.** D3 seeds 5000-5007, 4 threads (558 s): `c1cmp.py results/d_D1_bin5_D3.json results/e_A_bin6_D3.json`
  -> `8 runs, 0 differing`; `src/e_runcmp.py` (whole log entries, timing fields only ignored) -> 0 differing. Endless smoke D1,
  `endless.on=1;endless.maxGroups=6`, seeds `results/e_seeds6.txt` (5004-5007, 5012, 5013), bin5 and bin6 at 2 threads each (444 / 447 s):
  `e_runcmp.py results/e_B_bin5_end.json results/e_B_bin6_end.json` -> `6 runs, 0 differing`; `summary.endless` equal key by key
  (bin6 only adds `stopsByModifier`, `pool`).
- **(b) w0check: PASSED** (`e_w0check`, exit 0): `116 checks, 0 failed` = W0D's 111 + E05 (5): all minus B31 = 30 ids, tiers 1-4, no
  B31; first 30 endless bosses pairwise different and the next 30 the whole pool again; a state holding those plans is valid; none:
  12 endless bosses without a modifier, loot still drawn; such a state is valid.
- **(c) `endless.pool=all` smoke: PASSED** (`e_C_all_end`, same seeds, maxGroups 6, 4 threads, 273 s, errors 0): main line identical
  to the default run (`e_runcmp.py` differs only inside `endless`). Main-line wins 5004 / 5005 / 5007 / 5012: groups cleared
  default 0 / 0 / 1 / 1 (stops: boss B32, pressure, normal, normal) -> all 0 / 0 / 1 / 2 (boss B31, pressure, pressure, normal);
  faced B02, B12, B21, B31; `stopsByModifier` non-zero: B02 1/0, B12 1/0, B21 1/0, B31 1/1. Smoke only, no conclusion.
  Two earlier attempts were stopped at 8 min and deleted: a launcher quoting mistake (Start-Process) dropped `--seedfile`, so they
  played 8 seeds, not 6.

```powershell
.\run.ps1 -Mode run -Tag T7_poolall_D3 -Bin ..\bin6 -Ovr "endless.on=1;endless.pool=all;endless.pool.exclude=B31" -First 5000 -Seeds 300 -Threads 8 -Difficulty D3
.\run.ps1 -Mode run -Tag T7_poolnone_D3 -Bin ..\bin6 -Ovr "endless.on=1;endless.pool=none" -First 5000 -Seeds 300 -Threads 8 -Difficulty D3
```
