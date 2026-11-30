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

（已由下面的 W4b 改指 `GoldenScoresV112.json`。）

## W4b（2026-11-28，C# 与独立样例对拍）

交接包：[W4b](briefs/W4B_GOLDEN_GLUE.md)；备注：[W4B_NOTES](W4B_NOTES.md)。样例文件 `GoldenScoresV112.json`（2,215 条计分 = 新增 90 + p1.1.1 输入原样带入 2,125；纯函数 53 条；钥匙串 13 条）。p1.1.1 样例移到 `tools/balance_sim/baseline/GoldenScoresV111.p1.1.1.json`，C# 不再读它。没有改任何期望值，没有放宽比较；计分比较的字段与归一化与 p1.1.1 相同。

带入的旧输入在新文件里的编号是 `V111-` 加 p1.1.1 的编号（如 `V111-L08-G001`）。按旧文件分组的测试用例名保留最初的编号（`GOLD-G001`、`GOLD09-N001`、`GOLD10-P001`、`GOLD11-C01-two_hit`、`TRACE-G001`、`ART07_RECEIPT_G001` 不变）；逐条对拍整份文件的用例名随新编号变化。

### 退役（输入的减益已删除，RULES_DELTA §3.5）

| 测试 | 条数 | 理由 |
| --- | --- | --- |
| `V10GoldenTests.GoldenV10_EveryExpectedFieldMatchesTheIndependentReference` 的 `GOLD10-P096`、`P246`–`P251`、`P262`–`P265`、`P350`–`P358`、`P367`–`P371`、`P386`、`P388`–`P390` | 29 | 输入用 B01/B03/B04/B07/B08/B14/B15/B18/B23，生成器剔除（W4-01） |
| `V111GoldenTests` 的 `GOLD111-` 用例里上面 29 条与 `GOLD111-Q039`、`Q231`、`Q263` | 32 | 同上；其余 2,125 条改名见下 |
| `V111DisplayTests.DisplayV111_ShownFactorsMultiplyToTheScoreBeforeTheFloor` 的同样 32 条（`DISPLAY111-<p1.1.1 编号>`） | 32 | 同上 |

### 改名并改写

| 原名 → 新名 | 改动 |
| --- | --- |
| `V111GoldenTests.cs` → `V112GoldenTests.cs`（`.meta` 随之移动；`V111Json`/`V111GoldenCase`/`V111Golden`/`V111GoldenTests` → `V112Json`/`V112GoldenCase`/`V112Golden`/`V112GoldenTests`） | 读 `GoldenScoresV112.json`；三部分（`cases`、`functions`、`unlock`）都读入；带入输入的 `derivedFrom`（文件、p1.1.1 编号与来源、更早的来源）读成字段 |
| `GoldenV111_EveryExpectedFieldMatchesTheIndependentReference`（`GOLD111-<id>`，2,157 条）→ `GoldenV112_EveryExpectedFieldMatchesTheIndependentReference`（`GOLD112-<id>`，2,215 条） | 逐字段比较不变（33 个字段、计划的 19 个字段、手算 `handChecks`）。2,125 条为带入的旧输入（`GOLD112-V111-…`），90 条新增（`GOLD112-Y001`…`Y090`） |
| `GoldenV111_FileIsTheP111SetWithAtLeast2157UniqueCases` → `GoldenV112_FileIsTheP112SetWith2215UniqueCases` | 下限改为新文件的实际数：新增 ≥ 90；带入恰为 2,125 = 2,157 − 32；按 p1.1.1 来源：p0.8.0 160、p0.9.0 257、p1.0.0 416、p1.1.0 455、矩阵 573、p1.1.1 新增 264（来源 `evidence/v112/rules/golden-provenance.json`）；带入文件是基线目录里的那一份、游戏数据里已没有旧文件；没有用退役减益的输入；`functionCounts`、`unlockCount` 与实际一致 |
| `GoldenV111_EveryCaseCarriesTheFullExpectedFieldSet` → `GoldenV112_…` | 不变 |
| `GoldenV111_EveryChangedCardHasTriggeredAndUntriggeredCases` → `GoldenV112_EveryP111ChangedCardKeepsTriggeredAndUntriggeredCases` | 改读带入的 p1.1.1 矩阵（`v111Source = matrix`）；卡单、122 张卡与判定不变（p1.1.2 不改卡牌） |
| `GoldenV111_HandCheckedCasesAndEveryBossModifierArePresent` → `GoldenV112_…` | 手算样例 ≥ 263 → ≥ 90，且只在新增样例上（带入的输入不带 `handChecks`）；31 个减益都出现 |
| `GoldenV111_ReaderKeepsNullEmptyAndNestedValuesApart`、`GoldenV111_ComparisonNoticesAWrongAMissingAndAnUnknownField`、`GoldenV111_ChangingAnySingleExpectedFieldIsNoticed` → `GoldenV112_…` | 不变（样本取新增样例的第一条等） |
| `ScoreExplanationTests.Trace_EveryOtherP111GoldenInputAlsoRebuildsStepByStep` → `Trace_EveryOtherP112GoldenInputAlsoRebuildsStepByStep` | 在新文件除 160 条 p0.8.0 输入以外的全部 2,055 条上运行（原 ≥ 1,992） |

### 改指新文件（名字不变）

