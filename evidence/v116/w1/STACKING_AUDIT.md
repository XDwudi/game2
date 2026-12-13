# V1.1.6 W1 - stacking audit: three one-star copies under today's code

Read-only audit, 2026-12-12. Question: for each of the 124 non-unique cards, what do THREE one-star copies held at once do under
today's rules (no mimic), and does that agree with the "三张分开时" column (B, X) or the "三张分开是 3 倍" rule (A) of
`docs/specs/v116/DIAMOND_TABLE.md` (third draft)?

**Result: MATCH 118, PARTLY 6, MISMATCH 0, UNSURE 0.** No row of the third draft states a stacking that the code does not have
(the two rows the trial found, C146 and C154, are already corrected in the third draft and now match). The six PARTLY rows and
one cross-card problem are in section 1.

## 0 Basis

- Branch `codex/v1.1.6`, `.git` HEAD `41a6bd28f6d81779ced15f02939ccd5a6e1af3fa`. Git is not on PATH and was not run, so I could not
  confirm that the working tree equals that commit; the line numbers below are those of the working-tree files, identified by
  the first 16 hex digits of their SHA-256:

  | short name | file (under `DicePrototype/Assets/Game/Core/`) | SHA-256 (first 16) |
  | --- | --- | --- |
  | SC | `Rules/ScoreCalculator.cs` | 02EFEE9D84A6B15B |
  | SE | `Rules/ScoreExplanation.cs` | 708B3124FB42E640 |
  | CR | `Rules/ControllerRules.cs` | 74BF441DEAC3BBCC |
  | PC | `Rules/ProbabilityCalculator.cs` | 0F25D9A47EE0951B |
  | GS | `Session/GameSession.cs` | 22D79F46345F5000 |
  | GSS | `Session/GameSession.Submission.cs` | 1D215D137BD4E756 |
  | GSH | `Session/GameSession.Shop.cs` | 0EFE721E6FE24796 |

- Config `DicePrototype/Assets/Game/Data/P0Config.json`, `configVersion` p1.1.5, SHA-256 `3F9DF7C1...BBE3650` (the hash the table
  names). 153 controllers; 25 ids in `shop.uniqueControllerIds` + C74, C82, C86, C149 = 29 excluded; 124 audited.
- Method: every file above was read in full (plus `ProbabilityCalculator.cs`; `Models.cs`, `GameConfig.cs`,
  `ConfigValidation.cs`, `GameSession.Validation.cs` by search only). Nothing was run: no Unity, no simulator, no tests. All
  statements are from reading the code and the config numbers.
- How copies become effects: `ControllerRules.ResolveSources` (CR:21-46) emits one `AbilitySource` per alive card, so three
  copies are three sources with three separate states. Whether an effect stacks depends on how the reader uses the sources:
  per source (`foreach` over `sources` / `triggered`, `hits(id) x n`, `Count`) = stacks; `has(id)` / `hits(id) > 0` / `Any` /
  `FirstOrDefault` = a switch.
- Words used below: "hit" = the source triggered in this submission (SC:102-206). "pool" = dice not locked that have been
  rolled. Numbers in hundredths in the config are written as decimals (additive 200 = +2).

## 1 Rows that are not a plain MATCH, and where the diamond is not stronger

### 1.1 PARTLY (6)

1. **C137 客串明星 (B).** Table: "+6，再计3次". Code: every real C137 draws its OWN star pip at stage start (GS:428-436), and
   each source only acts on dice showing its own pip (SC:181, 237, 318). Three copies therefore usually have two or three
   different star pips: each matching die gets +2 and 1 retrigger per copy whose pip it shows. "+6 and 3 retriggers on one die"
   happens only when all three pips coincide (1 in 36 per stage). Expected total is 3x one copy, but spread over up to three
   pips. The diamond (+8, 4 retriggers on one pip) is 4/3 of that in expectation, but it covers one pip where three copies
   cover up to three. The spec has to say that a diamond has one star pip (W0 drew once per emitter).
2. **C22 大量提交 (X).** Table: "+6格，受上限8格限制，实际最多+3格". The numbers are right at face value, but the +6 is added
   BEFORE the clamp and before the boss's capacity change (CR:139-141: `n` is the unclamped sum, then `min(8, n + capacityDelta)`).
   The unused +3 therefore absorbs negative capacity effects: with C09 简化提交 (-1) three copies still give 8 slots
   (5 - 1 + 6 = 10 -> 8), and the same under boss B10 窄门 (CapacityDelta -1). **The table's diamond "提交栏+3格" gives 7 slots in
   both cases, so on capacity the diamond is WEAKER than three copies whenever C09 or B10 is in play** (it still has the +10 per
   die the copies lack). Two copies already reach the cap (5 + 4). C21's diamond (+3) equals three C21 on capacity in every case.
