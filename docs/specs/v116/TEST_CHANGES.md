# V1.1.6 测试改动表

状态：**骨架**（2026-12-12，W1）。这里先列出本版一定会动到的既有断言与要新增的测试组；每个工作包做完时把实际改动填进对应的表。规则依据是 [规则细则](RULES_DELTA.md)，验收条件编号见 [开发方案](DEV_PLAN.md) §10。

规矩（沿用 V1.1.5）：

- 不删失败的测试、不放宽阈值来让实现通过。一条既有断言要改，必须能指到规则细则里的条目；改之前和改之后的值都记在表里。
- “一星规则零变化”的证明是：现有黄金样例里，清单之外 0 条变化（R01）。
- 测试发现数为 0 是故障，不算通过。

基线（`3aa4798b`，p1.1.5）：规则宿主 4,598、会话宿主 661、表现宿主 2,914、Python 783，全部通过。

## 1 一定会变的既有断言

数量是 2026-12-12 在仓库里按关键字数出来的，只说明量级；逐条清单在动手时填。

| 被钉住的事实 | 现在钉在哪 | 本版怎么变 | 依据 |
| --- | --- | --- | --- |
| 配置版本 p1.1.5、存档结构 11 | `ConfigValidation.cs` 第 63 行；测试里 `"p1.1.5"` 6 个文件 7 处、`saveSchemaVersion` 6 个文件 9 处；Python 工具与测试 | p1.1.6、12 | 规则细则 §1 |
| 唯一卡名单 25 张 | `ConfigValidation.cs` 第 50、133 行；测试 2 个文件 5 处；Python 工具 8 个文件 | 29 张 | §5 |
| 奖励种类 L1–L6、权重合计 100 | `ConfigValidation.cs` 第 246 行起；测试里 `lootKinds` 8 个文件 14 处 | 加 L7（权重 15）及其限制 | §4 |
| 开局 5 颗标准骰 | `ConfigValidation.cs` 第 65 行；测试里 `initialDiceCount` 4 个文件 5 处 | 标准骰组仍是 5 颗；开局走骰组 | §9 |
| 关卡表 24 条就是整局 | `stages.Length`：Core 8 个文件 21 处、测试 9 个文件 13 处 | 主线仍 24 条；“最后一关”“周期数”改读主线长度，无尽关卡另算 | §10 |
| 每张卡一个附魔字段 | `enchantmentId`：Core 12 个文件 41 处、Runtime 5 个文件 10 处、测试 45 个文件 125 处、Python 工具 12 个文件 108 处 | 改为列表（分两步：先改结构不改行为，现有测试全过；再开放多附魔） | §11 |
| 通关记录是一个数 | `highestDifficultyCleared`：Runtime 2 个文件 15 处、测试 2 个文件 126 处 | 按骰组的表；旧文件读作标准骰组 | §9.3 |
| 回旋镖没有上限 | 测试里 `"C158"` 6 个文件 14 处；黄金样例与 Python 参考 | 计入次数至多 20 | §6.1 |
| 留白每格 +1.25、×1.25 | 测试里 `"C151"` 4 个文件 7 处；黄金样例与 Python 参考 | +1.5、×1.5 | §6.2 |
| 同名卡可以无限重复持有 | 会话测试里持有三张以上同名一星卡的用例；持有两张满堂彩、三三得九、单刀赴会、空城计的用例 | 三张即合成；这 4 张成为唯一卡。用例改到调试工作区或改写 | §3、§5 |
| 第 24 关过关即对局结束 | 会话与表现测试里的通关断言 | 仍是通关；通关状态下多一条“进入无尽”命令 | §10.1 |
| 24 关回放的状态散列 | 会话宿主的回放与解压包回放 | 开局的周期计划因 L7 而变：对照配置下散列不变，发布配置下重录（E07） | §10.1-c、§13.1 A20 |

## 2 黄金样例

| 项 | 内容 | 状态 |
| --- | --- | --- |
| 现有 2,582 条在 p1.1.6 下重跑 | 清单外 0 条变化 | 未做 |
| 受回旋镖上限影响的条目清单 | 持有回旋镖且重复计分超过 20 次 | 未做 |
| 受留白数值影响的条目清单 | 持有留白且有空栏位 | 未做 |
| 新样例 | 最低覆盖见方案 §9.2 与规则细则 §14-c | 未做 |

## 3 要新增的测试组

| 组 | 覆盖的规则 | 验收条件 | 宿主 | 状态 |
| --- | --- | --- | --- | --- |
| 钻石读数 | §2.2–§2.4、§7 | R02、R07 | 规则（黄金样例 + EditMode） | 未做 |
| 百变模仿与星级 | §2.5 | R08 | 规则 | 未做 |
| 钻石强于三张 | §7-e | R10 | 规则 | 未做 |
| 回旋镖上限、留白 | §6 | R01、R11 | 规则 | 未做 |
| 自动合成 | §3 | R03、R04 | 会话 | 未做 |
| 钻石升级与奖励计划 | §4 | R05、R12 | 会话 | 未做 |
| 唯一卡 29 张 | §5 | R06 | 会话 | 未做 |
| 卖价 | §2.6 | R13 | 规则、会话 | 未做 |
| 重复卡提醒的数据 | §8 | U05 | 会话 | 未做 |
| 起始骰组 | §9 | S01、S03、S04、S05 | 会话、Runtime | 未做 |
| 无尽流程、目标、首领、奖励 | §10 | E01–E04、E06、E07、E09 | 会话 | 未做 |
| 多附魔 | §11 | E05 | 规则、会话 | 未做 |
| 存档结构 12 与校验 | §12 | R09 | 会话 | 未做 |
| 界面（钻石卡、提醒、新局面板、无尽、大数） | 方案 §9.4 | U01–U04、S02、E08 | PlayMode 1080p 与 720p | 未做 |
| 模拟器对拍 | 方案 §9.3 | — | `tools/balance_sim` verify | 未做 |

## 4 各工作包的实际改动

每个工作包完成时在这里加一节：改了哪些既有断言（文件、条数、旧值、新值、依据）、新增了哪些测试、各宿主的通过数。

### M1A（2026-12-13，提交 `20fc0fd22`、`589aaee4e`）

做法与结论见 [M1A_NOTES.md](M1A_NOTES.md)。下表是改动过的**既有**断言；“条数”是被改的断言语句数。

| 编号 | 文件与用例 | 条数 | 旧 | 新 | 依据 |
| --- | --- | ---: | --- | --- | --- |
| A-01 | `Rules/V111ScoringTests` `V111_Config_VersionContentAndCardIdentity` | 3 | 配置 p1.1.5、存档 11；唯一卡 25 张的名单 | p1.1.6、12；29 张（按卡号顺序多出 C74、C82、C86、C149） | 规则细则 §1、5-a |
| A-02 | `Rules/V111ScoringTests` `V111_AdditiveCards_ThatCountCardsAndSlots` | 2 | 留白空 2 格 +2.5、空 3 格 +3.75 | +3、+4.5 | 6.2-a |
| A-03 | `Rules/V112BossModifierTests` `V112_Config_HasThe31ModifiersWithWindowsAndHints` | 2 | p1.1.5、11 | p1.1.6、12 | §1 |
| A-04 | `Rules/V113GoldenTests` 读取的文件与文件头（`V113Golden.FileName / Schema / ConfigVersion`） | 3 | `GoldenScoresV115.json`、`v115-golden-1`、p1.1.5 | `GoldenScoresV116.json`、`v116-golden-1`、p1.1.6 | §14；W4 读法 G-01 |
| A-05 | `Rules/V113GoldenTests` `GoldenV113_FileIsTheP113SetWith2311UniqueCases` | 6 | `caseCount`、编号唯一、`casesBySource` 按文件的全部样例数；函数种类 9 类；货架 SH-01…SH-08 | 文件的全部样例（旧输入 2,582 份 + 新样例）计数，旧输入先拆掉 p1.1.6 这一层再照原来的检查读；函数种类 17 类（对拍 11 类 + 留给后续工作包的 6 类）；货架 SH-01…SH-10 | G-01、G-02；W4_NOTES §1 |
| A-06 | `Rules/V113GoldenTests` `GoldenV113_HandCheckedCasesAndEveryBossModifierArePresent` | 2 | 手算样例不少于 102 份，都是 p1.1.5 的新样例 | 手算样例不少于 69 份，都是 p1.1.6 的新样例（旧输入重算后不带手算块，与 p1.1.5 文件对待它的旧输入相同） | W4_NOTES §2 |
| A-07 | `Rules/V113GoldenTests` 期望字段名单（`ExpectedFieldNames`、`ExpectedPlanFieldNames`）与函数向量的输入字段、编号前缀、下限 | 4 | 40 个明细字段、19 个计划字段；9 类函数 | 加 `repeatedScores`、`repeatedScoresCounted`、`sourceStars` 与 `copyFirstToIndices`、`dyeAllFacesRedIndices`、`pipDeltaByDie`；函数向量允许 `soldStar`、`c29DiamondSources` 两个可选输入；加 `sellPrice`、`biasShift` 两类 | G-03、G-06、G-14、G-16 |
| A-08 | `Rules/RulesTests` `GoldenJson_AllOriginalNullTokensAreAccountedFor` | 2 | 逐个核对的是旧文件的样例与 9 类函数向量里的 null | 文件的全部样例；p1.1.5 新样例被收进后 `derivedFrom.origin` 为 null 也计入；留给后续工作包的函数种类与 `sellPrice` 的 null 只计数 | G-01、G-03 |
| A-09 | 黄金样例的期望值（数据，不是断言）：Z037、Z039–Z043、V112-Y095 与 19 份 V112-V111-… | 26 份 | p1.1.5 的得分与明细 | p1.1.6 的值（留白新数值）；清单与新旧值在 `evidence/v116/rules/golden-provenance.json` 的 `one_star_zero_change` | 6.2-a；14-b |
| A-10 | `Session/V06SessionTests` `V06_InitialZeroWalletAndSchema4SeparateColorLevels` | 1 | 存档 11 | 12 | §1 |
| A-11 | `Session/V111ShopTests` `V111_ANewRunIsTheCurrentSchemaAndOlderSavesAreRefused` | 7 | 存档 11、p1.1.5；拒收 10、12、p1.1.4 | 12、p1.1.6；拒收 11、13、p1.1.5 | §1、12-d |
| A-12 | `Session/V111ShopTests` `V115_TheUniqueListIsTheTwentyFiveMultiplierCards` → 改名 `V116_TheUniqueListIsTheTwentyNineMultiplierCards` | 1 | 25 张 | 29 张；另加 3 条新断言（张数、C45 与 C93 不在内） | 5-a、5-d |
| A-13 | `Session/V112SessionTests` `V112_ThePlanDrawsEachCycleUniformlyFromItsWindowAndWidensBelowThreeCandidates` | 1 | 逐周期复算：奖励候选 = 全部种类去掉上一周期的种类 | 候选再去掉不能出的 L7（第 1、2 周期，或已排 2 个）；8 个周期之后按 4-c 复算保底抽取；整份奖励计划与关卡随机流的末状态一起比对 | 4-b、4-c |
| A-14 | `tests/test_v115_config.py` `test_active_files_are_the_generator_output` → 改名 `test_generator_still_reproduces_the_shipped_p115_configuration` | 2 | p1.1.5 生成器的输出 = 游戏里的两个文件 | p1.1.5 生成器的输出的 SHA-256 = 发布的 p1.1.5 配置（`v116_config.BASE_SHA`）；游戏文件改由 `tests/test_v116_config.py` 绑定到 p1.1.6 生成器 | §1 |
| A-15 | `tests/test_v115_golden.py` `setUpClass` | 0 | 读游戏里的配置 | 读 p1.1.5 生成器复现的配置（与样例文件记录的散列核对），做法同 `tests/test_v113_golden.py`；断言没有改 | §1 |
| A-16 | `tests/test_v115_delivery.py` `test_content_checks_current_config_and_golden` → 改名 `test_content_check_refuses_the_tree_once_the_config_moved_on` | 1 | V1.1.5 的发布检查在当前工作树上通过 | 当前工作树是 p1.1.6、存档 12，V1.1.5 的发布检查必须拒绝 | §1 |
| A-17 | `tests/test_v11_loot_jobs.py` 两个用例 | 3 | 奖励种类 L1–L6，每种都有插画任务 | L1–L7；L7 的插画是 W8 的工作，用 `ART_PENDING = {"L7"}` 标出并断言“只有它没有” | 4-a |
| A-18 | `EditMode/V21WrapTests` `FW11_AllShortTextsFitAcrossThemesAndReportEveryBreak`（只在 Unity 里运行） | 2 | 奖励种类 6 个；条目数 = 内容数 + 31 + 6 | 7 个；+ 7（L7 的短文字在六套风格里的断行由这个用例实测，通过） | 4-a |