| 测试 | 改动 |
| --- | --- |
| `RulesTests.Golden_All21Fields_Plan14_AndNoMutation`（`GOLD-`，160） | 读带入的 L08 输入 |
| `RulesTests.GoldenFile_HasExactly160UniqueCases` | 同上；另断言编号 `V111-L08-Gnnn`、来源 `GoldenScores.p0.8.0.json` |
| `RulesTests.GoldenJson_PreservesNullEmptyAndNonemptyGroupIdsExactly` | 只换读入器类名 |
| `RulesTests.GoldenJson_AllOriginalNullTokensAreAccountedFor` | 允许 null 的地方按新文件的字段说明扩充：`derivedFrom.origin`（p1.1.1 新增与矩阵样例没有更早来源）；`functions` 里 `relaxDistance`（只在 `allRemaining` 时）、不抽票的 `ticket`、不带颗数的 `requestedDice`/`accepted`；`unlock` 里没有回心转意、拒绝或换手时的 `source`、免费撤回的 `usesBefore`/`usesAfter`。每一处都逐条核对条件，总数仍须等于原文里的 null 个数（4,097） |
| `RulesTests.Score_RejectsEmptyDuplicateOverCapacityAndInvalidLevels` | 模板改为 `V111-L08-G001` |
| `ScoreExplanationTests.Trace_All160GoldenOutputsAndEveryArithmeticLinkRemainExact`（`TRACE-`，160） | 读带入的 L08 输入 |
| `V09GoldenTests` 的 `GOLD09-`（257）与 `GoldenV09_FileCoversEveryScoringNewControllerBothTriggeredAndPresent` | 读带入的 L09 输入；下限 257 不变 |
| `V10GoldenTests` 的 `GOLD10-`（416）、`V10_DisabledControllersPlanNoGrowthNoColourRotationAndNoRandomRedraw`、`GoldenV10_FileCoversEveryNewScoringControllerAndEveryScoringModifierEffect` | 读带入的 L10 输入；下限 445 → 416；“每个减益都出现”对 B40（p1.1.2 新增，p1.0.0 输入不可能有）改为在整份文件里找，并断言它确实不在 L10 输入里（出现时要求删掉这条例外） |
| `V11GoldenTests` 的 `GOLD11-`（455）与 4 条覆盖测试 | 读带入的 L11 输入与矩阵；配置版本断言 p1.1.1 → p1.1.2；下限 455 不变 |
| `PresentationTests.AllFrozenGoldenReceiptsAdaptWithoutMutationOrBudgetOverflow`（`ART07_RECEIPT_`，160） | 读带入的 L08 输入 |
| `V111DisplayTests.DisplayV111_ShownFactorsMultiplyToTheScoreBeforeTheFloor`（`DISPLAY111-<id>`） | 读新文件全部 2,215 条（用例名随新编号：`DISPLAY111-Y001`、`DISPLAY111-V111-L08-G001`…） |
| `PresentationValidation.csproj` | 编译项 `V111GoldenTests.cs` → `V112GoldenTests.cs` |
| `tests/test_v112_golden.py::test_case_count_floor_and_sources` | 带入样例的来源标签从写死的 `"GoldenScoresV111.json"` 改读 `golden.SOURCE_VECTORS.name`（文件移走后标签随文件名变为 `GoldenScoresV111.p1.1.1.json`）；断言的数不变 |

### 新增

- `V112GoldenTests.GoldenV112_RuleFunctionMatchesTheIndependentReference`：53 条（`GOLD112-FN-WC-01`…`RT-12`），把 `functions` 每条喂给 `ControllerRules.WindowCandidates`、`HandDisableCandidates`、`SubmissionDiceLimit`、`RollToll` 逐字段比较（字段对应见备注第 3 节）。
- `V112GoldenTests.GoldenV112_RuleFunctionVectorsHaveUniqueIdsAndTheDocumentedFields`、`GoldenV112_RuleFunctionComparisonNoticesAChangedValueInEveryComparedField`：纯函数样例的形状与比较的自检（每个被比较字段改一个值恰好多报一条）。
- `V112GoldenTests.GoldenV112_EveryNewScoringEffectHasEffectNoneStackAndMimicCasesAndTheGameAgrees`：5 个新计分效果各有 effect/none/stack/mimic 样例（样例自带的标签）；只有一个效果的减益，解除减益后 effect 样例的分数必须变、none 样例必须不变。
- `Tests/EditMode/Session/V112GoldenUnlockTests.cs`（新文件，`.meta` 新 GUID）：`GoldenV112_UnlockVectorReplaysInTheSession` 13 条（`UK-01`…`UK-13`，共 27 条命令）在会话里重放并比较；`GoldenV112_UnlockVectorsAreTheThirteenOfTheFileWithTheDocumentedFields`、`GoldenV112_UnlockComparisonNoticesAChangedValueInEveryField` 两条自检。

### 条数

| 宿主 | W4b 之前 | W4b 之后 | 变化 |
| --- | --- | --- | --- |
| 规则 | 4,002（失败 106） | 4,087（失败 0） | +90 新增计分 +53 纯函数 +3 新测试 −32 退役（`GOLD111-`）−29 退役（`GOLD10-`） |
| 会话 | 618（W3 记录） | 633（失败 0） | +15（钥匙串） |
| 表现（`PresentationValidation`） | 2,419（失败 53，全是 `DISPLAY111-`） | 2,477（失败 0） | +90 −32 |
| Python `tests.test_v112_golden` | 23（失败 1：`test_check_files_match_the_generator`，规格 §7.2 在 `7e9971f9` 改过） | 23（失败 0） | 0 |

## W7（2026-11-28，界面）

规格：[W7 交接包](briefs/W7_UI.md) U1–U12、[RULES_DELTA](RULES_DELTA.md) §8。以下 EditMode / PlayMode 测试只在 Unity 里运行，W7 未启动 Unity（交接包要求），全部由协调者在 W9 串行运行；W7 只做了 .NET 编译检查。

### 退役（规则已删除）

| 测试 | 理由 | 替代 |
| --- | --- | --- |
| `V10PlayModeTests.PLAY_V11_RewardHintsMatchTheActiveStageAndItsCardIncome` 的用例 `CheckRewardHint11(5007, 2, "B03", …)` | B03 苛税删除（§3.5），没有按骰扣钱的减益了 | 经济类首领由同一测试的 B12 用例与 `V112BossPlayModeTests.PLAY_V112_U5_…` 覆盖 |
| 同一测试里 B04 白干的“本关不发过关奖励和剩余提交奖励。”断言（`voided`、`suppressed` 两支） | B04 删除，界面已没有这句提示（`DrawSettle11` 的 `NoReward` 分支删除） | 其余用例照常断言正常奖励文字与 `rewardVoided` 为假 |

### 改写期望（名字不变）

