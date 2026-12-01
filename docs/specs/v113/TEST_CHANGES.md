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

### 运行时界面（`Tests/PlayMode`，W7）

| 编号 | 测试 | 处理 | 理由 |
| --- | --- | --- | --- |
| T-UI-01 | `V112BossPlayModeTests` U2 的失效卡悬停 | 文字改为“本手失效：技能不发动（加格数的卡本手不加格）；提交次数入关时已定，不受影响；下一手重新抽。” | §2、§10 |
| T-UI-02 | `Art07UpgradeVisualPlayModeTests` 两条、`Art07TransactionPlayModeTests.PLAY_ART07_TX_PhysicalUpgradeUsesActualFaceAndOverlapping360Or420Timeline` | 去掉 U07 一轮，保留 U05。实体问号翻面只属于 U07，U07 退役后没有对应改造 | §5 |
| T-UI-03 | `Art07ExtraCapturePlayModeTests.PLAY_ART07_ExtraCapture_S13UpgradeTargetsCancelAndRandomRange` | U07 换成 U08：预览断言改为“面 → 点数 +1”，截图名 random-upgrade-range → plus-one-upgrade | §5 |
| T-UI-04 | `ShopBoundaryPlayModeTests.PLAY_ShopTargetCancellationAndPermanentDiceBoundariesPreserveOffers` | 改造循环 U01–U07 → U01–U06，删去两段 U07 专属断言；满骰段改为：价格按钮写“替换”，详情页写“骰子已满 8 颗”且按钮可用，价格按钮进入整颗选择，选中后取消不改状态 | §4、§5、§10 |
| T-UI-05 | 同上 | `PurchaseError` 期望值“永久骰数量已满或候选无效。” → `GameSession.NewDieNeedsReplacement` | §4 |
| T-UI-06 | `ShopBoundaryPlayModeTests.PLAY_TX07_TotalDiceLimitUsesTheActiveCapOnTheShelfAndInTheOffer` | 总数上限时也可替换：按钮“替换”、详情页写“骰子已满 10 颗”、确认可用 | §4 |
| T-UI-07 | `V24ScreenWalkPlayModeTests` 的满骰战利品页 | 特制骰子满骰时照常出，断言领取按钮都写“替换”；页面名 loot-only-cash → loot-full-dice-replace | §7 |
| T-UI-08 | `V15LootPlayModeTests.PLAY_V15_SE08_SixLootKindsUseTheirRealOffersAndClaimExactlyOnce` | 特制骰子可领 2 件：领 1 件后“还可以领 1 件”、其余候选仍可领 | §7 |
| T-UI-09 | `V15LootCoveragePlayModeTests` 的只能折现页 | 满骰不再只剩折现：改查满骰时 3 个候选都在、折现照常 | §7 |
| T-UI-10 | `V111InteractionsPlayModeTests` 第二件改造的候选表 | 去掉 U07 | §5 |
| T-UI-11 | `V24ContentTextPlayModeTests` 的买骰子规则文字 | O03 的短文与详情改为满 8 颗时替换的说法（配置 `SERVICE_TEXT`） | §4 |

### 黄金样例接入（W4，`Tests/EditMode/Rules` 等）

W4 交付 `GoldenScoresV113.json`（2,311 份计分样例 = 新写 102 份 + V112 文件的 2,209 份输入；8 类纯函数 171 条；货架 8 组；钥匙串 13 组）。C# 侧逐字段对拍全部通过（规则宿主 4,294/4,294）。