没有删除用例，没有放宽阈值。既有断言共改 42 条（不计 A-09 的 26 份数据与 A-15）。

新增测试：

| 文件 | 内容 | 用例数 |
| --- | --- | ---: |
| `Rules/V113GoldenTests` 的样例与函数向量 | 593 份新样例逐字段对拍；原有 9 类里带星级的 19 条、`sellPrice` 19 条、`biasShift` 9 条 | 640 |
| `Rules/V116RulesTests`（新文件） | 配置契约与校验的正反例、来源的星级（2.5）、成长读数（2.3、2.4-a）、附魔列表（11-a、11-b）、标价与祭坛（2.6）、回旋镖上限（6.1，19、20、21、40 次与钻石）、R10 成对样例、A1 交叉检查、新样例的计分说明重建 | 18 |
| `Session/V116SessionTests`（新文件） | L7 排期（1,000 个种子）、领取（含唯一卡、钻石卡不是候选、没有一星卡、领取前卖卡与调序、领取后按钻石计分）、存档 12 往返与拒收、调试场景设星级、四张新唯一卡、钻石卖价与祭坛、钻石改骰面（C07、C26、C15、C36、C37、C124、C126）、错乱乘积的位置 | 19 |
| `Session/V111ShopTests` `V116_CycleThreeShelfHoldingANewUniqueCard…` | 货架向量 SH-09、SH-10，以及同一种子不持有时的货架 | 2 |
| `tests/test_v116_config.py`（新文件） | 游戏文件 = p1.1.6 生成器的输出；p1.1.6 相对 p1.1.5 的事实 | 2 |

各宿主（提交 `589aaee4e`，本机 .NET 10）：规则宿主 4,598 → 5,262，会话宿主 661 → 682，表现宿主 2,914 → 2,914，全部通过。Unity EditMode（`589aaee4e` 的代码，批处理 `V072BatchTests.RunEditMode`，报告 `evidence/v115/unity/nunit-20261213-093506.xml`，未入库）：8,990 项里 8,987 通过、3 失败——A-18 的 1 项（改后单独重跑通过）与 `PlayerVerificationBindingTests` 的 2 项（原因见 M1A_NOTES §5）。Python 的结果见 M1A_NOTES §5。

§1 表里本包**没有**动的几行（属于后面的工作包）：开局骰组、`stages.Length`、通关记录、同名卡自动合成、第 24 关之后、24 关回放散列。§2 的状态：现有 2,582 条重跑——清单外 0 条变化（R01 成立，清单 26 条）；回旋镖上限的清单为空（旧输入里没有超过 20 次的），由新样例覆盖；新样例 593 条全部一致。

### M1B-1（2026-12-13，提交 `7a20ed2ef` 起）

做法与结论见 [M1B_NOTES.md](M1B_NOTES.md)。本段**没有改任何既有断言的期望值**，没有删除用例，没有放宽阈值。下表是被改动的既有测试代码：都是把样例文件里原先留给本包的部分接入对拍，比对范围只增不减。

| 编号 | 文件与位置 | 旧 | 新 | 依据 |
| --- | --- | --- | --- | --- |
| B-01 | `Rules/V113GoldenTests` `V113Golden.FunctionKinds` / `DeferredFunctionKinds` | `mergeResult` 在“留给后续工作包”的名单里（6 类），对拍 11 类 | `mergeResult` 移到对拍名单（12 类），留给后面的剩 5 类；两份名单合起来仍是文件的 17 类，`GoldenV113_FileIsTheP113SetWith2311UniqueCases` 里对 17 类及其条数的断言原样通过 | 规则细则 3-c、3-d、3-e；任务书“`mergeResult` 全部向量对拍” |
| B-02 | 同上，`V113Golden.Deferred(vector)` 与 `FunctionVectors()` | `sellPrice` 里带 `mergedThisShopFrom` 的两条（SP-16、SP-17）不生成用例 | 函数删除，两条照常生成用例并对拍 | 2.6-d |
| B-03 | 同上，`FunctionCompared["sellPrice"]` / `FunctionNotCompared["sellPrice"]` | 比对 `listPrice`、`recyclePrice`、`salePrice`；不比对 `mergedPartPrices`、`extraGold` | 加比对 `mergedPartPrices`；不比对的只剩 `extraGold`（2.6-e，M1B-2） | 2.6-d |
| B-04 | 同上，`GoldenV113_RuleFunctionVectorsHaveUniqueIdsAndTheDocumentedFields` 的前缀表与下限表 | 11 类 | 加 `mergeResult`：前缀 `MG-`，下限 12（文件里的条数）；原有各项不变 | W4_NOTES §1 |
| B-05 | 同上，`FunctionDifferences` 取期望值的规范文本、`Perturb` | 期望值是标量或标量列表 | 期望值里含对象（`cashOut` 的条目、`readings`）时按键序展开成文本；`Perturb` 能给对象加一个多余的键。原有向量的规范文本逐字不变（只有含对象的值走新分支） | `mergeResult` 的字段形状 |
| B-06 | `Rules/RulesTests` `GoldenJson_AllOriginalNullTokensAreAccountedFor` | `mergeResult` 的空值经“留给后续工作包的种类”一支只计数 | `mergeResult` 既已对拍，改为与 `sellPrice` 同一支只计数（`readings` 对非成长卡为空）；计数方式与总数的断言不变 | W4 读法 G-03 的字段说明 |

既有的会话用例与表现用例没有改动：会话宿主原有 682 项在加上“同名一星非唯一卡至多两张”的校验与自动合成之后全部原样通过（原有用例里持有三张同名一星卡的都在调试工作区里，调试工作区不受这条约束）。§1 表里“同名卡可以无限重复持有”一行因此没有产生需要改写的用例。

不是测试、但属于校验逻辑的一处改动：`GameSession.ValidatePaidPrices` 核对购买回执时，把合成折现的金币与折现奖励一样计入“剩余金币 = 原有 − 价格 + 当条命令得到的金币”（3-e）。

新增测试：

| 文件 | 内容 | 用例数 |
| --- | --- | ---: |
| `Rules/V113GoldenTests` 的函数向量 | `mergeResult` MG-01 至 MG-12 全部字段（含 `readings`）；`sellPrice` SP-16、SP-17 | 14 |
| `Rules/V116RulesTests` | `Merge` 的适用条件与不改动输入、`ShopSalePrice` 的三层封顶、`TryGrowthReading` | 3 |
| `Session/V116MergeSessionTests`（新文件） | 见下 | 27 |

`V116MergeSessionTests` 对应验收 M1B1-2 的各项：

| 验收项 | 用例 |
| --- | --- |
| 购买与领奖两个入口；回执内容 | `V116_BuyingTheThirdCopyMergesInTheSameCommandWhereTheLeftmostStands`、`V116_ClaimingTheThirdCopyFromTheBossLootMergesTooAndCostsNothing` |
| 反例：两张、钻石加两张一星、不同名、唯一卡；调试对局 | `V116_TwoCopiesADiamondWithTwoCopiesOtherNamesAndUniqueCardsDoNotMerge`、`V116_ADebugWorkspaceNeverMergesAndKeepsItsLimits` |
| 栏位满与 10 张满时买第三张（货架与奖励）；金币不够仍被拒 | `V116_AFullRowTakesTheCopyThatMergesAndRefusesAnyOtherCard`、`V116_TenCardsStillTakeTheCopyThatMergesFromTheShelfAndFromTheLoot` |
| 三张带不同附魔；带同种附魔（五种折现金额）；混合 | `V116_ThreeDifferentEnchantmentsAllStayOnTheDiamondInCardOrder`、`V116_ARepeatedEnchantmentIsKeptOnceAndTheOthersTurnIntoGold`（5 例）、`V116_ARepeatAmongDifferentEnchantmentsIsTheOnlyOneCashed` |
| 成长卡三张状态各异；基金、卖价加成、养成计数、昙花一现；其余状态取最左 | `V116_AGrowthCardTakesTheLargestGrownPartAndTheLargestCatchUpSeparately`、`V116_FundsAndSaleBonusesAddUpTheCultivationCountIsTheLargestAndTheCountdownTheShortest`、`V116_TheOtherStateIsTheLeftmostCardsAndOnlyGettingAColourCardDraws` |
| 合成不消耗随机数；重放结果相同 | `V116_AMergeLeavesEveryStreamWhereItWasAndTheRunReplaysToTheSameStates`（另：每个合成用例都断言四个随机流不变、回执没有随机记录） |
| 合成后再买同名卡、再凑成第二张钻石；与钻石升级的衔接 | `V116_AfterAMergeTheCardCanBeBoughtAgainAndThreeMoreCopiesMakeASecondDiamond`、`V116_ACardUpgradedByTheBossLootDoesNotCountTowardsAMerge` |
| 合成后的卡牌列（3-j） | `V116_AfterAMergeTheNextStageBindsTheMimicToItsNewNeighbour` |
| 存档往返；违反不变量的状态被拒 | 各合成用例末尾的重新载入；`V116_ANormalSaveWithThreeOneStarCopiesIsRefusedAndADebugWorkspaceIsExempt`、`V116_TheSaveKeepsTheResaleCapOfTheMergeAndRefusesABrokenOne` |
| 合成当店卖出不赚（SP-16、SP-17 的场景；三张都是本店买的；上限的时点） | `V116_ADiamondMergedInThisShopResellsForNoMoreThanItsThreeParts`、`V116_WithARecycleKingThePartsCountAtTheirOwnRates`、`V116_ThreeCopiesBoughtInOneShopNeverSellForMoreThanWasPaid`、`V116_TheCapIsWhatThePartsWereWorthWhenTheyMerged` |
| 提醒数据的持有情况 × 货架与奖励；随买、卖、领奖更新；预览与实际一致 | `V116_TheReminderCountsCopiesAndDiamondsForShelfAndLootCardsAndFollowsEveryChange` |