| 测试 | 改动 |
| --- | --- |
| `V10PlayModeTests.PLAY_V10_BossStageDisablesCardsShowsItsModifierAndPaysLootInTheShop` | B25 改为每手随机失效 1 件：入关前不再提示失效、没有卡读“首领关将失效”；入关后本关名单为空、本手名单 1 件，只有那张卡读“本手失效”；提交快照冻结这一张、它不在触发名单里；得分按失效的是哪张卡手算三种情况（C13 → 10584、C50 → 4914、C46 → 4536，原 2106 是 C50 与 C46 同时失效）。战利品部分不变 |
| `V10PlayModeTests.PLAY_V11_RewardHintsMatchTheActiveStageAndItsCardIncome` | 四个 B04 用例改用 B02 徒手（第 1 周期窗口内，破咒符仍可用，替罪羊照常）；B12 用例改为“入关不扣钱，钱包仍为 40”（原为入关减半到 20）；`rewardVoided` 恒为假 |
| `V10PlayModeTests.PLAY_V10_HandbookListsTheCycleRulesAndTheBossOfThisChapter` | B07 停滞删除，本章首领改为 B25；新增断言：“失效的卡牌”一行为 U4 的新文字，本章首领一行以“\n应对：”+ hint 结尾（U1） |
| `V10PlayModeTests.PLAY_V10_EveryBossModifierReadoutIsUncoveredAndFitsItsBoxDuringAStage` | 只改注释（39 → 31 个减益），断言不变 |
| `W25BossEmblemPlayModeTests.PLAY_V25_InstalledBossEmblemsOnFourRealScreens` | B08 禁顺删除，乘法族改由 B24 削级代表；观察数仍为 120 |
| `V13CardTemplatePlayModeTests.PLAY_V13_CT01_CT02_CardGalleryInBothThemesAtTwoTextSizes`（`W13GalleryChecks`） | 卡牌图鉴的失效卡读“本手失效”（原“本关失效”）；图鉴第 6 种徽标由“首领关将失效”换成“右邻失效” |
| `V13CardTemplatePlayModeTests.PLAY_V13_ValueAndWarningBadgesAreDistinctInEveryTheme`（`W13Warnings`） | 警示徽标集合加入“本手失效”、去掉“首领关将失效”（U2、U3） |
| `V11PlayScreenW11bPlayModeTests.PLAY_V11_W11b_HintsBreakAtBalancedPunctuationWithoutOrphans`（`W11bHints`） | 去掉 B01 满员的提示；加入过路费拒绝（单独、接“按“提交”计分。”、接“点选要留下的骰子…”）、“过路费：−2 金币”、独木桥拒绝（单独、接“先取消多选的骰子。”）与“首领减益：稳稳分数 本手失效”，同样要求两行以内、平衡、无孤字 |
| `V24ScreenWalkPlayModeTests.PLAY_V24_SC16_SE04_*`（`ShopAndStages24`） | B25 首领关前的入关提示只断言“祭坛”，有替罪羊时另断言“替罪羊”，否则断言不含“失效”（原断言含“失效”）；截图名不变 |
| `V24AppendixPlayModeTests.PLAY_V24_TX06_MatrixChapterAndLoot` | 扩充：31 个减益在关卡情报卡上逐条读出“应对：”+ hint（按画出的字形，滚动、遮罩与截断照原规则判） |
| `V21WrapTests.FW11_AllShortTextsFitAcrossThemesAndReportEveryBreak` | 减益数 39 → 31；首领卡标题的档位词改为“开胃/考验/难关/终局”；新增 31 条 hint 的“stage-select-hint”排版（424 宽、19.5 × 字号，`V21WrapMatrix.HintPrefix`），并要求每个主题 100/150% 都有 |
| `W17SettlementMaskImportTests.EveryConfiguredBossUsesAnInstalledFamilyIncludingFinalBosses` | 减益数 39 → 31；新增：已删除的 9 个编号不再映射徽记族，B40 属 seal |
| `V10PersistenceTests.SAVE_V10_CyclePlanBossStageFaceChangesAndGiftGroupsSurviveARealJsonRoundTrip` | B25 不再有本关失效名单：调试场景用 `handDisabledControllerIds` 给出本手的 C50、C46（调试局不受 `amount` 限制），断言本关名单为空、本手名单经真实 JSON 往返不变（读档不重抽）；快照仍冻结 2 件、触发 2 件，其余不变 |
| `V111DisplayTests.DisplayV111_SpecExampleOpensTheBonusLineIntoItsEntries` | 合成的首领整手因子把已删除的 B01 换成仍会减半的 B26（只是来源编号，数值不变） |

### 新增

`Tests/PlayMode/V112BossPlayModeTests.cs`：9 条 PlayMode 测试。每条都按画出来的字形判“看得见”：文字没被截断、每个字都有可见字形、字形在所在表面的画框里（在滚动视口里时也在视口里），并且没有被之后画的不透明图、环的描边或其他文字压住（同一屏或同一对话框里先画的文字也算）。截图与报告写到 `artifacts/cache/v112/w7/<宽>x<高>/`，需在 1920×1080 与 1280×720 各跑一次。

