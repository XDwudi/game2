# V1.1.7 测试改动表

规矩沿用 [v116/TEST_CHANGES.md](../v116/TEST_CHANGES.md)：不删失败的测试、不放宽阈值；既有断言要改，写清文件、旧值、新值和依据。每个工作包只写自己的一节。

## S1 商店重排与改名

依据：[DEV_PLAN.md](DEV_PLAN.md) §3，[briefs/S1_SHOP_LAYOUT.md](briefs/S1_SHOP_LAYOUT.md)（下面写作“S1 改名”“S1 布局”“S1 做法 n”）。

### S1.1 改名与生成器

| 文件 | 旧值 | 新值 | 依据 |
| --- | --- | --- | --- |
| `tests/test_v116_config.py` `test_active_files_are_the_generator_output` | p1.1.6 生成器的输出 = 正在用的两份配置 | 改名 `test_generator_still_reproduces_the_shipped_p116_files`：p1.1.6 生成器的输出 = p1.1.6 发行配置的 SHA-256（`c964283a…`、`53034832…`）。正在用的两份改由 `tests/test_v117_config.py` 核对 | S1 改名第 1 条（新生成器 `v117_config.py`） |
| `tests/test_v116_diamond_text.py` `test_every_card_has_diamond_text_written_by_the_generator` | 正在用的配置 = `v116_config` 的输出 | 正在用的配置 = `v117_config` 的输出；钻石文字目录那一半不变 | 同上 |
| `tests/test_replay_v116.py`（2 项） | p1.1.6 的回放记录和 E07 差异表 = 正在用的配置 | = p1.1.6-rc.1 发行提交 `fc8c471b0` 里的配置（用 `git show` 取）。比的内容没有变 | S1 改名第 1 条。做法照 V1.1.6 冻结 V1.1.5 时的先例 |
| `tests/test_v116_delivery.py` `test_frozen_inputs_and_wrong_save_schema` | 发行审核在当前目录上跑 | 在 `fc8c471b0` 的文件上跑（用 `git archive` 取到临时目录），审核脚本和条件都没有变 | 同上 |
| `Tests/PlayMode/V24ContentTextPlayModeTests.cs` `SlotShort24` | “道具栏位+1（最多5个）。” | “道具栏多 1 格（最多 5 格）。” | S1 改名 O01 |
| 同上，O01 的名字 | “道具增加” | “扩充道具栏” | S1 改名 O01 |
| 同上，购买后的摘要 | “已购买 道具增加（−2 金币）” | “已购买 扩充道具栏（−2 金币）” | S1 改名 O01 |

### S1.2 布局

“S1 布局”指交接包的分区表，“做法 n”指交接包“做法要求”第 n 条。没有放宽任何阈值；去掉的断言只有“一页放不下就翻到第二页”的旧分支，因为正常商店的每一区现在都只有一页，换成了更严的“每件商品都画出来、每区只有一页”。

