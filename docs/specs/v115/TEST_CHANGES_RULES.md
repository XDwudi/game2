# V1.1.5 规则宿主测试改动登记

每行对应失败清单中的一个用例。参数化测试按输入分行。依据均指向 [RULES_DELTA](RULES_DELTA.md)。计分式中的 B 是基础分，H 是牌型倍率，A 是加成总值。倍率、加成的整数字段以百分之一为单位。

| 编号 | 测试（文件） | 原断言 | 新断言 | 依据 |
| --- | --- | --- | --- | --- |
| R-001 | `CopiesKeepTheirOwnGrowthColourRandomOutcomeAndGoldBudget`（`ControllerScoreTests.cs`） | 得分依次为 4、48、80、15、6、15 | 得分依次为 6、60、100、24、10、25 | §2.1–2.3 |
| R-002 | `CONTENT-C02-hit`（`ControllerScoreTests.cs`） | 得分 18 | 得分 30 | §2.1–2.3 |
| R-003 | `CONTENT-C02-boundary-single`（`ControllerScoreTests.cs`） | 得分 7 | 得分 12 | §2.1–2.3 |
| R-004 | `CONTENT-C03-hit`（`ControllerScoreTests.cs`） | 得分 16 | 得分 30 | §2.1–2.3、§4.5 |
| R-005 | `CONTENT-C03-not-equipped`（`ControllerScoreTests.cs`） | 得分 20 | 得分 28 | §2.1–2.3、§4.5 |
| R-006 | `CONTENT-C03-boundary-single`（`ControllerScoreTests.cs`） | 得分 3 | 得分 10 | §2.1–2.3、§4.5 |
| R-007 | `CONTENT-C06-hit`（`ControllerScoreTests.cs`） | 得分 40 | 得分 58；改名为 `V115_CONTENT-C06-four-distinct` | §2.1–2.3、§4.4 |
| R-008 | `CONTENT-C06-miss-two-distinct`（`ControllerScoreTests.cs`） | 得分 8 | 得分 70；改名为 `V115_CONTENT-C06-two-distinct` | §2.1–2.3、§4.4 |
| R-009 | `CONTENT-C06-boundary-duplicate-with-four-distinct`（`ControllerScoreTests.cs`） | 得分 104 | 得分 152；改名为 `V115_CONTENT-C06-duplicate-with-four-distinct` | §2.1–2.3、§4.4 |
| R-010 | `CONTENT-C08-hit`（`ControllerScoreTests.cs`） | 得分 9 | 得分 18 | §2.1–2.3、§4.3 |
| R-011 | `CONTENT-C08-boundary-one-empty-slot`（`ControllerScoreTests.cs`） | 得分 97 | 得分 150 | §2.1–2.3、§4.3 |
| R-012 | `CONTENT-C09-hit`（`ControllerScoreTests.cs`） | 得分 6 | 得分 10 | §2.1–2.3 |
| R-013 | `CONTENT-C09-not-equipped`（`ControllerScoreTests.cs`） | 得分 2 | 得分 4 | §2.1–2.3 |
| R-014 | `CONTENT-C10-hit`（`ControllerScoreTests.cs`） | 得分 24 | 得分 40 | §2.1–2.3 |
| R-015 | `CONTENT-C10-miss-pip-two`（`ControllerScoreTests.cs`） | 得分 2 | 得分 4 | §2.1–2.3 |
| R-016 | `CONTENT-C10-boundary-contribution-does-not-change-pair`（`ControllerScoreTests.cs`） | 得分 64 | 得分 80 | §2.1–2.3 |
| R-017 | `CONTENT-C11-hit`（`ControllerScoreTests.cs`） | 得分 277 | 得分 90 | §2.1–2.3、§4.1 |
| R-018 | `CONTENT-C11-miss-one-three`（`ControllerScoreTests.cs`） | 得分 22 | 得分 27 | §2.1–2.3、§4.1 |
| R-019 | `CONTENT-C11-boundary-extra-die-allowed`（`ControllerScoreTests.cs`） | 得分 297 | 得分 88 | §2.1–2.3、§4.1 |
| R-020 | `CONTENT-C12-hit`（`ControllerScoreTests.cs`） | 得分 8 | 得分 10 | §2.1–2.3 |
| R-021 | `CONTENT-C12-miss-even-unchanged`（`ControllerScoreTests.cs`） | 得分 7 | 得分 12 | §2.1–2.3 |
| R-022 | `CONTENT-C12-boundary-five-to-six`（`ControllerScoreTests.cs`） | 得分 30 | 得分 42 | §2.1–2.3 |
| R-023 | `CONTENT-C13-hit`（`ControllerScoreTests.cs`） | 得分 13 | 得分 22 | §2.1–2.3 |
| R-024 | `CONTENT-C13-miss-even`（`ControllerScoreTests.cs`） | 得分 5 | 得分 8 | §2.1–2.3 |
| R-025 | `CONTENT-C13-boundary-red-group-uses-original-one`（`ControllerScoreTests.cs`） | 得分 54 | 得分 72 | §2.1–2.3 |
| R-026 | `CONTENT-C14-hit`（`ControllerScoreTests.cs`） | 得分 15 | 得分 30 | §2.1–2.3、§4.3 |
| R-027 | `CONTENT-C14-miss-mixed-parity`（`ControllerScoreTests.cs`） | 得分 6 | 得分 10 | §2.1–2.3、§4.3 |
| R-028 | `CONTENT-C14-boundary-single-one`（`ControllerScoreTests.cs`） | 得分 5 | 得分 12 | §2.1–2.3、§4.3 |
| R-029 | `CONTENT-C17-hit`（`ControllerScoreTests.cs`） | 得分 15 | 得分 24 | §2.1–2.3 |
| R-030 | `CONTENT-C17-miss-four`（`ControllerScoreTests.cs`） | 得分 5 | 得分 8 | §2.1–2.3 |
| R-031 | `CONTENT-C18-hit`（`ControllerScoreTests.cs`） | 得分 48 | 得分 120 | §2.1–2.3、§4.3 |
| R-032 | `CONTENT-C18-miss-unequal`（`ControllerScoreTests.cs`） | 得分 24 | 得分 30 | §2.1–2.3、§4.3 |
| R-033 | `CONTENT-C18-boundary-two-different-pips`（`ControllerScoreTests.cs`） | 得分 54 | 得分 189 | §2.1–2.3、§4.3 |
| R-034 | `CONTENT-C19-hit-min-one`（`ControllerScoreTests.cs`） | 得分 4 | 得分 8 | §2.1–2.3 |
| R-035 | `CONTENT-C19-permanent-sum-no-longer-matters`（`ControllerScoreTests.cs`） | 得分 4 | 得分 8 | §2.1–2.3 |
| R-036 | `CONTENT-C19-miss-min-six`（`ControllerScoreTests.cs`） | 得分 7 | 得分 12 | §2.1–2.3 |
| R-037 | `CONTENT-C20-hit`（`ControllerScoreTests.cs`） | 得分 40 | 得分 82 | §2.1–2.3、§4.5 |
| R-038 | `CONTENT-C20-boundary-last-occupied-not-capacity-slot`（`ControllerScoreTests.cs`） | 得分 7 | 得分 144；改名为 `V115_CONTENT-C20-last-occupied-six-with-empty-slots` | §2.1–2.3、§4.5 |
| R-039 | `CONTENT-DUP-C02x2-multiplier-per-copy`（`ControllerScoreTests.cs`） | 得分 56 | 得分 90 | §2.1–2.3 |
| R-040 | `CONTENT-DUP-C10x2-die-add-per-copy`（`ControllerScoreTests.cs`） | 得分 46 | 得分 77 | §2.1–2.3 |
| R-041 | `CONTENT-DUP-C27x2-base-add-per-copy`（`ControllerScoreTests.cs`） | 得分 110 | 得分 154 | §2.1–2.3 |
| R-042 | `CONTENT-DUP-C64x2-retrigger-per-copy`（`ControllerScoreTests.cs`） | 得分 37 | 得分 60 | §2.1–2.3 |
| R-043 | `CONTENT-DUP-C109x2-middle-retrigger-per-copy`（`ControllerScoreTests.cs`） | 得分 17 | 得分 28 | §2.1–2.3、§4.5 |
| R-044 | `CONTENT-DUP-C84x2-hand-add-per-copy`（`ControllerScoreTests.cs`） | 得分 45 | 得分 57 | §2.1–2.3、§4.1 |
| R-045 | `CONTENT-DUP-C20x2-slot-add-per-copy`（`ControllerScoreTests.cs`） | 得分 64 | 得分 208 | §2.1–2.3、§4.5 |
| R-046 | `CONTENT-DUP-C47x4-count-multiplier-per-copy`（`ControllerScoreTests.cs`） | 得分 47 | 得分 92 | §2.1–2.3 |
| R-047 | `CONTENT-DUP-C12x2-switch-applies-once`（`ControllerScoreTests.cs`） | 得分 8 | 得分 10 | §2.1–2.3 |
| R-048 | `CONTENT-DUP-C03x2-switch-applies-once`（`ControllerScoreTests.cs`） | 得分 16 | 得分 40 | §2.1–2.3、§4.5 |
| R-049 | `CONTENT-DUP-C146x2-red-bonus-applies-once`（`ControllerScoreTests.cs`） | 得分 48 | 得分 64 | §2.1–2.3 |
| R-050 | `Configuration_ContainsExactly71SupportedItemsAnd13Hands2Colors`（`RulesTests.cs`） | 184 项内容、13 个牌型；测试名中的 71 已过时 | 187 项（153 张控制器、13 个道具、11 项服务、10 项改造）；14 个牌型配置；2 个颜色；改名为 `V115_Configuration_Contains187SupportedItemsAnd14Hands2Colors` | §2.3、§5、§9 |
| R-051 | `Score_EqualUpgradedMultipliersPreferHigherStructuralRank`（`RulesTests.cs`） | 用 1 级葫芦和 0 级四条制造平手；选四条，倍率 800，得分 200 | 两者均用 2 级，6 + 2×3.5 = 8 + 2×2.5 = 13；仍选四条；倍率 1300，得分 280 | §2.1–2.3 |
| R-052 | `Trace_GlobalFractionsSurviveEveryControllerAndC20AddsBeforeMultipliers`（`ScoreExplanationTests.cs`） | B=35；逐步 35 → 385/4 → 1155/2 → 5775/4 → 1443；末骰一条 C20 记录；提前取整为 1440 | B=77，红色设为 1 级以保留中间分数；H=15/2；逐步 77 → 1155/2 → 3465 → 17325/2 → 8662；末骰两条 C20 记录；提前取整为 8655 | §2.1–2.3、§4.3、§4.5 |
| R-053 | `Trace_StackedContributionsAddBeforeGlassAndGoldMovesToTheAdditiveLine`（`ScoreExplanationTests.cs`） | 加成行含蓝色 25、黄金 50、C19 250；得分 420 | H 步骤 ×2；加成行仅黄金 50、C19 250；得分 792 | §2.1–2.2 |
| R-054 | `V06-TRIGGER-C06-miss`（`V05RulesTests.cs`） | 两种点数不触发；附魔 +0、零次 | 同样输入触发 C06；附魔 +15、一次；改名为 `V115_TRIGGER-C06-two-distinct` | §4.4 |
| R-055 | `V06-TRIGGER-C20-miss`（`V05RulesTests.cs`） | 未放满，即使末骰为 6 也不触发；附魔 +0、零次 | 同样输入触发 C20；附魔 +15、一次；改名为 `V115_TRIGGER-C20-last-six-with-empty-slot` | §4.5 |
| R-056 | `BaseEnchantIsOncePerCardAndPairAddIsNotPerDieOrMultipliedByGold`（`V05RulesTests.cs`） | B=98；得分 1078 | B 仍为 98；H=5+1，A=1.5；得分 1470 | §2.1–2.3 |
| R-057 | `BoundaryTriggersReadFrozenOriginalAndEffectiveLayers`（`V05RulesTests.cs`） | 末骰贡献 (6+24)×3=90 | 末骰贡献 (6+30)×3=108；再计前读贡献；附魔仍 +15 | §4.5、§4.7 |
| R-058 | `GroupTransferFixedVectors(False,False,True,False,System.Int32[])`（`V05RulesTests.cs`） | 大数来源，标准均匀六面 [116667, 116667, 116667, 216667, 216666, 216666] | [83334, 83333, 83333, 250000, 250000, 250000] | §4.4 |
| R-059 | `GroupTransferFixedVectors(False,False,False,True,System.Int32[])`（`V05RulesTests.cs`） | 小数来源，标准均匀六面 [216667, 216667, 216667, 116667, 116666, 116666] | [250000, 250000, 250000, 83334, 83333, 83333] | §4.4 |
| R-060 | `GroupTransferFixedVectors(True,False,True,False,System.Int32[])`（`V05RulesTests.cs`） | 大数来源，6 点有权重 [103846, 103846, 103846, 203846, 203846, 280770] | [70513, 70513, 70513, 237179, 237179, 314103] | §4.4 |
| R-061 | `GroupTransferFixedVectors(True,False,False,True,System.Int32[])`（`V05RulesTests.cs`） | 小数来源，6 点有权重 [203846, 203846, 203846, 110989, 110989, 166484] | [237180, 237179, 237179, 82418, 82418, 123626] | §4.4 |
| R-062 | `HandbookAlwaysContainsFourteenHandAndTwoColorRowsAndSeparatesTemporaryFormationFromUpgradeEligibility`（`V05RulesTests.cs`） | 散点首行且不可升级；满级对子倍率 1100 | 散点首行且可升级；满级对子倍率 1450；改名为 `V115_HandbookIncludesUpgradeableScatterAndSeparatesTemporaryFormationFromUpgradeEligibility` | §2.3、§9 |
| R-063 | `MissingRepeatedAndExhaustedDonorDigitsMatchReferenceVectors`（`V05RulesTests.cs`） | 六面 1、2、4、4、5、6 的向量 [91667, 91667, 191667, 191667, 216666, 216666] | [41667, 41667, 208333, 208333, 250000, 250000] | §4.4 |
| R-064 | `MultipleMultiplierEnchantmentsUseOneFinalFloor`（`V05RulesTests.cs`） | 两个计分附魔，精确分数 425/4、得分 106 | 原夹具精确分数 200/1；补同测例中带黄金的红蓝对子，两个附魔，B=41、精确分数 1845/4、得分 461 | §2.1–2.3 |
| R-065 | `UnequippedControllersNeverTriggerAndNonSubmitCardsCannotScoreEnchant`（`V05RulesTests.cs`） | 未装备全部不触发；不可计分附魔的装备卡也不触发，并拒绝计分附魔 | 本手只有 C34、C35 各自装备时可触发；计分附魔仍非法；改名为 `V115_UnequippedControllersNeverTriggerAndProbabilityCardsCannotScoreEnchant` | §4.4、§9 |
| R-066 | `AllNewAndReplacementEnchantTicketsMatchIndependentPoolTables`（`V06SourceBoundaryTests.cs`） | 初始抽签 17500，重附魔池 850，重附魔抽签 38750 | 初始抽签 17800，重附魔池 868，重附魔抽签 39500 | §5 |
| R-067 | `C49HalfFactorStillTriggersEnchantIncomeAndFrozenPostPlan`（`V06SourceBoundaryTests.cs`） | 得分 10 | (2+15)×2×1/2=17 | §2.1–2.2 |
| R-068 | `C53PreviewUsesSharedUnknownOwnerRangeAndPreservesExplicitBranch`（`V06SourceBoundaryTests.cs`） | 范围 1–100，冻结分支 56–56 | 范围 2–160，冻结分支 90–90；校验预览不改输入 | §2.1–2.2 |
| R-069 | `ColorSingleDieIndependentAndExcludedFromPrimary`（`V06SourceBoundaryTests.cs`） | 全蓝得分 7，8 级全红得分 33；主牌型为散点 | 全蓝得分 12，H=200；8 级全红得分 87；主牌型均为散点；改名为 `V115_ColorSingleDieAddsToScatterMultiplierAndIsExcludedFromPrimary` | §2.1–2.3 |
| R-070 | `CopiedC45SharesColorButAppliesEachSourceAndPlansOwnerOnce`（`V06SourceBoundaryTests.cs`） | 得分 90 | (18+15)×2×2.5=165 | §2.1–2.2 |
| R-071 | `HandbookUsesMimicAbilitiesAndSeparatesColorFromFourteenHandRows`（`V06SourceBoundaryTests.cs`） | 配置外额外加散点行；全蓝值 125 | 配置正好提供 14 个牌型，散点首行；全蓝颜色项 300，独立颜色行的通用牌型倍率仍为 0 | §2.2–2.3、§9 |
| R-072 | `NetProbabilitySourcesStackAndSaturate(2,System.Int32[])`（`V06SourceBoundaryTests.cs`） | 两净来源 [66667, 66667, 66667, 266667, 266666, 266666] | 两净来源已耗尽 50% 供体质量；[0, 0, 0, 333334, 333333, 333333] | §4.4 |
| R-073 | `NetProbabilitySourcesStackAndSaturate(3,System.Int32[])`（`V06SourceBoundaryTests.cs`） | 三净来源 [16667, 16667, 16667, 316667, 316666, 316666] | 三净来源仍受同一上限；[0, 0, 0, 333334, 333333, 333333] | §4.4 |
| R-074 | `NumericConfigKeysPreserveValuesAndRejectMissingUnknownOrWrongTypes`（`V06SourceBoundaryTests.cs`） | C11 数字键复写到 `requiredCounts.pip2` 并保留 3，拒绝缺项、未知键、错误类型 | 改写后保留 401，`minPairKinds` 为 2，仍拒绝缺项、未知键、错误类型；改名为 `V115_C11ConfigPreservesGrowthValueAndRejectsMissingUnknownOrWrongTypes`。补注（第 5 轮后逐段核对登记时补写）：旧用例还顺带检查 `PrepareJsonForUnity` 把 `requiredCounts` 的数字键 `"2"`、`"3"` 改写成 `pip2`、`pip3`。p1.1.5 起没有卡带 `requiredCounts`（`ConfigJsonContract` 里 C11 的参数是 `minPairKinds`、`growthStart`、`growthEvent`），带它的配置在改写之前就被结构校验拒绝，这段改写已不会生效，所以新用例不再测它；拒绝缺项、未知键、错误类型三条仍在 | §4.1 |
| R-075 | `V111_AdditiveCard_AddsItsTableValue(C06,1R,2B,3B,,300)`（`V111ScoringTests.cs`） | 加成 300 | 三种点数，基础分 +36；改为 `V115_C06_AddsBasePointsPerDistinctPip` | §4.4 |
| R-076 | `V111_AdditiveCard_AddsItsTableValue(C06,1R,1B,2B,,0)`（`V111ScoringTests.cs`） | 未触发、无加成 | 两种点数仍触发，基础分 +24；改为 `V115_C06_AddsBasePointsPerDistinctPip` | §4.4 |
| R-077 | `V111_AdditiveCard_AddsItsTableValue(C11,2B,2B,3B,3B,6R,,800)`（`V111ScoringTests.cs`） | 加成 800 | H 加值 400，合计 800，成长 +100；改为 `V115_HandGrowthCard_AddsItsCurrentValueToTheHandMultiplier` | §2.3、§4.1、§6.2 |
| R-078 | `V111_AdditiveCard_AddsItsTableValue(C74,2B,3R,pool=1R+6B,400)`（`V111ScoringTests.cs`） | 只给加成 400 | 加成 400，并乘 3/2；改为 `V115_C74_AddsAndMultipliesWhenPoolCoversSubmission` | §4.2 |
| R-079 | `V111_AdditiveCard_AddsItsTableValue(C75,2B,rollsUsed=1,450)`（`V111ScoringTests.cs`） | 加成 450 | 起始成长值 700 | §4.3 |
| R-080 | `V111_AdditiveCard_AddsItsTableValue(C77,2B,rolls=0,250)`（`V111ScoringTests.cs`） | 加成 250 | 起始成长值 400 | §4.3 |
| R-081 | `V111_AdditiveCard_AddsItsTableValue(C81,2R,5R,,800)`（`V111ScoringTests.cs`） | 加成 800 | H 加值 500，合计 750，成长 +100；改为 `V115_HandGrowthCard_AddsItsCurrentValueToTheHandMultiplier` | §2.1–2.3、§4.1、§6.2 |
| R-082 | `V111_AdditiveCard_AddsItsTableValue(C82,2B,2B,2B,5R,5R,,450)`（`V111ScoringTests.cs`） | 加成 450 | 葫芦触发因子 4/1；改为 `V115_ConvertedMultiplierCard_UsesItsTableFactor` | §4.2 |
| R-083 | `V111_AdditiveCard_AddsItsTableValue(C83,1R,2B,3B,4R,5B,,600)`（`V111ScoringTests.cs`） | 加成 600 | H 加值 2000，合计 3000，成长 +150；改为 `V115_HandGrowthCard_AddsItsCurrentValueToTheHandMultiplier` | §4.1、§6.2 |
| R-084 | `V111_AdditiveCard_AddsItsTableValue(C86,1R,1R,2B,2B,3B,3B,,800)`（`V111ScoringTests.cs`） | 加成 800 | 三个对子种类触发因子 4/1；改为 `V115_ConvertedMultiplierCard_UsesItsTableFactor` | §4.2 |
| R-085 | `V111_AdditiveCard_AddsItsTableValue(C102,2B,left=1,450)`（`V111ScoringTests.cs`） | 加成 450 | 起始成长值 900 | §4.3 |
| R-086 | `V111_AdditiveCard_AddsItsTableValue(C104,2R,3B,4R,,450)`（`V111ScoringTests.cs`） | 加成 450 | 加成 700 | §4.4 |
| R-087 | `V111_AdditiveCard_AddsItsTableValue(C105,2R,3R,4B,,300)`（`V111ScoringTests.cs`） | 加成 300 | 加成 500 | §4.4 |
| R-088 | `V111_AdditiveCard_AddsItsTableValue(C106,2B,6R,2B,,250)`（`V111ScoringTests.cs`） | 加成 250 | 加成 400，首尾各再计 1 次 | §4.4 |
| R-089 | `V111_AdditiveCard_AddsItsTableValue(C149,3B,,800)`（`V111ScoringTests.cs`） | 加成 800 | 单骰触发因子 3/1；改为 `V115_ConvertedMultiplierCard_UsesItsTableFactor` | §4.2 |
| R-090 | `V111_AdditiveCard_AddsItsTableValue(C153,2B,ordinal=0,450)`（`V111ScoringTests.cs`） | 加成 450 | 起始成长值 700 | §4.3 |
| R-091 | `V111_AdditiveCard_AddsItsTableValue(C139,2B,wallet=69,300)`（`V111ScoringTests.cs`） | 加成 300 | 六档金币 × 100 = 加成 600 | §4.4 |
| R-092 | `V111_AdditiveCard_AddsItsTableValue(C147,2B,pool=1R+2B+3B,180)`（`V111ScoringTests.cs`） | 加成 180 | 三颗留池骰 × 120 = 加成 360，首颗提交骰再计 3 次 | §4.4 |
| R-093 | `V111_AdditiveCard_AddsItsTableValue(C150,2B,ordinal=3,600)`（`V111ScoringTests.cs`） | 加成 600 | 前三次提交 × 300 = 加成 900 | §4.4 |
| R-094 | `V111_AdditiveCards_ThatCountCardsAndSlots`（`V111ScoringTests.cs`） | C152 两张常见卡加 120 | 两张常见卡加 240 | §4.4 |
| R-095 | `V111_AdditiveZone_SpecExampleScores1200AndARetriggerOnlyChangesTheBase`（`V111ScoringTests.cs`） | H=300，C105 加成 300，A=700，得分 1200、1680 | H=400，C105 加成 500，A=900，得分 2000、2800；改名为 `V115_AdditiveZone_Scores2000AndARetriggerOnlyChangesTheBase` | §2.3、§4.4 |
| R-096 | `V111_BaseCard_AddsItsTableValue(C20,1R,2B,3B,4R,6B,,40)`（`V111ScoringTests.cs`） | C20 基础分 40 | 末骰计 (6+30)×2，基础分 82 | §4.5、§4.7 |
| R-097 | `V111_BaseCard_AddsItsTableValue(C80,1R,1B,6B,,38)`（`V111ScoringTests.cs`） | C80 基础分 38 | 最靠左的 1 和一颗 6 各再计一次，基础分 45 | §4.5 |
| R-098 | `V111_BaseCard_AddsItsTableValue(C135,2B,inv=1,17)`（`V111ScoringTests.cs`） | C135 基础分 17 | 一件道具加 25，基础分 27 | §4.4、§6.4 |
| R-099 | `V111_BaseCards_ThatReadTheSixPermanentFacesAndHandOrRetriggerCards`（`V111ScoringTests.cs`） | 三条触发 C84、四条触发 C85，H 分别 600、1200；C83 加成 600 | 三条和四条分别不触发，H 为 600、900；葫芦两张均触发，H 为 1400；C83 计入 H=3000，成长 +150；改名为 `V115_BaseCards_ThatReadTheSixPermanentFacesAndHandOrRetriggerCards` | §2.3、§3.1、§4.1、§6.2 |
| R-100 | `V111_C137_StarPipPerRealCardSharedByItsMimic`（`V111ScoringTests.cs`） | 四种场景加成系数为每颗 +100，得分 54、64、96、32 | 每颗 +200 且每个来源再计一次，得分 212、280、495、105；模仿的所有者仍是 c2 | §2.3、§4.4 |
| R-101 | `V111_C155_SevenDiceScoreAndC138BudgetAndC53Tickets`（`V111ScoringTests.cs`） | 七骰得分 960，C138 单次购买得分 6 | 七骰得分 864，C138 单次购买得分 10；金币与 C53 票值照旧 | §2.1–2.3 |
| R-102 | `V111_C156_TriggersStrictlyBelowHalfTheFrozenTarget(321,160,True)`（`V111ScoringTests.cs`） | 低于目标一半时加成 500，得分 30 | 仍低于同一目标的一半，起始成长值 700，得分 40 | §4.3 |
| R-103 | `V111_C156_TriggersStrictlyBelowHalfTheFrozenTarget(2430,1214,True)`（`V111ScoringTests.cs`） | 低于目标一半时加成 500，得分 30 | 仍低于同一目标的一半，起始成长值 700，得分 40 | §4.3 |
| R-104 | `V111_C19_SmallestPipOneOrTwo`（`V111ScoringTests.cs`） | 修改点数后成对，得分 50 | 对子 ×2.5，10×2.5×2.5 向下取整为 62 | §2.3 |
| R-105 | `V111_C43_ClampsAtLevel12ByTheRealLevel`（`V111ScoringTests.cs`） | 零等级减益下 H=200 | 真实 12 级仍不可升级，计分的 H=250+100=350 | §2.1–2.3、§7 |
| R-106 | `V111_C49_TwoCopiesAddPerFiveOrHalveTwiceWithoutAFive`（`V111ScoringTests.cs`） | 五点分支有颜色加成 25，得分 145；无五点分支得分 1 | 五点分支加成只有两笔 C49，得分 245；两个减半因子使无五点分支得分 2 | §2.1–2.3 |
| R-107 | `V111_Colour_IsAnAdditiveBonusByLevel(2B,all_blue,3,175,5)`（`V111ScoringTests.cs`） | 3 级蓝色加成 175，得分 5 | H 颜色项 400，H=500，A=0，得分 10；改为 `V115_Colour_IsAHandMultiplierTermByLevel` | §2.1–2.3 |
| R-108 | `V111_Colour_IsAnAdditiveBonusByLevel(2R,all_red,12,650,15)`（`V111ScoringTests.cs`） | 12 级红色加成 650，得分 15 | H 颜色项 1950，H=2050，A=0，得分 41；改为 `V115_Colour_IsAHandMultiplierTermByLevel` | §2.1–2.3 |
| R-109 | `V111_Colour_IsAnAdditiveBonusByLevel(2B,all_blue,0,25,2)`（`V111ScoringTests.cs`） | 0 级蓝色加成 25，得分 2 | H 颜色项 100，H=200，A=0，得分 4；改为 `V115_Colour_IsAHandMultiplierTermByLevel` | §2.1–2.3 |
| R-110 | `V111_Colour_IsAnAdditiveBonusByLevel(2R,all_red,0,50,3)`（`V111ScoringTests.cs`） | 0 级红色加成 50，得分 3 | H 颜色项 150，H=250，A=0，得分 5；改为 `V115_Colour_IsAHandMultiplierTermByLevel` | §2.1–2.3 |
| R-111 | `V111_Colour_ZeroLevelsKeepsLevel0AndNoRedClearsOnlyTheColourBonus`（`V111ScoringTests.cs`） | 零等级红色加成 50，得分 3；禁红清空颜色加成 | 零等级红色 H 项 150，得分 5；禁红清空 H 颜色项，黄金仍在 A；改为 `V115_Colour_ZeroLevelsKeepsLevel0AndNoRedClearsOnlyTheColourTerm` | §2.1–2.3、§7 |
| R-112 | `V111_Config_VersionContentAndCardIdentity`（`V111ScoringTests.cs`） | p1.1.4、结构 10、150 张、184 项、C159 非法、24 张唯一卡 | p1.1.5、结构 11、153 张、187 项、C159–C161 合法且 C162 非法、25 张唯一卡（加 C159） | §4.2、§5、§9 |
| R-113 | `V111_Explanation_RejectsAnInconsistentAdditiveBreakdown(total)`（`V111ScoringTests.cs`） | 基线四条含颜色，改总值后拒绝 | 基线三条（黄金、卡牌、附魔），改总值后仍拒绝 | §2.1 |
| R-114 | `V111_Explanation_RejectsAnInconsistentAdditiveBreakdown(amount)`（`V111ScoringTests.cs`） | 基线四条含颜色，以索引 1 改黄金金额后拒绝 | 基线三条，以索引 0 改黄金金额并同步总值后仍拒绝 | §2.1 |
| R-115 | `V111_Explanation_RejectsAnInconsistentAdditiveBreakdown(order)`（`V111ScoringTests.cs`） | 基线四条含颜色，倒序后拒绝 | 基线三条，倒序仍拒绝 | §2.1 |
| R-116 | `V111_Explanation_RejectsAnInconsistentAdditiveBreakdown(missing)`（`V111ScoringTests.cs`） | 基线四条含颜色，删除第四条附魔后拒绝 | 基线三条，删除第三条附魔并同步总值后仍拒绝 | §2.1 |
| R-117 | `V111_Explanation_RejectsAnInconsistentAdditiveBreakdown(colour)`（`V111ScoringTests.cs`） | 基线四条含颜色，改 `colorAdd100` 后拒绝 | 基线三条，伪造颜色加成并同步总值后仍拒绝；改为 `V115_Explanation_RejectsColourInTheAdditiveBreakdown` | §2.1、§9 |
| R-118 | `V111_FacePlans_C36AndC37TouchTheFirstThreeDiceAndNameEverySource`（`V111ScoringTests.cs`） | 满栏时 C36 改造索引为空 | 满栏仍改造首三颗，索引 [0, 1, 2] | §4.6 |
| R-119 | `V111_GoldFace_AddsHalfPerSubmittedFaceAndNoLongerDoublesTheDie`（`V111ScoringTests.cs`） | 黄金两条前有颜色加成 25；精确分数 1521/80，得分 19 | 加成只有两条黄金；精确分数 169/5，得分 33 | §2.1–2.3 |
| R-120 | `V111_GoldFace_StaysInTheAdditiveZoneUnderPipsOnlyAndOnASealedDie`（`V111ScoringTests.cs`） | B39、B05 的加成 75；得分 3、0；测试名沿用已移除的 PipsOnly | 按现行 B39 基础分减半和 B05 封最高骰测试；两种均加成 50，得分 6、0；改名为 `V115_GoldFace_StaysInTheAdditiveZoneUnderBaseAddHalfAndOnASealedDie` | §2.1–2.3、§7 |
| R-121 | `V111_Growth_C54ReadsItsMultiplierAndPlansGrowthOrHalving`（`V111ScoringTests.cs`） | 保留 C54 因子 7/4，得分 17 | 4×(2.5+1)×7/4 向下取整为 24 | §2.1–2.3 |
| R-122 | `V111_Growth_ValueIsStartPlusCatchUpPlusGrownPart`（`V111ScoringTests.cs`） | 加成行含颜色 25；C56 得分 8、9 | 加成行只有 C56；成长前后各得 16、17 | §2.1–2.2 |
| R-123 | `V111_GrowthHalf_HalvesOnlyTheGrownPartWhileScoring`（`V111ScoringTests.cs`） | 加成行含颜色 25；C56 得分 4 | 加成行只有 C56 的 122；得分 8 | §2.1–2.2、§7 |
| R-124 | `V111_HandHalf_FloorsTheHundredthsOfTheHandMultiplier`（`V111ScoringTests.cs`） | 原夹具 H=275，减半为 137，B=200、得分 274 | 用 C84 构造奇数百分单位 H=651，减半仍向下取整为 325，B=200、得分 650 | §2.3、§4.1、§7 |
| R-125 | `V111_MultiplierCard_HasItsTableFactor(C103,2B,perm=5,)`（`V111ScoringTests.cs`） | 5 颗永久骰时没有因子 | 5 颗永久骰时因子 3/2 | §4.2 |
| R-126 | `V111_RedGroup_SpecExampleWithTheFourRedGroupCards`（`V111ScoringTests.cs`） | 四种分支得分 33、33、63、24；C69 活跃和未触发时点数和 21、11 | C24 使红 1 每次多计 10；四种分支得分 63、63、153、32；点数和 51、21 | §2.1–2.3、§4.6–4.7 |
| R-127 | `V111_Score_SpecSection14WorkedExample`（`V111ScoringTests.cs`） | H=800，A=150，得分 3060、1530 | H=950，A=100，得分 2907、1453 | §2.1–2.3 |
| R-128 | `V112_BaseAddHalf_HalvesEachAddRoundedDownAndKeepsPipsMultipliersAndTheRollBonus`（`V112BossModifierTests.cs`） | 无减益和基础分减半得分 370、190 | B 仍为 148、76，H=3.5；得分 518、266 | §2.1–2.3、§7 |
| R-129 | `V112_BaseAddHalf_HalvesGrowthBaseCardsButNotTheRetriggerOrTheUnusedRolls`（`V112BossModifierTests.cs`） | 成长基础分含剩余投掷分的夹具得分 17；再计夹具得分 20 | H=2；14×2=28 和 16×2=32 | §2.1–2.2、§7 |
| R-130 | `V112_Config_HasThe31ModifiersWithWindowsAndHints`（`V112BossModifierTests.cs`） | p1.1.4，结构 10 | p1.1.5，结构 11；保留 31 项减益检查 | §7、§9 |
| R-131 | `V112_LevelsDown_CanChangeTheScoringGroupAndLeavesTheUpgradeCapToTheRealLevel`（`V112BossModifierTests.cs`） | 三条 4 级降至 1 级改变选组，得分 180、120；B35 对子倍率 350 | 三条 3 级降至 0 级仍改变选组，得分 168、112；B35 对子倍率 450 | §2.1–2.3、§7 |
| R-132 | `V112_LevelsDown_ReadsHandsAndColoursThreeLevelsLowerButNeverBelowZero`（`V112BossModifierTests.cs`） | 减等级后同点 650、颜色加成 75，得分 170；无减益得分 499，低等级对子得分 20 | 同点 800、颜色 H 项 200，得分 150；无减益得分 262，低等级对子得分 28 | §2.1–2.3、§7 |
| R-133 | `V112_MultiplierHalf_HalvesEveryCardFactorAboveOneOnly`（`V112BossModifierTests.cs`） | 减益、无减益得分 12、18 | H=2，得分 20、30；保留系数断言 | §2.1–2.2、§7 |
| R-134 | `V112_MultiplierHalf_LeavesTheItemFactorAndMarksHalvedStepsInTheExplanation`（`V112BossModifierTests.cs`） | 道具不减半的例子得分 12 | 道具因子仍 ×2，得分 20；保留标注断言 | §2.1–2.2、§7 |
| R-135 | `V112_PipFlip_ReadsThePoolFlippedAndLeavesPrintedPipReadersAlone`（`V112BossModifierTests.cs`） | 翻面后基础分 37 得分 46；明星加成 100 | H=2，得分 74；明星加成 200 并再计一次 | §2.1–2.2、§4.4 |
| R-136 | `V112_PipFlip_TurnsEveryFaceUpPipIntoSevenMinusItBeforeTheOtherPipChanges`（`V112BossModifierTests.cs`） | 翻面后蓝对子得分 45；C144 翻面全偶数得分 63 | 对子得分 63；C144 翻面全偶数得分 120 | §2.1–2.3、§4.3 |
| R-137 | `V112_SealHighest_ComparesEffectivePipsAndKeepsGoldAndRetriggers`（`V112BossModifierTests.cs`） | C12 改点后形成对子，得分 20；C67 仅再计被封骰，黄金加成合计 75，得分 3 | 有效点相同形成对子得分 28；C67 两骰都再计，黄金加成合计 50，得分 12 | §2.1–2.3、§4.5、§7 |
| R-138 | `V112_SealHighest_SealsTheOneHighestDieAndTheLeftmostOnATie`（`V112BossModifierTests.cs`） | 封最高骰后保留对子得分 27 | B=11，H=3.5，向下取整为 38 | §2.1–2.3、§7 |