各宿主（提交 `27ed8bb91`，本机 .NET 10）：规则宿主 5,262 → 5,279，会话宿主 682 → 709，表现宿主 2,914 → 2,914，全部通过。Unity EditMode（同一提交，批处理 `V072BatchTests.RunEditMode`，报告 `evidence/v115/unity/nunit-20261213-110923.xml`，未入库）：9,034 项里 9,032 通过、2 失败，仍是 `PlayerVerificationBindingTests` 的那 2 项，没有新增失败。Python：`tests.test_v116_golden`、`tests.test_v116_config` 15 项通过；本段没有改 Python 文件，全套没有跑。

### M1B-2（2026-12-13，提交 `92e063916` 起）

做法与结论见 [M1B_NOTES.md](M1B_NOTES.md) §7–§13。本段**没有改任何既有断言的期望值**，没有删除用例，没有放宽阈值；既有的会话用例与表现用例一个字没有动。下表是被改动的既有测试代码：都是把样例文件里原先留给本段的部分接入对拍，比对范围只增不减。

| 编号 | 文件与位置 | 旧 | 新 | 依据 |
| --- | --- | --- | --- | --- |
| C-01 | `Rules/V113GoldenTests` `V113Golden.FunctionKinds` / `DeferredFunctionKinds` | `freeUnlocksPerHand`、`grantCount`、`mercenaryDice`、`giftOffer` 在“留给后续工作包”的名单里（5 类），对拍 12 类 | 这四类移到对拍名单（16 类），留给后面的只剩 `endlessTargets`（M3）；两份名单合起来仍是文件的 17 类，`GoldenV113_FileIsTheP113SetWith2311UniqueCases` 里对 17 类及其条数的断言原样通过 | 规则细则 2.2、7-d，DIAMOND_PARAMS；任务书“全部对拍 0 处不一致” |
| C-02 | 同上，`FunctionCompared["sellPrice"]` / `FunctionNotCompared["sellPrice"]` | 比对 `listPrice`、`recyclePrice`、`salePrice`、`mergedPartPrices`；不比对 `extraGold` | 加比对 `extraGold`；`sellPrice` 没有不比对的字段了 | 2.6-e |
| C-03 | 同上，`FunctionCompared` / `FunctionNotCompared` / `FunctionInputs`、`FunctionActual` 的四个新分支、`GoldenV113_RuleFunctionVectorsHaveUniqueIdsAndTheDocumentedFields` 的前缀表与下限表 | 12 类 | 加四类：字段（`freeUnlocks`、`sourceIds`；`perSource`、`asked`、`granted`；`temporaryDiceCap`、`asked`、`granted`；`choices`、`picks`）全部比对；前缀 `FU-`、`GC-`、`MD-`、`GO-`；下限 7、45、6、7（文件里的条数）。原有各项不变 | W4_NOTES §1、§3.11 |
| C-04 | `Rules/RulesTests` `GoldenJson_AllOriginalNullTokensAreAccountedFor` | `grantCount`、`giftOffer` 的空值经“留给后续工作包的种类”一支只计数 | 两类既已对拍，改为与 `sellPrice`、`mergeResult` 同一支只计数（`room` 在没有会话上限参与时为空）；`freeUnlocksPerHand`、`mercenaryDice` 没有空值，走“不允许有空值”的一支。计数方式与总数的断言不变 | W4 读法 G-03 的字段说明 |

不是测试、但属于校验逻辑的改动（都只放宽到规则细则允许的范围，一星状态下与原来等价）：

- `GameSession.ValidateState` 的临时骰数量：上限由配置的 3 改为“持有活着的钻石雇佣兵时是它的 `temporaryDiceCap`（4），否则 3”（DIAMOND_PARAMS C136）。
- `ValidateActiveHand` 的免费撤回：由“用过就必须有回心转意来源”改为“已用次数不超过当手的次数（各来源里最大的一个）”，并检查新字段 `unlockCardExtraUses`（7-d）。没有钻石时两种写法等价。
- `ControllerRules.ValidateInstances`、`ValidateDynamicState`、`EmptyOfferController`：新字段 `scapegoatUses` 的取值范围与“报价不带旧状态”（12-c）。

新增测试：

| 文件 | 内容 | 用例数 |
| --- | --- | ---: |
| `Rules/V113GoldenTests` 的函数向量 | `grantCount` GC-01 至 GC-45、`mercenaryDice` MD-01 至 MD-06、`giftOffer` GO-01 至 GO-07、`freeUnlocksPerHand` FU-01 至 FU-07（另：`sellPrice` 21 条多比对一个字段） | 65 |
| `Rules/V116RulesTests` | 计分说明红组备注（一星不变、钻石红运当头单列、两张卡各自不叠加）；会话一侧的纯函数（17 张卡一星与钻石的量、一星模仿与钻石模仿、钻石加一星、失效；余量；临时骰上限；替罪羊次数与装备校验；回收大王的金币） | 2 |
| `Session/V116DiamondSessionTests`（新文件） | 见下 | 23 |

`V116DiamondSessionTests` 对应任务书 M1B-2 的验收（每张卡“一星、钻石、钻石加一星”；随机抽取的次序与次数）：

| 卡 | 用例 | 随机抽取的断言 |
| --- | --- | --- |
| 一星行为不变（21 张卡） | `V116_ARunWithoutDiamondsLeavesTheReceiptsAndStatesItLeftBeforeTheSessionSideDiamonds` | 三局脚本对局的全部回执与状态的摘要，在本段动规则之前录得（M1B_NOTES §9） |
| C95（含一星模仿、钻石模仿） | `V116_SteadyJobPaysThreeGoldAStageAndTwelveAsADiamond` | 不抽 |
| C133 | `V116_BountyHunterPaysTheBossAndPressureGoldOfItsStar` | 不抽 |
| C96 | `V116_CompoundInterestRaisesThePrincipalByTheAmountOfItsStar` | 不抽 |
| C97（每关 2 次不变） | `V116_WarChestPaysTheGoldOfItsStarAndStillTwiceAStage` | 不抽 |
| C99（钻石卡算 1 张；SP-20） | `V116_TreasureBowlRaisesEveryCardByTheAmountOfItsStarAndADiamondIsOneCard` | 不抽 |
| C52（含模仿；SP-18、SP-19） | `V116_GrowthFundGainsThreeAStageAndTwelveAsADiamondEachCardItsOwn` | 不抽 |
| C98（最低价 1；买进再卖出） | `V116_HagglerTakesOneOffAndFourAsADiamondNeverBelowOne` | 不抽 |
| C05（每手每来源一次） | `V116_ThreeMoreRollsBecomeTwelveForADiamondOnceAHandPerSource` | 不抽 |
| C110（GC-34、GC-36 的场景） | `V116_GrabBagDrawsOneItemAndFourAsADiamondOneTicketEachWhileThereIsRoom` | 每个道具 1 张票，范围 13；从命令前的随机流状态重放出同样的道具，流的末状态相同；放不下的不抽 |
| C136（MD-01、MD-02、MD-06 的场景；上限 4 的存档校验；I02） | `V116_MercenaryBringsOneDieAndFourAsADiamondUnderTheCapOfFour` | 不抽（回执里没有随机记录） |
| C112（栏位、10 张上限） | `V116_PaddingTheRanksGivesUpToFourCommonCardsOneByOne` | 每张 1 张票，范围逐张减 1；按票重放出同样的卡；此外不抽 |
| C114（GC-42、GC-44 的场景） | `V116_TheTouchEnchantsOneOtherCardPerBossAndFourAsADiamondDrawnOneAfterTheOther` | 每次“目标、附魔”两张票，目标票的范围是当时没有附魔的其他卡数；按票重放出同样的目标；此外不抽 |
| C116（GC-38、GC-40 的场景） | `V116_RecruitingAddsOneDiePerBossAndFourAsADiamondUpToEightPermanentDice` | 每颗骰一组生成票（以模板票计数），放不下的不抽；全部在效果流 |
| C115（含一星模仿） | `V116_AccidentalWillowsDoesItsThreeFacesOnceAndFourTimesOverAsADiamond` | 每遍“面、改造”各 3 张票，面票范围每遍都是 6、5、4（一遍之内互不相同，下一遍重新开始） |
| C120、C121（先后次序；一星模仿） | `V116_ForcingTheSeedlingsAndMakingLittleOfItRunFourPassesAsDiamondsEachOnTheFacesAsTheyAre` | 不抽；逐面的点数按规则手算 |
| C111、C113（GO-01 至 GO-04、GO-06、GO-07 的场景；GO-03 的道具栏） | `V116_PedlarAndSmithyOfferThreeToPickOneAndFourToTakeAllAsDiamonds` | 每个候选 1 张票，范围逐张减 1，是这家店最后抽的；杂货郎按票重放出同样的道具 |
| C140（SP-11、SP-13、SP-14、SP-15 的场景；模仿） | `V116_ADiamondRecyclerPaysThreeGoldOnTopOfASaleButNotForItselfNorForACardOfThisShop` | 不抽 |
| 买进再卖出不赚（钻石砍价高手 + 钻石回收大王；SP-17；三张都在本店买） | `V116_BuyingAndSellingInOneShopNeverPaysWithADiamondHagglerAndADiamondRecycler` | 不抽 |
| C154（FU-02 至 FU-06；存档校验） | `V116_ChangeOfHeartGivesOneFreeUnlockAHandAndTwoAsADiamondNeverAddedUp` | 不抽 |
| C154（FU-07 失效；调试场景往返） | `V116_ADisabledDiamondChangeOfHeartLeavesTheAllowanceOfTheOtherAndASceneCarriesTheCount` | 不抽 |
| C131（正式对局连过四个首领） | `V116_ADiamondScapegoatLiftsFourBossModifiersAndDestroysItselfOnTheFourth` | 不抽 |
| C131（一星、两张并存、模仿、存档校验、三张合成） | `V116_OnlyTheLeftmostScapegoatActsAndAOneStarOneStillDiesAtItsFirstUse` | 不抽 |

“三张一星”的对照（样例里标 R10 的向量）只在调试对局里才摆得出来，由规则宿主的函数向量比对；会话测试跑的是正式对局里摆得出的三种持有方式。

各宿主（提交 `5b6bc9edc`，本机 .NET 10）：规则宿主 5,279 → 5,346，会话宿主 709 → 732，表现宿主 2,914 → 2,914，全部通过。Unity EditMode：提交 `5b6bc9edc` 的代码，批处理 `V072BatchTests.RunEditMode`，报告 `evidence/v115/unity/nunit-20261213-120916.xml`（未入库）：9,124 项里 9,122 通过、2 失败，仍是 `PlayerVerificationBindingTests` 的那 2 项，没有新增失败（基线 9,034，+90）。Python：`tests.test_v116_golden`、`tests.test_v116_config` 15 项通过；本段没有改 Python 文件，全套没有跑。

### M2（2026-12-14，提交 `5a53a2cce` 起）