| 文件 | 旧值 | 新值 | 依据 |
| --- | --- | --- | --- |
| `Tests/EditMode/Presentation/ShopPaletteSourceTests.cs` `ShopFiles` | 扫描 5 个商店源文件 | 扫描 7 个，加上 `GameApp.Shop117.cs`、`DashedFrame117.cs` | S1 布局、做法 1、验收 S1-3 |
| `Tests/EditMode/V21WrapMatrix.cs`（`FW11` 用的“goods”场景） | 按旧货架一行三件的宽度（145–160）量道具、服务、改造的短句，两行放不下就算“不显示”，不报错 | 按新分区的真实宽度量：道具方格 166–178、服务铭牌 236–240、改造横条 193.5–201（取自 `PLAY_V117_S1_EveryGoodKeepsItsWords` 的实测）。货架短句也一起量；没有更短说法的整句和货架短句放不下都算失败。不许拆词的规则和例外名单没有变 | S1 布局、验收 S1-2。旧的那一行已经没有了；改名后的 O05、O06 在旧宽度下会把“卡牌”“道具”拆成两行 |
| `Tests/PlayMode/Art073PlayModeTests.cs` 分区表 | 道具、牌型与同色升级、服务都在 `ShopProducts`；新骰子与改造都在 `DiceCounter` | 道具 `ShopItems`；牌型与同色升级 `ShopHands`；服务 `ShopServices`；新骰子 `DiceCounter`；改造 `FaceCounter` | S1 布局 |
| 同上，商品是否画出 | 不在当前页的商品允许不画，只要页数大于 1 | 每件商品都必须画出来 | S1 布局（各区一页放得下） |
| 同上，货架最大时 | 100 % 字号全画；放大字号每页 6 件，点 `ProductsNext14` 看其余 | 全画，并且五个区的页数都是 1 | 同上 |
| `Tests/PlayMode/Art07ShopEntrancePlayModeTests.cs` | 入场后 `ShopProducts` 停在 (16, −523) | `ShopHands` 停在 (16, −523)，`ShopItems` 停在 (428, −523)。组数 8 与时长不变 | S1 布局、做法 10 |
| `Tests/PlayMode/Art07TransactionPlayModeTests.cs`（刷新） | 刷新时 `ShopProducts` 的位置和缩放不变 | 五个商品区的位置和缩放都不变 | S1 布局 |
| 同上（购买收据） | 收据盖住时 `ShopProducts` 透明，结束后恢复 | `ShopHands`、`ShopItems`、`ShopServices` 三区都透明，结束后都恢复 | S1 布局 |
| `Tests/PlayMode/V111InteractionsPlayModeTests.cs`（2 处） | “自选改造 · 还剩 2 次”“……还剩 1 次” | “自选改造 · 剩 2”“……剩 1” | S1 布局“自选改造 · 剩 N” |
| `Tests/PlayMode/V114GlyphAttributionPlayModeTests.cs` | 商品文字的路径在 `ShopProducts` 下 | 路径按商品种类取分区 | S1 布局 |
| `Tests/PlayMode/V114ShopPlayModeTests.cs`（标题） | `ShopProducts/ProductsTitle14` = “升级与服务”，五个字都有墨 | `ShopHands/HandsTitle117` = “牌型升级”，四个字都有墨 | S1 布局 |
| 同上（纸边的字，只在瑞士风格 1600×900 跑） | 离纸边最近的是第一件道具的类别字“道具”，倾斜时每个字都有墨 | 离纸边最近的是第一条牌型升级的名字，倾斜时每个字都有墨 | S1 布局（那个位置现在是牌型升级区，方格上不再写类别） |
| 同上（选牌型面板盖住货架，瑞士风格） | 面板开着时，货架上“三条带一对”这个名字会被纸边切到，所以必须整个隐藏 | 名字现在整个在纸外（墨迹到 145 像素，纸从 160 像素开始），必须完整画出；会被切到的是它下面那行“Lv.0 ×6 → ×9.5”，改为要求这一行整个隐藏、关掉面板后完整画出 | S1 布局（名字移到了 404 宽的分区里） |
| `Tests/PlayMode/ShopBoundaryPlayModeTests.cs` `AssertBoundaryCardPrice` | 能买时按钮一律写“购买” | 牌型与同色升级写“升级”，改造写“改造”，其余写“购买”；仍要求“写着动词”与“能按”同时成立 | 做法 3 |
| `Tests/PlayMode/Art07ExtraCapturePlayModeTests.cs` S13 | 直接按第三件改造的购买按钮 | 先用改骰面的翻页按钮翻到那一件。这个用例摆了 3 件改造，正常商店只有 2 件；断言没有变 | S1 布局“2 项改造”、做法 7 |
| `Tests/PlayMode/V115ReviewCapturePlayModeTests.cs` | 散牌升级行“Lv.0 → Lv.1 · ×a → ×b” | “Lv.0 ×a → ×b”；倍率仍从配置算 | S1 布局“`Lv.1 ×5 → ×6.5`” |
| `Tests/PlayMode/V11TextP0PlayModeTests.cs` | “指定升级 · 加价 1” | “指定升级 · 自己选牌型 · 加价 1”；加价仍从配置读 | S1 布局“下面一整条指定升级”，示意图 |
| `Tests/PlayMode/V14ShopPlayModeTests.cs` `W14Expected` | `ShopProducts` 16,523,1404,396；`DiceCounter` 1432,92,472,579；另有一套放大字号的矩形 | `ShopHands` 16,523,404,396；`ShopItems` 428,523,616,396；`ShopServices` 1052,523,368,396；`DiceCounter` 1432,92,472,254；`FaceCounter` 1432,354,472,317。放大字号那一套本来就没有用例在用，删掉 | S1 布局；317 见 S1_NOTES |
| 同上，商品归属 | 核对 `ShopProducts` 里的件数、商品不出框 | 每个区画出的商品名单 = 该种类的全部商品，不出框、两两不重叠、不翻页 | 验收 S1-1、S1-2 |
| 同上，第二页分支 | 摆满且有 `ProductsNext14` 时拍第二页 | 删除：正常商店没有第二页。翻页改由 `PLAY_V117_S1_MoreGoodsThanAZoneHoldsPage` 检查 | 做法 7 |
| 同上，SH-07 新骰子卡 | 类别字“新骰子 · 点数和 N”，名字是骰子的长标题 | 名字是“点数和 N”，没有类别字；长标题仍在悬停和购买页 | S1 布局“点数和 N” |
| `Tests/PlayMode/V15LootCoveragePlayModeTests.cs` | 战利品页的说明区 = `DiceCounter` 的矩形 | 同一个矩形 1432,92,472,579，改用常量 `W14DiceBand` | S1 布局（`DiceCounter` 变矮了，战利品页不变，做法 8） |
| `Tests/PlayMode/V21TitleFontPlayModeTests.cs` | 标题名单含 `ProductsTitle14` | 换成 `HandsTitle117`，加 `ItemsTitle117`、`ServicesTitle117`、`FacesTitle117` | S1 布局 |
| `Tests/PlayMode/W20XThemeInterfacePlayModeTests.cs` | 沿用风格标题色的取样点在 `DiceCounter` 标题条 (380, 30) | 取样点在 `ShopHands` 标题条 (330, 30)；期望的颜色不变 | 做法 1（骰子两区标题偏绿，牌型升级沿用原来的标题条） |

新增的用例：`Tests/EditMode/Presentation/V117ShopZoneTests.cs`、`Tests/PlayMode/V117ShopPlayModeTests.cs`、`tests/test_v117_config.py`。

## S2 存量问题修正

依据：[briefs/S2_FIXES.md](briefs/S2_FIXES.md)（下面写作“F1”……“F9”）。没有删用例，没有放宽阈值。