| 测试 | 处理 | 理由 |
| --- | --- | --- |
| `V112GoldenTests.cs` | 改名 `V113GoldenTests.cs`（`.meta` 随文件，GUID 不变）；`V112Golden*` 类改名 `V113Golden*`，读 `GoldenScoresV113.json`。旧输入编号为 `V112-<p1.1.2 编号>`；p1.1.1 一脉的来源标签和更早的出处从 V112 文件自己的 `derivedFrom` 读，链条不断 | §11 |
| `GoldenV112_FileIsTheP112SetWith2219UniqueCases` | 改为 `GoldenV113_FileIsTheP113SetWith2311UniqueCases`：新写 ≥ 102、旧输入 2,209（2,219 剔除含 C78/C79 的 10 份）、其中 p1.1.1 一脉 2,116、V112 新样例 93；各旧来源下限 L09 257 → 252、L10 416 → 413、p1.1.1 新样例 264 → 263；样例不得持有已退役的卡；货架 8 组 | §6.1、§11 |
| `GoldenV112_EveryNewScoringEffect…` | 改为 `GoldenV113_EveryP112ScoringEffect…`：p1.1.2 五种首领效果的覆盖标签改读旧输入的 `derivedFrom.v112Tags` | W4-01 |
| 新增 `GoldenV113_EveryChangedCardHasEffectNoneMimicAndMortalCasesAndTheGameAgrees` | 九张新卡/改动卡各有 effect、none、mimic、mortal（唯一卡另有 stack，且只在调试局）；把该卡移出卡列后，effect 样例分数要变、none 样例不变 | §6 |
| 纯函数对拍 | 新增 handCapacity、handUpgradeLegal、altarGrowth、specialDiePipRanks 四类，调用游戏新提取的纯函数 `ControllerRules.HandCapacity / HandUpgradeLegal / AltarGrowthStep / SpecialDiePipRanks`（会话层改为调用它们，行为不变，祭坛见 A10）。`counts` 是参考实现的解释字段，不比对 | §2、§3、§6.2、§7 |
| 手算核对 | `handChecks.capacityBeforeItems`（本手扩容符之前的格数）与游戏的按手格数比对 | §2、A07 |
| `GoldenV112_EveryP111ChangedCardKeeps…` | 压轴好戏（C65）不再要求占满，矩阵里原来的“自然不触发”现在触发，改为断言它触发；红色共鸣（C69）要红组 ≥ 3，矩阵输入的红组只有 2 颗，它的各族样例改取新样例 Z096–Z102（标签 `C69:hit` 等），并断言旧矩阵命中样例确实不再触发 | §6.3 |
| `RulesTests.GoldenFile_HasExactly160UniqueCases`、`GoldenJson_AllOriginalNullTokensAreAccountedFor` 等 | 编号前缀 `V111-` → `V112-V111-`；null 统计改为：V112 新样例的 `derivedFrom.origin` 与 `capacityBeforeItems` 的 null | §11 |
| `V09GoldenTests` | 下限 257 → 252（N124、N231、N232、N234、N236 持有 C78/C79 被剔除）；C65 列入“每次都触发” | §6.1、§6.3 |
| `V10GoldenTests` | 下限 416 → 413（P180、P190、P203 剔除）；C157、C158 从新样例统计、列入“每次都触发”，核对卡数 37 → 39；`V111-L10-P001` → `V112-V111-L10-P001` | §6.1 |
| `V11GoldenTests` 三项 | C65 同上；C69 的两张、三张、模仿混合样例改取新样例；模仿混合计数下限 242 → 242 − 2（C69 的两份旧输入）+ C69 新模仿样例数 | §6.3 |
| `V112GoldenUnlockTests` | 改读 `GoldenScoresV113.json`（钥匙串规则没变，样例原样保留，W4-16） | §11 |
| `V05SessionTests` / `V111ShopTests` 货架向量 | 换成样例文件的 SH-01–SH-08（W4 独立脚本按 p1.1.3 卡池重算；C# 输出与之逐字相同） | §6 |

### 美术与文字输入（W8，`tests/`）

| 测试 | 处理 | 理由 |
| --- | --- | --- |
| `test_art_v11_install`（4 项）、`test_art_v11_crops`（2 项） | 内容编号 185 → 184（C78、C79、U07 退役，C157、C158 新增）；安装清单允许最后一个字段 `reusedFrom`，沿用插画按被沿用卡的生成记录核对，只允许 C157←C79、C158←C78 | §5、§6.1（插画沿用经方案 D5 采纳） |

### Unity EditMode 首轮（2026-11-30，7,629 过 / 11 不过）