3. **C123 二三其德 (X).** Table: "各改一次，1点会越过2、3". Code: each source plans its delta from the FROZEN face pip
   (SC:431-438) and the three deltas are applied one after another (GSS:228-249): pip 1: +1 three times -> 4 (as the table
   says); pip 6: -2 with floor 3 applied while the face is above 3 (GSS:322-327, 245-246) -> 6 -> 4 -> 3, i.e. **3, not 4**;
   pip 4 -> 3 and pip 5 -> 3 as with one copy; pips 2 and 3 untouched. The table's diamond (one-star mapping on the face-up face
   and its opposite) is a different effect, neither a superset nor a subset of three copies (three copies push a 1 to 4 and a
   6 to 3 in one submission; the diamond does not).
4. **C34 大数致胜 / 5. C35 小数出奇 (A).** Per-die add: +5 per source -> +15 (SE:44), as assumed. Probability: additive, by NET
   sources: `net = C34 sources - C35 sources`, moved mass = min(probability of all non-target faces, |net| x 25 points)
   (PC:42-52; GS:637). So three copies ask for +75 points but can never move more than the non-target mass: on the standard die
   (non-target mass 50 %) TWO copies already give 100 % target pips and the third adds nothing; a C34 and a C35 cancel one for
   one. **The diamond's "+100%" is equal to three copies on the probability item for every die whose non-target faces hold 75 %
   or less of the probability** (it is stronger only through the per-die +20 against +15).
6. **C49 千年老二 (A).** With a 5: +1.5 per five per source -> +4.5 per five (SC:316), as assumed. Without a 5: every triggered
   source is its own factor x0.5 (SC:340), so three copies = x0.125, not "x0.5 three times weaker by addition". The diamond
   (x0.5 once) is stronger on both items; just note that the penalty of copies multiplies.

### 1.2 MATCH rows where the diamond is only equal on the item it shares with three copies

Not errors in the table; listed because "钻石强于三张" rests on the extra clause alone:

- **C21** (capacity +3 = three copies, the cap; the gain is the +5 per die). **C29** (length 5 - 3 = 2 = three copies; the gain
  is the +3 additive). **C124** (three copies: weight +2 three times, capped at 5 -> a weight-1 face also ends at 5; the gain is
  the +10). **C126** (three copies: +2 three times capped at 6 -> any pip ends at 6; the gain is the +10 per pool die).
- **C36 / C37**: the diamond changes all submitted dice by 3, three copies the first three dice by 3 -> identical on a
  submission of 2 or 3 dice, stronger from 4 dice on.
- **C110** (items limited by free item slots, 2 at the start: three copies and a diamond both give 2 then), **C136** (three
  copies give 3 temporary dice; both are also limited by `maxActiveDice` 10, so with 8 permanent dice both give 2 unless the
  spec lifts that too), **C116** (limited by 8 permanent dice).
- **C45 / C93**: x27 against the diamond's x9 - the known, deliberate exception in the table header.

### 1.3 Cross-card: cases where three copies beat a diamond although the card's own numbers are 4x against 3x

The per-card comparison holds the rest of the build fixed. These readers count card INSTANCES, so three copies count three
times and a diamond once (same point as README_W0 doubt 9, extended):

- C47 控制欲 (unique): +0.6 and x1.05 per alive card (SC:315, 352).
- C152 草根逆袭: +1.2 per alive COMMON card (SC:92, 326): three copies of a common card are three commons.
- C161 水涨船高: grows 0.25 per OTHER card instance that grows in the submission plan (SC:398-402): three copies of a plan-growth
  card (C55, C56, C57, C08, C11 ...) feed it 3 x, their diamond once.
- C99 聚宝盆: +1 sale price per held card per stage (GSS:397-402).
- Enchantments: one per card, so three copies can carry three (base10 / mult2 are counted per triggered source, SC:293, 332;
  roll1 / submit1 per card, CR:150, 158); C114 / O11 need cards without an enchantment (GSH:353-360).
- In the other direction three copies use three ordinary slots (5 at start, 7 at most) and three of the 10 instances; C151 留白
  favours the diamond.

## 2 Cards whose three copies are NOT simply "3 x the one-star numbers" (what a spec writer must know)

Includes rows where the table already says so.

**Switches (three copies = one copy):** C07, C12, C15, C25, C26, C38, C73, C140, C146, C154 (one shared unlock per hand);
the "counts as red" half of C03; the red-group mapping half of C24; the "counts all red and all blue" half of C18 (SC:210-214).
Same result because every copy rewrites the same faces to the same values: C117, C118, C119 (faces chosen from the frozen
copy), C122, C127.

**Caps and floors:** C21 / C22 (bar 8; raw sum before the clamp, see 1.1); C29 (floor 2); C43 (hand level cap 12, only the
levels really applied grow C61); C124 (weight 5); C126, C36 (pip 6), C37 (pip 1); C147 (each source: min(3, pool dice)
retriggers, so 9 at most; additive not capped); C97 (gold x sources, but the 2 triggers per stage are ONE shared counter);
C110 (free item slots); C111 / C113 (3 candidates in ONE group, picks = min(candidates, sources)); C112 (free ordinary slot,
10 instances, never a held id, not after the last stage); C114 (cards without an enchantment, never the emitter itself);
C116 (8 permanent dice); C136 (3 temporary dice AND 10 dice in total); C98 (price floor 1; a card bought in the open shop
resells for at most the price paid, GSH:114-120); C34 / C35 (non-target mass); C51 (one growth event per shop, shared; all
copies grow on it; selling one copy grows the other two, GSH:821-838); C96 (cap +25 principal per source = +5 interest each,
only if the gold is there).

