# Combos comparison (B09, B11)

- current: **p1.1.4**: `artifacts/cache/v115/sim115r4/results/full_base.jsonl` - 1733 rows, 500 hands per row, seed 99 for every row, config `DicePrototype/Assets/Game/Data/P0Config.json` p1.1.4 (sha256 a8808ca509b9), spec sha256 374689efab47
- new: **p1.1.5 D1**: `artifacts/cache/v115/w6/combos/full_p115.jsonl` - 1733 rows, 500 hands per row, seed 99 for every row, difficulty D1, config `tools/balance_sim/candidates/v115_r4_all.json` p1.1.5 (sha256 b580c636618d), spec sha256 9677e053b1d1
- pairs: 1733 (rows matched by entry, phase, role and chosen cards); ratio = new stage total / current stage total
- WARNING: the two files were made from different spec files (sha256 374689efab47 / 9677e053b1d1); pairs are matched by row identity, and a pair whose builds differ in a way the identity does not show (card growth, dice) is still compared

## B09

| measure | count | limit | within |
|---|---|---|---|
| pairs below 0.90 x current | 75 | 90 | yes |
| the same without straight/E, red/L, same/E, fullhouse/E | 14 | 20 | yes |

By the categories of UPDATE_PLAN section 3.6:

| category | entry/phase | below / pairs | lowest ratio | left out of the second B09 count |
|---|---|---|---|---|
| 红组后期 | red/L | 35 / 70 | 0.786 | yes |
| 顺子前期 | straight/E | 11 / 28 | 0.338 | yes |
| 少交 / 留池前期 | few/E, pool/E | 8 / 83 | 0.775 | no |
| 同点 / 葫芦前期 | fullhouse/E, same/E | 15 / 49 | 0.690 | yes |
| 其他 | all other groups | 6 / 1503 | 0.593 | no |

Groups with pairs below 0.90:

| entry/phase | below / pairs | lowest ratio | lowest combo | cards most often in the rows below |
|---|---|---|---|---|
| pair/E | 2 / 28 | 0.832 | C11 2233 + C27 对穿肠 | 2233 2, 对穿肠 1, 成双成对 1 |
| fullhouse/E | 8 / 28 | 0.784 | C82 满堂彩 + C85 三足鼎立 | 三足鼎立 4, 2233 3, 对穿肠 3, 满堂彩 3, 成双成对 3 |
| same/E | 7 / 21 | 0.690 | C31 四平八稳 + C85 三足鼎立 | 三足鼎立 4, 四平八稳 3, 成双成对 3, 对穿肠 2, 得寸进尺 2 |
| straight/E | 11 / 28 | 0.338 | C142 一条龙 + C83 顺水推舟 | 一条龙 6, 顺水推舟 4, 数字多多 3, 顺藤摸瓜 3, 简单顺子 2 |
| scatter/E | 3 / 28 | 0.593 | C06 数字多多 + C80 天生一对 | 散兵游勇 2, 数字多多 1, 大数开路 1, 有也不交 1, 天生一对 1 |
| few/E | 8 / 55 | 0.775 | C149 单刀赴会 + C72 厚积薄发 | 散兵游勇 5, 单刀赴会 3, 有也不交 2, 板凳深度 2, 厚积薄发 2 |
| red/E | 1 / 28 | 0.882 | C45 飘忽不定 + C69 红色共鸣 | 飘忽不定 1, 红色共鸣 1 |
| red/L | 35 / 70 | 0.786 | C146 锦上添红 + C24 我是状元 + C25 红运当头 + C45 飘忽不定 | 首当其冲 20, 锦上添红 20, 我是状元 20, 红运当头 20, 飘忽不定 20 |

## B11 (same/L: 8 dice all showing 6)

| measure | value |
|---|---|
| best current stage total | 617,287,584 (C31 四平八稳 + C87 得寸进尺 + C32 天地大同 + C93 始终如一) |
| best new stage total | 612,582,117 (C31 四平八稳 + C87 得寸进尺 + C32 天地大同 + C93 始终如一) |
| **B11 ratio** = best new / best current (limit >= 0.95) | 0.992, within: yes |
| per pair (35 pairs): lowest / geometric mean / highest ratio | 0.959 / 0.974 / 0.994 |
| pairs below 0.95 | 0 |