| 测试 | 覆盖 |
| --- | --- |
| `PLAY_V112_U1_BossCardsPrintTheirHintWhole` | U1：最长的常规与终局首领卡和 B40，关卡情报与选关页各 6 主题 × 100/150%，“应对：…”整段可见且不小于 19.5；首领图鉴（本章首领一行）以 hint 结尾且可见；四个档位各一个减益在关卡卡标题上读“首领减益 · 开胃/考验/难关/终局”，悬停给出 hint |
| `PLAY_V112_U2_ACardOffForTheHandSaysSo` | U2：缴械 6 主题 × 100/150%、万籁俱寂默认主题，本手失效的卡读“本手失效”、警示色、变暗、可见，其余卡不读；悬停说明整句可见 |
| `PLAY_V112_U4_EffectRecordsOfTheNewModifiersReadInWords` | U4：`ControllerDisabledForHand` 与 `RollTolled` 的效果文字 |
| `PLAY_V112_U5_TheTollIsOnTheRollButtonAndAShortWalletStopsIt` | U5：主按钮与次按钮两种投掷按钮上“−2 金”在按钮面内、与按钮文字不相压，6 主题 × 100/150%；1 金币时投掷不可用、提示与悬停给出 `TollRefused`、点击被会话拒绝且钱包与次数不变；付费后提示“过路费：−2 金币”、钱包少 2 |
| `PLAY_V112_U6_TheSubmissionLimitStandsBesideTheTray` | U6：独木桥上一手 4 颗时“本次最多 3 颗”在提交栏上沿、可见、不压格子，6 主题 × 100/150%；选 4 颗时锁定按钮不可用读“最多锁 3 颗”、提示以 `ShrinkingRefused` 开头；会话拒绝锁定的通知文字即 `ShrinkingRefused`；第一手不显示 |
| `PLAY_V112_U7_LevelsReadLowerAreNamed` | U7：削级 6 主题 × 100/150%、打回原形默认主题：牌型表 5 级一对读“本关按 2 级计算”、2 级三条读“本关按 0 级计算”、0 级不读，颜色页同理，与行内其他文字不相压；得分明细的牌型步骤注明一次 |
| `PLAY_V112_U8_HalvedStepsAreMarked` | U8：釜底抽薪下三颗奇数骰的就要奇数加值与稳稳分数各标“（减半）”（共 4 条），凡人下蓝色疯狂的倍率标一次；得分抽屉与逐步明细都数一遍；减半步骤不再被当作卡牌注记 |
| `PLAY_V112_U9_FlippedPipsAreTaggedOnEveryThrownDie` | U9：乾坤颠倒 6 主题 × 100/150%（10 颗骰两主题），骰池与提交栏每颗已掷骰都有“按 x 计”、可见、不压骰身与“已选”标签；预计牌型按换算后的点数（1、1 → 一对 6）。U10：出头鸟预览只封印最左的 6，封印标记只在那一格 |
| `PLAY_V112_U11_ColourRowsOfTheShopAreWhole` | U11：商店全蓝（0 级）与全红（3 级）两行 6 主题 × 100/150% 读“1 级 · 加成 +0.75”“4 级 · 加成 +2.5”，两行以内、在价格按钮左侧的行框内可见、“加成”不拆行；悬停保留“Lv.0 → Lv.1 · 加成 +0.25 → +0.75” |

U3（失效预告与调序提示删除）由上表 `V10PlayModeTests` 与 `V24ScreenWalkPlayModeTests` 的改写覆盖；U12 的筹码名字让位顺序由现有 `V11PlayScreenW11bPlayModeTests` 的筹码行检查（W11bAssertChipRow）与 `W9bLayoutPlayModeTests.PLAY_W9B_BrokenGlassLeadsTheSummaryAndIsNeverCut` 覆盖，未新增专门断言。

## W6（2026-11-28，校准）

| 测试 | 改动 |
| --- | --- |
| `V112BossModifierTests.V112_Config_HasThe31ModifiersWithWindowsAndHints` | 窗口按 W6 实测改：打回原形 3–6 → 3–5、乾坤颠倒 2–4 → 2–2；每周期基本候选 8/16/15/12/8/6/5 → 8/15/14/11/8/5/5（窄门 1–2 → 1–1 也在其中）。理由见 RULES_DELTA §3.1 表下的说明 |
| `V08BalanceTests.V08_StageCurveStartsAt160EndsAt7MillionAndEveryStageIsHigherThanTheLast` | 第 15 关（首领关）26 万 → 32 万，第 24 关目标 1,150 万（暂定）→ 1,720 万（W6 第 t2 轮）。2026-11-29 第 t4 轮：第 11 关（高压关）5.8 万 → 6.4 万、第 15 关 32 万 → 30 万（普通、高压关目标改动的理由见 W6_CALIBRATION 的“首领关占失败”一节）。名字里的“7Million”是历史名，按 W3 一节的约定定稿后再改名 |

## W3 复核（2026-11-28，只读复核后的修正）

| 测试 | 改动 |
| --- | --- |
| `V112SessionTests.V112_TheTalismanKeepsTheStageBudgetsOfACardDisabledForTheHand` | 新增：复核 D1。缴械第一手抽中增加提交（+1 格）或多交一手（+1 次）后用破咒符，提交栏仍为 6、提交次数仍为 4（旧代码给 7 和 5）。把修正改回旧代码时本条失败 |
| `V112SessionTests.V112_TheSettlementQuoteCountsTheCardDisabledForTheHandLikeTheSettlement` | 新增：复核 D2。达标后下一手抽中赏金猎人，“现在结束”的报价与实际结算都给首领赏金 4。把修正改回旧代码时本条失败 |

## 独木桥第二版：黄金样例（2026-11-29）

理由：B34 独木桥重新设计，`ShrinkingSubmissions`（每次提交颗数少于上一次）删除，改为 `BestHandOnly`（每次有效提交后本关得分取 `max(本关得分, 这一手的得分)`）。依据 RULES_DELTA §3.3、§3.5 末段、§4.6（第二版）、§9；用户 2026-11-29 决定“Redesign it again”（重新设计）。样例由独立生成器 `tools/v112_golden.py` 按 §4.6 重写后重生成；备注见 [W4B_NOTES](W4B_NOTES.md) 第 9 节。会话测试的改动不在本节（另由协调者登记）。

### 退役（规则已删除）

| 测试 / 样例 | 条数 | 理由 |
| --- | --- | --- |
| `V112GoldenTests.GoldenV112_RuleFunctionMatchesTheIndependentReference` 的 `GOLD112-FN-SL-01`…`SL-12`（`functions.submissionDiceLimit`） | 12 | `ShrinkingSubmissions` 与 `ControllerRules.SubmissionDiceLimit` 删除 |
| `tests/test_v112_golden.py::test_section_4_6_shrinking_submissions_example` | 1 | 同上；由下面的 `test_section_4_6_best_hand_only_example` 取代 |

### 新增

