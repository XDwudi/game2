# V1.1.6 W1 - independent review of the rules specification (first draft)

Read-only review, 2026-12-12/13. Reviewer did not take part in drafting. Nothing was modified, Unity was not run, no
simulation was run. Two read-only scripts compared `diamond_params.json` with `P0Config.json`, and
`python tools/v116_diamond.py --check` was run once (result: "up to date").

## 0 Verdicts

| Question | Verdict |
| --- | --- |
| (1) Specification conformance (spec against DEV_PLAN 2.1-2.5, W0_TRIAL 0, DIAMOND_TABLE, config, code) | **HAS DEFECTS** |
| (2) Document quality (consistency, precision, testability) | **HAS DEFECTS** |

Findings: **2 BLOCKER, 6 MAJOR, 14 MINOR**. The CP0 numbers themselves (P1-P13, the four readings) are carried over
correctly and the 153-card parameter table is numerically clean. The defects are two normative statements that are wrong or
unsafe against today's rules, two places where the hard rule D12 does not hold as the spec defines it, one acceptance
criterion that cannot be met as written, and unpinned random draws.

### Versions reviewed

The documents were being edited while this review ran. The findings refer to these versions (SHA-256, first 16 hex):

| File | Hash | Note |
| --- | --- | --- |
| `docs/specs/v116/RULES_DELTA.md` | F9B130EA65718265 | unchanged during the review |
| `docs/specs/v116/DIAMOND_PARAMS.md` / `diamond_params.json` | 1CEAF51780833F7C / 9C5244F296B0D8A7 | unchanged |
| `docs/specs/v116/DEV_PLAN.md` | 78938B6A21E81B80 | section 4.7 (留白) was added mid-review; an earlier copy had a dangling "§4.7" |
| `docs/specs/v116/DIAMOND_TABLE.md` | 0D72BB2F49E20A0C | rows C151, C21, C22 and the header were changed mid-review (see section B) |
| `docs/specs/v116/W0_TRIAL.md` | 8E9C46CEDF54ED74 | section 12 (留白 tests) was added mid-review |
| `docs/specs/v116/TEST_CHANGES.md` | 51CB1ACB434A460A | appeared mid-review; read once |
| `artifacts/cache/v116/w1/STACKING_AUDIT.md` | D18FA617AE4A49AB | |
| `P0Config.json` | 3F9DF7C1...BBE3650 | p1.1.5, as the spec names |
| Code | SC 02EFEE9D84A6B15B, SE 708B3124FB42E640, CR 74BF441DEAC3BBCC, GS 22D79F46345F5000, GSS 1D215D137BD4E756, GSH 0EFE721E6FE24796 | same hashes as STACKING_AUDIT section 0 |

Short names: SC = `Rules/ScoreCalculator.cs`, SE = `Rules/ScoreExplanation.cs`, CR = `Rules/ControllerRules.cs`,
GS = `Session/GameSession.cs`, GSS = `Session/GameSession.Submission.cs`, GSH = `Session/GameSession.Shop.cs`,
GSV = `Session/GameSession.Validation.cs`, all under `DicePrototype/Assets/Game/Core/`. "Spec" = RULES_DELTA.md.

## 1 Findings (by severity)

Suggested fixes are proposals; none was applied.

### BLOCKER

**F-01 Spec 11-b and 2.4-d switch off "不占栏位" under silence; today it is exempt.**
- Where: spec 11-b "提交附魔、投掷附魔、不占栏位按卡算。沉默时都不算。"; spec 2.4-d "沉默时它的附魔都不计".
- Wrong because: the current rule keeps the slotless enchantment under EnchantSilence. Config B06 `shortText`:
  "卡牌的附魔本关失效（不占栏位除外）。"; `docs/specs/v112/RULES_DELTA.md:95` (B37): "卡牌附魔全部失效（不占栏位除外）";
  code: `OrdinaryUsed` (CR:216-220) never reads the modifier, silence is only read for roll1 / submit1 (CR:150, CR:158) and
  base10 / mult2 (SC:293, SC:332).