做法与结论见 [M2_NOTES.md](M2_NOTES.md)。会话宿主与规则宿主原有的用例**一条没有改**，全部原样通过（包括 M1B-2 录制的三局一星对局）；改动的既有断言只有表现宿主里正式记录写出的确切文本 4 条，都因为文件升到 `schema` 2（规则细则 9.3-c）。没有删除用例，没有放宽阈值。

| 编号 | 文件与用例 | 条数 | 旧 | 新 | 依据 |
| --- | --- | ---: | --- | --- | --- |
| M2-01 | `Presentation/V115DifficultyRecordTests` `V115_D03_AnOlderRecordFileKeepsItsHandRecordAndGainsTheTier` | 1 | 写入后的文本含 `"schema":1`（“其他字段保留”） | 含 `"schema":2`：`schema` 成为记录自己的成员，原位改写。分数与档位的两条断言不变 | 9.3-c |
| M2-02 | 同上，`V115_D03_AnySoundObjectReadsAndAWriteChangesOnlyItsOwnTwoMembers` 的最后一条 | 1 | 键名转义的文件写入后为 `{"historicalHighestHand\u0053core":"80","highestDifficulty\u0043leared":5}\n`（“没有加成员”） | 开头多出 `"schema":2,"sets":{…}`（六个骰组，标准骰组 5 档），两个转义键的值仍原位改写；同一用例里“嵌套对象、字符串原样保留”“档位与分数原位改写”的四条断言不变 | 9.3-c |
| M2-03 | 同上，`V115_D03_ARepairKeepsTheBackupsOtherMembersAndAHugeFileIsDamage` | 1 | 从备份修复后为 `{"keep":"me","historicalHighestHandScore":"40","highestDifficultyCleared":3}\n` | 开头多出 `"schema":2,"sets":{…}`（标准骰组 3 档），`keep` 仍保留 | 9.3-c |
| M2-04 | 同上，`V115_D03_AWriteNeverMakesAFileTheNextLoadRejects`（两个用例共用一条断言） | 1 | 超过 1 MiB 时只写记录：`{"schema":1,"historicalHighestHandScore":"<分>","highestDifficultyCleared":5}\n` | `{"schema":2,"historicalHighestHandScore":"<分>","highestDifficultyCleared":5,"sets":{…}}\n`；“写出的文件不超过 1 MiB、下一次载入不拒绝、原文件成为备份”的断言不变 | 9.3-c |

为写这 4 条断言，测试类加了一个辅助函数 `Sets(stdTier)`（六个骰组、只有标准骰组有档位时 `sets` 的文本）。`Runtime/Presentation/Validation~/PresentationValidation.csproj` 加了新测试文件 `V116SetRecordTests.cs` 的编译项。

不是测试、但属于校验逻辑的改动：

- `GameSession.ValidateState`：存档必须有配置认识的骰组编号；卡牌栏位 = 本局骰组的起点 + 购买次数，且不超过骰组的上限（原来是配置的 5 与 7；标准骰组相同）；正式对局的颜色等级不低于骰组的起始等级（标准骰组为 0，等于原来）。
- `GameSession.ApplyDebugScene`：场景的栏位购买次数按场景骰组的起点与上限检查（原来按配置；标准骰组相同）。
- `GameConfig.Validate`：标准骰子（`diceDefinition`）必须是 F01–F06 的顺序、每面权重 1、无纹理、非黄金、非玻璃（现在的配置就是这样）。
- `FormalRecordStore` 的读法：`schema` 只认 1、2（没有为 1），其余按损坏；`schema` 2 的 `sets` 必须是对象；逐骰组的读法见 M2_NOTES §3。V1.1.5 的全部损坏用例（18 种结构损坏、12 种字节与空白、档位越界等）原样通过。

新增测试：

| 文件 | 内容 | 用例数 |
| --- | --- | ---: |
| `Session/V116StartingSetSessionTests`（新文件） | 标准骰组逐字节（录制，规则改动前录得）与写明 `std` 相同；S01 六个骰组逐颗逐面（规则正文与配置两边）、开局卡、颜色等级、投掷、栏位、其余开局与标准相同；不认识的骰组被拒；精兵（每手 4 次、带投掷附魔 5 次、首领“孤掷”2 次、破咒符解除后 4 次）；宁缺毋滥按 5 颗；人海（扩充栏位只能买 1 次、6 个栏位后不上架，标准仍是 2 次）；深蓝（全蓝 2 级起，计分读 2 级，研习从 2 级起价并升到 3）；阶梯（顺子触发顺水推舟并成长 1.5，照常卖出）；六个骰组开局与商店里的存档往返；非法状态被拒与调试豁免；调试工作区选骰组；S04 练习用标准骰组 | 13 |
| `Rules/V116StartingSetRulesTests`（新文件） | 骰组骰子与标准骰子逐字段相同；骰组的查找；投掷预算（骰组、附魔、首领的增减与固定次数、沉默）；配置校验的新条款 | 4 |
| `Presentation/V116SetRecordTests`（新文件） | `schema` 2 的写出文本与读回；`schema` 1 与没有 `schema` 的旧文件（含不读的 `sets`）读作标准骰组；40 种损坏或异常文件各一例（整个文件损坏 14 种：不是 JSON、截断、空文件、schema 3、远大于 2、0、负数、字符串、小数、写两次、sets 不是对象、sets 是字符串、sets 写两次、顶层档位越界；逐骰组 26 种：不认识的骰组（两例，一例的项是坏的）、不认识的难度、档位越界、负数、小数、字符串、null 与 true、项不是对象、endless 不是对象、无尽值为负、小数、字符串、超过 2^31−1、骰组写两次、档位写两次、endless 写两次、难度写两次、转义的编号、项里的其他成员、项没有档位、sets.std 与顶层不同、sets.std 不健全、sets.std 缺失、schema 2 没有 sets、空 sets），都不崩溃、读法符合 9.3-e，损坏的在下一次正式记录时被覆盖、健全的写入后保留读到的每个骰组；损坏文件读健全备份的全部骰组（3 例）；缺失文件；两个存储同时记不同骰组不丢值；无尽记录只升不降；S05 解锁（标准骰组通关任一档后其余五组开放；各骰组的阶梯互不影响）；`sets.std` 与顶层 | 53 |

各宿主（本机 .NET 10）：规则宿主 5,346 → 5,350，会话宿主 732 → 745（提交 `31ae0322f`），表现宿主 2,914 → 2,967（提交 `c9dbe16a2`），全部通过。Unity EditMode（提交 `c9dbe16a2` 的代码，批处理 `V072BatchTests.RunEditMode`，报告 `evidence/v115/unity/nunit-20261214-065840.xml`，未入库）：9,194 项里 9,192 通过、2 失败，仍是 `PlayerVerificationBindingTests` 的那 2 项，没有新增失败（基线 9,124，+70）。Python：`tests.test_v116_golden`、`tests.test_v116_config` 15 项通过，`tools/v116_config.py --check` 一致；本包没有改 Python 文件，全套没有跑。

#### M2 验收时协调者的改动（2026-12-14）

协调者在 `92584479d` 上复跑：规则宿主 5,350、会话宿主 745、表现宿主 2,967 全过，`tools/v116_config.py --check` 一致，`tests.test_v116_golden`、`tests.test_v116_config`、`tests.test_v116_balance_sim` 22 项通过。随后按规则细则 13.1 的 A29 改了正式记录的两处读法（R-04、R-08），改动的是本包新写的 `V116SetRecordTests` 里的断言：

| 编号 | 用例 | 旧 | 新 | 依据 |
| --- | --- | --- | --- | --- |
| M2-05 | `V116_S03_EachDamagedOrUnusualFileReadsAsTheRulesSayAndNeverThrows(sets.std and the top level differ)`（顶层 4、`sets.std` 2） | 标准骰组读 2 | 读 4（取两者较大的） | A29（R-04） |
| M2-06 | `V116_S03_SetsStdIsTheStandardSetsRecordAndTheTopLevelFollowsIt` | 顶层 4、`sets.std` 2 时读 2，4 档不开放 | 改名 `V116_S03_ATierAnOlderGameRaisedAtTheTopLevelIsKept`：读 4，5 档开放，`sets.std` 的无尽记录照读；通关 3 档什么都不写，通关 5 档后顶层与 `sets.std` 都写 5 | A29（R-04） |
| M2-07 | 同一个参数化用例的“unknown set”“unknown set with a bad entry” | 写入后不保留不认识的骰组（注释“drops what it did not”） | 不认识的骰组成员照原文写在六个骰组之后（后一例把冒号前后加了空格，验证原样保留） | A29（R-08） |

新增 1 个用例：同一参数化用例的“sets.std above the top level”（顶层 1、`sets.std` 3 读 3，无尽照读）。表现宿主 2,967 → 2,968，全部通过。变异检查：把两处改回原读法，表现宿主 4 项失败（M2-05、M2-06、M2-07 的两例），恢复后全过。规则宿主与会话宿主不编译 `FormalRecordStore`，没有重跑；Unity EditMode 没有重跑。
### W6 主线曲线写进配置（2026-12-14，提交 `4f23fdb5a`，协调者）

配置五档第 8 关起的目标变了（规则细则没有变，曲线是校准量）。无尽目标以各档第 24 关为 B(0)，所以黄金样例里 100 条 `endlessTargets` 的期望值随之重算（独立参考实现 `tools/v116_golden.py write`；C# 一侧这时还没有实现，属于 M3）。规则细则 10.2-e 的算例是在 B(0) = 1.16 亿（p1.1.5 的三档第 24 关）上写的，三档改到 2.6 亿后不能再用当前配置核对：

| 编号 | 位置 | 旧 | 新 | 依据 |
| --- | --- | --- | --- | --- |
| W6-01 | `tools/v116_golden.py` 的用例生成：三档第 1–3 组的 `endlessTargets` 带“10.2-e例”标签并以算例为期望值；必需标签表里有“10.2-e例” | 用当前配置的三档 | 去掉这 3 条的算例期望值与标签（它们仍由参考实现按当前配置给出期望值）；算例改在抽查里用 `with_stage24` 固定 B(0) = 1.16 亿核对，九个目标的期望值不变 | 10.2-e（例子说明算法） |
| W6-02 | `tests/test_v116_golden.py` 的 `test_10_2_e_nine_targets` | 读当前配置的三档 | 读 `with_stage24(cfg, "D3", 116000000)`，期望值不变 | 同上 |

Python：`tests.test_v116_golden`、`tests.test_v116_config`、`tests.test_v116_balance_sim`、`tests.test_opening_dp` 42 项通过；`tools/v116_config.py --check` 一致；`tools/v116_golden.py check` 一致。

三个宿主在 `4f23fdb5a` 的导出副本上（不受工作区里 M3 未提交改动的影响）：规则宿主 5,350 / 5,350、表现宿主 2,968 / 2,968；会话宿主 745 项里 4 项失败，都因为目标变了。同一份代码换回 `2f9152a07` 的配置跑会话宿主是 745 / 745，所以失败只来自配置。处理如下（代码不变，只改测试）：

