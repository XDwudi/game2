# V1.1.2 测试改动登记

规则规格：[RULES_DELTA](RULES_DELTA.md)。每一条都说明为什么改、改成什么；没有为了让实现通过而放宽的断言。

## W3（2026-11-28，规则层与会话层）

### 退役（规则已删除）

| 测试 | 理由 | 替代 |
| --- | --- | --- |
| `V10SessionTests.V10_MustFillRejectsAShortSubmissionAndAcceptsAFullRow` | B01 满员删除（§3.5） | — |
| `V10SessionTests.V10_TheTaxTakesOneGoldPerSubmittedDieDownToZero(10,5)`、`(3,0)` | B03 苛税删除 | — |
| `V10SessionTests.V10_NoRewardVoidsTheStageRewardButKeepsInterest` | B04 白干删除 | — |
| `V10SessionTests.V10_TheTollTakesHalfTheGoldRoundedDownOnEntry` | 旧 B12“入关失去一半金币”删除 | `V112SessionTests` 的两条过路费测试 |
| `V10SessionTests.V10_GrowthFreezeStopsEveryGrowthValueForTheStageIncludingItsSettlement` | B07 停滞删除 | — |
| `V10SessionTests.V10_HandDowngradeLowersThePrimaryHandAfterAnyUpgrade` | 旧 B24“永久降级”删除 | `V112BossModifierTests` 的两条 LevelsDown、`V112SessionTests` 的会话计分 |
| `V10SessionTests.V10_CapacityModifiersShrinkTheSubmitRow(B34,,3)`、`(B34,C22,5)` | B34 不再减提交栏（§4.6） | 新增 `(B10,C22,6)`；独木桥见 `V112SessionTests` 两条 |
| `V111StageTests.V111_GrowthFreezeSkipsTheHalvingTheGrowthAndTheC141Countdown` | B07 删除 | — |
| `V111StageTests.V111_B29DisablesOnlyTheFirstRareCardOfTheRowAndTheTalismanClearsTheList` | B29 改为 MultiplierHalf（§4.5） | `V112BossModifierTests` 两条凡人；破咒符清空本手名单见下 |
| `V111ScoringTests.V111_Modifiers_B29DisablesOnlyTheLeftmostRareCardAndB25TheLeftmostTwo` | 按位置失效删除 | `V112_HandDisableCandidates_AreTheLiveCardsInRowOrderWithoutTheStageList`（含养成卡免位的原断言） |

### 改名并改写

| 原名 → 新名 | 改动 |
| --- | --- |
| `V111StageTests.V111_TheDisabledListIsFrozenAfterAltarAndScapegoatAndBeforeTheOtherStageStartAbilities` → `V111_ThePerHandDrawComesAfterTheAltarAndTheStageStartAbilities` | 本关名单恒空；第一手的抽取在祭坛、明星点数与雇佣兵之后（裁定 A10），用固定票验证顺序 |
| `V10SessionTests.V10_StageStartControllersActLeftToRightAndDisabledOnesDoNot` → `V10_StageStartControllersActLeftToRightBeforeAnyPerHandDisable` | 缴械部分：入关技能先于每手抽取，被第一手抽中的雇佣兵已经加了骰子（A10） |
| `V10SessionTests.V10R_ADisabledControllerKeepsItsGrowthValueThroughRollsItemsClearsAndSettlement` → `V10R_ADisabledControllerDoesNotGrowInItsHandButActsAtTheSettlement` | 本手失效的卡在本手的投掷、道具里不成长；关末结算不属于任何一手，过关成长、首领成长与昙花一现倒数照常（A10） |
| `V10SessionTests.V10R_DisabledEconomyCardsPayNothingAndTheGlassRiskDoesNotDependOnTheCards` → `V10R_EconomyCardsPayAtTheSettlementAndTheGlassRiskDoesNotDependOnTheCards` | 铁饭碗与赏金猎人在结算时照常付钱（A10）；玻璃部分不变 |
| `V111StageTests.V111_C125NeedsARealEffectiveUnfrozenInstanceAtTheSettlement` → `V111_C125GrowsAtTheSettlementWhateverTheLastHandDisabledAndAMimicHasNoState` | 停滞部分随 B07 删除；缴械部分改为“结束本关的那一手抽中了抛光匠，结算时它仍成长一次”（A10）；模仿部分不变 |
| `V111ShopTests.V111_ANewRunIsSchemaEightAndOlderSavesAreRefused` → `V111_ANewRunIsTheCurrentSchemaAndOlderSavesAreRefused` | 结构 9、规则 p1.1.2；拒绝结构 8 与 p1.1.1 的档 |

### 改写期望（名字不变）