**Per-card state (three copies read the SUM of three own values, not 3 x one value):**
- Growth cards: `growth` and `growthCatchup` are per instance (CR:79-83). Cards bought in different shops differ: the catch-up
  is fixed per offer by shop cycle for C51, C56, C57, C60, C61, C129, C132, C134 (+0.5 per cycle) and C55, C59, C62 (+6 per
  cycle) (GSH:94-99, 203); the conditional and hand growth cards (C08, C11, C14, C18, C28, C40, C75, C77, C81, C83, C84, C85,
  C102, C144, C148, C153, C156, C161) and C135 have none. Each real instance grows on its own event; three copies held together
  grow in step, so the growth per event is 3 x.
- C141: countdown per instance (`growth` = stages cleared since it was bought; expires at 4); three copies bought in different
  shops expire at different times.
- C137: star pip per instance (1.1). C45: active colour per instance, drawn on acquisition and redrawn per owner after every
  valid submission (GSH:600-605, GSS:148-154). C05: used-flag per emitter per hand, all eligible copies fire on the same roll.
- C52: the +3 goes onto each emitter's own `fundAccrual` (hard-coded 3 in GSS:377; the config parameter is only pinned to 3 by
  ConfigValidation:162) and is realised only when that card is sold; `SalePrice` and state validation reject a fund that is
  not a multiple of 3 (CR:226, 253) - a diamond fund of +12 per stage or a merged sum keeps that, any other step would not.
- C131: only the leftmost copy is consumed per boss stage (GS:392-401); it reads the card id, not a source.

**Stacks by multiplication, not addition:** C45, C93 (per die x3 per matching source, SE:55-56); C49's penalty (1.1).

**Sequential, not a plain sum:** C120 / C121 (three passes, each re-picks the three lowest / highest faces of every permanent
die from the live faces; all C120 passes before all C121 passes, GSS:435-445); C123 (1.1); C115 (three sources x 3 faces;
faces are distinct only within one source, so nine upgrades land on nine or fewer faces, GSS:450-481); C36 + C37 together
cancel (one net delta, SC:463).

**Where a retrigger multiplies a stacked add:** the per-die adds of C20 (+30 per source) and C92 (+15 per source) are part of
the die's contribution and are repeated by every retrigger (three C20: (pip + 90) x (1 + 3)); C80's +30 per pair and C160's
+25 per retrigger event are whole-hand base adds and are not repeated; C106 / C137 / C147 adds go to the additive zone.

**Other readers of the source count:** C94: each source adds the opposite pip (SE:48) AND counts as one repeated scoring per
unsealed die for C158 (SC:252). C160: events x 25 x sources as ONE amount, halved once under BaseAddHalf, while every other
base add is halved per source with its own rounding (SC:256, 276, 289-292; SE:52). C69 triggers on the red count including
C73 / C146 but repeats only the submitted red members. C01: `extraInterestPerTen` is 0, so copies add submission gold only.

## 3 The 124 rows

Columns: class; what the table says three copies do (B / X: the "三张分开时" cell; A: the 3 x rule applied to the one-star
numbers); what the code does with three one-star copies; verdict; deciding lines.

### 3.1 B class (15)

Retriggers accumulate per triggered source at SC:247 (`retriggers[i] += times`); a die scores contribution x (1 + retriggers) (SC:249).