| 测试 / 样例 | 条数 | 内容 |
| --- | --- | --- |
| `V112GoldenTests.GoldenV112_RuleFunctionMatchesTheIndependentReference` 的 `GOLD112-FN-SS-01`…`SS-20`（`functions.stageScoreAfter`） | 20 | 喂给 `ControllerRules.StageScoreAfter(before, hand, active)`，比较 `score`。§4.6 例（400、900、600 → 400、900、900；对照的累加 1,900；第二手 1,000 达标）、第一手、更高、相等、更低、零分、按数值不按字符（9 与 10）、不生效时累加、破咒符解除后累加、超过 64 位的比较与相加（2^63、2^64、10^20） |
| `tests/test_v112_golden.py::test_section_4_6_best_hand_only_example` | 1 | §4.6 例逐手断言、相等 / 零分 / 大数 / 解除后累加、非规范输入被拒绝、每条 `SS-` 样例的期望等于 `max` 或和 |
| `tests/test_v112_golden.py::test_b34_is_a_session_effect_and_scores_like_a_plain_stage` | 1 | B34 的效果是 `BestHandOnly`、属于会话效果、白名单里没有 `ShrinkingSubmissions`；B34 的计分样例去掉减益后期望不变 |

### 改写（名字不变）

| 测试 | 改动 |
| --- | --- |
| `V112GoldenTests.GoldenV112_FileIsTheP112SetWith2215UniqueCases` | 函数样例种类 `submissionDiceLimit` → `stageScoreAfter`；函数样例总数下限 53 → 62（21 + 9 + 20 + 12）。计分样例数不变 |
| `V112GoldenTests.GoldenV112_RuleFunctionVectorsHaveUniqueIdsAndTheDocumentedFields` | 前缀 `SL-` → `SS-`，下限 12 → 20；新增：三个分数是规范十进制串（不是 JSON 数字）、至少一条超过 64 位 |
| `V112GoldenTests.GoldenV112_RuleFunctionComparisonNoticesAChangedValueInEveryComparedField` | 只随种类表变化（`stageScoreAfter` 比较 1 个字段 `score`） |
| `RulesTests.GoldenJson_AllOriginalNullTokensAreAccountedFor` | 删 `submissionDiceLimit` 的 null 许可（`requestedDice`、`accepted`）；`stageScoreAfter` 不含 null |
| `tests/test_v112_golden.py` 的 `test_hand_checks_fail_when_the_rules_are_wrong`、`test_coverage_check_notices_a_missing_case`、`test_config_contract_is_enforced` | 加：按字符比较或不生效也取较大者时手算核对报错；去掉“大数”样例时覆盖检查报缺；B34 配回 `ShrinkingSubmissions` 时配置检查报错 |
| 计分样例 `Y090`（`GOLD112-Y090`） | 只改说明（“只限制提交颗数” → “只在提交后改本关得分的更新方式”），输入与期望不变 |

### 条数

| 宿主 | 之前 | 之后 |
| --- | --- | --- |
| 规则 `RulesNUnitValidation` | 没有基线实测：改动前的工作树里 `Core` 已删除 `SubmissionDiceLimit`，旧对拍编译不过；4,096 − 20 + 12 = 4,088 只是推算 | 4,096，失败 0（2026-11-29 实测） |
| Python `tests.test_v112_golden` | 23 条（改动前没有运行；同一时刻生成器 `verify` 实测在配置检查处停下：“effect codes outside the whitelist: ['BestHandOnly']”“B34 effects ['BestHandOnly'], rules text ['ShrinkingSubmissions']”） | 24，失败 0（实测） |

## 独木桥第二版：会话层与界面（2026-11-29，主实施者）

用户 2026-11-29 对独木桥选择“Redesign it again”。第一版（`ShrinkingSubmissions`：每次提交比上一次少一颗）实测终局损失 94%，删除；第二版 `BestHandOnly`：本关得分取单手最高分（RULES_DELTA §4.6）。

### 退役（规则已删除）

| 测试 | 理由 |
| --- | --- |
| `V112SessionTests.V112_EachSubmissionMustHoldFewerDiceThanTheLastUntilOneIsLeft` | 提交颗数上限、`ShrinkingRefused`、`MaxDiceThisSubmission` 删除；由下面两条取代 |
| `V112SessionTests.V112_TheTalismanLiftsTheShrinkingLimitAndAPlainStageNeverHasOne` | 同上 |
| `PLAY_V112_U6_TheSubmissionLimitStandsBesideTheTray` | “本次最多 n 颗”标签删除；由 `PLAY_V112_U6_TheBestHandRuleIsNamedWhereTheStageScoreShows` 取代 |

### 改名并改写

| 旧名 | 新名 | 改动 |
| --- | --- | --- |
| `V112_ADebugSceneCarriesTheHandListAndTheLastSubmissionWithoutDrawing` | `V112_ADebugSceneCarriesTheHandListWithoutDrawing` | 去掉 `lastSubmittedDiceCount`；改为：独木桥场景从场景的本关得分 50,000 开始，交一手较低的分（断言 0 < 这一手 < 50,000），本关得分仍是 50,000 |
| `V112_ValidationRejectsAHandListOrALastCountThatCannotHappen` | `V112_ValidationRejectsAHandListThatCannotHappen` | 去掉上一次提交颗数的三条拒绝；加“正式局本关失效名单非空”的拒绝 |

### 新增

| 测试 | 内容 |
| --- | --- |
| `V112_TheStageKeepsOnlyItsBestSingleHand` | 一颗红 4（0 < x < 1,620）→ 本关 x；五颗红 4 → 1,620（不是 x + 1,620）；再一颗红 4 → 仍是 1,620 |
| `V112_OnlyOneHandAtTheTargetClearsAndTheTalismanBringsBackTheSum` | 目标 2,000：两手 1,620 本关仍是 1,620、未达标；首掷前用破咒符时同样两手累加到 3,240、达标；普通关两手 3,240 |
| `V112_ValidationRejectsABestHandStageScoreAboveTheRunRecord` | 正式局终局首领独木桥：本关得分 = 本局最高单手 + 1 时读档被拒，原状态可读 |
| `PLAY_V112_U6_TheBestHandRuleIsNamedWhereTheStageScoreShows` | 六套主题 × 100%/150%：得分框里“本关只算最高一手”（100% 不缩写）完整可见、不压得分与目标；关卡面板“一手要打到”加目标；公式行“本关最高一手”；悬停给短句；普通首领关三处都是原文字。**还没有在 Unity 里跑** |

