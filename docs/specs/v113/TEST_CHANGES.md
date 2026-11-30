# V1.1.3 测试改动登记

按任务契约：钉住旧规则的测试逐条改写或退役，在这里登记，不静默删除。黄金样例的期望值只来自独立参考实现（W4），不在本表里手改。

## W3（2026-11-30，Claude）

### 会话层（`Tests/EditMode/Session`）

| 测试 | 处理 | 理由（RULES_DELTA 节） |
| --- | --- | --- |
| `ShopTests.CONTENT_UpgradeAppliesOnlyToTargetAndIsIdempotent(U07)`、`CONTENT_UpgradeRejectsMissingTargetWithoutConsumingOffer(U07)` | 删去 U07 这一行用例，其余 6 行不变 | §5 U07 退役 |
| `ShopTests.FLOW_E10_TransformExcludesOldPipAndPreservesAttributes` | 退役，换成 `FLOW_E10_RetiredTransformIsNeverOffered`：配置没有 U07；80 个种子的货架、自选改造列表都不出现；自选 U07 被拒 | §5 |
| `ShopTests.FLOW_E15_C09RechecksDisplayedHandQualification` | 退役，换成 `FLOW_E15_C09KeepsTheUpgradeAndReportsTheHandAsNotPlayableNow`：买简化提交后顺子升级仍可买，“现在打不出”报 5 / 4 | §3、§10 |
| `ItemAndSaveTests.FLOW_E13_TransformSaveFailureRetainsExactCandidateAndBlocksNewActions` | 随机购买由 U07 改成 C45（买入时从效果流抽颜色）；断言不变，另加“效果流确实前进”和颜色一致 | §5 |
| `V05SessionTests.V05_C29ReenablesFourSlotStraightStudyWithoutColorHands` | 退役，换成 `V05_C29ShortensTheStraightThatTheNotPlayableQuoteReads`：指定升级不再随提交栏增减，简单顺子改变的是“现在打不出”的门槛 | §3、§10 |
| `V05SessionTests.V05_ShopInterleavesIdAndEnchantmentWithFrozenReferenceVectors`（4 组） | 期望值等 W4 独立脚本按 p1.1.3 卡池重算（稀有度与卡牌变了，抽卡票对应的卡也变了） | §6 |
| `V111ShopTests.V111_CycleThreeShelfMatchesTheIndependentReferenceVectors`（4 组） | 同上 | §6 |
| `V06SessionTests.V06_InitialZeroWalletAndSchema4SeparateColorLevels` | 存档结构 9 → 10 | §9 |
| `V08BalanceTests.V08_C47AddsSixTenthsPerHeldController`（7 组） | 期望值按“加成 +0.6 / 件并且 ×1.05 / 件”重算（11、16、21、26、32、53、70），另断言控制器连乘的分子分母 | §6.2 |
| `V08BalanceTests.V08_C47CopiedByMimicAppliesTwiceButCountsEachInstanceOnce` | 36 → 53；改断言两条 C47 因子各 194481/160000 | §6.2 |
| `V08BalanceTests.V08_SalePriceIsHalfTheListPriceRoundedDownAndNeverBelowOne` | 计数 123×6 + 27×4 → 125×6 + 25×4（C78、C79 非计分卡退役，C157、C158 是计分卡） | §6.1 |
| `V09SessionTests.V09_C78AddsARollPerSource` | 退役，换成 `V09_RetiredBudgetCardsAreRefused`：配置没有 C78、C79，持有它们的状态被拒 | §6.1 |
| `V09SessionTests.V09_C79AndC101ChangeSubmissionsPerSourceWithAFloorOfOne` | 改名 `V09_C101RemovesSubmissionsPerSourceWithAFloorOfOne`，删去含 C79 的 3 行，其余 3 行不变 | §6.1 |
| `V09SessionTests.V09_AltarDestroysItsRightNeighbourAtStageStartAndGainsFifteenHundredthsPerGoldOfItsPrice` | 退役，换成 `V09_AltarNoLongerDestroysAndGrowsOnTheFirstReceivingSaleOfAShop` | §6.2 |
| `V09SessionTests.V09_AnAltarDestroyedByAnotherAltarDoesNotAct` | 退役，换成 `V09_ASaleWithoutAnAltarKeepsTheShopsGrowthAndSellingTheAltarGrowsNothing` | §6.2 |
| `V09SessionTests.V09_MimicOfTheAltarSharesItsMultiplierButNeverSacrifices` | 改为 `V09_MimicOfTheAltarSharesItsMultiplier`：不再摧毁，3892 → 2531（1620 × 1.25 × 1.25） | §6.2 |
| `V09SessionTests.V09_StagePreviewQuotesBudgetsForTheControllersThatSurviveTheAltar` | 退役，换成 `V09_StagePreviewQuotesEveryCardNextToTheAltar`（用 C101、C21 代替 C79、C78） | §6.1、§6.2 |
| `V10SessionTests.V10_RollModifiersChangeTheBaseBudget` | 含 C78 的 3 行改成不带卡（B32 2、B05 3）；新增 `V10_RollModifiersKeepTheRollEnchantment` 用投掷附魔覆盖原来 C78 那部分 | §6.1 |
| `V10SessionTests.V10_SubmissionModifiersNeverGoBelowOne("B27","C79",3)` | 改为 `("B27","C13",2)` | §6.1 |
| `V10SessionTests.V10_ThePreviewQuotesBudgetsTargetAndDisabledCardsForTheBossThatIsComing` | C78 → 投掷附魔，C79 → C101（期望 3 → 1） | §6.1 |
| `V10SessionTests.V10_DisabledControllersHaveNoAbilityBudgetOrEnchantButStayInPlace` | 预算部分 C79 → C101、C78 → 投掷附魔；新增两条按手提交栏断言（缴械抽中 C22 时 5 格，没抽中 7 格） | §2、§6.1 |
| `V10SessionTests.V10_EnchantedLootHandLootDiceLootUpgradeLootAndItemLootFollowTheirRules` | 特制骰子部分按 4 个新模板、2 次领取、点数排名、替换领取重写；其余战利品不变 | §7 |
| `V10SessionTests.V10R_TheAltarActsBeforeTheScapegoatAndAMimicOfTheScapegoatDoesNothing` | 改名 `V10R_TheScapegoatNextToTheAltarActsAndAMimicOfTheScapegoatDoesNothing`：祭坛不再摧毁，旁边的替罪羊照常解除减益 | §6.2 |
| `V10SessionTests.V11_SessionEffectsStackPerCopyOrApplyOnceAsTheDeltaTableSays` | 每份叠加的预算例子 C78 → 两张投掷附魔、C79 → 两张 C101 | §6.1 |
| `V111ShopTests.V111_TheUniqueListIsTheNineteenMultiplierCards` | 改名 `V111_TheUniqueListIsTheTwentyFourMultiplierCards`，列表加 C47、C142、C151、C157、C158 | §6.5 |
| `V111ShopTests.V111_TheFaceCountOfAnUpgradeFollowsItsDefinition` | 去掉 U07 | §5 |
| `V111ShopTests.V111_ARandomTransformOfTwoFacesDrawsInFaceIdOrderFromTheFiveOtherPips` | 退役，换成 `V111_TheRetiredRandomTransformIsAnUnknownUpgrade` | §5 |
| `V111ShopTests.V111_TheSelfSelectedPriceIsBasePlusOneAndTheBargainerAppliesWithAFloorOfOne` | 自选改造列表 11 → 10 项 | §5 |
| `V111ShopTests.V111_ANewRunIsTheCurrentSchemaAndOlderSavesAreRefused` | 结构 9 → 10、规则 p1.1.2 → p1.1.3，拒绝的旧档相应前移 | §9 |
| `V111StageTests.V111_TheAltarGrowsByTheConfiguredBasePriceOfItsVictimEvenWhenTheBossThenDisablesIt` | 退役，换成 `V111_TheAltarKeepsItsNeighboursAndB25DrawsOverTheWholeRow` | §6.2 |
| `V111StageTests.V111_ThePerHandDrawComesAfterTheAltarAndTheStageStartAbilities` | 改名 `V111_ThePerHandDrawComesAfterTheStageStartAbilities`：卡列 4 张（不再被吃掉一张），抽票改为 4 选 1 | §6.2 |
| `V112SessionTests.V112_TheTalismanClearsTheHandListAndGivesBackTheRollOfADisabledRollCard` | 投掷来源 C78 → C50 的投掷附魔，断言不变 | §6.1 |
| `V112SessionTests.V112_TheTalismanKeepsTheStageBudgetsOfACardDisabledForTheHand` | 改名 `V112_TheTalismanGivesBackTheSlotOfTheHandAndKeepsTheStageSubmissions`：提交栏按手算（被抽中的 C21 本手 5 格，破咒符后 6 格）；提交次数部分 C79 → C101（2 → 2） | §2、§6.1 |