| 测试 | 处理 | 理由 |
| --- | --- | --- |
| `V09PersistenceTests.SAVE_V09_GrowthPoolRetriggerSlotsAndStageIncomeSurviveARealJsonRoundTrip` | 一马当先再计 `{1,0}` → `{2,0}` | §6.3 |
| `W22iArtImportTests` 两项、`V21WrapTests.FW11_AllShortTextsFitAcrossThemesAndReportEveryBreak` | 内容数 185 → 184 | §5、§6.1 |
| `V21TitleFontAssetTests` 五项（新字“宁”等落到后备字体） | 不改测试：W8/W9 在 Unity 里重烘标题字体与粗体图集 | 新卡名带来新字 |
| `PlayerVerificationBindingTests.VERIFY_RecoveryRoleReport…` 两项（配置哈希与构建身份不符） | 不改测试：W9 冻结时 `v113_delivery.py identity` 重写构建身份 | 配置已是 p1.1.3 |

### W6 关卡目标（会话层）

| 测试 | 处理 | 理由 |
| --- | --- | --- |
| `V08BalanceTests.V08_StageCurveStartsAt160EndsAt7MillionAndEveryStageIsHigherThanTheLast` | 钉住的四个目标改为 p1.1.3（W6 t3）：第 6 关 4,000 → 5,500，第 11 关 64,000 → 54,000，第 15 关 300,000（不变），第 24 关 1,720 万 → 3,200 万；每关 1.1–2.8 倍的曲线断言不变 | §8（W6 t3） |
| `V111StageTests.V111_C156ReadsTheTargetActuallyInForce_BossPercentThenThePlainTargetOnceLifted` | 第 6 关基础目标 5,500：B11 下 8,800（触发边界 4,399 / 4,400），解除后 5,500（2,749 / 2,750）；断言结构不变 | §8 |
| `ItemAndSaveTests.TwentyFourStageFlowSupportsEightRiskBranchesAndNoFinalShop` | 固定构筑里双刃剑的附魔由“加成 +1.5”改为“基础分 +10”，一手约 2,340 万：第 23 关高压目标（t3：4,200 万）两手可过（原构筑在 t2 的 3,750 万下已差 1.5%），终局在 B39 下约为 3,200 万目标的 1.06 倍；构筑仍在正式局限制内，8 个高压分支与“没有终局商店”的断言不变 | §8 |

### 冻结前 PlayMode 1920×1080（2026-11-30，363 过 / 28 不过）

全部原因已查明并处理；其中 4 项是代码或数据问题（场景绑定、特制骰子说明溢出、两条过时文字），其余是测试钉住了旧规则。