- Effect: the independent reference (spec 14-a: it does not read C#) would stop slotless under 沉默 / 万籁俱寂. That changes
  the empty-slot count (SC:91) and with it 留白 C151, and it breaks "一星规则零变化" (R01) for every sample with silence,
  a slotless card and 留白. A C# implementer following the text would change today's behaviour.
- Proposal: 11-b "沉默时基础分、加成、提交、投掷四种不算；不占栏位照常（不变）"; same wording in 2.4-d.

**F-02 Diamond 回收大王 C140 "+3 gold per sale" has no carve-out for cards acquired in the open shop: buy-then-sell becomes profitable.**
- Where: DIAMOND_PARAMS C140 (`goldPerSale: 3`, "卖出卡牌时按全价回收（含附魔加价），每卖出一张再 +3 金币"); spec 2.6-a
  does not mention the +3 at all.
- Evidence of the standing rule: `docs/specs/v08/RULES_DELTA.md:18` "任何控制器的卖价都严格低于买入价，买入再卖出必然亏损";
  `docs/specs/v10/RULES_SPEC.md:440` "...在离开这家商店之前按半价回收，所以买进再卖出不会赚钱（含砍价高手）";
  GSH:108-120, comment "v1.1 (user decision D on stacked C98 discounts): a controller bought from the shelf of the open shop
  resells for at most the price actually paid ... so no number of C98 copies makes a buy-then-sell profit."
- What the text gives: a card bought and sold in the same shop sells for min(max(1, floor(list / 2)), paid) + 3. Buy price 2:
  sell 1 + 3 = 4 (+2). Price 3: +1. Price 4: +1. Price 5: 0. With 砍价高手 (-1, diamond -4) every card whose price drops to 1 nets +3. The
  shelf can be refreshed (3, 5, 7 ... gold, 4-6 cards each), so this is a repeatable gold pump, not a one-off.
- Also undefined: whether selling the diamond 回收大王 itself pays the +3 (today the card being sold still counts as a
  source, GSH:871 computes the price before removal), and whether the +3 is part of the displayed "卖价".
- Proposal: "+3 只给不是在当前这家店里取得的卡" (same condition as the full-price rule, GSH:116), or put the +3 inside the
  "at most the price paid" cap; state the self-sale case; add the +3 to 2.6-a. The user confirmed the table row at CP0, so
  the carve-out should be shown to the user as a consequence, not decided silently.

### MAJOR

**F-03 客串明星 C137: the R10 test as defined in 7-e fails whenever the three copies' star pips differ, and no comparison convention or exception is declared.**
- Where: DIAMOND_PARAMS C137 ("钻石只有一个明星点数", three copies "各抽各的明星点数"); spec 7-e lists special conventions for
  二三其德 and the two exceptions, not for C137.
- Evidence: every real C137 draws its own pip at stage start (GS:428-436); each source acts only on dice showing its own pip
  (SC:181, SC:237, SC:318). Hand 2-2-3 with copies on pips 2, 3, 5: three copies give +6 and one retrigger on each die; a
  diamond on pip 5 gives nothing. Coverage of a given pip: 1/6 for the diamond, 1 - (5/6)^3 = 42 % for three copies. The
  expected total is 4/3 of three copies, but 7-e's rule "同一手牌、同样的其余构筑下，一张钻石的得分不低于三张一星" is false in
  most draws. STACKING_AUDIT 1.1(1) already marked this row PARTLY.
- Proposal: either add to 7-e "客串明星：三张的明星点数取与钻石相同" (a comparison convention, to be shown to the user as a
  third D12 caveat next to C45 / C93), or change the diamond (for example one pip drawn, plus the weaker effect on a second
  pip). It is the user's hard rule; the choice is the user's.

**F-04 Merge keeps the state with the highest un-halved reading (3-d); under 成长减半 (2.4-a) the diamond can then read below the three copies.**
- Where: spec 3-d "取三张里一星读数（起始 + 追赶 + 已成长，不计减益）最高的那一张的整份状态", 2.3-b, 2.4-a; plan 4.1 "所以一定高于三张分开的合计".
- Evidence: GrowthHalf halves only `growth`, not `growthCatchup` (CR:82). Catch-up is (cycle - 1) x 50 for additive cards
  (GSH:94-99; `growthCatchupPerCycle.additive` 50), so a card bought in a cycle-8 shop starts at catch-up 350.
  深蓝 C56 (start 100, event 40): A bought in cycle 1 and grown 9 times: catch-up 0, growth 360, reading 460. B and C bought
  in cycle 8: catch-up 350, growth 0, reading 450 each. Merge keeps A. Under 返璞归真 B35 (GrowthHalf, final cycle and in
  the endless pool): three copies = (100 + 180) + 2 x 450 = 1180 (+11.8); diamond = 4 x (100 + 180) = 1120 (+11.2).
  Condition in general: with x and y the halved readings of the kept card and of the other two, the diamond loses when
  3x < 2y; it needs late-bought copies (catch-up-heavy) and an early copy whose growth is close to that catch-up, which is
  what the catch-up is designed to approximate.
- Proposal: merge takes the larger `growthCatchup` and the larger `growth` separately (component-wise maximum; it dominates
  every copy under both readings), or pick by the halved reading and accept a lower normal reading, or declare the case in
  7-e with the user's consent. Add a 2.4 x 3-d golden case either way.

**F-05 Acceptance E07 ("主线流程逐字节不变") cannot be met once L7 is in the loot table; the spec narrows it in 10.1-c without a section-13 entry.**
- Where: spec 4-a/4-b/4-c, 10.1-c "（L7 加入奖励表引起的变化除外）"; plan section 10 E07 "现有 24 关回放的状态散列与改动前相同".
- Evidence: the cycle plan is drawn at run start from the stage stream, ticket range = sum of the candidate weights
  (GS:259-271). With L7 (weight 15) the range changes from cycle 3 on, cycles 1-2 keep it only because L7 is removed there,
  and 4-c may add one more draw. Every existing 24-stage replay therefore diverges at the first affected boss loot. The
  shelf and loot filters also change for a run that holds C74 / C82 / C86 / C149 (spec 5-b, GSH:140).
- Proposal: restate E07 in the plan as a criterion that can be measured (for example: with `lootKinds` L7 weight 0 and the
  25-card unique list the old replays are byte-identical; with the release config the replays are re-recorded and the
  differences are explained by L7 and the unique list only), list it in spec 13 and in TEST_CHANGES. The criterion is the
  plan owner's to change, not the implementer's.

**F-06 Random draws are not pinned: order, candidate order and pool membership are left open in five places.**
1. Spec 4-c "7 个周期排完后 ... 用关卡随机流再抽一次": today the loop draws modifier(c) then loot(c) per cycle and ends with
   modifier(8) (GS:260-271). The text does not say whether the guarantee draw comes before or after the modifier of
   cycle 8, nor the candidate order (ascending cycle?) and the call (`NextIndex(n)`).
2. Spec 10.1-b lists "抽第 24 关的奖励种类 ... 抽无尽第 1 组的计划": inside a plan the order (modifier first, then loot kind,
   as in the main line) is not stated; 10.3-c the same.
3. Spec 10.3-a/b: the pool is "按编号排序" and "不重复", but "等概率" is never said (the main line is uniform,
   CR:176-194). 10.3-c bribe: is the modifier that was bribed away back in the round's unused pool (in the main line the
   exclusion list is "modifiers now in the plan", GSH:647, so a replaced one can come back)? What happens when the round
   has no other unused modifier (30th group)? Does a new round exclude the last modifier of the previous round?