| 文件 | 旧值 | 新值 | 依据 |
| --- | --- | --- | --- |
| `tests/test_v117_config.py` `test_only_text_differs_from_the_shipped_p116_configuration` | 与 p1.1.6 相比没有数据变化；`CardText114.json` 与 p1.1.6 完全相同 | 只有两处：3 颗红的标题“榜眼”→“探花”，4 颗红的“探花”→“榜眼”。目录改由下面新增的用例逐张核对 | F3、F2 |
| 同上，`test_the_five_new_names_and_nothing_else_changed` | 改过的条目 = 五个新名字和 B27、B33 | 再加本包改的 25 张卡和 B12、B25、B35、B37、L6、O11 | F2、F4 |
| `tests/test_v116_diamond_text.py` `X_EXPECT` 的 C110、C111、C114、C116 | “送 N 个”“道具 N 个全拿”“随机 N 件”（附魔卡牌）“送 N 颗” | “送 N 件”“获得 N 件”“附赠 N 件道具，可以全拿”“随机 N 张”“获得 N 颗”；数字仍从配置算 | F4；C111、C116 是 F2（一张卡一种说法） |
| 同上，`test_every_card_has_diamond_text_written_by_the_generator` | 正在用的目录 = p1.1.6 生成器的输出 | 正在用的目录 = `v117_config` 的输出；p1.1.6 的钻石文字仍与 p1.1.6 生成器核对 | F2、F4 |
| `Tests/PlayMode/V114Cp1PairPlayModeTests.cs` `FourteenApproved114` | C05、C07、C73、C97、C110、C111、C116、C138、C146 的浮窗第一句是另一种说法 | 与卡面同一句（配置的 `shortText`） | F2“C97 等” |
| `Resources/Data/LineBreakWords.json`（`V21WrapTests`、`V116LineBreakTests`、`tests/test_v21_linebreak_words.py` 的词表） | “每件” | “每张”。改之前查过：界面写死的文字和道具说明里都没有“每件” | F4，协调者同意 |
| `Tests/PlayMode/Art07GuideLayoutPlayModeTests.cs` | 对局里四步“n / 5”，依次指向 `Roll`、`Die_D001`、`Confirm`、`Submit` | 对局里三步“n / 4”，依次指向 `StageScoreFrame`、`Die_D001`、`Submit`。避让检查没有变 | F5 |
| 同上，商店 | “5 / 5”，指向 `DiceCounter` | “4 / 4”，指向货架上的一张卡 | F5、F9 |
| 同上，正文 | “掷骰开始这一手，初始可掷 N 次”，指向 `Roll` | 含“还能提交 N 手”，指向 `StageScoreFrame`；N 从会话读 | F5 |
| `Tests/PlayMode/Art07EdgeScreensPlayModeTests.cs` | 掷骰 → 2/5，选中 → 3/5，锁定 → 4/5，商店 5/5 | 掷骰 → 2/4，选中仍是 2/4，锁定 → 3/4，商店 4/4 | F5 |
| `Tests/PlayMode/V11TextP0PlayModeTests.cs`（手册练习） | “1 / 5” | “1 / 4” | F5 |
| `Tests/PlayMode/V24ScreenWalkPlayModeTests.cs`、`V16AccessibilityMetricsPlayModeTests.cs` | 画面名单有 `guide-1` 到 `guide-5` | `guide-1` 到 `guide-4` | F5 |
| `Tests/PlayMode/V16AccessibilityMetricsPlayModeTests.cs`（`PLAY_V16_BossHover…`） | 首领悬停说明的那句话总在 `State` 里 | 没有细则的首领，那句话只出现一次，在 `Description` 里；有细则的仍在 `State`。字号和逐字清晰度的断言没有动 | F2 |
| `Tests/PlayMode/V117ShopPlayModeTests.cs` `PLAY_V117_S1_GuidePointsAtTheDiceToBuy` | 箭头离 `DiceCounter` 最近 | 箭头离 `ControllerShelf` 最近，并指着其中一张卡。方法名没有改 | F5、F9 |
| `Tests/EditMode/Persistence/AtomicSaveMetadata07Tests.cs`、`AtomicSaveStoreTests.cs`（共 4 处） | 删掉旧版本存档后 `LastIncompatibleSave` 是 null | 写着被删那一局的版本。`LastLoadNotice` 仍是 null，文件仍全部删除，再读一次就回到 null | F8（D8） |
| `Tests/PlayMode/Art07LoadingThreadSpikePlayModeTests.cs` | 读旧版本存档后结构号是 0、版本是空 | 结构号大于 0、版本不为空；说明仍为空 | F8 |
| `Tests/PlayMode/Art07SettlementLegacyPlayModeTests.cs` `PLAY_V11_OLDSAVE_…` | 主菜单上什么提示都没有 | 有一条可以关掉的 `VersionNotice117`；关掉以后与原来一样。仍没有浮动提示、没有说明页、没有备份 | F8 |
| `Tests/PlayMode/Art07LoadingUiPlayModeTests.cs` `PLAY_ART07_LOADING_UI_FastActiveBackup…` | 读到旧结构的存档后，主菜单直接写“暂无存档” | 先有一条可以关掉的 `VersionNotice117`，关掉以后写“暂无存档”。文件仍全部删除、没有说明页、没有备份 | F8 |
| `Tests/PlayMode/V24ContentTextPlayModeTests.cs` `PLAY_V24_TX06_…` | 人员流动（C51）的细则没有“越靠后的章买到，起步越高” | 细则里有这一句，与配置相同 | F2（成长卡） |
| `Tests/PlayMode/V116ShopLootPlayModeTests.cs` 的夹具 `W7bEdit116`（`V116CardFacePlayModeTests` 也用） | 改正式对局的金币时只写 `x.gold` | 金币变了，最后一条回执的 `goldAfter` 跟着改成钱包里的数。断言没有改 | [R1_TEST_CHANGES.md](R1_TEST_CHANGES.md) T-101 |

集成时协调者改的（依据 [S2_NOTES.md](S2_NOTES.md) 的 F4 清单，牌型名字以配置的 `displayName` 为准）：

| 文件 | 旧值 | 新值 | 依据 |
| --- | --- | --- | --- |
| `Tests/EditMode/Rules/V117DieKindTests.cs` `V117_BudgetsAndTheHandbookReadTheTrait` | “……凑不成四对” | “……凑不成四对子” | 手册的原因句改用牌型表的名字。同时把“不算两个三条”改成“不算双三条”，没有用例写死它 |

新增的用例：`Tests/EditMode/Presentation/V117FixesTests.cs`、`Tests/PlayMode/V117FixesPlayModeTests.cs`（F7 的两项是合并规则包以后加的）、`AtomicSaveMetadata07Tests.S2_F8_TheRemovedRunSaysWhetherItHadEnded`，以及 `tests/test_v117_config.py` 里 S2 那一段的 7 项。

