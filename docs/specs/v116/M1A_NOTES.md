# V1.1.6 M1A 说明：配置契约、规则核心的钻石读数、钻石升级

任务书：[briefs/M1A_RULES_CORE.md](briefs/M1A_RULES_CORE.md)。规则依据：[RULES_DELTA.md](RULES_DELTA.md)、[DIAMOND_PARAMS.md](DIAMOND_PARAMS.md)。改动过的既有断言逐条列在 [TEST_CHANGES.md](TEST_CHANGES.md) §4。实施者没有读 `tools/v116_golden.py`；`tools/v115_golden.py` 只用关键字检索看了它读配置文件的几行（`CONFIG` 的路径、`check_config` 开头、`main` 里的调用），没有读计分部分。

## 1 提交

| 提交 | 内容 |
| --- | --- |
| `20fc0fd22` | 激活 p1.1.6 配置；配置类、契约、校验；L7 的周期排期（4-b、4-c）；回旋镖上限；黄金样例文件换成 V116 并对拍 2,582 份旧输入；钉住旧事实的 C# 与 Python 测试 |
| `589aaee4e` | 星级与附魔列表、存档结构 12 的校验；规则核心按星级读参数（A、B、U、X 类、成长、百变模仿、错乱乘积按位置、卖价、概率）；改骰面计划的应用；钻石升级的领取；593 份新样例与规则核心的函数向量全量对拍；新测试 |
| `7827cf393` | 本文与 TEST_CHANGES §4 |
| 之后一个提交 | `HandNotPlayableNow` 的顺子所需长度按星级读；Unity 里钉着“奖励 6 种”的 `V21WrapTests`；两个新测试文件的 `.meta`；本文补 Unity 的结果 |

## 2 做法

- **配置**：`ControllerDefinition.diamondParameters` 只写与一星不同的键；`ParametersFor(star)` 在第一次读钻石时把这些键盖在一星参数上（键的名单在 `ConfigJsonContract.DiamondParameters`，与生成器逐卡一致，缺键、多键、别的卡的键都拒收）。`startingSets[].dice` 在文件里是数组的数组，JsonUtility 读不了，`PrepareJsonForUnity` 把每颗骰包成 `{"faces":[…]}`，文件本身与生成器输出逐字节相同。`startingSets`、`endless` 只解析与校验。
- **一个来源读钻石参数**：`ControllerRules.Parameters(cfg, source)` 是读参数的唯一入口；`AbilitySource.star` 是这个来源读的星级（真实卡读自己的；模仿链上有一星模仿读 1，全是钻石模仿读末端目标的星级）。`ScoreCalculator` 里原来“来源数 × 一星参数”的地方改成逐来源求和，一星结果不变。
- **成长**：状态照一星累计；`GrowthReading` 先按现行规则折已成长的部分，再乘 `growthReadingMultiplier100`；唯一成长倍率卡用 `GrowthMultiplier` 给出精确分数 (10000 + 150 × (g − 100)) / 10000。
- **附魔列表**：保留 `enchantmentId`（第一个附魔或 `none`），另加 `extraEnchantmentIds`（之后的附魔，按获得顺序）。只带一个附魔的卡读写与以前逐字节相同。计分、预算、栏位都改用 `HasEnchantment`。
- **错乱乘积**：`RandomMultiplierChoice.position` 记抽到的位置，`units2` 仍是一星表在该位置的值；没有位置（−1）时各来源直接读 `units2`。调试覆盖给的是一星值，取这个值第一次出现的位置。
- **改骰面计划**：新字段 `copyFirstToIndices`、`dyeAllFacesRedIndices`、`pipDeltaByDie` 是完整目标；`growthNetDelta`、`growthIndices` 只记一星来源；`copyFirstToSecond`、`dyeAllFacesRed` 表示这张卡是否生效（不分星级）。钻石灌铅用新的改写种类 `weightSet`。会话按新字段应用，一星计划的效果记录与以前相同。
- **钻石升级**：奖励组里每张活着的一星卡一个报价（类别 `diamond_upgrade`，`contentId` 是卡的编号，`ShopOffer.targetInstanceId` 是持有的实例），折现报价排在最后。卖卡、调序后由 `SyncDiamondLoot` 重排；领取时把这张卡的 `star` 改成 2，不消耗随机数，效果记录是 `ControllerDiamondUpgraded`。
- **周期计划**：抽奖励时把不能出的 L7 与上一周期的种类一起去掉；8 个周期排完后，第 4–7 周期没有 L7 就用关卡随机流再抽一次（随机记录种类 `DiamondLootGuarantee`）。存档校验不检查排期（规则细则 12-c 没有列，调试工作区与测试会改计划）。