4. Spec 11-d: the card is drawn "按卡牌列顺序编号", but the order of "这张卡还缺的、被允许的附魔" is not given (today's order
   is `enchantRules.rawDrawOrder`), and the stream is not named (today O11 and C114 both use the effect stream,
   GSH:662, GSS:495; L2 the shop stream).
5. DIAMOND_PARAMS C114 "至多 4 张可以附魔的其他卡各获得 1 个附魔": in the main line four different cards follow from the
   rule; in endless a card that just got an enchantment is still a candidate, so "four different cards" and "four
   independent draws" differ.
- Proposal: one short "抽取次序" table per command (BuildCyclePlan, EnterEndless, endless boss settlement, O09, O11 / C114),
  each row: stream, candidate list and its order, range, what is removed afterwards.

**F-07 A14's reason is false, and the endless enchantment draw silently changes the odds.**
- Where: spec 13.1 A14 "主线的附魔权重表里有“无附魔”一项，不适用于“必给一个”"; spec 11-d "等概率抽一种".
- Evidence: O11 and C114 already are "必给一个" draws and already use the weights without "none":
  `DrawControllerEnchantment(s, id, "none", rng, "effect")` (GSH:357) builds the pool from `rawDrawOrder` minus "none" and
  draws by weight (GSH:168-178): 18 / 10 / 4 / 9 / 9 for a scoring card, 50 / 25 / 25 for the others.
- Effect: for a card with no enchantment the endless rule gives 加成 (mult2, the strongest and rarest) 20 % instead of
  8 %, and 不占栏位 20 % instead of 36 %; the same shop service behaves differently one command after "进入无尽".
- Proposal: keep today's weights restricted to the kinds the card still lacks (it also fixes the order question of F-06.4),
  or keep "equal" as a deliberate decision with the true reason and show it to the user.

**F-08 Spec 7-e widens the "card count held fixed" convention beyond what the user confirmed, with no section-13 entry.**
- Where: spec 7-e "三张多出的两张不计入控制欲、草根逆袭、留白、聚宝盆、水涨船高的读数，附魔按合成后的钻石卡算"; plan P12 and R10
  name only 控制欲、草根逆袭、留白.
- Why it matters: this is the comparison base of the user's hard rule D12. 聚宝盆 C99 (+1 per held card, GSS:397-402),
  水涨船高 C161 (counts other growing instances, SC:398-402) and "three copies carry three enchantments" (SC:293, SC:332)
  are real cases where three copies read higher; STACKING_AUDIT 1.3 found them. Folding them into P12 is reasonable, but it
  is an extension of a user-confirmed exception list and section 13 must say so (spec line 3: "与方案不一致时 ... 在 §13 写明").
- Proposal: add an A18 row to 13.1 and carry the three additions into plan P12 / R10 after the user has seen them.

### MINOR

**F-09 Diamond plus one-star copies of the same card (legal after a merge, 3-h) is undefined where the parameter is not per source.**
杂货郎 C111 / 铁匠铺 C113: one gift group, `giftChoices` read once, picks = min(candidates, giftPicks x sources)
(GSH:229-236); with a diamond and a one-star copy the number of candidates (3 or 4) and of picks is not stated. 红运当头 C25:
two diamonds - is the red-group bonus 1 or 2 (7-d says "+ 钻石红运当头的 1")? 7-d settles C146, C154, C36 / C37, C131 and
C136; add these two.

**F-10 Spec 11-e contradicts 10.1-a.** 11-e: "第 24 关结算时的点化按主线规则". Under main-line rules there is no 点化 at
stage 24 at all (GSS:493 `bossStage && !lastStage`; config C114 details "第 24 关通关直接结束，没有这次附魔"), which is what
10.1-a says. Proposal: "第 24 关结算没有点化（10.1-a）".