## N1 特性的界面、新局面板、S2 留下的小事

依据：[briefs/N1_NEWRUN_TRAIT.md](briefs/N1_NEWRUN_TRAIT.md)（下面写作“N1-A”……“N1-E 第 n 条”）。

### N1-D 八面骰的平面骰面

| 文件 | 旧值 | 新值 | 依据 |
| --- | --- | --- | --- |
| `Tests/PlayMode/V117ShopPlayModeTests.cs` `PLAY_V117_S1_EightFacesTakeTwoRows` | 夹具拿一颗六面骰，多加两个编号 F07、F08 的面，当作八面骰 | 夹具用规则层的 `DiceFactory.CreateFromSet` 造一颗真正的八面骰（E01–E08）。断言没有改 | N1-D：骰子是哪一种向规则层问。规则层不认识 F07、F08，会报错 |

新增的用例：`Tests/PlayMode/V117FlatFacePlayModeTests.cs`。

### N1-A 接上规则

只改调用写法，没有改任何断言。

| 文件 | 旧值 | 新值 | 依据 |
| --- | --- | --- | --- |
| EditMode：`Presentation/V116ShopLootViewTests.cs`，`Rules/{V06SourceBoundaryTests,V09GoldenTests,V113GoldenTests,V116RulesTests,V11GoldenTests}.cs`，`Session/V06SessionTests.cs`；PlayMode：`Art07CardReadabilityPlayModeTests.cs`、`Art07ShopInterestPlayModeTests.cs`、`Art07WalletPlayModeTests.cs`、`V114ActionsAndDragPlayModeTests.cs` | 调用三参数的 `ControllerRules.ResolveSources` | 调用四参数的版本，特性传 null 或那一局的 `trait`；`V114ActionsAndDrag` 有一处把 `List` 传进去，改成 `ToArray()` | N1-A：旧重载已删 |

新增的用例：`Tests/PlayMode/V117TraitPlayModeTests.cs`。

### N1-B 特性牌

没有改旧期望。在 `Tests/PlayMode/V117TraitPlayModeTests.cs` 里加了 5 项：`…TheTraitCardStandsLeftOfTheCardsAndTakesNoSlot`、`…TheTraitCardIsNotDraggedSoldOrChosen`、`…TheTraitsHoverAndDetailsReadAsItsCardAtOneStar`、`…TheTraitCardActsAsTheLeftmostCard`、`…TheHalvingBossesChangeTheTraitLikeACard`。

### N1-C 新局面板

依据都是任务书的 N1-C 一节。表里没有写“断言改了”的，断言照旧。

| 文件 | 旧值 | 新值 | 依据 |
| --- | --- | --- | --- |
| PlayMode：`GameplayPlayModeTests.cs`（`StartRun`）、`Art071MenuTablePlayModeTests.cs`、`Art07InformationPlayModeTests.cs`、`Art07SettlementLegacyPlayModeTests.cs`、`FailureAndInputPlayModeTests.cs`、`UiBoundaryPlayModeTests.cs`、`UiPoolingPlayModeTests.cs`、`V114MenuInkPlayModeTests.cs`、`V115DifficultyPlayModeTests.cs`、`V17MenuTrayPlayModeTests.cs`、`V116NewRunPlayModeTests.cs` | 打开新局面板后直接找种子输入框 | 用 `SeedField117()` 找：输入框没露出来时先按“更多选项” | 种子收进“更多选项”，默认收起 |
| `V114DiceDetailsPlayModeTests.cs` `PLAY_V114_A12…` | 点得到的控件：种子、随机、关闭、开始 | 先按“更多选项”，同样这四个，再加“更多选项”本身 | 同上 |
| `V16MenuSettingsPlayModeTests.cs` `PLAY_V16_MenuNewRunAndSettings…` | 标题旁写“初始 5 颗骰子”；种子说明直接看得见 | 标题是骰组名，旁边是它的一句话；种子和说明先看不见，按“更多选项”后看得见，说明原句不变 | 左边标题写骰组名；种子默认收起 |
| `V116NewRunPlayModeTests.cs` `CheckNewRun116` | 左边写“初始 N 颗骰子”；格子里有一句话说明和“开局卡：……” | 左边写骰组名和一句话、“特性 ……”和它的卡在一星时的说明、“代价 ……”；格子里是每颗骰子最能说明问题的面、特性、代价。面逐个核对点数、颜色、金边，八面骰核对数字和字号 | 格子的五行内容；左边的内容 |
| 同上 | 骰盘里的立体骰子数等于骰子数 | 有八面骰的骰组：立体骰子 0 颗，骰盘里有同样多的平面骰面；别的骰组照旧，并且没有剩下的平面骰面 | N1-D：立体骰盘还不会画八面骰，先画平面（A2 换掉） |
| 同上 | 只查每段字自己 | 加查：同一格里、同一个弹窗里的字互不重叠，格子里的字不压骰面。八面骰的数字不按“点阵面”查，按“数字面”查 | N1-4 |
| `V116NewRunPlayModeTests.cs` 三个用例 | 用“人海”“深蓝”做例子（有开局卡） | 用“黄金”“成双”做例子：开局带特性，没有开局卡，栏位数从配置读，每颗骰子有一个金 6 | p1.1.7 没有深蓝和人海了（RULES_DELTA v117 第 4 节） |
| `V116W8aPlayModeTests.cs` `PLAY_W8A_3_…` | 每个格子里都有一句话说明，“1、2、4点”不拆行 | 逐个选中骰组，看左边标题旁的那一句：一行放完，赤红那句含“1、2、4点” | 一句话说明从格子移到左边标题旁 |
| EditMode：`Presentation/V116NewRunViewTests.cs`（`RulesText`） | 投掷、提交、金币、栏位四行 | 投掷、提交、金币一行，栏位一行 | 左边要放下特性和代价 |