## 3 黄金样例对拍

- 2,582 份旧输入、593 份新样例、规则核心的函数向量（原有 9 类含带星级的新向量，`sellPrice` 里不涉及合成的 19 条，`biasShift` 9 条）：**0 处不一致**。
- 第一次对拍有 4 份新样例不一致（D078、D112、D385、D417），都是同一处：钻石骰子复制、钻石红色主义生效时，样例的 `copyFirstToSecond` / `dyeAllFacesRed` 为真，我写成了“只记一星来源”。W4 读法 G-06 只说 `growthNetDelta`、`growthIndices` 只记一星来源，文字清楚，错在 C#，已改 C#。没有改样例文件，没有需要裁定的歧义。
- 另做的交叉检查（都通过）：108 组 R10 成对样例里游戏算出的钻石得分都不低于三张一星；78 份 A、B 类钻石样例与“原位换成四张一星”的得分相同；593 份新样例的计分说明都能逐步重建出同一个得分。
- 没有对拍的函数向量（属于后面的工作包）：`mergeResult`、`grantCount`、`mercenaryDice`、`giftOffer`、`freeUnlocksPerHand`（M1B），`endlessTargets`（M3），`sellPrice` 的 SP-16、SP-17 与 `extraGold`、`mergedPartPrices` 两个字段（M1B）。清单在 `V113Golden.DeferredFunctionKinds` 与 `Deferred`。
- `CoreRulesValidation.csproj` 这个旧宿主在基线（`4ba0f85d3`）上就因为找不到 `Data/GoldenScores.json` 而异常退出，与本包无关；本包只把它读配置的一行改成先过 `PrepareJsonForUnity`。

## 4 升成钻石后会话一侧仍按一星执行的卡（留给 M1B）

这 21 张卡的钻石参数没有任何代码读，会话把它当作一个一星来源：

再来三次 C05、成长基金 C52、铁饭碗 C95、利滚利 C96、以战养战 C97、砍价高手 C98、聚宝盆 C99、百宝袋 C110、杂货郎 C111、滥竽充数 C112、铁匠铺 C113、点化 C114、无心插柳 C115、招兵买马 C116、拔苗助长 C120、大事化小 C121、替罪羊 C131、赏金猎人 C133、雇佣兵 C136、回收大王 C140（“另给 3 金币”；全价回收不变）、回心转意 C154。

已经按钻石执行、但任务书把它们列在 M1B 名下的两处，因为它们出现在计分计划里、样例要对拍：存钱罐 C01 的提交金币（计划的 `earnedGold`）、牌型提升 C43 的升级级数（计划的 `upgradeRequested` / `upgradeApplied`）。

## 5 占位与已知的红灯

实际运行结果（2026-12-13，本机）：

| 项 | 命令 | 结果 |
| --- | --- | --- |
| 配置与生成器 | `python tools/v116_config.py --check` | 一致 |
| 规则宿主 | `RulesNUnitValidation.csproj`（提交 `a2d5cbe83`） | 5,262 / 5,262 |
| 会话宿主 | `SessionValidation.csproj`（同上） | 682 / 682 |
| 表现宿主 | `PresentationValidation.csproj`（同上） | 2,914 / 2,914 |
| Python | `python -m unittest discover -s tests`（提交 `589aaee4e` 的 Python 文件；之后没有改过 Python） | 798 项，793 通过，5 失败（下面第三条） |
| Unity EditMode | `V072BatchTests.RunEditMode` 批处理（提交 `a2d5cbe83`） | 8,990 项，8,988 通过，2 失败（下面第四条）；报告 `evidence/v115/unity/nunit-20261213-095538.xml`（未入库） |
| 来源检查 | `python tools/quality_check.py sources --manifest references/sources.lock.json` | CHECKS_PASSED |

Python 全套要把 git 所在目录加进 PATH 才能跑：不加时 `test_package_v11*`、`test_v115_delivery_packages`、`test_v114_*` 等 58 项因为找不到 `git` 报错，与本包无关。全套一次约 47 分钟。