| 编号 | 用例 | 旧 | 新 | 依据 |
| --- | --- | --- | --- | --- |
| W6-03 | `ItemAndSaveTests.TwentyFourStageFlowSupportsEightRiskBranchesAndNoFinalShop` | 七张一星卡的固定构筑（每手约 3,900 万）；一档第 23 关高压目标 1.05 亿、第 24 关 8,600 万打不过 | 同样七张卡都设为钻石（`star = 2`，正式对局里合法），每手约 2.69 亿，24 关都是第一手过关；最紧的是第 24 关在 B39 下 2.52 倍、第 23 关高压 2.57 倍。流程上的断言一条不变 | W6 曲线（同 V1.1.3、V1.1.5 校准后加强构筑的先例 T-025） |
| W6-04 | `V116DiamondSessionTests.V116_ARunWithoutDiamondsLeavesTheReceiptsAndStatesItLeftBeforeTheSessionSideDiamonds` 的三个摘要 | `af1fde7c…`、`e8a89547…`、`7dcdad00…`（M1B-2 之前的代码与旧曲线录得） | `91841f78…`、`7dc553f2…`、`80b1ac9d…`（`4f23fdb5a` 上用同一份代码重录） | W6 曲线；旧配置下仍得旧摘要 |
| W6-05 | `V116StartingSetSessionTests` 的两个用例（M2 录下的一档、五档两局） | `70eb5a08…`、`bf863446…` | `2436808a…`、`7e09e8ce…`；练习局的摘要 `ca5cdcf2…` 不变 | 同上 |

改后会话宿主 745 / 745（同一导出副本、新配置）。Unity EditMode 没有重跑（M3 正在串行使用 Unity 工程）。

### M3（2026-12-14，提交 `ad40667fc` 起）

做法与结论见 [M3_NOTES.md](M3_NOTES.md)。本包**没有改任何既有断言的期望值**，没有删除用例，没有放宽阈值；既有的规则、会话、表现用例在每个提交上都原样通过（含 M1B-2、M2 与 W6 录下的摘要）。下表是被改动的既有测试代码与宿主：

| 编号 | 文件与位置 | 旧 | 新 | 依据 |
| --- | --- | --- | --- | --- |
| M3-01 | `Rules/V113GoldenTests` `V113Golden.FunctionKinds` / `DeferredFunctionKinds` | `endlessTargets` 在“留给后续工作包”的名单里，对拍 16 类 | 移到对拍名单（17 类），留给后面的名单为空；两份名单合起来仍是文件的 17 类，`GoldenV113_FileIsTheP113SetWith2311UniqueCases` 原样通过 | 10.2；任务书 M3-1 |
| M3-02 | 同上，`FunctionCompared` / `FunctionNotCompared` / `FunctionInputs`、`FunctionActual` 的新分支、`GoldenV113_RuleFunctionVectorsHaveUniqueIdsAndTheDocumentedFields` 的前缀表与下限表 | 16 类 | 加 `endlessTargets`：五个字段（`base`、`normalTarget`、`pressureTarget`、`pressureChallengeTarget`、`bossTarget`）全部比对，输入 `difficultyId`、`group`，前缀 `ET-`，下限 100（文件里的条数）。`RulesTests.GoldenJson_AllOriginalNullTokensAreAccountedFor` 没有改：这 100 条没有空值，改走“不允许空值”的一支，空值总数不变 | W4_NOTES §1 |
| M3-03 | `Session/V116StartingSetSessionTests` 的 `AddedByM2`（M2 录制时不写的字段名） | `startingSetId` | 再加 M3 新增的字段名（`V116EndlessMainLineTests.AddedByM3`：对局的五个无尽字段、命令的 `endlessStage`）；两局一档、五档与练习局的摘要都不变 | 录制只比较改动前就有的字段（M2 的做法） |
| M3-04 | `Session/V116EndlessMainLineTests`（本包第一个提交录下并钉住）的 `Dump` | 只在 `RunState` 上略去 M3 的字段 | 在任何类型上按名字略去（命令多了 `endlessStage`），`AddedByM3` 加 `endlessStage`；三份摘要不变 | 同上 |
| M3-05 | `Core/Session/Validation~/Program.cs`（会话宿主） | 跑全部用例 | 可选的第二个参数：只跑名字含它的用例（工作中快速检查用；验收照旧不带它跑全部） | — |
| M3-06 | `Runtime/Presentation/Validation~/PresentationValidation.csproj`（表现宿主） | — | 编译新测试文件 `V116EndlessRecordTests.cs` | — |

不是测试、但属于校验逻辑的改动（主线上与原来等价）：

- `GameSession.ValidateState`：阶段多了 `EndlessEnded`；关卡位置在进入无尽后可以越过第 24 关（`StageTable`）；通关状态之后的商店只在无尽中合法；结算后继多了 `EndlessEnded`；新的 `ValidateEndless`（无尽状态与进度、组计划的减益池、一轮不重复、奖励不与上一份同种、每段的保底、第 24 关奖励不与第 7 周期同种、止步关的位置；调试工作区只要求减益与奖励是已知的）；附魔数量上限按模式（`ControllerRules.MaxEnchantments`：主线一星 1、钻石 3，无尽里允许的全部）。
- `ServiceLegal("O09")`、`ServiceLegal("O11")`：在无尽里分别按本轮未占用的减益、还缺附魔的卡判断。
- `FormalRecordStore.NoteRun`：处在无尽中或无尽已结束的对局也算通过这一档；写入无尽最远关。

新增测试：

| 文件 | 内容 | 用例数 |
| --- | --- | ---: |
| `Rules/V113GoldenTests` 的函数向量 | `endlessTargets` ET-01 至 ET-100（五档 × 第 1–20 组，W6 曲线） | 100 |
| `Rules/V116EndlessRulesTests`（新文件） | 入口按配置读主线；两位有效数字的取法（恰好一半进位、不小于 100）；10.2-e 的算例（B(0) = 1.16 亿）；五档 × 25 组与手工长除法的取整逐个相同 | 4 |
| `Session/V116EndlessMainLineTests`（新文件，本包第一个提交） | 三局录制的摘要（M3-2） | 1 |
| `Session/V116EndlessSessionTests`（新文件，含 `V116EndlessEnchantSessionTests.cs`） | E01 进入的条件与等待、E02 进入时的抽取次序与第 24 关之后的商店、第 24 关奖励不与第 7 周期同种（七种逐个）、E03 五档 × 21 组的目标、E04/E09 五个种子各 100 组的计划逐组核对、下一组计划在首领关结算时抽（含 C112/C114/C116/C129/C132 在无尽里照常）、贿赂首领在本轮里重抽与一轮最后一组不可买、破咒符与替罪羊、E06 两种止步、无尽中途存读、非法无尽状态与 10.4-c 的上限、调试接口；E05 附魔上限按模式、附魔台的对象与抽法（六种行与全满、主线对照）、点化、无尽里合成出 5 个附魔、5 个附魔各算一次 | 19 |
| `Presentation/V116EndlessRecordTests`（新文件） | `EndlessStagesCleared` 的各种情形；无尽记录按骰组与难度只升不降并写进文件；无尽中的对局算通过这一档、练习与调试不写 | 3 |

各宿主的通过数与 Unity EditMode 的结果见 M3_NOTES §4。

#### M3 验收时协调者的复跑（2026-12-14）

协调者在 `2e394d401` 的导出副本上（工作区之外）复跑：规则宿主 5,454 / 5,454、会话宿主 764 / 764、表现宿主 2,971 / 2,971；`tools/v116_config.py --check`、`tools/v116_golden.py check` 一致；`tests.test_v116_golden`、`test_v116_config`、`test_v116_balance_sim`、`test_opening_dp` 42 项通过；从导出副本构建模拟器，`verify --n 100000` 0 差异、覆盖无缺口。核对过 M3 的测试改动里没有删去或改变任何断言与钉住的摘要。随后规则细则加了 A30、A31，黄金样例的文件头随之重生成，规则宿主在工作区复跑 5,454 / 5,454。没有复跑 Unity EditMode（M3 报告 9,321 项，只有已知的 2 项失败）。

### E07 的对照回放（2026-12-15，协调者；规则细则 13.1 的 A30，用户 2026-12-15 批准）

新增测试（会话宿主与 Unity EditMode 都编译）：

| 文件 | 内容 | 用例数 |
| --- | --- | ---: |
| `Session/E07ControlReplay.cs`（新文件，不是测试类） | 逐条命令重放 24 关记录，每条命令后把整个状态写成规范文本再取 SHA-256（按字段名排序；去掉 p1.1.6 新加的字段、版本头与回执链；空字符串与空列表同 null）；严格的 JSON 读取。规范文本沿用 M3 诊断用的写法（M3_NOTES §8）。同一个文件也由 `tools/v116_e07_reference.py` 拿去和 p1.1.5 的发行代码（`ad76e25c7`）一起编译，算出参考数据，所以它不能用 NUnit，也只能用两版代码都有的东西 | — |
| `Session/V116E07ControlReplayTests`（新文件） | 对照配置只能经测试入口载入（发布校验、公开的会话构造都拒绝它；测试入口拒绝发布配置；四项控制各自单独放进发布配置都被拒；对照里留着 L7 或保底窗口也被拒）；对照只收回列明的值（唯一名单是发布名单的前 25 张、留白 125 / 125、五档目标第 1–7 关与发布相同、其余不高于发布）；保底窗口 0–0 不抽（20 个种子，对照里计划没有 L7，发布配置的第 4–7 周期都有）；规范文本文件与参考数据记录的一致；两条 p1.1.5 记录在对照配置下逐条命令与参考相同（一档 361 条、三档 307 条，到第 24 关通关） | 6 |

参考数据 `DicePrototype/Assets/Game/Data/E07ControlReplayV116.json`：`python tools/v116_e07_reference.py write` 用 `git archive` 取出 `ad76e25c7` 的规则与会话代码和它的配置，放到仓库外的临时目录，和上面的规范文本文件一起编译、重放两条记录，写下每条命令的散列、终局状态，以及对照要收回的 p1.1.5 值（唯一名单、留白两项、五档目标）；`check` 重做一遍并要求逐字节相同。工作区的规则代码不参与参考数据。

不是测试、但属于校验逻辑与规则的改动：

- 规则细则 4-c：保底周期写成 0–0 表示没有保底、不抽；发布配置不许这样写。`GameSession.BuildCyclePlan` 照此实现，发布配置（4–7）下行为不变。
- `GameConfig.Validate()` 改为 `Validate(false)`；新增 `internal ValidateE07Control()`：唯一名单取前 25 张、L7 权重必须为 0、保底窗口必须为 0–0，其余与发布校验相同。`GameSession` 的公开构造照旧调 `Validate()`；新增 `internal static ForE07Control`。Core 程序集加了 `InternalsVisibleTo("DiceCraft.EditMode")`，只为这个测试。
- 模拟器的配置替身 `ConfigValidationRelaxed.cs` 加了 `ValidateE07Control()`（直接抛出：模拟器不用对照配置），否则编译不过。

协调者的检查：
- 参考数据的 361 + 307 个散列与 M3 诊断目录里独立写的重放器在 p1.1.5 代码上的输出（`artifacts/cache/v116/m3/e07/out-p115-D*.txt`）逐条相同。
- 变异：对照不收回五档目标时，两条记录分别在第 101 条、第 97 条命令（第 7 关后离店、第 8 关的预告）报不同。
- 工作区：规则宿主 5,454 / 5,454、会话宿主 770 / 770（764 + 新增 6）、表现宿主 2,971 / 2,971；黄金样例（规则细则改了，文件头重生成）`write` 后 `check` 一致；`tools/v116_config.py --check` 一致；Python 42 项通过；模拟器重新构建，`verify --n 100000` 0 差异、覆盖无缺口。
- 没有跑 Unity EditMode（新测试在 Unity 里读仓库根下的 `evidence/v115/balance/` 两条记录）。