| id | name | class | table says (3 copies) | code does (3 copies) | verdict | evidence |
| --- | --- | --- | --- | --- | --- | --- |
| C03 | 首当其冲 | B | 再计3次 | First die: 1 retrigger per source = 3. "Counts as red" is a switch (`has`), once. | MATCH | SC:46, SC:240 |
| C20 | 66大顺 | B | +90，再计3次 | Last die showing 6: +30 per source = +90 in its contribution, 1 retrigger per source = 3 (so (6 + 90) x 4). | MATCH | SE:42, SC:239 |
| C64 | 一马当先 | B | 再计6次 | First die 2 per source = 6. | MATCH | SC:223 |
| C65 | 压轴好戏 | B | 再计9次 | Last die 3 per source = 9 (no full-bar condition, `requireFullCapacity` false). | MATCH | SC:142, SC:224 |
| C66 | 小小回声 | B | 每颗再计3次 | Every die showing 1 / 2 / 3: 1 per source = 3. | MATCH | SC:225 |
| C67 | 掷地有声 | B | 每颗再计3次 | Every die showing 2 / 4 / 6: 1 per source = 3. | MATCH | SC:225 |
| C68 | 谢幕 | B | 再计3次 | First and last submission of the stage: every die 1 per source = 3. | MATCH | SC:146, SC:226 |
| C69 | 红色共鸣 | B | 各再计6次 | Red count >= 3 (pool reds of C73 and C146's +1 included): the submitted members of the largest red group 2 per source = 6. | MATCH | SC:148, SC:227 |
| C80 | 天生一对 | B | +90，各再计3次 | Per sum-7 pair: base +30 per source = +90 (whole-hand add); each member 1 retrigger per source = 3. | MATCH | SC:269, SC:235 |
| C92 | 纯色主义 | B | +45，再计3次 | Each mono-colour die: +15 per source = +45 in its contribution, 1 retrigger per source = 3. | MATCH | SE:47, SC:234 |
| C106 | 对称美学 | B | +12，各再计3次 | Additive +4 per source = +12; first and last die 1 per source = 3 each. | MATCH | SC:173, SC:327, SC:238 |
| C109 | 中流砥柱 | B | 6次；各3次 | Odd count: middle die 2 per source = 6. Even count: the two middle dice 1 per source = 3 each. | MATCH | SC:230 |
| C137 | 客串明星 | B | +6，再计3次 | Each copy has its own star pip (drawn per real card at stage start). Per copy: +2 additive per die showing ITS pip and 1 retrigger on those dice. +6 / 3 on one die only if all three pips are equal; otherwise up to three pips each at +2 / 1. | PARTLY | GS:428-436, SC:181, SC:237, SC:318 |
| C143 | 好事成双 | B | 各再计6次 | Dice of every pip that occurs exactly twice: 2 per source = 6. | MATCH | SC:185, SC:241 |
| C147 | 观众席 | B | 每颗+3.6，再计最多9次 | Additive +1.2 per pool die per source = +3.6 per pool die (no cap). First die: min(3, pool dice) retriggers per source = 3 x min(3, pool), at most 9. | MATCH | SC:236, SC:322 |

### 3.2 X class (39)

| id | name | class | table says (3 copies) | code does (3 copies) | verdict | evidence |
| --- | --- | --- | --- | --- | --- | --- |
| C05 | 再来三次 | X | 每手+9次 | On the roll that brings the rolls to 0 with 1-2 dice not locked, every C05 emitter not yet used this hand grants +3 at once: +9 in one go, each emitter once per hand. | MATCH | GS:647-657 |
| C07 | 骰子复制 | X | 只生效一次 | `copyFirstToSecond = hits > 0`: one copy operation; only the first triggered source gets the cultivation credit. | MATCH | SC:110, SC:460, SC:452-453, GSS:174-192 |
| C12 | 不要奇数 | X | 只生效一次 | `if (has("C12"))` odd pips +1 once. | MATCH | SC:44-45 |
| C15 | 红色扩散 | X | 只生效一次 | `redSpreadIndices` set when hits > 0; one dye pass. | MATCH | SC:73, SC:461, GSS:221-222 |
| C21 | 增加提交 | X | +3格 | +1 per source: 5 + 3 = 8 = the cap. | MATCH | CR:137-142 |
| C22 | 大量提交 | X | +6格，受上限8格限制，实际最多+3格 | +2 per source: 5 + 6 = 11 -> clamped to 8 (+3 effective; two copies already reach 8). The clamp comes after all deltas and after the boss's CapacityDelta, so the surplus offsets C09 (-1) and B10 (-1): still 8. | PARTLY | CR:139-141, CR:112-116 |
| C25 | 红运当头 | X | 只生效一次 | `merge = has("C25")`. | MATCH | SC:78-79 |
| C26 | 红色主义 | X | 只生效一次 | `dyeAllFacesRed = hits > 0`; one pass. | MATCH | SC:124, SC:462, GSS:193-203 |
| C29 | 简单顺子 | X | −3（最少2） | Required run = max(2, 5 - sources x 1) = 2. | MATCH | SC:59, SC:644-649 |
| C36 | 不断成长 | X | 前三颗各+3点 | Net delta = +1 x C36 hits - 1 x C37 hits = +3, applied once to the face-up face of dice 1-3 (those that exist), clamped to 6. Needs >= 2 dice. | MATCH | SC:132, SC:463-464, GSS:204-220 |
| C37 | 缩小射线 | X | 前三颗各−3点 | Same with -3, clamped to 1. | MATCH | SC:463-464, GSS:204-220 |
| C38 | 蓝色扩散 | X | 只生效一次 | `blueSpreadIndices` set when hits > 0; one pass. | MATCH | SC:465, GSS:223-224 |
| C43 | 牌型提升 | X | 升3级 | Requested = hits x 1 = 3; applied = min(3, 12 - real level). C61 grows by the levels applied. | MATCH | SC:137, SC:456, SC:466-468, GSS:139-145 |
| C45 | 飘忽不定 | X | 多张相乘，三张同时命中时每颗×27（每张的颜色各抽各的） | Each source whose own active colour equals the die's colour multiplies the die's contribution by 3: x3 / x9 / x27 for 1 / 2 / 3 matching copies. Colour per real card: drawn on acquisition, redrawn per owner after every valid submission. | MATCH | SE:55, GSS:148-154, GSH:600-605 |
| C73 | 场外红人 | X | 只生效一次 | `redPool = has("C73") && submittedRed > 0 ? pool reds : 0`. | MATCH | SC:82 |
| C93 | 始终如一 | X | 多张相乘，三张时每颗×27 | Each source x3 on every die whose six faces show one pip: x27. | MATCH | SE:56 |
| C98 | 砍价高手 | X | −3 | Price change = sources x (-1) = -3 on shelf cards, shelf die upgrades and self-selected die upgrades, floor 1. | MATCH | GSH:104, GSH:64, GSH:67, GSH:101 |
| C110 | 百宝袋 | X | 3个 | Per source at stage start: 1 random item while an item slot is free -> up to 3, fewer when the slots run out (2 slots at the start of a run). | MATCH | GS:446-456 |
| C111 | 杂货郎 | X | 三选三 | One gift group: 3 candidates (`giftChoices`), picks = min(candidates, 1 x sources) = 3. Each claim still needs a free item slot. | MATCH | GSH:229-237, GSH:567 |
| C112 | 滥竽充数 | X | 3张 | Per source at settlement (not after the last stage): one random common card whose id is not held, if an ordinary slot is free and fewer than 10 cards are held -> up to 3 different commons. | MATCH | GSS:482-492 |
| C113 | 铁匠铺 | X | 三选三 | As C111 with die upgrades that have a legal target (fewer than 3 candidates is possible). | MATCH | GSH:229-237 |
| C114 | 点化 | X | 3件 | Per source after a boss stage (not the last stage): 1 random card without an enchantment, never the emitter itself (another copy may be picked) -> up to 3. | MATCH | GSS:493-496, GSH:353-360 |
| C115 | 无心插柳 | X | 9个骰面 | Per source: up to 3 faces, distinct within that source only, each one random legal upgrade -> 9 upgrades on 9 or fewer faces of permanent dice. | MATCH | GSS:450-481 |
| C116 | 招兵买马 | X | 3颗 | Per source after a boss stage (not the last): 1 random die while permanent dice < 8 -> up to 3. | MATCH | GSS:497-505 |
| C117 | 点金手 | X | 只生效一次 | Each source plans "gild first and last"; the second and third find the faces already gold and change nothing. | MATCH | SC:420, GSS:297-312 |
| C118 | 表里同色 | X | 只生效一次 | Each source repaints the opposite face in the frozen face-up colour; same result. | MATCH | SC:421 |
| C119 | 潜移默化 | X | 只生效一次 | Each source picks the same two faces (chosen from the FROZEN faces, by face id) and sets the same pip. | MATCH | SC:422-428 |
| C120 | 拔苗助长 | X | 连做3遍 | Per source one pass: per permanent die the three lowest faces below 6 (re-picked from the live faces) +1. Three passes. | MATCH | GSS:435-445 |
| C121 | 大事化小 | X | 连做3遍 | Same, the three highest faces above 1, -1; all after every C120 pass. | MATCH | GSS:435-445 |
| C122 | 见五成群 | X | 结果与一张相同 | Each source sets the face-up face to 5. | MATCH | SC:429 |
| C123 | 二三其德 | X | 各改一次，1点会越过2、3 | Delta chosen per source from the frozen pip, applied three times: 1 -> 4; 6 -> 4 -> 3 (ends at 3, not 4); 4 -> 3; 5 -> 3; 2, 3 unchanged. | PARTLY | SC:431-438, GSS:245-246, GSS:322-327 |
| C124 | 灌铅 | X | +6，受上限5限制 | +2 per source on the face-up face of every submitted die, each clamped to 5. | MATCH | SC:439, GSS:332 |
| C126 | 养精蓄锐 | X | +6点，受上限6点限制 | +2 per source on the face-up face of every pool die, each clamped to 6 (so any pip ends at 6). | MATCH | SC:176, SC:440, GSS:322-327 |
| C127 | 移花接木 | X | 只生效一次 | Each source copies the same frozen first face (pip, colour, texture, gold) onto the last die's face-up face. | MATCH | SC:441-447 |
| C131 | 替罪羊 | X | 可用3次（每个首领关用掉一张） | At the start of a boss stage with a pending modifier the leftmost C131 removes itself and lifts the modifier; one card per boss stage. | MATCH | GS:392-401, GS:213-219 |
| C136 | 雇佣兵 | X | 3颗（到临时骰上限） | Per source 1 temporary die unless 3 temporary dice or 10 dice in total are reached -> 3 (2 with 8 permanent dice). | MATCH | GS:437-445 |
| C140 | 回收大王 | X | 只生效一次 | `Sources.Any(C140)`: full list price on a sale, once. | MATCH | GSH:114-120, CR:229-230 |
| C146 | 锦上添红 | X | 多张不叠加，仍按多1颗 | `redBonus = has("C146") && submittedRed > 0 ? 1 : 0`. | MATCH | SC:83-84 |
| C154 | 回心转意 | X | 多张共用一次，仍是每手一次 | One `unlockCardUsed` flag per hand; the source is `FirstOrDefault`; `freeUnlocksPerHand` is not read by the session (ConfigValidation pins it to 1). | MATCH | GS:544-547, GS:587 |

### 3.3 A class (70)

"own value" of a growth card = `growthStart + growthCatchup + growth` of that card (CR:79-83). "each grows" = every real copy
gets the growth event separately. SC:327 is the default branch of the additive loop: `additiveBonus100` or the source's growth
value, once per triggered source. SC:391-392 is the growth entry of the hand and conditional growth cards (one per real
instance whose own source triggered).

| id | name | class | table says (3 copies) | code does (3 copies) | verdict | evidence |
| --- | --- | --- | --- | --- | --- | --- |
| C01 | 存钱罐 | A | 3 gold per submission | `earnedGold = hits x 1` = 3. No interest effect (`extraInterestPerTen` 0). | MATCH | SC:459, GSS:128-132, GS:237-238 |
| C06 | 数字多多 | A | +36 base per different pip | Per source: distinct pips x 12, as separate whole-hand adds. | MATCH | SC:265, SC:278 |
| C08 | 少数派 | A | +6, +0.9 per event | Additive = sum of the three own values (2 + own growth each); each grows +0.3 when its source triggered. | MATCH | SC:327, SC:391-392 |
| C10 | 少就是多 | A | +45 per die showing 1 | +15 per source in the die's contribution. | MATCH | SE:38 |
| C11 | 2233 | A | hand multiplier +12, +3 per event | Hand add = sum of own values (4 + growth each); each grows +1. | MATCH | SC:282, SC:391-392 |
| C13 | 就要奇数 | A | +24 per odd die | +8 per source. | MATCH | SE:39 |
| C14 | 只要奇数 | A | +12, +0.6 per event | Sum of own values (4 + growth); each grows +0.2. | MATCH | SC:327, SC:391-392 |
| C17 | 小鬼当家 | A | +27 per die showing 1-3 | +9 per source. | MATCH | SE:40 |
| C18 | 红蓝相当 | A | +15, +1.5 per event; colours | Additive = sum of own values (5 + growth); each grows +0.5. "All red and all blue both count" is applied once however many sources. | MATCH | SC:327, SC:391-392, SC:210-214 |
| C19 | 小头大用 | A | +7.5 (min pip 1) / +4.5 (min pip 2) | 2.5 or 1.5 per source. | MATCH | SC:314 |
| C24 | 我是状元 | A | +30 per red 1; mapping | +10 per source on every red die showing 1. The 1-as-4 red-group mapping is a switch (`has`), once. | MATCH | SE:45, SC:78-79 |
| C27 | 对穿肠 | A | +60 base per paired pip | `hits x pairKinds x 20`. | MATCH | SC:289 |
| C28 | 对对穿肠 | A | +12, +0.9 per event | Sum of own values (4 + growth); each grows +0.3. | MATCH | SC:327, SC:391-392 |
| C30 | 三条开泰 | A | +7.5 | 2.5 per triggered source. | MATCH | SC:128, SC:327 |
| C32 | 天地大同 | A | +9 | 3 per triggered source. | MATCH | SC:129, SC:327 |
| C34 | 大数致胜 | A | +75% total probability of 4-6; +15 per die | +5 per source on dice showing 4-6 = +15. Probability: net = C34 sources - C35 sources; moved mass = min(mass of the non-target faces, net x 25 points) -> +75 points asked, capped by the non-target mass (standard die: 50 %, reached with two copies). | PARTLY | SE:44, PC:42-52, GS:637 |
| C35 | 小数出奇 | A | +75% total probability of 1-3; +15 per die | Mirror of C34 (net negative); cancels C34 one for one. | PARTLY | SE:44, PC:42-52, GS:637 |
| C39 | 蓝色价值 | A | +27 per blue die | +9 per source. | MATCH | SE:46 |
| C40 | 不断增加 | A | +13.5, +0.9 per event | Sum of own values (4.5 + growth); each grows +0.3. | MATCH | SC:327, SC:391-392 |
| C44 | 有钱真好 | A | +6 base per gold | `wallet x hits x 2`. | MATCH | SC:290 |
| C46 | 稳稳乘数 | A | +6 | 2 per source. | MATCH | SC:327 |
| C48 | 有也不交 | A | +45 base per empty bar slot | `hits x (capacity - n) x 15`. | MATCH | SC:291 |
| C49 | 千年老二 | A | +4.5 per five; penalty | With a 5: 1.5 per five per source. Without a 5: one factor x0.5 PER source = x0.125. | PARTLY | SC:316, SC:340 |
| C50 | 稳稳分数 | A | +90 base | `hits x 30`. | MATCH | SC:292 |
| C51 | 人员流动 | A | +3, +2.4 per shop event | Sum of own values (1 + catch-up + growth). The first card sale of a shop grows every C51 held before and after the sale by 0.8; one event per shop for all copies together (selling one copy grows the other two). | MATCH | SC:327, GSH:821-838 |
| C52 | 成长基金 | A | sale price +9 per stage in total | Each emitter's own fund +3 per cleared stage (so each of the three cards sells for +3 more per stage). | MATCH | GSS:361, GSS:374-379, CR:225-237 |
| C55 | 积少成多 | A | +36 base, +9 per submission | Base = sum of own values (12 + catch-up + growth); each grows +3 on every valid submission. | MATCH | SC:264, SC:384 |
| C56 | 深蓝 | A | +3, +1.2 per event | Sum of own values; each grows +0.4 on a submission without a red die. | MATCH | SC:327, SC:385 |
| C57 | 红火 | A | +3, +2.4 per event | Sum of own values; each grows +0.8 when the red count (C73 / C146 included) is >= 3. | MATCH | SC:327, SC:386 |
| C59 | 余勇可贾 | A | +36 base, +9 per unused submission | Sum of own values; at settlement each grows 3 x submissions left. | MATCH | SC:264, GSS:382 |
| C60 | 千锤百炼 | A | +3, +1.5 per shop upgrade, +0.9 per card-change occasion | Sum of own values; each grows +0.5 per die-upgrade transaction and +0.3 per occasion in which a card changed a permanent face. | MATCH | SC:327, GSH:669, GSH:701, GSS:517-527 |
| C61 | 学无止境 | A | +3, +1.5 per level | Sum of own values; each grows +0.5 per hand or colour level gained (shop, study, loot, C43). | MATCH | SC:327, GSH:616, GSH:817, GSS:144 |
| C62 | 熟能生巧 | A | +36 base, +3 per roll | Sum of own values; each grows +1 on every roll. | MATCH | SC:264, GS:632, GS:667-676 |
| C63 | 收藏家 | A | +1.5 per permanent die | `permanent dice x 0.5` per source. | MATCH | SC:317 |
| C70 | 板凳深度 | A | +27 base per pool die | `pool x 9` per source. | MATCH | SC:266 |
| C72 | 厚积薄发 | A | pool pip sum x 9 | `pool pip sum x 3` per source. | MATCH | SC:267 |
| C75 | 一锤定音 | A | +21, +0.9 per event | Sum of own values (7 + growth); each grows +0.3. | MATCH | SC:153, SC:327, SC:391-392 |
| C76 | 越挫越勇 | A | +45 base per roll after the first | `(rollsUsed - 1) x 15` per source. | MATCH | SC:268 |
| C77 | 孤注一掷 | A | +12, +0.6 per event | Sum of own values (4 + growth); each grows +0.2. | MATCH | SC:155, SC:327, SC:391-392 |
| C81 | 散兵游勇 | A | hand multiplier +15, +3 per event | Sum of own values (5 + growth); each grows +1. | MATCH | SC:282, SC:391-392 |
| C83 | 顺水推舟 | A | hand multiplier +60, +4.5 per event | Sum of own values (20 + growth); each grows +1.5. | MATCH | SC:282, SC:391-392 |
| C84 | 成双成对 | A | hand multiplier +9, +1.5 per event | Sum of own values (3 + growth); each grows +0.5. | MATCH | SC:282, SC:391-392 |
| C85 | 三足鼎立 | A | hand multiplier +12, +1.5 per event | Sum of own values (4 + growth); each grows +0.5. | MATCH | SC:282, SC:391-392 |
| C88 | 杂牌军 | A | +18 | 6 per triggered source. | MATCH | SC:162, SC:327 |
| C91 | 纹理大师 | A | +7.5 | 2.5 per triggered source. | MATCH | SC:165, SC:327 |
| C94 | 表里如一 | A | each die + 3 x its opposite pip | Opposite pip added once per source. Each source also counts as one repeated scoring per unsealed die for C158. | MATCH | SE:48, SC:252 |
| C95 | 铁饭碗 | A | +9 gold per stage | `sources x 3`. | MATCH | GSS:552 |
| C96 | 利滚利 | A | interest cap +15 gold | Principal cap +25 per source = +75 (interest = principal / 5). | MATCH | GS:233, GS:237-238 |
| C97 | 以战养战 | A | +9 gold per trigger, still 2 per stage | `income = sources x 3`; one counter `warIncomeCount` < 2 per stage for all copies. | MATCH | GSS:73-80 |
| C99 | 聚宝盆 | A | every held card +3 sale price per stage | `sources x 1` added to every held card (the copies themselves included). | MATCH | GSS:397-402 |
| C102 | 背水一战 | A | +27, +1.5 per event | Sum of own values (9 + growth); each grows +0.5. | MATCH | SC:144, SC:327, SC:391-392 |
| C104 | 红蓝相间 | A | +21 | 7 per triggered source. | MATCH | SC:171, SC:327 |
| C105 | 泾渭分明 | A | +15 | 5 per triggered source. | MATCH | SC:172, SC:327 |
| C107 | 顺藤摸瓜 | A | +60 per qualifying die | +20 per source. | MATCH | SE:49 |
| C108 | 排头兵 | A | first pip x 18 base | `first pip x 6` per source. | MATCH | SC:270 |
| C129 | 屠龙者 | A | +3, +7.5 per boss | Sum of own values; each grows +2.5 per cleared boss stage. | MATCH | SC:327, GSS:385 |
| C132 | 高压锅 | A | +3, +7.5 per pressure challenge | Sum of own values; each grows +2.5 per cleared pressure challenge. | MATCH | SC:327, GSS:386 |
| C133 | 赏金猎人 | A | +12 per boss, +6 per pressure challenge | `sources x (4 on a boss stage + 2 on a pressure challenge)`. | MATCH | GSS:550-552 |
| C134 | 物尽其用 | A | +3, +1.2 per item use | Sum of own values; each grows +0.4 per item use. | MATCH | SC:327, GS:596-601 |
| C135 | 囤积居奇 | A | +75 base per item, +15 per item use | Per source: items held x (25 + own growth); each grows +5 per item use. | MATCH | SC:272, GS:603 |
| C139 | 富甲一方 | A | +3 per 10 gold | `floor(wallet / 10) x 1` per source. | MATCH | SC:319 |
| C141 | 昙花一现 | A | +12, -3 per stage | Per source: 4 - its own cleared-stage count; each copy counts and expires on its own (at 4). Equal to +12 / -3 only for copies bought in the same shop. | MATCH | SC:321, GSS:391-396 |
| C144 | 偶数为王 | A | +12, +0.6 per event | Sum of own values (4 + growth); each grows +0.2. | MATCH | SC:186, SC:327, SC:391-392 |
| C148 | 见好就收 | A | +3 per roll left, +0.3 growth per roll left | Per source: rolls left x 1 + own growth; each grows rolls left x 0.1. | MATCH | SC:323, SC:392 |
| C150 | 渐入佳境 | A | +9 on the 2nd submission, +18 on the 3rd | `previous submissions x 3` per source. | MATCH | SC:324 |
| C152 | 草根逆袭 | A | +3.6 per common card | `alive common cards x 1.2` per source (C152 itself is not common). | MATCH | SC:92, SC:326 |
| C153 | 开门红 | A | +21, +1.5 per event | Sum of own values (7 + growth); each grows +0.5. | MATCH | SC:193, SC:327, SC:391-392 |
| C156 | 绝地反击 | A | +21, +0.9 per event | Sum of own values (7 + growth); each grows +0.3. | MATCH | SC:196, SC:327, SC:391-392 |
| C160 | 回音壁 | A | +75 base per retrigger event | `events x hits x 25` as one whole-hand add. | MATCH | SC:255-256 |
| C161 | 水涨船高 | A | +3, +0.75 per other growing card | Sum of own values (1 + growth); each C161 grows 0.25 x the number of OTHER card instances the submission plan grows (another C161 does not count). | MATCH | SC:327, SC:398-402 |

## 4 Re-check of the trial's doubts (README_W0 "Rule doubts found")

1. C146: confirmed, +1 once (SC:83). The README quotes the second draft ("按多3颗"); the third draft's row is correct.
2. C154: confirmed, one unlock per hand shared (GS:544-547, 587). Third draft correct.
3. C111 / C113: confirmed, picks = min(3 candidates, sources) (GSH:234-235); a diamond with 4 items needs `giftChoices` 4.
4. C36 / C37: confirmed, net delta x first three dice; the table's diamond (all dice, 3) is >= three copies.
5. C49: confirmed, x0.125 for three copies without a 5.
9. Card-count readers: confirmed and extended in 1.3 (C161, C99, enchantments).

## 5 Older documents against the code

- `docs/specs/v11/RULES_DELTA.md` section 4 (multi-copy table of p1.1.0) is out of date for many cards because later versions
  changed them; do not use it for V1.1.6. Rows that now differ in stacking: C03 (said once; the retrigger added in p1.1.5
  stacks), C24 (said once; the per-die +10 stacks), C29 (said once; stacks since p1.1.5), C122 (said +-1 stacking past 5; now
  "set to 5", same result), C123 (said +-1; now +1 / -2 with floor 3), C36 / C37 (first two dice; now three), C115 (2 faces;
  now 3), C124 / C126 (+1; now +2), C34 / C35 (15 points; now 25). Its "只生效一次" rows for C07, C12, C15, C25, C26, C38, C73,
  C117-C119, C127, C140, C146 still hold.
- `docs/specs/v115/RULES_DELTA.md` agrees with the code on every point checked: section 3.1 (C29 per source), 4.3 (C18 colour
  term once), R-05 (C147 min(3, pool) per source), R-04 (C160 one amount), 6.2 (one growth per real instance), 6.5 (C161).
- `docs/specs/v116/DIAMOND_TABLE.md` line 7 says the column was re-checked against the code by W1: this file is that check.
  `docs/specs/v116/RULES_DELTA.md`, which the table refers to, does not exist yet.

## 6 Not determined / limits of this audit

- Nothing was executed. No row is UNSURE, but every statement is a reading of the code, not an observed run.
- Working tree vs commit not verified (git not run); see the file hashes in section 0.
- The fast scorer of the simulator (`tools/balance_sim/Fast.cs`) is a separate implementation and was not audited; the
  repository's own `verify` mode is what ties it to Core.
- Mimic (C41) interactions, debug scenes and boss-modifier interactions other than CapacityDelta / BaseAddHalf were out of
  scope and not checked per card.
- `GameSession.Validation.cs`, `GameSession.Debug.cs`, `GameConfig.cs` and `ConfigValidation.cs` were searched for the
  relevant fields, not read in full.
- Whether the diamond is "stronger" in play (section 1.2, 1.3) is a rules comparison only; no power estimate was made here.