### 变异检查（会话宿主，2026-11-29 实测）

| 变异 | 失败 |
| --- | --- |
| `Submit` 总是累加 | 上面 3 条会话测试（场景、最高一手、只有一手达标） |
| `StageScoreAfter` 总是取较大者 | 22 条（其中 `V112_OnlyOneHandAtTheTargetClearsAndTheTalismanBringsBackTheSum` 与 21 条旧版测试） |
| 删去独木桥得分上限校验 | `V112_ValidationRejectsABestHandStageScoreAboveTheRunRecord` |

条数：退役 2、新增 3、改名改写 2，净增 1 条。改动后会话宿主 636 条全部通过、表现宿主 2,477 条全部通过（2026-11-29 实测；改动前没有单独跑条数基线）。

## 万籁俱寂第二版：黄金样例（2026-11-29）

理由：B37 万籁俱寂由 `EnchantSilence` + `DisableRandomPerHand`（amount 1）改为 `EnchantSilence` + `SealHighest`（amount 0）。依据 RULES_DELTA §3.3 B37 行、§3.5 末段“万籁俱寂第二版”、§4.1、§4.4（只剩 B25）、§9 新的“万籁俱寂”一行；用户 2026-11-29 选“附魔失效 + 出头鸟”。样例由独立生成器 `tools/v112_golden.py` 重生成（子代理按规格写期望，写完后才读 C#）；备注见 [W4B_NOTES](W4B_NOTES.md) 第 10 节。

### 退役（规则已删除）

| 测试 / 样例 | 条数 | 理由 |
| --- | --- | --- |
| `V112GoldenTests.GoldenV112_EveryExpectedFieldMatchesTheIndependentReference` 的 `GOLD112-Y084`（“万籁俱寂 附魔静默且本手抽中第 3 张”，标签“万籁俱寂:静默与本手失效”） | 1 | B37 不再每手失效；编号不复用，`Y085`–`Y090` 不变 |
| `V111DisplayTests.DisplayV111_ShownFactorsMultiplyToTheScoreBeforeTheFloor` 的 `DISPLAY111-Y084`（表现宿主，读全部计分样例） | 1 | 同上 |

### 新增

| 测试 / 样例 | 条数 | 内容 |
| --- | --- | --- |
| `GOLD112-Y091`…`Y095` | 5 | B37 第二版，全部手算：静默与封印同时（252）、并列取最左（228）、封印黄金面骰（60）、再计（27）、不占栏位照常（567）；去掉任一效果分数都变 |
| `DISPLAY111-Y091`…`Y095`（表现宿主） | 5 | 随样例文件自动增加 |
| `tests/test_v112_golden.py::test_b37_second_version_silences_enchantments_and_seals_the_highest_die` | 1 | B37 配置与规格表项、Y084 不复用、Y091–Y095 名单为空且两个效果都改变分数、五条的手算算术与关键字段 |

### 改写期望（名字不变）

| 测试 / 样例 | 改动 |
| --- | --- |
| `GOLD112-V111-Q258`、`GOLD112-V111-L10-P295`、`P296`、`P297`、`P422`、`P445`；`GOLD10-P295`、`P296`、`P297`、`P422`、`P445`；表现宿主 `DISPLAY111-` 的同名 6 条 | 输入不变；期望按第二版重算（多了封印）：282 → 252、517 → 462、34 → 24、282 → 252、183 → 129、188 → 0；`derivedFrom.notes` 由“只抽 1 件”改为“p1.1.2 正式局没有失效名单” |

### 改名并改写 / 改写

| 测试 | 改动 |
| --- | --- |
| `V112GoldenTests.GoldenV112_FileIsTheP112SetWith2215UniqueCases` → `GoldenV112_FileIsTheP112SetWith2219UniqueCases` | 新增样例下限 90 → 94（`NewFloor`）；带入 2,125 不变 |
| `V112GoldenTests.GoldenV112_HandCheckedCasesAndEveryBossModifierArePresent` | 手算样例下限 90 → 94（随 `NewFloor`） |
| `ScoreExplanationTests.Trace_EveryOtherP112GoldenInputAlsoRebuildsStepByStep` | 下限 2,055 → 2,059（2,219 − 160） |
| `tests/test_v112_golden.py::test_carried_inputs_that_a_formal_game_cannot_produce_carry_notes` | Q258 的说明改为“p1.1.2 正式局没有失效名单”且不再是“只抽 1 件”；加 Q109（缴械）仍为“只抽 1 件” |
| `tests/test_v112_golden.py` 的 `test_hand_checks_fail_when_the_rules_are_wrong`、`test_coverage_check_notices_a_missing_case`、`test_config_contract_is_enforced` | 加：B37 只剩静默或只剩封印时 Y091 手算报错；去掉“万籁俱寂:不占栏位照常”标签时覆盖检查报缺；B37 配回旧效果时配置检查报“B37 effects” |

### 变异检查（规则宿主，子代理在工作区副本上实测）

| 变异 | 失败 |
| --- | --- |
| B37 下忽略封印 | 17 条：`GOLD112-Y091`–`Y095`、6 条带入 B37 样例、5 条 `GOLD10-` 同名样例、`Trace_EveryOtherP112…` |
| B37 下忽略附魔失效 | 11 条：`GOLD112-Y091`–`Y095`、`Q258`、`P295`、`P445`、`GOLD10-P295`、`P445`、`Trace_EveryOtherP112…` |

## 万籁俱寂第二版：配置、会话与界面测试（2026-11-29，主实施者）

| 测试 | 改动 |
| --- | --- |
| `V112BossModifierTests.V112_Config_HasThe31ModifiersWithWindowsAndHints` | B37 的效果改为 `EnchantSilence`、`SealHighest` |
| `V10SessionTests.V10_EnchantSilenceStopsBudgetEnchantsAndScoreEnchants` | B37 部分改写：不再用“首手失效第 0 张”的夹具；入关后本关与本手失效名单都为空，投掷与提交附魔静默（3 次、3 次），五颗红 4 最左一颗被封：(16 + 30) × 12 × 4.5 × (1 + 0.5 + 2) = 8,694，`sealedDice` 为 [true, false, false, false, false]（原 9,450） |
| `V112SessionTests.V112_WithoutCardsNothingIsDrawnAndAReloadNeverDrawsAgain` | “读档不重抽”一段改用 B25（B37 不再抽） |
| `PLAY_V112_U2_ACardOffForTheHandSaysSo` | 只测缴械（原来也测万籁俱寂） |
| `PLAY_V112_U9_FlippedPipsAreTaggedOnEveryThrownDie` 的 U10 段 | 出头鸟的封印标记检查对万籁俱寂再做一次（同一场景，最左的 6 被封）。**还没有在 Unity 里跑** |