**F-11 A3 misstates the size of its own deviation.** A3: "两者只在取整上差 1 个最小单位". Plan order gives
4(s + c) + floor(4g / 2) = 4(s + c) + 2g; spec order gives 4(s + c) + 4 floor(g / 2). They differ by 2 units when g is odd
(events of 15, 25 and 5 make odd growth possible). Harmless, but the deviation table should be exact.

**F-12 The general U rule of 2.2-b does not reproduce two table values, and rounds in opposite directions.**
Recomputed: 控制欲 105 -> 106.5, table 107 (rounded up, CP0 reading 1); 回旋镖 112 -> 115.6, table 115 (rounded down, CP0 P5
"×1.15"). 错乱乘积 C53 does not come from the rule at all. All three values are the confirmed ones; 2.2-b should name the
three as fixed by CP0 rather than by the formula. DIAMOND_PARAMS C151 says "取整到配置精度" although 225 and 165 are exact.

**F-13 The "ties on the shared item" list of 7-e is incomplete**, so the "持平 and 更强" sample coverage it orders is too.
Also tie on the shared item: 增加提交 C21 and 大量提交 C22 on capacity in the normal case (5 + 3 and 5 + 4 both clamp to 8;
5 + 6 and 5 + 8 too), 大数致胜 C34 / 小数出奇 C35 on probability for any die whose non-target faces hold 75 % or less (PC:42-52
per STACKING_AUDIT), 牌型提升 C43 at the level cap, 无心插柳 C115 on a small dice set, 点化 C114 with few cards without an
enchantment.

**F-14 Small D12 corners that are neither fixed nor declared.**
(a) Sale value: a duplicate enchantment refunds floor(premium / 2) (3-e), the copy it sat on would have sold for
floor((base + premium) / 2): three 深蓝 (5) each with 投掷 (3) sell for 3 x 4 = 12; diamond floor(18 / 2) = 9 plus refunds
2 = 11; with 回收大王 24 against 20. (b) 无心插柳 C115 with one permanent die: three copies make 9 upgrades on 6 faces
(distinct per source only, GSS:456-465), the diamond 6. (c) 点化 C114: three copies can enchant each other (only the emitter
is excluded, GSS:495), the diamond cannot enchant itself. (d) 缴械 B25 (one card disabled per hand): a diamond loses
everything in the hand that draws it, three copies lose a third. (d) is inherent in "one card" and may not be what D12
means; it is listed so the user is not surprised.

**F-15 Merge bookkeeping that the text does not cover.** The "acquired in this shop" set and the paid price
(`acquiredControllerIds`, `paidControllerPrices`, GSH:606-608, GSH:116-119) of the surviving card after a merge; the
moment the L7 candidates are fixed (cards can be sold before loot is claimed: `Sell` has no `RequireLootResolved`,
GSH:860-872) and what happens when the chosen card is gone.

**F-16 Debug runs and the invariant 3-i.** 3-b: debug placement goes through the same function and merges; 3-i: "任何命令
结束时" at most two one-star copies; 5-b and 5-e and GSV:51 (`s.isDebug ||`) exempt debug runs for unique cards;
TEST_CHANGES section 1 moves "持有三张以上同名一星卡的用例" "到调试工作区或改写". If debug also merges, those cases cannot
live there. State whether 3-i binds debug runs.

**F-17 10.4-b "无尽最远关（打过的无尽关数）" has two readings** (N, the stage reached, or N - 1, the stages cleared); 10.4-a
shows N to the player. One of them must be the stored record.

**F-18 Things S03 and S01 need that the spec does not give.** 9.3-c describes the record file in prose only (no field
names, no version field, no rule for unknown set ids), so "18 种损坏各有用例" cannot be written from the text. 人海: with a
slot cap of 6 the purchase limit of 扩充栏位 O08 ("最多2次", legality `controllerSlots < maxOrdinaryControllerSlots`,
GSH:448) becomes per set; say so. Starting dice ids and their order are "as today" only by implication.

**F-19 Plan statements changed or dropped without a section-13 entry.** Plan 4.6 save check "钻石卡的来源合法" is absent
from 12-c. Plan 5.1 "`initialDiceCount` 与单一的 `diceDefinition` 改由“标准骰组”提供" against 12-b "保留". 4-c adds "相邻周期都
不是 L7" to the plan's "随机一个周期" (needed, because of the no-repeat rule). Plan 5.1 lets a set decide items and gold;
9.1-b does not.

**F-20 Facts an implementer needs and section 12 does not mention.** The 成长基金 step is the literal 3 in GSS:377, not the
parameter the table scales (the parameter is pinned by ConfigValidation per STACKING_AUDIT section 2); 锦上添红's bonus is
the literal 1 in SC:83; `freeUnlocksPerHand` is pinned to 1 (ConfigValidation:203) and not read (one flag, GS:587).
2.5-e needs the drawn position, but `RandomMultiplierChoice` stores `units2` and Validate accepts any value of the table
(SC:588), so position 0 and 1 of the diamond table cannot be told apart: the frozen choice has to become a position.

