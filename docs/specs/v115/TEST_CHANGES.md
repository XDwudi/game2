# V1.1.5 测试改动登记

规则：不删测试、不降阈值、不缩范围。钉住 p1.1.4 规则、数值或文字的断言逐条改写或退役，在此登记原断言、新断言与依据（[RULES_DELTA](RULES_DELTA.md) 小节）。新期望值都按新规则手算核对过（算式写在测试注释里）；与实现不一致时先查实现，不改期望值。

## 登记表

| 编号 | 测试（文件） | 原断言 | 新断言 | 依据 |
| --- | --- | --- | --- | --- |
| T-001 | 读关卡目标的用例：`V111ScoringTests`（配置反例）、`V112BossModifierTests`（`target` 反例）、`ItemAndSaveTests`、`V10SessionTests`、`V111ShopTests`、`V111StageTests`、`V112GoldenUnlockTests`、`V112SessionTests`、`V113SessionTests` 的夹具与断言 | `cfg.stages[i].normalTarget` / `riskTarget`；字面量 160、320、480、500、800 等 | `cfg.StageNormalTarget(难度, i)` / `StageRiskTarget`；字面量改为 D1 的值或由配置算出 | §8.2 目标只在 `difficulties` 里 |
| T-002 | `V08BalanceTests.V08_StageCurveStartsAt160EndsAt7MillionAndEveryStageIsHigherThanTheLast` | 单条曲线的四个钉值、步长 1.10–2.80、高压 1.5 倍 | 改为 `V115_DifficultyCurvesFollowTheShapeRules`：五档 × 24 关的步长、偶数、1.5 倍、同关随档位不降，一至四档前六关不高于 p1.1.4、一至三档逐档更松、五档第 2–6 关高于四档。数值留给 W6，不钉值 | §8、方案 §5.1、V115-B03、V115-D07 |
| T-003 | `V08BalanceTests.V08_SalePriceIsHalfTheListPriceRoundedDownAndNeverBelowOne` | 检查对数 125 × 6 + 25 × 4 | 128 × 6 + 25 × 4（三张新卡都可附计分附魔） | §5 |
| T-004 | 以“五颗红 4”或单颗蓝骰为参照手的会话与规则用例（`V08`、`V06`、`V09`、`V10`、`V111Shop`、`V111Stage`、`V112`、`V113` 共约 40 处） | 1620、810、4050 等 | 颜色进牌型倍率：五颗红 4 = 20 × (12 + 1.5) × 4.5 = 1215；单颗蓝骰 = 点数 × (散点 1 + 全蓝 1)；减益、道具、成长卡按同一参照手重算 | §2.1、§2.2 |
| T-005 | `V06SessionTests.V06_InitialZeroWalletAndSchema4SeparateColorLevels`、`V111ShopTests.V111_ANewRunIsTheCurrentSchemaAndOlderSavesAreRefused` | 存档结构 10、13 个牌型等级、p1.1.4、拒绝结构 9 / 11 | 结构 11、14 个牌型等级（含散点）、p1.1.5；拒绝结构 10 / 12、p1.1.4 存档；新增拒绝未知难度与缺少难度 | §8.3、§9 |
| T-006 | `V09SessionTests.V09_PoolCardsScoreFromTheDiceLeftBehind` | 卡牌倍率 3/2，得分 1181 | 空城计另乘 1.5：9/4，得分 2953 | §4.2 |
| T-007 | `V09SessionTests.V09_C97ComparesAgainstExactlyHalfTheTarget` | 目标 160，一半 80；低于一半与恰好一半两手 | D1 第 1 关 120，一半 60；低于一半：一颗蓝 5 = 10；恰好一半：三颗 4（红蓝蓝）= 12 × 5 = 60。断言目标为 120 | §8、§2.3 |
| T-008 | `V09SessionTests.V09_C68AndC102OnlyActOnTheLastSubmissionOfTheStage` | 谢幕只在最后一次提交触发 | 改为 `V115_C68ActsOnTheFirstAndTheLastSubmissionAndC102OnlyOnTheLast`：第一次与最后一次都再计，中间一次不触发；背水一战 +9 只在最后一次 | §4.5 C68、§4.3 C102 |
| T-009 | `V111StageTests` 的绝地反击三个用例 | 目标 160 / 320 / 480 / 5500 / 8800，加成 +5 | D1 目标 120 / 240 / 360 / 4000 / 6400，加成 +7（成长起始值） | §4.3 C156、§8 |
| T-010 | `V111StageTests` 的客串明星三个用例、`V111ShopTests.V111_TheHoarderCountsAKeyRingAsOneItemWhateverItsUses` | 客串明星每颗 +1、不再计；囤积居奇每个道具 +15 | 客串明星每颗 +2 且这颗再计 1 次；囤积居奇每个道具 +25 | §4.4 |
| T-011 | `V111ShopTests.V111_TheUniqueListIsTheTwentyFourMultiplierCards` | 24 张唯一卡 | 改名 `V115_TheUniqueListIsTheTwentyFiveMultiplierCards`，加 C159 | §4.2、O-01 |
| T-012 | `V113SessionTests.V113_C158CountsEveryRetriggerOfAnUnsealedDieAndC94PerDie` | 1.1^4 = 14641/10000 | 1.12^4 = 614656/390625 | §4.2 C158 |
| T-013 | `V05SessionTests.V05_ProbabilityControllersUseSameFinalVectorAsActualRoll` | 大数致胜 +15 点的六面概率 | +25 点：1–3 点各 1/12，4–6 点各 1/4；余下 1 个单位按面编号给 F01 | §4.4 C34 |

## 实现修正（测试发现的缺陷）

| 编号 | 发现于 | 缺陷 | 修正 |
| --- | --- | --- | --- |
| F-001 | `V05SessionTests.V05_C29ShortensTheStraightThatTheNotPlayableQuoteReads` | 商店“现在打不出”的报价直接读简单顺子的参数（现在是下限 2），而不是叠加后的所需长度 | `GameSession.Shop` 改用 `HandEvaluator.RequiredStraightLength`；测试原断言 (4, 4) 不变 |

## 待办（依赖其他工作包）

- `V05SessionTests.V05_ShopInterleavesIdAndEnchantmentWithFrozenReferenceVectors`、`V111ShopTests.V111_CycleThreeShelfMatchesTheIndependentReferenceVectors` 的 8 组货架向量：等 W4 独立参考按 153 张卡重算后替换（不取 C# 的输出）。
- `ItemAndSaveTests.TwentyFourStageFlowSupportsEightRiskBranchesAndNoFinalShop`：固定构筑在 D1 第 23 关（高压 6,300 万）只打出约 4,190 万。等 W6 定稿曲线后按定稿目标调整构筑，保持“每关都能过、八个高压分支、终关不进商店”的检查不变。
- 规则宿主里钉住 p1.1.4 数值的用例（`ControllerScoreTests`、`V111ScoringTests`、`ScoreExplanationTests`、`RulesTests`、`V06*`、`V112BossModifierTests`）与四组黄金用例：等 W4 的 `GoldenScoresV115.json` 到位、C# 与独立参考对拍一致后改写。