- **界面占位**：`UI/GameApp.Loot15.cs` 把钻石升级的候选画成持有的那张卡，候选多于 5 张时缩小间距（卡面会互相遮挡）。没有“升为钻石”的专门文案、图标与钻石卡面，W7 做。没有在编辑器里看过这块画面。
- **L7 没有插画**：`tests/test_v11_loot_jobs.py` 用 `ART_PENDING = {"L7"}` 标出，W8 补图后删掉。
- **Python 有 5 处失败，都在 `tests/test_v21_title_chars.py`**：L7 的名称与说明带来 3 个新字（钻、石、唯），`Fonts/Themes/title_chars.txt`、`bold_chars.txt` 没有重新生成；四个骰组名（标准、赤红、阶梯、人海）里的 准、赤、阶、梯、海 不在标题字表里，因为词表规则 `tools/v11_text/glossary_rules.json` 的 `configFields` 没有 `startingSets`。重新生成字表之后还要在编辑器里重建静态字图，字体文件不在本包的可写路径里，所以没有动。这是激活配置带出来的文字与字体工作（W7、W8）。
- **Unity EditMode 有 2 处失败，都在 `PlayerVerificationBindingTests.VERIFY_RecoveryRoleReportBindsActualConfigWithoutReplayInitialization`**：它把载入的配置与 `Assets/Resources/BuildIdentity.json` 比对，这个文件不入库，是 V1.1.5 交付工具写的（配置散列 `3f9df7c1…`、存档 11）。配置换成 p1.1.6 之后散列对不上。写 p1.1.6 身份文件的交付工具还没有（`tools/v115_delivery.py identity` 只认 p1.1.5），属于 W9；本包没有手改这个文件。
- **界面上的骰面概率**：`UI/GameApp.V05.cs` 的 `FaceProbability` 仍按“来源个数”调用旧的 `BuildUnits`，钻石大数致胜、小数出奇在界面上显示的是一星的概率；实际掷骰（会话）已按星级算。W7 改成 `BuildUnitsForBias(…, NetBiasPoints(…))`。界面其余读 `enchantmentId` 的地方只认第一个附魔。
- **计分说明的红组备注**：`ScoreExplanation` 的红组一行仍把全部加数记在 `C146:n` 下，钻石红运当头的 1 颗也算在里面（只影响显示）。
- **表现层**：`Runtime/Presentation/**` 没有改；钻石来源的事件数值取自计分明细，表现宿主的现有用例全过，没有专门的钻石用例。

## 6 可能受本包影响的 PlayMode 用例（本包没有跑 PlayMode，留给 W7）

- `V114LootTextPlayModeTests`（断言 `configVersion == "p1.1.5"`）、`V26ReleaseNavigationSmokePlayModeTests`（回放文件头与 `rulesVersion` 是 p1.1.5）。
- 走真实周期计划到第 3 周期以后的用例会遇到 L7 的奖励组（`V15Loot*`、`V24ScreenWalk`、`V14Shop` 里遍历 L1–L6 的不受影响，它们自己指定种类）。
- 读存档夹具、钉存档结构 11 或状态散列的用例；回放类用例（开局的周期计划因 L7 变了，规则细则 10.1-c、A20）。
- 持有留白或重复计分超过 20 次的回旋镖并断言具体得分的用例。

## 7 M1B 要注意的事

- 本包**没有**加“同名一星非唯一卡至多两张”的存档校验，也没有自动合成；加校验必须与合成同时到位，否则买第三张会被校验拒绝。
- 合成后要调用 `SyncDiamondLoot`（如果奖励还没领），并处理 `shop.paidControllerPrices`：它的上界现在是 `ControllerRules.ListPrice`（钻石按 3 倍）。
- `ControllerRules.SalePrice` 已按 2.6-a 算钻石标价；2.6-d 的合成当店上限、2.6-e 的 3 金币不在里面。
- 会话里数来源个数再乘一星参数的地方（`BargainDelta`、`InterestPrincipalCap`、以战养战、礼物组、关卡开始与结算的各张卡）都还没有按星级读；改的时候用 `ControllerRules.Parameters(cfg, source)` 或 `SourceSum`。成长事件的量照一星（2.3-a），不要改。
- `EnchantRandomController`（附魔台、点化）仍以“没有附魔”为对象，主线规则不变；无尽的多附魔是 M3。
- 状态散列包含新字段（`star`、`extraEnchantmentIds`、`targetInstanceId`、`position`），配置版本也在状态里，所以 p1.1.5 的散列不会再出现；验收 E07 要用别的办法比。
- 调试工作区通过调试场景里的 `controllers[].star` 与 `SetEnchantments` 设星级和附魔列表；调试局里钻石升级的候选不做“与持有一致”的校验。
- 规则宿主只运行带 `[SetUp]` 的测试类；`[TestCase]` 没有用数组参数。