**F-21 X-class rule texts that two implementers can read differently.** 红色扩散 C15 diamond "左边或右边有一颗红骰的蓝骰":
are the first and last die included (one-star scans interior dice only, SC:73), and "冻结的颜色" is the effective colour
(after 首当其冲 and the wave items, SC:46-48) or the printed one? 灌铅 C124 "权重已是 5": `baseWeight` of the face-up face.
简单顺子 C29 "有顺子时加成 +3": the same test as 顺水推舟 (`hasStraight`, SC:61)? 场外红人 C73 additive under 褪红 / 色盲.

**F-22 Rules without an acceptance criterion, and one clause that asserts something untested.** No criterion covers:
the L7 schedule (4-b, 4-c: not before cycle 3, at most 2, guarantee), endless loot and the L7 segment guarantee (10.3-d,
10.3-e), the bribe in endless (10.3-c), the unlock rules 9.3-a/b other than through the panel (S02 is PlayMode only), sale
prices 2.6 (TEST_CHANGES maps them to R02), the reminder data of section 8 (only U04, PlayMode). Spec 14-b says "现有 2,582
条样例" (count not verified here).

## A Conformance to decisions - verdict: **OK for the numbers, DEFECT on D12 and on unflagged deviations** (F-03, F-04, F-05, F-08, F-19)

Checked: 13 P items, 4 readings, 20 D items, 15 Q items, 6 N items, 7 R (understanding) items.

| Item | Where in the spec | Result |
| --- | --- | --- |
| P1 x4 values and retriggers | 2.2-b A / B; DIAMOND_PARAMS A (69) and B (15) | OK, every scaled value recomputed (section B) |
| P2 unique x1.5 / per step x1.3 | 2.2-b U; 2.3-d; DIAMOND_PARAMS U (29) | OK (F-12 on the wording) |
| P3 no shelf help | 4-e | OK |
| P4 L7 guaranteed once, at most 2 | 4-a, 4-b, 4-c | OK (F-06.1 on the draw) |
| P5 回旋镖 cap 20, x1.12 / x1.15 | 6.1; DIAMOND_PARAMS C158 | OK; 1.12^20 = 9.646, 1.15^20 = 16.367 recomputed |
| P6 飘忽不定 / 始终如一 not unique, x9 | 5-d; 7-e; DIAMOND_PARAMS C45, C93 | OK |
| P7 four cards join the unique list, 29 | 5-a | OK; list = config 25 + C74, C82, C86, C149 |
| P8 starting sets | 9.2 | OK: 赤红 1 / 2 / 4, 深蓝 level 2, 阶梯 + 顺水推舟, 精兵 no card +1 roll, 人海 5 slots max 6 |
| P9 endless curve and pool | 10.2-b (g 2, q 1.1), 10.3-a (all but B31) | OK; examples of 10.2-e recomputed (232 -> 230, 92.8 -> 93, 174 -> 170; 510.4, 204.2, 382.8; 1235.2, 494.1, 926.4 million) |
| P10 main-line curve | 13.3 (calibration) | not a rule; nothing to check |
| P11 锦上添红 +2, 回心转意 2 | 7-d; DIAMOND_PARAMS C146, C154 | OK |
| P12 card count held fixed | 7-e | carried, and widened without notice (F-08) |
| P13 留白 | 6.2 (+1.5 / x1.5; diamond +2.25 / x1.65) | OK, equals plan 4.7 |
| Reading 1 (控制欲 x1.07, 留白) | DIAMOND_PARAMS C47, C151 | OK |
| Reading 2 (pool without 天堑) | 10.3-a | OK (31 - 1 = 30 in the config) |
| Reading 3 (stage 24 settles by main-line rules) | 10.1-a | OK (F-10: 11-e words it wrongly) |
| Reading 4 (5 kinds; non-scoring cards 3) | 11-d | OK (25 ids in `nonSubmitControllerIds`) |
| D1, D2 | 10.1, 10.2 | OK |
| D3 | 11-d | OK |
| D4 | 9 | OK |
| D5, D11, R2 | 3-a to 3-j | OK |
| D6 | 4 | OK |
| D7, D13 | 5; U class | OK |
| D12 | 7-e, 3-d, 2.4 | DEFECT: F-03, F-04; smaller corners F-14 |
| D14, N5 | 8 (data only; interface in W7) | OK |
| D15, Q6 | 4-e | OK |
| D18 | 5-d | OK |
| D19, D20 | whole spec; 6.2 | OK |
| D8, D9, D10, D16, D17 | not rules | n/a |
| Q4 | 2.5-a to 2.5-e | OK (A4 flagged in 13.1) |
| Q5 | 4-b, 4-c | OK |
| Q7, Q8, Q9 | 9.2, 9.3 | OK |
| Q10 | 10.3-a, 10.3-b | OK |
| Q13 | 2.2-d | OK |
| Q1, Q2, Q3 | 3, 2.2, 5 | OK |
| Q11, Q12, Q14, Q15 | calibration / interface / scope | n/a in this spec |
| N3 enchantments on merge | 3-e | OK; refunds 2 / 1 / 2 / 2 / 1 match premiums 5 / 2 / 5 / 4 / 3 and divisor 2 |
| N6 full slots | 3-f | OK |
| N1, N2, N4 | = P6, P1, P3 | OK |
| R1, R3, R4, R5, R6 | 2.1, 5-a, 3 / 4, 11-c / 11-d, 10.1-a | OK |