播放器自检和录像（`Runtime/Verification/` 四个文件）也先按“更多选项”再填种子。

新增的用例：`Tests/PlayMode/V117NewRunPlayModeTests.cs`（2 项），`Tests/EditMode/Presentation/V117TraitViewTests.cs` 里的 `V117_ASetsCostFollowsTheConfiguredSlots`、`V117_ASetsCellShowsItsTraitAndItsTellingFaces`。

### N1-E 七件小事

| 文件 | 旧值 | 新值 | 依据 |
| --- | --- | --- | --- |
| `V117FixesPlayModeTests.cs` `ItemsAnswer117`、`PLAY_V117_S2_F7_ItemsShowWhatTheSessionAnswers` | 选中一颗没锁定的骰子时，每件道具都压暗、加锁，都写“先锁定选中的骰子，或取消选择。” | 规则本来就不让用的，照旧压暗加锁，写它自己的原因；只是因为有选中才不能用的，不压暗、不画锁、没有金边，写“先锁定……” | N1-E 第 2 条 |
| 同上 `GuideStep117` | 不查留白 | 加查：标题离纸的上沿至少 10 个单位；正文两行时，上下留白相差不超过 6 个单位。留白从每套风格纸张的边框里面算起 | N1-E 第 4 条 |
| `V114LootTextPlayModeTests.cs` `PLAY_V114_N1_L5RankText…` | 配置版本必须是 p1.1.6 | 不写死版本，夹具造的状态用现行配置的版本；多查一句“点数是 7、8 时做成八面骰” | N1-E 第 5 条；RULES_DELTA v117 2.5-e |
| `V24ContentTextPlayModeTests.cs` `SmoothRules24`（两个用例用到） | “其余五面各 ×1.04；标准骰对面约 13.3%……” | “其余各面 ×1.04；标准六面骰对面约 13.3%……” | N1-E 第 6 条：配置里的新句子 |
| `V15SettlementPlayModeTests.cs` `PLAY_V15_SE_EscapeFreezes…` | 布置、提交、结束本关之后立刻开始按键 | 布置完先把界面停两帧，长的那一帧不计入结算动画，再开始按键。断言一个字没改 | N1-E 第 7 条 |

读发布记录文件的三项没有动，等发布时重录：`PLAY_V115_D06_AFormalFirstTierWin…`、`PLAY_V15_SE14_NormalMenuContinues…(100)`、`PLAY_V15_SE15_OrdinaryReceiptBlocks…`，都读 `evidence/v116/balance/trace_p116_D1_5000.json`，那份文件写着 p1.1.6。

新增的用例：`PLAY_V117_N1_TheItemsTitleNamesTheCharmThatWorks`。

### N1B 验收后的小修

依据：[briefs/N1B_POLISH.md](briefs/N1B_POLISH.md) 的 B1–B5。

| 文件 | 旧值 | 新值 | 依据 |
| --- | --- | --- | --- |
| EditMode：`Presentation/V117TraitViewTests.cs` `V117_ASetsCostFollowsTheConfiguredSlots` | 栏位和标准骰组不同，就写“栏位开局 X 个，最多 Y 个” | 起始和上限少得一样多时写“少 N 个卡牌栏位”，N 从配置算；别的情况照旧。另外逐字核对候选栏位下七套的代价，再查只差起始、只差上限、少得不一样多、比标准多、完全一样五种情况 | B1 |
| EditMode：`Presentation/V117ShopZoneTests.cs` `S1_ShelfWordsCarryTheNumbersOfTheConfiguration` | 短句里的数字在规则里找得到 | 加查：带 +、−、× 的数字，规则里也要带同样的符号；`U08`、`U09` 必须有短句 | B5 |
| EditMode：`V21WrapMatrix.cs` 的 `cell` 一行 | 高格子量配置里的长句，最多四行 | 量货架短句，最多两行；宽度跟着界面加了 4 个单位 | B2 |
| PlayMode：`V116NewRunPlayModeTests.cs` `CheckNewRun116` | 不查代价的行数 | 加查：代价最多两行；有分号又占两行时必须断在分号后面；离最下面那行的字至少 8 个单位 | B1 |
| PlayMode：`V117TraitPlayModeTests.cs` `SetHold117` | 夹具里的普通卡都占栏位 | 超过这套骰组栏位上限的卡标成不占栏位。候选栏位进配置以后夹具仍然合法。断言没有改 | B1 的候选栏位 |

新增的用例：`PLAY_V117_N1_TheCostsFitWithTheCandidateSlots`（`V117NewRunPlayModeTests.cs`）、`PLAY_V117_N1_TallItemCellsSayTheShelfsWords`（`V117ShopPlayModeTests.cs`）、`PLAY_V117_N1_TheResultRowCountsItemsInARunWithATrait` 和 `PLAY_V117_N1_TheResultPagesBuildStartsWithTheTrait`（`V117TraitPlayModeTests.cs`）。这四项先在改之前的界面上跑过（720p，`nunit-20261225-184727.xml`），四项都不过；其中高格子那项是因为“削点”还没有短句，报错停下，没有查到道具。

### N1C 另外五套风格和小骰面

依据：[briefs/N1C_STYLES.md](briefs/N1C_STYLES.md) 的 C1–C3。没有删用例，没有放宽阈值。

| 文件 | 旧值 | 新值 | 依据 |
| --- | --- | --- | --- |
| PlayMode：`V116NewRunPlayModeTests.cs` `CheckFlatFace117`（新局面板的用例都用到） | 六面骰的金面上有金圈图 `GoldRim14`，普通面上没有 | 六面骰的面有自己的边：金面是 3 个单位的金色，普通面是一条看得见的细边，中间是没有贴图的纸色；任何面上都不许有 `GoldRim14`。加查：点的中心和面的中心相差不超过 0.6 像素。点数、颜色和八面骰的检查没有改 | C1：“金面是 3 单位宽的金边，不再套拉伸的金圈” |