### 赤红骰组的全红从 2 级起（2026-12-17，协调者；用户 2026-12-17 定，方案 §2.5 的 P14）

配置生成器里赤红骰组加 `colorLevels {"all_red": 2}` 与说明文字“全红从2级起步”，规则细则 9.2 同改。独立参考实现 `tools/v116_golden.py` 自己抄了一份 9.2 的骰组表，用来核对配置，红组一行同改；黄金样例只有文件头（配置散列）变。

| 编号 | 位置 | 旧 | 新 | 依据 |
| --- | --- | --- | --- | --- |
| S-01 | `V116StartingSetSessionTests` 逐组开局检查里全红的起始等级 | 六组都是 0 | 赤红 2，其余 0（下一行的断言本来就按配置逐色比较，不用改） | 9.2 |
| S-02 | `tools/v116_golden.py` 的 `check_config` 骰组表 | 赤红没有颜色等级 | 赤红 `{"all_red": 2}` | 9.2 |

工作区：规则宿主 5,454 / 5,454、会话宿主 770 / 770、表现宿主 2,971 / 2,971；黄金样例 `write` 后 `check` 一致；`tools/v116_config.py --check` 一致；Python 48 项通过。新配置与校准用的 `v116_r2.json` 只差赤红一组，赤红一组又与跟进 1、2 量过的 `v116_r2_red2.json` 除说明文字外相同。没有跑 Unity EditMode。

### 人海骰组开局送板凳深度（2026-12-17，协调者；用户 2026-12-17 定，一档结果在 B05、B07 之内才落实）

一档 `s_crowdC70_D1` 55.7%（B05 上限 58%，B07 上限 60%），三档 36.0%（上限 37%），条件满足。配置生成器里人海骰组加 `startControllerIds ["C70"]` 与说明文字“开局带板凳深度”，规则细则 9.2 同改。

| 编号 | 位置 | 旧 | 新 | 依据 |
| --- | --- | --- | --- | --- |
| S-03 | `V116StartingSetSessionTests` 逐组开局检查里的开局卡 | 只有阶梯有（C83） | 阶梯 C83，人海 C70（下一行按配置比较的断言不用改；开局卡一星、无附魔、成长为 0 的检查对 C70 同样成立） | 9.2、9.1-e |
| S-04 | `tools/v116_golden.py` 的 `check_config` 骰组表 | 人海没有开局卡 | 人海 `["C70"]` | 9.2 |

工作区：规则宿主 5,454 / 5,454、会话宿主 770 / 770、表现宿主 2,971 / 2,971；黄金样例 `write` 后 `check` 一致；配置检查一致；Python 48 项通过。新配置与 `v116_r2.json` 只差赤红、人海两组，人海一组与量过的 `v116_r2_crowdC70.json` 除说明文字外相同。没有跑 Unity EditMode。

### W7a 无尽模式的界面（2026-12-17，提交见 [W7A_NOTES.md](W7A_NOTES.md) §1）

本包**没有改任何既有断言**，没有删除用例，没有放宽阈值。被改动的既有测试代码只有表现宿主的工程文件：

| 编号 | 文件与位置 | 旧 | 新 | 依据 |
| --- | --- | --- | --- | --- |
| W7A-01 | `Runtime/Presentation/Validation~/PresentationValidation.csproj`（表现宿主） | — | 编译新文件 `EndlessView116.cs` 与新测试 `V116EndlessViewTests.cs` | — |

新增测试：

| 文件 | 内容 | 用例数 |
| --- | --- | ---: |
| `EditMode/Presentation/V116EndlessViewTests`（新文件，表现宿主也跑） | 主线与无尽的关卡名、周期名、类型（无尽第 1、2、3、7 关，第 31 组，第 1000 组，表外不抛异常）；商店通向的下一关；顶栏的点与章节条的组窗口；通关画面一块的三种状态只看 `EnterEndlessError()`；止步画面的标题、位置、记录行与“新纪录”的有、无、不知道三种；调试工作区跳到无尽第 1、6、92 关后名字与会话的状态、周期面板、组计划、目标一致，一手之中被拒 | 6 |
| `PlayMode/V116EndlessPlayModeTests`（新文件） | W7A-1：正式对局从通关画面进入无尽、打过第 1–7 关（经过两个首领与奖励、中间的商店）、第 8 关止步，逐画面核对并截图；W7A-2：拒绝时按钮不可用并写原因、练习没有这一块；W7A-3：没有新纪录、应用重启后不标；W7A-5：调试面板跳到无尽第 1、6、92 关 | 4 |

### 无尽曲线写进配置（2026-12-18，协调者；W6 校准记录第 4 步）

| 编号 | 文件与位置 | 旧 | 新 | 依据 |
| --- | --- | --- | --- | --- |
| E-01 | `EditMode/Rules/V116RulesTests` 钉住配置值的一条（`cfg.endless.growth100`、`growthStep100`） | 200、110（CP0 初值） | 400、100 | 规则细则 10.2-b：g、q 是校准量，W6 定为 g = 4、q = 1 |
| E-02 | `tools/v116_golden.py` 的 `check_config` 无尽一节 | 200、110 | 400、100 | 同上 |
| E-03 | `tools/v116_golden.py` 的文字例子抽查“v116 10.2-e 例的前三组”（B(0) 固定 1.16 亿） | 9,300 万 / 1.7 亿 / 2.3 亿；2 亿 / 3.8 亿 / 5.1 亿；4.9 亿 / 9.3 亿 / 12 亿 | 1.9 亿 / 3.5 亿 / 4.6 亿；7.4 亿 / 14 亿 / 19 亿；30 亿 / 56 亿 / 74 亿 | 规则细则 10.2-e 的例子随 g、q 改写（同一算法，手算核对过） |
| E-04 | `tests/test_v116_golden.py` 的 `test_10_2_e_nine_targets` | 同 E-03 的旧值 | 同 E-03 的新值 | 同 E-03 |
| E-05 | `EditMode/Rules/V116EndlessRulesTests.V116_Endless_TheWorkedExampleOf10_2e` | 同 E-03 的旧值 | 同 E-03 的新值 | 同 E-03 |

黄金样例的 `endlessTargets` 100 条由独立参考实现按新配置重新生成（算法不变）；按配置算目标的用例（`V116EndlessRulesTests` 等）不用改。

工作区：规则宿主 5,454 / 5,454（改 E-05 之后重跑）、会话宿主 770 / 770、表现宿主 2,977 / 2,977；黄金样例 `write` 后 `check` 一致；配置检查一致；Python `tests.test_v116_config`、`test_v116_golden`、`test_v116_diamond_text`、`test_v115_config` 31 项通过。没有跑 Unity EditMode（E-01、E-05 两条 C# 断言只在规则宿主里跑过）。
### PlayMode 用的 p1.1.5 轨迹换成 p1.1.6 的（2026-12-18，协调者；W7a 跑受影响用例时发现）

p1.1.6 激活后，三个既有 PlayMode 用例第一条断言就失败：它们重放 `evidence/v115/balance/trace_p115_D1_5000.json`，并断言轨迹的配置版本等于当前配置（p1.1.5 ≠ p1.1.6）。做法同 V1.1.5 的 T-038：用模拟器 `binF`（W5C 之后构建；规则核心与模拟器自那以后没有改动）在现行游戏配置上重录同一局（一档种子 5000，322 步，通关，0 条被拒、0 处计分或掷骰不符），存为 `evidence/v116/balance/trace_p116_D1_5000.json`。前三关的命令种类与 p1.1.5 的轨迹逐项相同。

| 编号 | 文件与位置 | 旧 | 新 | 依据 |
| --- | --- | --- | --- | --- |
| P-01 | `PlayMode/V115DifficultyPlayModeTests.PLAY_V115_D06_AFormalFirstTierWinOpensTheSecondTierAndSaysSo` | 读 p1.1.5 轨迹；最后一手提交后直接进结算 | 读 p1.1.6 轨迹；这局最后一关达标时还剩提交次数，轨迹里机器人接着发了“结束本关”，用例在界面上同样点“结束本关”（先断言此时已达标）。其余断言不变（通关、解锁二档、记录） | 配置版本断言不变；轨迹换成当前配置下录的 |
| P-02 | `PlayMode/V15SettlementPlayModeTests` 的 `NormalReceiptPath15`（`PLAY_V15_SE14_NormalMenu…`、`PLAY_V15_SE15_OrdinaryReceipt…`） | 读 p1.1.5 轨迹 | 读 p1.1.6 轨迹 | 同上 |

运行：这两个文件里的六个用例（`PLAY_V115_D06_`、`PLAY_V15_SE14_`、`PLAY_V15_SE15_`）1080p 6 / 6（`nunit-20261218-113049.xml`），720p 6 / 6（`nunit-20261218-113247.xml`）；报告在 `evidence/v115/unity/`，未入库。

### W7c 卡面与说明（2026-12-18，提交见 [W7C_NOTES.md](W7C_NOTES.md) §1）

改了一条既有断言（悬停的行表，规格要求的新行），没有删除用例，没有放宽阈值。另改了表现宿主的工程文件：

| 编号 | 文件与位置 | 旧 | 新 | 依据 |
| --- | --- | --- | --- | --- |
| W7C-01 | `Runtime/Presentation/Validation~/PresentationValidation.csproj`（表现宿主） | — | 编译新文件 `CardFaceView116.cs`、它用到的 `Runtime/PlayerNumberFormat.cs` 与新测试 `V116CardFaceViewTests.cs` | — |
| W7C-02 | `PlayMode/V114CardContextPlayModeTests.ReadCardTip114`（`PLAY_V114_CARD04_RealPlayShelfOwnedAndL1CardTooltipsAgree` 的悬停行表；C47 控制欲是一星唯一卡） | 名字、两个数值、效果、两条细则之后直接是“这一手”/卖价/“点击看全部” | 两条细则之后多三行：`Unique116`“唯一 · 不能重复持有，不能合成；可由首领奖励“钻石升级”升为钻石”、`DiamondPreviewTitle116`“钻石效果预览”、`DiamondPreview116`（目录里 C47 的 `diamond.effect`）；其余行、顺序、行距、墨迹与对比度的检查不变 | W7c 任务书“悬停与详情”：一星唯一卡写唯一一行并显示钻石效果预览 |

新增测试：

| 文件 | 内容 | 用例数 |
| --- | --- | ---: |
| `EditMode/Presentation/V116CardFaceViewTests`（新文件，表现宿主也跑） | 153 张卡都有目录的钻石文字；附魔按获得顺序（0、1、3、5 个）；悬停与详情的四种情形（合成提示只给持有的一对一星非唯一卡）；35 张成长与倒计时卡的钻石版逐张、三种状态 × 是否减半，文字等于规则的钻石读数（用例里按十进制另算），且是一星读数的 4 倍或 1 + 1.5 ×（g − 1）；“已成长”与三位小数的写法；手册新页四段 | 6 |
| `PlayMode/V116CardFacePlayModeTests`（新文件） | 四种尺寸 × 七种卡（一星、钻石、唯一、多附魔）看得见与框线像素差；六套风格；对局卡牌列、商店货架与我的构筑；153 张钻石卡面的文字；悬停与详情的四种情形；三张钻石成长卡四处读数一致；5 个附魔；手册新页 | 8 |
### PLAY_V114_N1 的版本断言（2026-12-18，协调者；W7c 跑受影响用例时发现）