Deviations the spec does flag (13.1 A1-A17, 13.2, 2.2-b'): read and found consistent with the rules they point to, except
A3 (F-11) and A14 (F-07).

## B Per-card table - verdict: **OK** (two notes: F-12, F-20)

What was checked, for all 153 cards, by script and by reading:

1. One-star values: 127 `oneStar` entries in `diamond_params.json` against `P0Config.json`: **0 mismatches** (C151 and
   C158 carry this version's one-star change and were checked against 6.1 / 6.2). Every `set` parameter exists in the
   config for that card; no `new` parameter collides with an existing one on the same card (0 issues). The generator's
   `--check` reports the two files up to date; every `set` line of the Markdown equals the JSON (0 missing).
2. A / B rule: every numeric `set` value of the 69 + 15 cards is exactly 4 x the one-star value (0 violations); the 30
   "成长 ×4" cards are exactly the code's growth sets minus the four unique multipliers (CR:57-73: 8 additive + 3 base +
   5 hand + 13 conditional + C135).
3. U rule, recomputed for all 29: fixed multipliers 100 + (v - 100) x 1.5: 20 values, all equal. Additive parts x1.5:
   5 values, all equal. Steps 1 + (step - 1) x 1.3: C71 33/20, C86 23/10, C87 33/20, C89 139/100, C151 165: equal;
   C47 106.5 -> 107 and C158 115.6 -> 115 differ and are the CP0 values (F-12). C53 is a table change. C54, C58, C100,
   C125 use the growth formula (3g - 100) / 200: g = 160 gives 1.9, as the example says.
4. Numeric parameters left unscaled were read one by one (thresholds, indices, pips, caps, costs): `noFiveMultiplier100`
   (C49), `maxTriggersPerStage` (C97), `expireGrowth` (C141), `goldPerStep` (C139), `minimumStraightLength` (C29),
   `capacityDelta` -1 (C09), `submissionsDelta` (C101), `goldCost` (C138), 15 % (C42), `retriggers` 1 of 一条龙 C142 (U),
   all `min*` / `index` / `pips` / `pairSum` / `requiredDice`. None should scale. Scaled caps: `maxRetriggers` 3 -> 12
   (C147, needed to beat 9) and `maxScoreMultiplier100` 500 -> 700 (C157, consistent with 250 + 3 x 150). No parameter
   was found that should scale and does not.
5. DIAMOND_TABLE diamond column against DIAMOND_PARAMS. In the version first read (A828BC25291668FB) three rows disagreed in
   substance: C151 (+1.25 / x1.25 and +1.9 / x1.325 against 1.5 / 1.5 and 2.25 / 1.65), C21 (+3 格 against +4), C22 (+3 格
   against +8). All three were corrected in the table during the review (0D72BB2F49E20A0C; lines 49, 83, 84 re-read).
   Remaining differences: the class header (A 70 / X 39 against 69 / 40, because 表里如一 C94 sits under A in the table;
   flagged in spec 2.2-b', same effect). The table does not mention 祭坛's "被卖卡基础价按 3 倍" (spec 2.6-b); not a
   contradiction. All other rows agree (U 29, B 15, X 39, A 70 rows compared in the first version; after the mid-review
   edit only the changed lines and the header were re-read).

## C D12 "diamond beats three copies" - verdict: **DEFECT** (F-03, F-04; F-02 and F-14 touch it)

Checked: the 124 non-unique rows of STACKING_AUDIT against the diamond parameters, with the code open for the stacking
readers (SC:102-206 triggers, SC:215-256 retriggers and C158 / C160, SC:259-295 base adds and BaseAddHalf, SC:309-368
additive and multipliers, SE:33-57 per-die adds, CR:79-83 and CR:137-160 growth and budgets, GS:425-457, GSS:355-509,
GSH:94-120, GSH:229-237, GSH:353-360).

Holds, with the reason checked:
- Caps before / after sums: 增加提交 +4 and 大量提交 +8 against +3 and +6 before the clamp (CR:139-141): never lower, also
  with 简化提交 and 窄门 (A7 is right). 观众席 min(12, 4 x pool) against 3 x min(3, pool): 4 / 8 / 12 against 3 / 6 / 9.
  大数致胜 / 小数出奇 100 points against 75, same cap. 牌型提升 4 against 3 under the level cap. 灌铅 / 养精蓄锐 / 简单顺子:
  equal on the shared item, as 7-e says.
- Shared allowances: 以战养战 12 x 2 against 9 x 2 (one counter, GSS:73-80); 再来三次 12 against 9; 千年老二 x0.5 against
  x0.125.
- BaseAddHalf: per source and per die, each add halved on its own (SC:276, SC:289-294, SE:52): floor(4v / 2) >= 3 floor(v / 2)
  for every add; 回音壁 one amount (SC:256).
- MultiplierHalf: no non-unique card has a whole-hand factor above 1 (C45 / C93 act inside the die contribution, SE:55-56).
- Growth, equal states: 4 x reading against the sum of three readings, also with the halved reading; growth per event 4e
  against 3e.
- 成长基金 fund stays a multiple of 3 (CR:226) with +12 and with sums.

Does not hold:
- 客串明星 (F-03). Merged growth state under 成长减半 (F-04). The sale and "each other" corners of F-14.
- By convention only (7-e, widened: F-08): 控制欲, 草根逆袭, 留白, 聚宝盆, 水涨船高, duplicate enchantments.
- Declared: 飘忽不定, 始终如一 (P6); 二三其德 (different effect, compared by faces changed).

## D Internal consistency and precision - verdict: **DEFECT** (F-01, F-06, F-07, F-09, F-10, F-15 to F-18, F-21)

Cases the brief asked about:

| Case | Result |
| --- | --- |
| Merge when a copy is a mimic target | covered: 3-j (bindings are re-frozen at the next stage start, GS:403); merges happen in the shop only |
| Dead cards | covered: 3-a counts "活着的" cards |
| A second diamond | covered: 3-h, 2.1-b |
| Merge during loot with full slots | covered: 3-f; checked that used slots never rise through a merge, also with slotless and the free cultivation slot (CR:213-220) |
| L7 placement when cycles 4-7 all have L7 neighbours | cannot occur: the guarantee runs only when 4-7 hold no L7, so the only possible L7 is cycle 3 and cycles 5-7 always qualify. The clause "且全局不足 2 个" is always true there (harmless) |
| Endless plan draw against 贿赂首领 O09 | partly: 10.3-c; open points in F-06.3; today's legality test `next < cfg.stages.Length` (GSH:450) has to change |
| Enchantment list order | 3-e gives it for a merge; 11-a says "有序" without saying the order is acquisition order; scoring does not depend on it |
| Sale price of multi-enchant cards | covered: 2.6-a, 2.6-c (F-02 on the +3, F-14a on refunds) |
| Records file migration | prose only: F-18 |
| Rounding and order of operations in scoring | clear enough to implement twice: growth halving before x4 (2.4-a), exact fraction for unique growth (2.3-d), one add per die for 表里如一, one factor for powers (SC:350-355, "同样" in 2.4-b). Endless targets: exact B(c), then two significant digits; say explicitly that 10.2-c uses the exact B(c) (the examples do) |

## E Truth of "as today" statements - verdict: **DEFECT** (2 wrong of 34 checked: F-01, F-07; 1 imprecise)

| # | Statement (spec) | Code / config | Result |
| --- | --- | --- | --- |
| 1 | 2.3-b reading = start + catch-up + grown (`GrowthValue`) | CR:79-83 | true |
| 2 | 2.4-a GrowthHalf halves the grown part, rounded down | CR:82 (`state.growth / 2`) | true |
| 3 | 2.4-b MultiplierHalf: f > 1 read as 1 + (f - 1) / 2 | SC:363-364 | true |
| 4 | 2.4-c BaseAddHalf per source; 回音壁 one amount | SC:256, SC:276, SC:289-294, SE:52 | true |
| 5 | 2.4-d / 11-b silence switches every enchantment off | CR:150, CR:158, SC:293, SC:332; CR:216-220; config B06 | **false for 不占栏位** (F-01) |
| 6 | 6.1-a C158 counts retriggers of unsealed dice plus one per C94 source per die | SC:252 | true |
| 7 | 6.1-c no factor at 0 repeats | SC:355 | true |
| 8 | A7 capacity: sum, then clamp, boss delta inside | CR:139-141 | true |
| 9 | 2.6-a sale price: list / divisor, floor at base price, C140 full, plus bonuses | CR:221-238, GSH:114-120 | true (the same-shop rule is not restated: F-02) |
| 10 | 3-e premiums 5 / 2 / 5 / 4 / 3, refunds 2 / 1 / 2 / 2 / 1 | config `enchantments`, `controllerSellDivisor` 2 | true |
| 11 | 11-d 25 non-scoring cards cannot carry base / additive enchantments | config `nonSubmitControllerIds` (25); CR:240-241 | true |
| 12 | 3-b C112 never grants a held card | GSS:484 (`!Has(s, c.id)`) | true |
| 13 | 10.1-a C112, C114, C116 do not act on the last stage | GSS:482, GSS:493, GSS:497 | true |
| 14 | A10 C131: leftmost copy only | GS:394 | true |
| 15 | 4-b loot kind per cycle 1-7, never the previous kind, by weight | GS:259-271 | true |
| 16 | 4-a six kinds, weights 30 / 20 / 20 / 10 / 10 / 10 | config `lootKinds` | true |
| 17 | 5-b held unique cards are not offered on shelf or loot; two are rejected | GSH:137-141, GSH:270, GSH:275, GSH:565; GSV:51 | true (debug runs exempt) |
| 18 | 3-b L1 / L2 can offer an owned card | GSH:264-283; config L1 details | true |
| 19 | 11-c O11 / C114 act on cards without an enchantment; C114 not on itself | GSH:353-360, GSH:452, GSS:495 | true |
| 20 | A14 main-line weights include "none", so they do not fit "must give one" | GSH:168-178 | **false** (F-07) |
| 21 | 10.2-f per-cycle values stop at cycle 8 | GSH:89 (`Math.Min(length, ...)`), GSH:94-99 | true |
| 22 | 9.1-c opposites F01-F06, F02-F05, F03-F04 | config `faceOpposites` | true |
| 23 | 9.2 standard die: 1 and 4 red | config `diceDefinition` | true |
| 24 | 9.1-f 宁缺毋滥 compares with the configured 5 | SC:354 | true |
| 25 | 9.2 精兵: fixed rolls of the boss override the bonus | CR:148 | true for today's enchantment bonus |
| 26 | 2.5-d mimic: no enchantment copied, state shared | CR:38-43 | true |
| 27 | 2.5-e C53: one draw per real owner, nine equal cells, mimic shares | SC:341; config C53 | true (stored as value, not position: F-20) |
| 28 | 2.2-c C137 one pip per real card per stage | GS:428-436 | true |
| 29 | 9.1-e C45 colour drawn on acquisition | GSH:600-605, GSS:489 | true |
| 30 | 10.1-a no shop and no loot after stage 24 | config STAGE_24 `shopAfterClear` false; GS:263 | true |
| 31 | 10.3-a all modifiers minus B31 = 30; B31 = target x2.5 | config `bossModifiers` (31) | true |
| 32 | 6.2-a empty slots = ordinary slots minus slot-using cards | SC:91, CR:213-220 | true, but the free cultivation slot is not mentioned (imprecise) |
| 33 | 2.6-b 祭坛 reads the sold card's base price | CR:128-129 | true |
| 34 | 2.2-d 控制欲 counts live cards; 草根逆袭 live common cards | SC:315, SC:352, SC:92 | true |

## F Testability - verdict: **DEFECT** (F-05, F-22; details per group)

| Group | Test writable from the text alone? | Missing |
| --- | --- | --- |
| 2.1 | yes | - |
| 2.2 | yes | mixed-star cases of F-09 |
| 2.3 | yes | - |
| 2.4 | yes after F-01 | 2.4-d wording |
| 2.5 | yes | storage of the C53 position (F-20) |
| 2.6 | yes | +3 of 回收大王 (F-02); refund corner (F-14a) |
| 3 | mostly | acquired-in-shop status (F-15); debug runs (F-16); growth merge under F-04 |
| 4 | no for the plan draw | F-06.1; L7 candidate timing (F-15) |
| 5 | yes | - |
| 6 | yes | - |
| 7-d | yes | C25 with two diamonds; C15 ends (F-21) |
| 7-e | no for C137 | F-03; incomplete tie list (F-13) |
| 8 | yes | - |
| 9 | 9.1 / 9.2 yes; 9.3 no | record format (F-18) |
| 10 | targets yes; boss, loot, bribe no | F-06.2, F-06.3; record meaning (F-17) |
| 11 | no for the draw | F-01, F-06.4, F-07 |
| 12 | partly | 12-c lists checks without messages or the record schema; "钻石卡的来源合法" dropped (F-19) |

Plan criteria against spec rules: R01 14-b; R02 section 7; R03 3; R04 3-f; R05 4-d; R06 5; R07 2.4 (after F-01);
R08 2.5; R09 12-c / 12-d; R10 7-e (F-03, F-04, F-08); R11 6.1; S01 9.2; S02 9.3-a/b; S03 9.3-c (F-18); S04 9.1-a;
E01 10.1-b/c; E02 10.1-b; E03 10.2; E04 10.3-a/b; E05 11; E06 10.4; **E07 no rule can satisfy it as written (F-05)**;
E08 interface (not in this spec). Rules that need a criterion and have none: F-22.

## Not checked

- No Unity run, no test run, no simulation: every statement about behaviour is from reading the code and the config.
- The claim "现有 2,582 条样例" and the 14-b exception lists; TEST_CHANGES counts.
- DIAMOND_TABLE after its mid-review edit: only the header and the rows C151, C21, C22, C94 were re-read; the other rows
  were compared in the earlier version.
- `GameSession.Validation.cs`, `GameSession.Debug.cs`, `ConfigValidation.cs`, `GameConfig.cs`, `Models.cs`,
  `SessionModels.cs`: searched, not read in full. `Runtime/FormalRecordStore.cs`: not read. `ProbabilityCalculator.cs`:
  not read (C34 / C35 statements rest on STACKING_AUDIT).
- STACKING_AUDIT was used as given; about 35 of its code references were re-opened (the ones cited above), not all 124 rows.
- Older rule documents (v111-v115 RULES_DELTA) were only searched for two points (silence, resale); whether every "与现行
  相同" in the spec can be resolved from them by a reader who may not open C# (14-a) was not checked.
- Balance and strength (how strong any diamond is), interface, text and art; W0_TRIAL sections 1-9 and 11.
- `tools/v116_diamond.py` beyond its first 120 lines and its `--check` path.