| PlayMode：`V116ShopLootPlayModeTests.cs` `PLAY_W7B_7_EveryItemRowKeepsItsText` | 道具格印的是配置里的短句 | 印的是货架自己的两行短句（`GameApp.ShelfWords117`）。“不缺字、不出格、不压名字和价格”的检查没有改 | S1 的商店分区：道具格只有两短行，整句放在悬停和详情里。这一条当时漏改，合并后的 1080p 全量跑出来（`nunit-20261226-000933.xml`） |
| PlayMode：`V117TraitPlayModeTests.cs` `PLAY_V117_N1_TheTraitsHoverAndDetailsReadAsItsCardAtOneStar` | 没有查 | 加查：特性详情的正文全部在纸面里，不用滚动 | 复核截图时看到最后一行被切掉一半 |

新增的用例，都在 `V117StylesPlayModeTests.cs`：

- `PLAY_V117_N1C_TheNewRunPanelInSixStyles`（复核时加查：未开放骰组“怎么开放”那一行比骰组名字清楚）
- `PLAY_V117_N1C_ASmallFaceLooksTheSameOnThePanelAndOnTheShelf`
- `PLAY_V117_N1C_ThePlayPageWithATraitInFiveStyles`
- `PLAY_V117_N1C_TheShopAndTheResultsWithATraitInFiveStyles`
- `PLAY_V117_N1C_TheShelfKeepsInsideItsFrameInSixStyles`
- `PLAY_V117_N1C_TheShopsQuietWordsReadInSixStyles`

对局那项拍“结算后”时，只放过一条：“×2”角标盖住特性名字的最后一个字。任务书写明这是已知的，不用改。

在改之前的界面上跑过（720p）：`TheNewRunPanel…`、`TheShelf…` 不过，报的正是旧画法和越界（`nunit-20261225-223152.xml`）；`ASmallFace…` 在同一次里是空引用报错停下的，因为旧画法没有 `FacePaper117`，之后把用例改成报“没有边”，没有再到旧界面上跑；`TheShopAndTheResults…` 因为漫画和装饰的标签盖字不过（`nunit-20261225-221724.xml`）。`TheShopsQuietWords…` 在旧颜色上就通过，它是守着不退步的。

## A2 八面骰显示

依据：[briefs/A2_D8_VIEW.md](briefs/A2_D8_VIEW.md)。没有删用例，没有放宽阈值。

| 文件 | 旧值 | 新值 | 依据 |
| --- | --- | --- | --- |
| `Tests/PlayMode/V11PlayScreenW11bPlayModeTests.cs` `W11bHints` | 大数多来用过以后的提示“本手更容易掷出 6 点” | “本手更容易掷出最大点数” | R1_NOTES 第 7 节“6 点”的说法；与配置里这个道具的短说明同一种说法。八面骰的最大点数是 8 |
| `Tests/PlayMode/V116NewRunPlayModeTests.cs` `CheckNewRun116` | 有八面骰的骰组：立体骰子 0 颗，骰盘里有同样多的平面骰面 | 每套骰组都一样：立体骰子数等于骰子数；八面骰整颗在骰盘里面 | N1 任务书 N1-D：平面骰盘是占位，由 A2 换掉 |
| `Tests/PlayMode/V117TraitPlayModeTests.cs` `TraitHands117`（三个用例用到） | 只有五套骰组，注明八面骰组等 A2 | 加上八面骰组：1、3、5、7、8 触发，7、7、1、3、5 不触发 | N1-2：“八面除外由 A2 验” |

新增的用例：`Tests/EditMode/Presentation/V117D8GeometryTests.cs`、`Tests/PlayMode/V117D8BaselinePlayModeTests.cs`、`Tests/PlayMode/V117D8ViewPlayModeTests.cs`、`Tests/PlayMode/V117D8PicturesPlayModeTests.cs`。

### A2B 小修

依据：[briefs/A2B_POLISH.md](briefs/A2B_POLISH.md) 的 B1–B4。没有删用例，没有放宽断言，没有改旧的期望值；下面这一项是加查。

| 文件 | 旧值 | 新值 | 依据 |
| --- | --- | --- | --- |
| `Tests/PlayMode/V117TraitPlayModeTests.cs` `PLAY_V117_N1_TheResultPagesBuildStartsWithTheTrait` | 标准、阶梯、黄金三套；只查构筑一行 | 加上八面骰组，胜利、失败、无尽止步都查。四套都加查右边的骰子（`CheckResultDice117`）：标题和颗数、种类、朝向玩家的是掷出的那一面、那一面画的点数、互相不重叠；八面骰再查数字是正的、轮廓在自己的格子里 | 协调者合并 N1B 之后的要求 |

新增的用例：`Tests/PlayMode/V117D8PolishPlayModeTests.cs` 四项（`PLAY_V117_A2B_1` 到 `_4`），`Tests/EditMode/Presentation/V117D8GeometryTests.cs` 的 `V117_A2B_TheEdgeOnGlassIsTwiceAsWideAndTheHolesStayOpen`。`V117D8PicturesPlayModeTests.cs` 的走查从默认一套加到六套风格。

### 文字定稿后的字体和断行（协调者，2026-12-26）

| 文件 | 旧值 | 新值 | 依据 |
| --- | --- | --- | --- |
| EditMode：`Presentation/V116LineBreakTests.cs` `W8A_3_TheNewLexiconWordsStayWhole` 的一条 | “板凳深度”不拆行，用的是人海骰组的说明 | 改查“八面骰”“六面骰”“标准骰”三个词，句子取自本版的骰组说明和精雕 | 人海骰组已经取消，这句话不再出现，词表也删了“开局”“板凳深度”“顺水推舟”三个没有句子用到的词。断行的检查方法没有改 |