| 测试 | 改动 |
| --- | --- |
| `V10SessionTests.V10_DisabledControllersHaveNoAbilityBudgetOrEnchantButStayInPlace` | 改用每手失效（固定票指定失效的卡）；本手投掷次数按失效后计算；提交次数入关时已定，不受本手失效影响（A03）；稀有卡部分随 B29 删除；模仿两种情况的期望按 1 件失效重算 |
| `V10SessionTests.V10_EnchantSilenceStopsBudgetEnchantsAndScoreEnchants` | 万籁俱寂部分：附魔静默 + 本手失效 1 件（固定票指定），得分仍为 9450 |
| `V10SessionTests.V10_TheTalismanRestoresBudgetsTargetAndDisabledCardsAndKeepsEarlierItemBonuses` | 厚墙 750 → 800（×1.6）；破咒符清空本手名单 |
| `V10SessionTests.V10_ThePreviewQuotesBudgetsTargetAndDisabledCardsForTheBossThatIsComing` | 厚墙 750 → 800；缴械的入关报价不再有本关失效名单 |
| `V10SessionTests.V10_CycleViewShowsTheThreeStagesOfTheCycleWithModifierLootAndProgress` | 厚墙 750 → 800 |
| `V10SessionTests.V10_RollModifiersChangeTheBaseBudget(B32,C78,…)` | 孤掷每手 1 → 2 次投掷 |
| `V10SessionTests.V10_TheFixedRollBudgetStillAcceptsTheExtraRollItem` | 2 + 1 = 3（原 1 + 1 = 2） |
| `V10SessionTests.V10R_TheTalismanTakesTheTargetFromTheConfigurationAndRechecksTheQualifiedFlag` | 厚墙 ×3/2 → ×8/5 |
| `V111StageTests.V111_C156ReadsTheTargetActuallyInForce_BossPercentThenThePlainTargetOnceLifted` | 6000 → 6400；半分线 2999/3000 → 3199/3200 |
| `V111StageTests.V111_TheAltarGrowsByTheConfiguredBasePriceOfItsVictimEvenWhenTheBossThenDisablesIt` | 失效来自第一手的抽取（固定票抽中祭坛），抽取对象是祭坛吃掉邻居后的卡列 |
| `V111StageTests.V111_ADisabledC137StoresItsStarPipAndTheTalismanNeedsNoDraw` | 第一手抽中第一张客串明星；得分 20 与 40 不变 |
| `V111StageTests.V111_ADebugSceneGivesStarPipsExplicitlyAndACopyOfADisabledC137AddsNothing` | 场景用 `handDisabledControllerIds` 自己给出本手失效的两张卡；应用场景不抽票 |
| `V111StageTests.V111_ADisabledC53DrawsNoTicket` | 第一手抽中第一张错乱乘积（固定票） |
| `V111ShopTests.V111_CopiesAndMimicsShareOneFreeUnlockAndADisabledCardGivesNone` | 缴械部分改为第一手抽中回心转意（固定票） |
| `V06SessionTests.V06_InitialZeroWalletAndSchema4SeparateColorLevels` | 存档结构 8 → 9 |
| `V08BalanceTests.V08_StageCurveStartsAt160EndsAt7MillionAndEveryStageIsHigherThanTheLast` | 第 24 关 700 万 → 1,150 万（**暂定值**，W6 校准后再改为定稿值；名字随之改） |
| `V111ScoringTests.V111_Config_RejectsOldKeysMissingContentAndChangedLists` | “B29 数量改 2 应被拒绝”改为“B25 数量改 0 应被拒绝”（B29 不再读数量） |
| `V111ScoringTests.V111_Config_VersionContentAndCardIdentity` | 版本 p1.1.2 / 结构 9；卡牌部分不变 |

### 新增

- `Tests/EditMode/Rules/V112BossModifierTests.cs`：21 条（12 个测试 + 9 个配置拒绝用例），全部手算：出头鸟、削级、凡人、釜底抽薪、乾坤颠倒、每手失效候选、配置窗口与拒绝。
- `Tests/EditMode/Session/V112SessionTests.cs`：12 条：窗口抽取（300 个种子按规格独立重放周期计划流）、贿赂重抽、每手抽取与重抽、无候选不抽票、读档不重抽、破咒符清空并归还投掷、过路费（首投免费、收费、钱不够拒绝且状态不变、遥控骰子收费、破咒符解除）、独木桥（递减、锁定与提交两处拒绝、1 颗、破咒符解除）、会话里的计分减益、调试场景、存档校验。

### 待 W4

规则宿主里 106 条黄金样例对拍仍按 p1.1.1 的样例文件运行，涉及已删除或换机制的减益，等 W4 用独立参考实现重新生成样例后再改指新文件。宿主结果（2026-11-28）：规则 4002 条通过 3896、失败 106（全部是 `V09/V10/V11/V111GoldenTests` 与 `ScoreExplanationTests.Trace_EveryOtherP111GoldenInputAlsoRebuildsStepByStep`）；会话 618/618。