新增 `V113SessionTests`（13 条）：按手提交栏（扩容符跨手保留、简化提交本手失效、模仿复制被抽中的大量提交）；七豹子升级不随加格卡的买卖与调序消失、货架照常抽到七豹子；满骰时货架仍有新骰并可替换购买（不退钱、效果顺序）、未满时可加入或替换、临时骰不能当替换目标；满骰时特制骰子照常出、两次领取各替换一颗；同点类特制骰的点数排名；宁缺毋滥 5/4/3/2 颗；回旋镖（封印骰不算、表里如一按颗算、没有重复计分时不记因子）。

### 规则层（`Tests/EditMode/Rules`）

| 测试 | 处理 | 理由 |
| --- | --- | --- |
| `ControllerScoreTests` 的 `CONTENT-DUP-C64x2-retrigger-per-copy` | 22 → 37（第一颗计 1 + 2 + 2 次） | §6.3 |
| `ControllerScoreTests` 的 `CONTENT-DUP-C47x4-count-multiplier-per-copy` | 21 → 47（加上每张 ×1.05^4） | §6.2 |
| `RulesTests.Configuration_ContainsExactly71SupportedItemsAnd13Hands2Colors` | 185 → 184（U07 退役） | §5 |
| `V06SourceBoundaryTests.AllNewAndReplacementEnchantTicketsMatchIndependentPoolTables` | 非计分卡名单去掉 C78、C79；计数 17700 / 846 / 38850 → 17500 / 850 / 38750 | §6.1 |
| `V111ScoringTests.V111_AdditiveZone_SpecExampleScores1200AndARetriggerOnlyChangesTheBase` | 一马当先再计 2 次：基础分 24 → 28，得分 1440 → 1680 | §6.3 |
| `V111ScoringTests.V111_RedGroup_SpecExampleWithTheFourRedGroupCards` | 红色共鸣再计 2 次：16 / 48 → 21 / 63；新增红组 2 颗时不触发的断言 | §6.3 |
| `V111ScoringTests.V111_Growth_ClassificationMatchesTheConfig` | 祭坛的事件量 15 → 4 | §6.2 |
| `V111ScoringTests.V111_MultiplierCard_HasItsTableFactor(C103, …)` | 3/1 → 5/1、2/1 → 3/1 | §6.3 |
| `V111ScoringTests.V111_Config_VersionContentAndCardIdentity` | 版本、184、退役卡加 C78 / C79、新卡加 C157 / C158、唯一卡 24 张 | §6、§9 |
| `V112BossModifierTests.V112_Config_HasThe31ModifiersWithWindowsAndHints` | 版本号 p1.1.3 / 10（31 个减益不变） | §9 |
| `ScoreExplanationTests` 的 `TRACE-G068`、`TRACE-G086` 与各版本黄金样例测试 | 等 W4 的 `GoldenScoresV113.json`，C# 测试改读新文件 | §11 |