### 第一轮复核的修正（协调者，2026-12-26）

依据：[Q1_REVIEW.md](Q1_REVIEW.md)。

| 文件 | 旧值 | 新值 | 依据 |
| --- | --- | --- | --- |
| EditMode：`Persistence/AtomicSaveMetadata07Tests.cs` `S2_F8_TheRemovedRunSaysWhetherItHadEnded` 的 `RunWon` | 算已结束，不提示 | 算没结束，要提示 | Q1-1：旧期望写错了，打赢后还能进无尽 |
| EditMode：`Presentation/V116CardFaceViewTests.cs` `W7C_5_TheHandbookPageHasItsFourSections` | 每套骰组有“名字：说明” | 原来的断言保留；加查每行接着特性和代价、七行各不相同、开头有特性的总说明 | Q1-3 |
| PlayMode：`V117FixesPlayModeTests.cs` `PLAY_V117_S2_F8_OldRunIsMentionedOnceOnTheMainMenu` | 查进行中和失败两种旧对局 | 加上打赢未进无尽的一种，要提示 | Q1-1 |

新增 `Tests/PlayMode/V117ReviewPlayModeTests.cs` 两项：`PLAY_V117_Q1_ADashedItemPlaceCanStillBeOpened`（Q1-2）、`PLAY_V117_Q1_ASavedSettlementShowsTheTraitAsTheHandMetIt`（Q1-4）。

## P1 发行工具、版本号、发行记录

依据：[briefs/P1_DELIVERY.md](briefs/P1_DELIVERY.md)（下面写作“P1 §n”）。没有删用例，没有放宽断言。改的是读哪份记录、和哪个版本比、截图写到哪里。

| 编号 | 文件 | 旧值 | 新值 | 依据 |
| --- | --- | --- | --- | --- |
| P1-01 | `Tests/PlayMode/V115DifficultyPlayModeTests.cs` `PLAY_V115_D06_AFormalFirstTierWin…` | 读 `evidence/v116/balance/trace_p116_D1_5000.json` | 读 `evidence/v117/balance/p117_D1_std_main.json`。断言没有改 | P1 §2.3。旧记录是 p1.1.6 的局，在本版配置上重放不出来 |
| P1-02 | `Tests/PlayMode/V15SettlementPlayModeTests.cs` 的 `PLAY_V15_SE14_NormalMenuContinues…(100)`、`PLAY_V15_SE15_OrdinaryReceiptBlocks…` | 同上 | 同上。断言没有改。录制工具给这条路线选种子时要求前三关没有别的命令、第 1 关和第 3 关由玩家结束（`plain-opening`），所以换种子后这两项仍然适用 | P1 §2.3 |
| P1-03 | `Tests/PlayMode/V26ReleaseNavigationSmokePlayModeTests.cs` | 九条命令和期望的版本是 `p1.1.6` | `p1.1.7`。九条命令没有改，期望的牌型和分数仍由会话层现算 | P1 §2.1、§2.3 |
| P1-04 | `Tests/PlayMode/V116EndlessPlayModeTests.cs`、`V116ShopLootPlayModeTests.cs`、`V116CardFacePlayModeTests.cs`、`V116NewRunPlayModeTests.cs`、`V116W8aPlayModeTests.cs` | 截图写到 `evidence/v116/postcp1/ui/` 的 `w7a`、`w7b`、`w7c`、`w7d`、`w8a`，会改写已提交的旧图 | 写到 `evidence/v117/ui/regress/` 的同名目录，不进 Git。断言没有改 | P1 §2.1 |
| P1-05 | `tests/test_v116_delivery.py` 的两项 | 编辑器源码、`bundleVersion`、美术版本与正在用的工程文件比 | 与 p1.1.6-rc.1 发行提交 `fc8c471b0` 里的同名文件比（用 `git show` 取）。断言没有改 | P1 §2.1。做法照 W9D-01 和 S1.1 的先例。正在用的文件由 `tests/test_v117_delivery.py` 查 |

新增的用例：

| 文件 | 查什么 |
| --- | --- |
| `Tests/EditMode/Session/V117ReleaseTraceTests.cs` | 九条新记录属于当前配置，逐步重放的状态散列、开局、标记都相同，回放代码的读取和重放也接受它们。`V116ReleaseTraceTests` 仍旧重放旧记录 |
| `Tests/PlayMode/V117ReleaseReplaySmokePlayModeTests.cs` | 用打包后回放的同一段代码，在编辑器里走八面骰组到买下第一颗八面骰、赤红骰组到离开第一个商店 |
| `tests/test_v117_delivery.py`、`tests/test_v117_delivery_packages.py`、`tests/test_replay_v117.py`、`tests/test_v117_player_texts.py` | 身份、门禁、打包、回放、录制、发布计划、玩家文字里的数，都带反例 |
| `tests/test_v117_delivery_doc.py` | DELIVERY.md 里的每条命令、参数、Unity 入口、路径和链接都存在 |

### 校准后的栏位（协调者，2026-12-26）

依据：[CALIBRATION.md](CALIBRATION.md)。栏位（起始→上限）：赤红、精兵、黄金 4→6 改 3→5，阶梯、成双 5→7 改 4→6，八面 4→6 改 3→4，标准不变。没有删用例，没有放宽断言。