| 编号 | 文件与位置 | 旧 | 新 | 依据 |
| --- | --- | --- | --- | --- |
| P-03 | `PlayMode/V114LootTextPlayModeTests.PLAY_V114_N1_L5RankTextAtStageReceiptAndRewardMatchesGeneratedDice` 第一条断言 | 配置版本是 `p1.1.5`（V1.1.5 的 T-020：确认 L5 文字没变） | `p1.1.6` | p1.1.6 的 L5 定义与 p1.1.5（`ad76e25c7`）逐字段相同，用意仍成立；其余断言不变 |

运行：1080p 1 / 1（`nunit-20261218-144845.xml`），720p 1 / 1（`-144954.xml`）。

仍然失败、期望不改的既有 PlayMode 用例（与 W7a、W7c 无关）：`PLAY_V17_DefaultLootIllustrationsInReceiptAndPicker` 与 `PLAY_V23_ThemedLootInReceiptAndPicker`（五套风格）断言战利品种类恰好 L1–L6，L7 还没有插画（W8）；`PLAY_V24_SC16_SE04_*`（六套风格，720p）新局面板五档“终关目标”出框（W7d）。

### W7b 商店与战利品（2026-12-18，提交见 [W7B_NOTES.md](W7B_NOTES.md) §1）

本包**没有改任何既有断言**，没有删除用例，没有放宽阈值。被改动的既有测试代码只有表现宿主的工程文件：

| 编号 | 文件与位置 | 旧 | 新 | 依据 |
| --- | --- | --- | --- | --- |
| W7B-01 | `Runtime/Presentation/Validation~/PresentationValidation.csproj`（表现宿主） | — | 编译新文件 `ShopLootView116.cs` 与新测试 `V116ShopLootViewTests.cs` | — |

新增测试：

| 文件 | 内容 | 用例数 |
| --- | --- | ---: |
| `EditMode/Presentation/V116ShopLootViewTests`（新文件，表现宿主也跑） | 正式对局的商店：货架与奖励的四种持有情况（另加钻石与一星同时持有）的档位、角标与四个字段都是会话的 `DuplicateCardView`；领取、购买、卖出之后其他卡随之变化；合成预览的效果、附魔、折现、成长读数、张数与栏位等于买下后的实际结果，回执文字读真实回执；栏位满、10 张满、两张不占栏位的合成；钻石升级的候选含唯一卡、领取的回执、没有一星卡时没有候选；一星写死的五处（回收大王另得的金币与实际到账、成长基金每个来源的步长与回执的增量、钻石雇佣兵的临时骰上限与会话的拒绝原因、回心转意每手的免费次数与逐次剩余、替罪羊剩余次数与 `ScapegoatKept`） | 10 |
| `PlayMode/V116ShopLootPlayModeTests`（新文件） | W7B-1：货架与奖励的四种提醒看得见（角标在卡内与稀有度框内、不压任何字与小块、边框只在两档上、流光在“立即”下也在动、不接收点击），两档边框的像素差，合成的悬停与详情；奖励页单独一例；六套风格。W7B-3：栏位满、10 张满、都放不下三种商店。W7B-4：标准、快速、减少动态、立即、跳过五种方式买下第三张，飞行中途的位置，结束的状态与画面相同，回执与提示；文字最长的三张卡的合成悬停在窗口里。W7B-5：九个候选分页不遮挡、前后并排、唯一卡、升级演出与回执、没有一星卡。W7B-6：回收大王的详情与确认框、替罪羊的选关页、成长基金的结算行。720p 商店货品行的说明 | 9 |

运行：表现宿主 2,993 / 2,993；Unity EditMode 全量 9,349 项只有已知 2 项失败；PlayMode 本包 9 项两档都过，受影响的既有用例 262 项 1080p 过 256、720p 过 250，失败的都是已知的 `PLAY_V17`、`PLAY_V23`（L7 插画）与 720p 的 `PLAY_V24_SC16_SE04_*`（新局面板），断言没有改。详见 W7B_NOTES §5。

### W7d 新局面板、大数写法、调试工作区（2026-12-18，提交见 [W7D_NOTES.md](W7D_NOTES.md) §1）

改动的既有断言**只有依据 Q12 的 5 条**（钉着旧写法的数字），没有删除用例，没有放宽阈值；与大数写法无关的既有断言没有改。另改了两处测试代码（不是断言）：

| 编号 | 文件与位置 | 旧 | 新 | 依据 |
| --- | --- | --- | --- | --- |
| W7D-01 | `Runtime/Presentation/Validation~/PresentationValidation.csproj`（表现宿主） | — | 编译新文件 `NewRunView116.cs` 与新测试 `V116NumberFormatTests.cs`、`V116NewRunViewTests.cs` | — |
| W7D-02 | `PlayMode/V11TextP0PlayModeTests.PLAY_V11_TEXT_NumberFormatUsesDecimalsSeparatorsAndShortLargeNumbers`：`Integer(999999999999999)` | `"999,999,999,999,999"`（15 位以内全写） | `"约 1,000 万亿"` | Q12：1 亿起用单位，4 位有效数字，四舍五入加“约” |
| W7D-03 | 同上：`Integer(10^15)` | `"约 1×10<sup>15</sup>"` | `"1,000 万亿"`（精确，不加“约”） | Q12：10²⁰ 之前用单位 |
| W7D-04 | 同上：`Integer(12345678901234567890)` | `"约 1.23×10<sup>19</sup>"` | `"约 1,235 亿亿"` | Q12：亿亿，10²⁰ 之前不用 ×10ⁿ |
| W7D-05 | 同上：`Times(4294967296, 1, 6)`（6 位的倍数小块） | `"约 ×4.29×10<sup>9</sup>"` | `"约 ×42.95 亿"` | Q12：同上；小块的位数限制改为“单位从 10⁶ 起”（W7D_NOTES §4 的 N-01） |
| W7D-06 | `PlayMode/Art07ScoreLabelsPlayModeTests.PLAY_ART07_ScoreLabelsPreviewMixedZeroAndRandomKeepEveryGlyphAfterRedraw`：Debug32 场景（32 张蓝色疯狂）得分条“卡牌”小块的值（3³² = 1,853,020,188,851,841，6 位的小块） | `"约 ×1.85×10<sup>15</sup>"` | `"约 ×1,853 万亿"` | Q12：10²⁰ 之前用单位、4 位有效数字；小块的位数限制见 N-01。同一用例里逐步明细的公式仍写出每一位（断言不变，照旧通过） |
| W7D-07 | `PlayMode/GameplayPlayModeTests.Setup`（夹具，不是断言） | 只隔离记住的难度 | 另隔离记住的骰组 `DiceCraft.NewRunStartingSet116`（与难度同样地保存、删除、还原） | 新偏好不能在用例之间串 |

同一用例里其余的断言（两位小数、“≈”、千位分隔、`Unlimited` 写出每一位、概率）原样保留，照旧通过。

新增测试：

| 文件 | 内容 | 用例数 |
| --- | --- | ---: |
| `EditMode/Presentation/V116NumberFormatTests`（新文件，表现宿主也跑） | 1 亿以下照旧；9、10–12、13、17、20、21 位与 25 位；精确与四舍五入（含进到下一个单位、进到 10²⁰）；负数；大于 1 亿的分数；三位小数的倍数（与 W7c 的卡面同一入口）；只给 6、9 位的小块；`Unlimited`；从 100 万起的对照门槛 | 11 |
| `EditMode/Presentation/V116NewRunViewTests`（新文件，表现宿主也跑） | 新玩家只开标准骰组一档、其余骰组写怎么开放（9.3-a）；标准骰组一档通关后六组都开，各自爬自己的阶梯（9.3-b），菜单与解锁提示的文字；每档的无尽记录与 Q12 的终关目标；每个骰组的预览就是会话开的这个骰组的新局（逐颗逐面、开局卡、投掷、提交、金币、栏位） | 4 |
| `PlayMode/V116NewRunPlayModeTests`（新文件） | W7D-1：新玩家与六组都开两种记录下的面板（骰子数、每颗骰子的六面、规则、六格的状态记录与一句话与开局卡、阶梯的状态与终关目标与无尽记录，未开放的不接收点击，看得见：画出、不截断、每个字、墨迹在框内、在格内、格不相叠、13 像素、40 像素的点击目标），换骰组时难度的回退，CP1 截图；六套风格各一遍。W7D-2：新局命令带骰组、开出的就是那个骰组，记住骰组，练习仍是标准骰组且不改记住的。W7D-3：菜单与解锁提示按本局骰组 | 4 |
| `PlayMode/V116NumbersDebugPlayModeTests`（新文件） | W7D-4：正式对局打过无尽 90 关（第 31 组，目标过 10²⁰）后商店的下一关、选关页三张卡、顶栏与关卡卡、止步画面（差多少分、本局最高单手）六套风格逐一核对写法与看得见；调试手 32 颗蓝 6 × 32 张蓝色疯狂（过 10²⁰）对 27 位的目标：顶栏、得分条、得分明细与逐步明细（每个数放得下才写全，否则 Q12）、提交之后的本关得分。W7D-5：调试工作区的星级、附魔列表（追加、移除、重复被会话拒绝并写会话的原因、什么都不变）、按骰组新建（精兵 4 颗 4 次）、不认识的骰组被会话拒绝。W7D-7：两种门槛的样例图 | 3 |

### PLAY_V26 的命令前缀（2026-12-18，协调者；W7d 跑受影响用例时发现）

| 编号 | 文件与位置 | 旧 | 新 | 依据 |
| --- | --- | --- | --- | --- |
| P-04 | `PlayMode/V26ReleaseNavigationSmokePlayModeTests` 的 `ReleasePrefix26` 与 `rulesVersion` 断言 | `configVersion` 与断言都是 `p1.1.5` | `p1.1.6` | 九条命令就是 p1.1.6 一档种子 5000 轨迹（`evidence/v116/balance/trace_p116_D1_5000.json`）的前九条，逐条相同；期望的手牌与得分仍由 `CoreReplay26` 现场重放 |

运行：1080p 1 / 1（`nunit-20261218-203312.xml`），720p 1 / 1（`-203446.xml`）。

### W8a 默认风格的 L7 与无尽入口插画、字表与断行（2026-12-19，提交见 [W8A_NOTES.md](W8A_NOTES.md) §1）

改动的既有断言都是“战利品恰好 L1–L6”与“术语字段的类别”这两类被钉住的事实，依据规则细则 §4-a（L7 进奖励表）与任务书（术语规则读骰组名）；没有删除用例，没有放宽阈值。字表重生成后没有钉着字数或散列的断言（标题字表 685 → 692 字、粗体字表 1,095 → 1,109 字，没有断言要改）。