### 条数

| 宿主 | 之前 | 之后 |
| --- | --- | --- |
| 规则 `RulesNUnitValidation` | 4,096 | 4,100，失败 0（子代理实测：−1 + 5） |
| 会话 `SessionValidation` | 636 | 636，失败 0（实测；改写不增减条数） |
| 表现 `PresentationValidation` | 2,477 | 2,481，失败 0（实测：−1 + 5） |
| Python `tests.test_v112_golden` | 24 | 25，失败 0（子代理实测） |

## 2026-11-29 只读复核后的修正

独立只读复核（今天的改动，`815dd61f^..fa250b16`）：规格符合性与制作质量都是“有缺陷”，没有阻塞项。按复核意见改：

| 测试 | 改动 |
| --- | --- |
| `V112SessionTests.V112_OnlyOneHandAtTheTargetClearsAndTheTalismanBringsBackTheSum` | 补上名字承诺的情形：目标 1,620 时一手参考牌（1,620）单独达标 |
| `V112SessionTests.V112_ValidationRejectsABestHandStageScoreAboveTheRunRecord` | 加两个对照：终局换成天堑（B31）、独木桥被破咒符解除，本关得分高于本局最高单手都照常读档 |
| `PLAY_V112_U6_TheBestHandRuleIsNamedWhereTheStageScoreShows` | 加：独木桥下交一手没达标的牌，计分动画的 `FinalScore` 与 `PostScore` 两拍里关卡面板都读“一手要打到”加整个目标（复核发现 1：动画中曾显示“离目标还差 目标 − 这一手”）。**还没有在 Unity 里跑** |
| `V11PlayScreenW11bPlayModeTests` 的提示文字表 `W11bHints` | 删去独木桥第一版的两条拒绝文字（游戏不再显示） |

代码修正（不是测试）：关卡面板改为按正在画的那个状态判断独木桥（`GameApp.BestHandOnlyIn112`），计分动画里“还差”不再随滚动的本关得分倒数；顶栏的“本关只算最高一手”在连“最高一手”都放不下时不画（不再压到达标标记或框外）；`NormalRunSearch` 在独木桥下按整个目标决定是否提交。会话宿主 636 条全部通过（新断言在原有测试里）。

## W9 第一次 PlayMode 全量（2026-11-29，冻结提交 `d3f0fba0`）

1920×1080 全量 391 条：382 通过、9 失败（`evidence/v112/unity/nunit-20261129-203618.xml`）。V1.1.2 的界面测试（U1–U11）这是第一次在 Unity 里跑。逐条归因：(a) 测试或夹具的问题，(b) 界面缺陷。

| 失败 | 归因 | 改动 |
| --- | --- | --- |
| U1（4 张首领卡）、U2、U5、U6、U11 的悬停“提示框是淡的” | (a) 提示框有 0.08 秒渐入（`Art07PanelMotion`），`V112Hover` 在它出现的第一帧就读透明度 | `V112Hover` 等渐入结束（`IsPlaying` 为假）再读 |
| U2 瑞士“本手失效不是警示样式”、唐三彩“卡没有变暗” | (a) `LabelOn11` 为了字的对比度会把表面每步 5% 加深或提亮（W11 起的设计）：瑞士的警示徽标被调过几步，唐三彩变暗的卡面被提亮过 0.63。测试要求颜色完全等于警示色、卡面 r ≤ 0.63 | 徽标改为“警示色或它按 5% 步进加深 / 提亮后的颜色”（`V112Stepped`）；卡面改为 r < 0.75（V13 对变暗商品用的界限）；失败信息带上颜色值，报告记录每套的颜色；六套都截图 |
| U5 漫画主题“−2 金”的字形低出按钮内框 1.5 单位（主按钮、次级按钮、钱不够时） | (b) 漫画按钮底部的墨色厚底比别的主题厚，标记行只离按钮底 2 单位 | `RollToll112` 读按钮框的下边厚度（`FrameInsets11`），标记行落在内框里（至少离底 2 单位） |
| U6 150% 时六套得分框里都没有说明 | 调试对局的顶栏多出“调试对局”字样和“组合试验”按钮（约 260 单位），150% 时得分框连“最高一手”都放不下；玩家对局的顶栏没有这两样 | 测试按玩家对局的顶栏（`GameApp.CleanCapture11`）查六套 × 两档；调试顶栏另在 100% 查一次全句。**已知限制**：调试对局在 150% 字号下顶栏不写说明（关卡面板仍写“一手要打到”加目标），记入 W9 说明 |
| U11 六套 × 两档“这一行的文字被隐藏” | (a) 夹具放了 7 件商品（3 个升级），100% 时排成三行、每行约 90 单位，按 W14 起的设计任何商品行都放不下说明；真实商店是 6 件（升级 2 个）、两行，即复核截图 `19-Shop-pressure` 的情形。(b) 150% 时商品总是分页两行、每行约 125 单位，类别“牌型升级”和名字下面放不下说明：V1.1.1 时所有升级行在 150% 都是这样（`artifacts/cache/v111/w9b/1280x720/shop-default-text150.png`），W7 只把文字缩短了，没有做到 L1 要求的“150% 完整可见” | 夹具改为 6 件（全蓝、全红两个升级），并断言件数；界面：升级行（牌型、颜色）的说明在类别和名字下放不下时，去掉类别行再画一次，说明可以缩到 19.5 正文下限，仍放不下才隐藏（`DrawCompactCard13`） |
| `PLAY_V15_SE14_…`（100、150）、`PLAY_V15_SE15_…` | (a) 夹具：回执路线读 p1.1.1 的 trace | 用同一条模拟器命令（`trace --seed 5000 --steps 80`）在 p1.1.2 配置上生成 `evidence/v112/balance/trace_p112_5000.json`（81 步，前 40 步走到第 3 关结束，没有新命令种类） |
| `PLAY_V26_ReleaseNavigationSmokeToFirstCommittedMultiplier` | (a) 夹具：冒烟前缀写的是 p1.1.1 | 前缀与断言改为 p1.1.2（前 8 条命令与新 trace 相同） |