| 文件 | 旧值 | 新值 |
| --- | --- | --- |
| `tests/test_v117_config.py` | 七套骰组的旧栏位；O08“每局最多买 2 次”；七套的上限减起始都是 2 | 新栏位；O08“上限看骰组”；逐套写死能买几次（八面 1 次，其余 2 次），另查 O08 的四段文字里没有“2 次”；O08 的 `priceRule` 登记进与 p1.1.6 的差异清单 |
| EditMode：`Rules/V116RulesTests.cs`、`Rules/V117DieKindTests.cs`、`Session/V116StartingSetSessionTests.cs`、`Presentation/V116NewRunViewTests.cs`、`Presentation/V117TraitViewTests.cs` | 旧栏位 | 新栏位，仍逐套写死。八面“上限低于起始要拒绝”的一条从 3 改用 2（起始是 3 了）；精兵买两次扩容从 4→6 改为 3→5 |
| EditMode：`Session/V117TraitSessionTests.cs` `V117_C112NeverGivesTheTrait` | 用八面骰组的正式栏位（4） | 用例里把八面设成 4→6 再查，期望不变。栏位少了以后滥竽充数只能给一两张，看不出候选在减少 |
| EditMode：`Presentation/V117TraitViewTests.cs` `V117_ASetsCostFollowsTheConfiguredSlots` | 临时套上校准中的候选栏位 | 直接读正式配置。八面的代价是“栏位 3 个，最多 4 个；同点更难凑”。起始和上限减得不一样多时，这句原来写“栏位开局 3 个，最多 4 个”，720p 的格子里一行放不下、断在逗号上，所以缩短 |
| PlayMode：`V117NewRunPlayModeTests.cs` `PLAY_V117_N1_TheCostsFitWithTheCandidateSlots` | 同上 | 直接读正式配置，改名 `PLAY_V117_N1_TheCostsFitWithTheCalibratedSlots`；加查八面的代价句 |
| PlayMode：`V117StylesPlayModeTests.cs` `PLAY_V117_N1C_TheNewRunPanelInSixStyles` | 同上；看标准、精兵、阶梯、黄金四套 | 直接读正式配置；加上八面（代价句最长） |

### 第二轮复核的修正（协调者，2026-12-26）

依据：[Q2_REVIEW.md](Q2_REVIEW.md)。没有删用例，没有放宽断言。

| 文件 | 旧值 | 新值 | 依据 |
| --- | --- | --- | --- |
| EditMode：`Session/V117ReleaseTraceTests.cs` `EveryRouteShowsWhatItIsRecordedFor` | 八面主线要有“改了一个面” | 要有“改了八面骰的一个面”，和 `tools/replay_v117.py` 查的一样 | Q2-5 |
| PlayMode：`V117D8PicturesPlayModeTests.cs` `PLAY_V117_A2_4_FinishesOfAnEightSidedDie` | 只拍图 | 每行 16 颗都查：种类对、整颗在屏幕里、画在给它的位置上、互不重叠 | Q2-5 |
| PlayMode：`V117FixesPlayModeTests.cs` `PLAY_V117_S2_F9_ItemCellsAreSharpInSixStyles`；EditMode：`Presentation/V117FixesTests.cs` `S2_F9_ShelfWordsDoNotStartALineWithABracket` | 摘要各多说了半句没有断言的话 | 删掉那半句，断言没有改 | Q2-5 |
| `tests/test_v117_player_texts.py` | 放过“栏位写错”和“待定稿”（定稿前留的） | 一条问题都不许有，`fill` 不能再改动任何字 | Q2-5 |
| `tests/test_v117_delivery.py`、`tests/test_v117_delivery_packages.py` | 复核报告是任意一段文字，提交号由模板填 | 报告里要有单独一行完整的冻结提交号和两行“通过”，全文不能再有别处写着没通过；加上旧提交、结论不是“通过”、缺一行、写在代码块或注释里等反例 | Q2-3 |

新增：`tests/test_replay_v117.py` 另开一个进程导入回放工具，查续跑时核对的脚本清单正好是它实际导入的仓库脚本，不多不少（Q2-6）。

### 冻结时分辨率检查的修正（协调者，2026-12-26）

冻结提交 `c7df53549` 的默认风格十一档检查里，1600×900 的新对局页有三处 `RES02`：骰组格子最下面一行“标准骰组通关任一档后开放”的墨迹是 12 像素，下限是 13。这一行在 V1.1.6 是 17 号字，本版改成了 16 号。改回 17 号。1080p 和 720p 的全量测试都量不到这一档。

重新冻结前先量了几档小窗口，又查出一处：彩绘玻璃 1366×768 的商店里打开设置，面板右边缘切在商品名“粗糙骰面”的最后一个字上，旁边露出 3 像素。右边以前没有字，本版那里是“改骰面”。第一种改法是把右边缘往外挪、盖住行尾的字，实测不行：它又切到下一行“这一面点数 −1”，只剩一个 12 像素高的“1”。现在商店上的设置面板和“自选改造”“指定升级”两个弹窗用同一套处理（V1.1.4 的 `PickerBackdrop114`）：被边缘切到的词能挪开就挪开，挪不开就在面板打开时不显示，关上面板全部恢复。面板的大小和位置没有变。首领战利品页也算商店阶段，在那里打开设置同样这样处理；其余页面上的设置面板没有变。这条新测试只比较关闭后哪些词看得见，不比较位置；位置还原由复核者读代码确认过，下次改测试时补上。

| 文件 | 旧值 | 新值 |
| --- | --- | --- |
| PlayMode：`V117FixesPlayModeTests.cs` 新增 `PLAY_V117_TheSettingsWindowOverTheShopCutsNoWord` | 无 | 六套风格：商店里打开设置，露在面板旁边的词没有一个被边缘切到，旁边还留着至少 8 处文字，关上面板后商店的文字全部恢复 |
| PlayMode：`V116NewRunPlayModeTests.cs` 骰组格子的检查（`PLAY_W7D` 各例共用） | 只查当前窗口里字够不够大 | 加一条：在 1080p 及更大的窗口里，格子里每行字不小于 16.8 号，这样缩到 1600×900 还有 14 像素 |
| `tools/v11_text/glossary_allowlist.json` | “调试口令”登记在 `GameApp.Art07Settings.cs` 191 行 | 195 行。上面加了四行代码；文字、理由和显示条件没有变 |