| 编号 | 测试 | 处理 | 理由 |
| --- | --- | --- | --- |
| — | `PLAY_ART07_ResourceDiagnostic…`、`PLAY_ART071_FullArtEveryContentAndPrefabUsesPrintAssets`、`PLAY_W22I_02_CompactIconStaysInTheStyle`、`PLAY_V13_CompactIconsResolve…` | 不改测试：Bootstrap / ArtStyleLab 场景的 `contentIcons` 与 `compactIcons13` 仍引用已删除的 U07 图（W8 漏了场景重绑）。用 `V09Setup.Integrate`、`V13CardSetup.BindCompactIcons` 重绑（184 张插画、每套 184 个图标） | W8 |
| — | `PLAY_V15_SE01_SE07_LootForegroundLayoutAndInk`（六套风格） | 不改测试：150% 字号下特制骰子的说明超出战利品信息栏。配置把说明缩短为 55 字（p1.1.2 是 45 字） | §7 文字 |
| T-UI-12 | `PLAY_V15_SE14…`（100 / 150）、`PLAY_V15_SE15…`、`PLAY_V26_ReleaseNavigationSmokeToFirstCommittedMultiplier` | 录制轨迹换成同一条模拟器命令在 p1.1.3 上的输出 `evidence/v113/balance/trace_p113_5000.json`；前 9 条命令与 p1.1.2 逐字相同，版本字样改为 p1.1.3 | §9 |
| T-UI-13 | `PLAY_ShopCapacityDiscountAndStudyUiRefreshAcrossTransactions` | 原测试断言“提交栏减到 4 格时顺子升级被拒、指定升级里消失”，正是用户要修的第 4 条 BUG。改为：仍可购买、仍在指定升级里，升级行和指定升级都写“现在打不出”；卖掉加格卡后提示消失 | §3、§10 |
| T-UI-14 | `PLAY_ShopPurchaseFooterShowsFullSlotFailuresBeforeConfirm` | p1.1.3 的教学货架第一张是养成卡，最左一张养成卡不占栏位，一排同名养成卡永远放不满；改取第一张普通卡 | 货架内容随配置变化 |
| T-UI-15 | `V24ContentTextPlayModeTests` 的人员流动说明 | 去掉“被祭坛摧毁不算”（配置同步改） | §6.2 |
| T-UI-16 | `V24ScreenWalkPlayModeTests` 入关提示（`PLAY_V24_SC16_SE04_*` 六套、`PLAY_W20X_03_TableTextOnNonPlayScreens` 共用） | “提示里有祭坛”改为“没有祭坛” | §6.2 |
| T-UI-17 | `PLAY_V09_AltarVictimIsMarkedInTheShopAndNamedBeforeTheStageStarts` | 退役，换成 `PLAY_V113_TheAltarMarksNoVictimAndTheStageKeepsEveryCard`：商店不标红框、入关不警告、开局后三张卡都在、祭坛显示起步值 | §6.2 |
| T-UI-18 | `PLAY_V21_FW14_AllShopFacePickStepsKeepWholeLines` | 改造列表去掉 U07；截图状态数 70 → 64（每种字号 35 → 32） | §5 |
| — | `PLAY_Bootstrap_RealReferences71IconsFontAndSingleInputSystem`、`PLAY_W22I_01_EveryStyleShowsItsOwnArtWherePicturesAppear`、`PLAY_V111_CustomUpgradeListBuysTwiceThenTheEntryIsGreyed` | 内容数 185 → 184、自选改造 11 → 10 | §5、§6.1 |

同时修正玩家可见的过时文字：手册“祭坛”条目（`GameApp.V05.cs`，原文仍写“每关开始时摧毁右侧卡牌”）与人员流动的说明。

修正后在 `72c6e360` 提交前的工作区里复查了三次（只跑相关用例，报告在 `evidence/v113/unity/`，不进门禁；W9 复核 N7 补记）：`nunit-20261201-043042.xml` 29 条里 28 过，`PLAY_V21_FW14…` 仍按旧数期望 70、实得 64，于是改为 T-UI-18；`nunit-20261201-043243.xml` 单跑 FW14 通过；`nunit-20261201-043456.xml` 单跑新加的满骰替换截图用例（S1、S3）通过。

### 冻结运行记录（不改测试）

- 冻结候选 `72c6e360`：EditMode 7,640 / 7,640；PlayMode 1080 与 720 各 391 / 391。门禁拒收两份 PlayMode 报告：运行开始时编辑器改写过的动态字体缓存 `DiceChineseFallback.asset` 没有还原，绑定快照与冻结源不一致（门禁按设计拒收）。两档在干净工作区重跑，各 391 / 391。
- macOS 打包拒收：`bundleVersion` 仍是 1.1.2。改为 1.1.3 成为新的冻结提交 `f361ba20`，门禁链全部重跑。
- `f361ba20` 的第一次 PlayMode 1080：390 / 391，`PLAY_W20X_00_StrayRealMouseLeavesTheGameplayItemHoverTestUnaffected` 量到悬停延迟 0.29980 秒，下限 0.2999。原因是 `Time.unscaledTime` 为 32 位浮点，长时间运行后（超过 2,048 秒）分辨率约 0.24 毫秒，大于测试的 0.1 毫秒容差；与本版改动无关，前三次全量都通过。为不再次重冻结，不改测试、原样重跑；容差按浮点分辨率放宽（或改用 `Time.realtimeSinceStartupAsDouble`）留作后续修正。
- `f361ba20` 进门禁的三份报告：EditMode 7,640 / 7,640（`nunit-20261201-101610.xml`），PlayMode 1080 原样重跑 391 / 391（`nunit-20261201-130044.xml`），720 为 391 / 391（`nunit-20261201-141812.xml`）。