| 编号 | 文件与位置 | 条数 | 旧 | 新 | 依据 |
| --- | --- | ---: | --- | --- | --- |
| W8A-01 | `tests/test_v11_loot_jobs.py` 的 `ART_PENDING` | 1 | `{"L7"}`（L7 没有主体与 job，测试跳过它） | `set()`：L7 与 L1–L6 一样核对主体表、job、提示词与固定段 | §4-a；任务书“去掉 `ART_PENDING` 的 L7” |
| W8A-02 | `tests/test_art_v11_install.py::test_every_style_has_six_independently_recorded_reward_sprites` | 2 | 每套风格的清单恰好 L1–L6；六套共 36 个不同的散列 | 默认风格 L1–L7、另外五套 L1–L6；共 37 个。其余逐项核对（记录、`runValid`、`jobPath`、修订号、存档路径、源与游戏内文件的散列）不变，L7 一样逐项核对 | §4-a；五套风格的 L7 在 CP1 之后 |
| W8A-03 | `tests/test_v11_glossary_check.py::test_config_scan_reads_exactly_player_facing_fields` | 1 | `configFields` 的类别里没有 `startingSets` | 加 `startingSets: [displayName, shortText]`（用例本意是“不许意外多出字段”，这次是任务书要求的） | 任务书“术语检查的规则读到骰组名” |
| W8A-04 | `EditMode/Presentation/W22iArtImportTests`：`V114_DefaultContentUsesTheSameSamplingAtEveryResolution`、`V114_MeasureAllSixIllustrationSets` | 2 | 默认风格的奖励图 6 张；每套风格的插画 187 + 6 | 默认风格 7 张（五套仍 6 张）；默认 187 + 7、五套 187 + 6。前一个用例另外核对无尽入口图（目录里只有它，取样设置与默认插画相同） | §4-a |
| W8A-05 | `PlayMode/V15LootPlayModeTests.LootPictures17`（`PLAY_V17_DefaultLootIllustrationsInReceiptAndPicker` 与 `PLAY_V23_ThemedLootInReceiptAndPicker` 共用） | 1 | 配置的奖励种类恰好 L1–L6 | L1–L7；之后对每一种照旧逐项核对（结算卡与选卡页的图是这套风格自己的、看得见、有稳定的像素）。`PLAY_V23`（五套风格）因此不再停在种类数上，而是停在“这套风格没有 L7 的图”上，期望没有改，仍等推广 | §4-a；任务书“`PLAY_V17` 改为 L1–L7” |

没有改、仍然失败的（期望不改）：`PLAY_V23_ThemedLootInReceiptAndPicker`（五套风格）、`PLAY_W22I_04_ThemeArtLoadTimeAndTextureMemory`、`PLAY_W22I_05_SwitchingStylesReleasesThePreviousStylesArt`。后两个只在五套风格（`Styles22i`，不含默认）上逐个要 `ContentArt("illustration_" + 每种奖励)`，并断言奖励种类恰好 L1–L6：默认风格有了 L7 也过不了，要五套风格都有 L7 的图才过，所以留到推广时一起改（按 `PLAY_V17` 的规矩改为 L1–L7）。

加了断言、没有改既有断言的：

| 编号 | 文件与位置 | 加了什么 |
| --- | --- | --- |
| W8A-06 | `PlayMode/V116EndlessPlayModeTests.AssertEndlessOffer116`（`PLAY_W7A_1`、`_2`、`_3` 调用它） | 无尽入口图：是默认风格绑定的那张、不透明、在块内、保持大小；每段字与按钮都不压图；标题从图的右边开始 |

新增测试：

| 文件 | 内容 | 用例数 |
| --- | --- | ---: |
| `tests/test_v11_loot_jobs.py` 的 `DefaultArtW8aTests` | 无尽入口的 job 只带锁定的样板图、没有内容编号与编辑；默认风格的奖励种类 L1–L7、五套 L1–L6；`--loot --styles default` 与 `--endless` 的检查通过；清单里两张图的记录有效、散列一致、L7 的记录指向配置的“钻石升级” | 2 |
| `EditMode/Presentation/V116LineBreakTests`（新文件，只在 Unity 里跑；断行器不在表现宿主里） | 赤红骰组说明的“1、2、4点”与每个骰组说明里的词表词在任何宽度、行数下都不拆开；“第1、3、5、7格”等带单位的数字列举；“3.4 亿”“1,235 万亿”“1,235 亿亿”“1,235 万”“1.4亿”“第3组”不在数与单位之间断开；新词“无尽”“止步”“钻石”“板凳深度”；不带单位的列举（“1 配 6、2 配 5、3 配 4”“1、2、3、4、6 之一”）仍能在顿号后断开 | 17 |
| `PlayMode/V116W8aPlayModeTests`（新文件） | W8A-1：首领关卡卡的战利品行写“战利品 · 钻石升级：…”且看得见；结算的战利品卡与选卡页画 L7 的图（是绑定的那张、不是“钻”框、在卡内、名字不压图、有稳定的像素），选卡页的候选就是三张一星卡（含唯一卡）且不压左侧的奖励栏。W8A-2：通关画面的无尽一块（W7a 的矩形不变）画入口图、三行规则不截断不小于 13 像素、图有稳定的像素。W8A-3：新局面板六个骰组的说明就是配置的文字、TMP 画的行就是断行器的行、赤红的“1、2、4点”在同一行。每张截图前断言没有淡入淡出的弹窗、提示条、悬停与演出层 | 3 |

运行结果见 W8A_NOTES §6。

## CP1 后的推广与交付

依据 [CP1 决定](CP1_DECISION.md) 与方案 §9.5、§9.6、§10。以下用例全部要求实际运行，不能用安装清单代替。

| 编号 | 变化 | 依据 |
| --- | --- | --- |
| W8B-01 | `test_art_v11_install` 的非默认风格从 L1–L6 增至 L1–L7 加无尽入口，六套独立奖励图散列数从 37 增至 42。原 W23 夹具另加未列在历史收据里的 L7，原有锁定和篡改反例不变。 | K11、规则 §4 |
| W8B-02 | `test_v11_loot_jobs` 的五套风格各从六张奖励图增至七张。另逐套检查两张新图的风格锚点和主体参考散列、安装文件与生成记录、10 张图去重。 | K11、A02 |
| W8B-03 | `W22iArtImportTests` 的五套风格每套从 187+7+6 增为 187+7+7+1。六套纹理测量都包含无尽入口图。沿用 512、三线性、mipmap 和压缩断言。 | K11、A02 |
| W8B-04 | `PLAY_W22I_04/05` 的奖励清单 L1–L6 改为 L1–L7，加载、总数和切换释放再加一张无尽图。新增 `PLAY_W8B` 在五套风格检查通关页和钻石升级选卡页各自的精灵及可见像素。已有 `PLAY_V23` 原样保留。 | K11、A02 |
| W8B-05 | `ShowBuildVersion` 复制技术信息的原有术语例外从 269:25 移至 282:25，文件、技术字符串、理由及精确匹配规则完全不变。 | T01、原 TX-02 |
| W8B-06 | W7 和 W8a 运行输出增加 `postcp1/` 路径，保留审阅时的界面原图。 | A01 |

其余变更详见以下记录。

- [CP1-UI-01 至 08](CP1_UI_NOTES.md) 记录新数字门槛、卡面小签、角标、成长卡与多风格覆盖。
- [W9D-01 至 03](W9_DELIVERY.md) 记录交付检查。旧版编辑器断言仍对 V1.1.5 真实冻结源执行，新增 V1.1.6 对应检查。
- [W9-T01 至 03](W9_REPLAY.md) 记录 8 个 EditMode 轨迹用例、10 个 Python 回放用例与共用的 V26 入口。2026-12-19 定向 EditMode 报告 `nunit-20261219-172038.xml` 通过 29/29，包含八局共 1,469 个逐命令状态散列对照。发布包 Q03 仍须实际重放。
- CP1-UI-09 记录已验证可达的七免槽卡布局和相应用例，详见 [界面修订](CP1_UI_NOTES.md)。
- W9-T04 增加 V26 骰组、难度偏好不变和无回放计时键的断言。回放不再临时写入再恢复偏好，专用 Windows 回放进程也不迁移旧的字号设置。普通游戏继续保存玩家设置。检查目的为 Q03 回放隔离。
- W9D-03、04 增加 8 条轨迹与配置差异表的冻结校验，区分按钮上的快捷键和正文，拒绝表现降级日志。在 GitHub 草稿公开前重新检查草稿编号、目标提交、远端分支与标签。
- T01 增加当前项目全量术语扫描用例，须实际扫描配置、卡面目录和 C#，无违规、无失效允许项。
- W9-R11、W9-C53、W9-E06 见[回旋镖](W9_BOOMERANG_FIX.md)、[倍率与归属](W9_RANDOM_FIX.md)、[无尽结算](W9_ENDLESS_FIX.md)。新增 3 + 3 项 PlayMode、16 项表现层和 2 项会话层 EditMode，保留原有断言，另加强已有止步用例。
- W9-W8 在 W8A-2、W8B 各主题的无尽入口检查中，增加所有规则行底部距面板下沿至少 12 个设计单位、字号不低于 13 实际像素的断言。复现见 [W9 复核](POST_CP1.md)。
- W9-W8-2 改 `tests/test_art_v11_crops.py` 的独立图标盘点。W8b 安装前仅有 L1–L6，新增的 L7 是钻石升级战利品，和 `tools/art_v11/crops/make_crops.py` 既有分类一致。每套紧凑图标仍逐一比对 187 项。新增用例比对配置的七种战利品、五套风格每套的 L1–L7 全集，明确它们均不在裁切表中。原安装校验仍校验默认风格在内的全部 42 份图片。定向运行两项通过。
- W9-R13 按[用户决定 A32](W9_SHOP.md)增加两项交易测试。原有普通买卖、无折现合成、SP-16、SP-17 等断言保留。用户拒绝共用上限方案，采用原交易逻辑。黄金生成输入更新规则和开发方案的散列，计分期望、卖价函数与折现函数用例保持原值。
- Q04-01 增加 `PLAY_W9_L7_ClaimKeepsTheOneStarComparisonAndMovesInspectionToTheDiamond`，在两张同名、不同成长值的“深蓝”中领取有附魔的第二张，领取前后核对列标题、星标、附魔、数值、悬停、详情、按钮和实际回执。保留原有分页及唯一卡用例。l7_regression 提供隔离用例，协调者负责集成和实测。
- A17 增加 `PLAY_V116_R11_OppositePipCountBelongsToTheOtherCardsStar`。一星及钻石回旋镖搭配钻石表里如一，确认每骰 4 次的说明及各自的 ×1.12、×1.15 和 8 次乘积。详情复用已签署的跨卡说明，计分和签署的文字表不变。
- A17 对照。首次修复后 1080p 全套 616/617，`PLAY_V24_TX06_MatrixCardsC` 正确发现详情多出“（钻石 4 次）”。依 [DIAMOND_TEXT.md 的 C158 more[0]](DIAMOND_TEXT.md) 和规则 7-d、A17，该说明按表里如一的星级读取。V24 增加一星原文完整匹配与独立的固定后缀，继续逐字核对整段、倍率和其余行。无过滤、无跳过、无宽松匹配。失败报告 `nunit-20261220-033217.xml` 保留在本机。