修正后只跑这 9 条所在的测试（`-v072TestFilter PLAY_V112_,PLAY_V15_SE14_,PLAY_V15_SE15_,PLAY_V26_`，诊断运行，不作门禁）：15 条里 13 通过、2 失败（`nunit-20261129-205300.xml`，已移出门禁目录）。U2 的报告证实了归因：瑞士的警示徽标是 #CB0C0D（#D60D0E 加深一步），唐三彩变暗的卡面是 #ACACAC（0.62 提亮两步）。剩下两条：

| 失败 | 归因 | 改动 |
| --- | --- | --- |
| U11 有 17 处“这一行读作‘1 级 / 加成 +0.75’” | (a) 文字已经完整画出（六套 × 两档都在行框内、价格按钮左边，150% 时 23–27 单位）；商品行按 W14 E2 在“ · ”处换行，分隔号让位给换行，测试却把换行删掉后和带“ · ”的句子比 | 接受一行的原句或在“ · ”处断成两行的原句 |
| U6 瑞士、漫画 150%：本关得分“1,200”的字形高出得分框内框约 2 单位 | 一半量法一半界面。(a) `W11bGlyphRects` 取 TMP 的字形四边形，带着 SDF 的留白；(b) 扣掉留白后，按 U6 截图逐行量：漫画 150% 的粗体得分墨迹从第 22 行开始，框的内上沿阴影带到第 24 行，压进去约 3 像素（瑞士 1 像素）；得分的基线也比目标高约 2 像素。这是 V1.1 起的顶栏（第一次运行时这条检查排在说明检查之后，没有走到） | 界面：`ScoreInkDrop112` 只把得分下移到它的墨迹（按字形度量）离上沿阴影带 1 单位，离进度条至少 1 单位；墨迹本来就在框内的主题与字号不动。第一版（`ScoreLineDrop112`，得分与目标一起移、按四边形量）因目标逗号碰进度条的限位移动量为 0，已撤回。测试：U6 对得分与目标按墨迹检查（`V112InkFrame`，框的上下各放宽字形四边形超出字形度量的那段留白，墨迹仍须在内框里）；说明照旧按四边形检查；六套都截图，报告记下得分的四边形与框 |

第二次诊断运行（U6、U11 与读顶栏得分框的 `PLAY_ART07_QUALIFIED_`、`PLAY_ART07_STATUS_`，`nunit-20261129-205824.xml`）：8 条里 7 通过，U11 通过；U6 仍是这两处。第三次（全部 `PLAY_V112_`，墨迹检查，`nunit-20261129-210410.xml`）：9 条里 8 通过，瑞士通过，漫画差约 2.7 单位；第四次（只跑 U6，加截图与量值，`nunit-20261129-210639.xml`）定位到上面的数字。三份报告都已移出门禁目录。加 `ScoreInkDrop112` 后再跑 `PLAY_V112_`、`PLAY_ART07_QUALIFIED_`、`PLAY_ART07_STATUS_`：15 条全部通过（`nunit-20261129-211306.xml`，诊断运行，已移出门禁目录）；漫画 150% 的截图里得分顶上与框的阴影带之间有了空隙，基线与目标齐平。以上都是诊断运行，门禁以新提交上的 EditMode 与两档 PlayMode 全量为准。

## W9 第二次 PlayMode 全量（2026-11-29，提交 `446668ab`）

EditMode 全量 7347 条全部通过（`nunit-20261129-212052.xml`）。1920×1080 PlayMode 全量 391 条：389 通过、2 失败（`nunit-20261129-224249.xml`），两条是同一项检查：

| 失败 | 归因 | 改动 |
| --- | --- | --- |
| `PLAY_V13_CT01_CT02_CardGalleryInBothThemesAtTwoTextSizes` 与 `PLAY_W20X_00_StrayRealMouseLeavesTheCardGalleryContrastTestUnaffected`（同一样张检查）：默认、瑞士 × 100 / 150% 的 `GalleryGoodsRow14_4` 没有商品类别 | (b) 上一节的商店改动越出了 L1：L1 只要求全蓝、全红两行，改动却作用于所有升级行。样张第 5 行是牌型升级（对子，“Lv.0 → Lv.1 · ×2 → ×2.75”，按满店三行的行高），说明在类别和名字下放不下，于是去掉了类别，违反 CARD_TEMPLATE E2 与 CT-01“商品在名字上方写类别” | 界面：去掉类别再画只用于颜色升级行；牌型升级行照 E2 保留类别，说明放得下才显示，悬停里总有完整变化。第一版按类别 `color_upgrade` 判断，漏掉了商店的颜色行（商店把颜色也放在 `hand_upgrade` 类别下），U11 在六套 150% 共 12 处隐藏（`nunit-20261129-224724.xml`）；改为按颜色定义的 id 认出颜色 |

修正后只跑 `PLAY_V13_CT01`、`PLAY_W20X_00`、`PLAY_V112_U11`（诊断运行）：4 条全部通过（`nunit-20261129-225001.xml`）；两份诊断报告都已移出门禁目录（它们的 `*.binding.json` 起初漏在原处，W9 复核指出后于 11-30 一并移到 `artifacts/cache/v112/unity/diagnostic/`）。唐三彩 150% 的截图里全蓝、全红两行读“1 级 / 加成 +0.75”“4 级 / 加成 +2.5”，没有类别行；道具、服务各行仍有类别。牌型升级行在 150% 与满店三行时不显示变化，与 V1.1.1 相同，不在 L1 范围内，记为遗留。门禁以新提交上的 EditMode 与两档 PlayMode 全量为准。
