# N1 实施记录：特性的界面、新局面板、S2 留下的小事

依据：[briefs/N1_NEWRUN_TRAIT.md](briefs/N1_NEWRUN_TRAIT.md)，验收后的小修见 [briefs/N1B_POLISH.md](briefs/N1B_POLISH.md)。测试改动见 [TEST_CHANGES.md](TEST_CHANGES.md) 的 N1 一节。截图在 `evidence/v117/ui/n1/`。这一轮只做了默认风格。

## N1-D 八面骰的平面骰面

- 八面骰的面画成八边形，印数字，1–6 点也印数字。代码在 `UI/OctagonFace117.cs`，是网格画的，不用新图。红面数字压在圆底上，蓝面压在菱形底上，不只靠颜色分。
- `FacePips117`、`HandNumbers117`、`FaceStrip14` 都认八面骰，一颗的八个面排成 4×2。种类只问 `Config.KindOf` / `KindOfFace`。
- **占位，等 A2 换掉**：立体骰盘还不会画八面骰。新局面板选中八面骰组时，骰盘里放大画五个平面骰面（`DrawFlatTray117`，物件名 `NewRunFlatDie117_<i>`），立体骰子一颗不画。A2 换的时候删掉这个函数和 `GameApp.Art07NewRun.cs` 里用到 `flatTray` 的三处，`V116NewRunPlayModeTests.CheckNewRun116` 里的 `flat` 分支也一起删。画面上没有“占位”之类的字。
- 八面骰组开局会报错，按任务书没有修，也没有拦。

## N1-A 接上规则

- 搜 `ResolveSources`：`DicePrototype/` 和 `tools/` 里全部是四参数的写法，旧重载已删。`tools/balance_sim/Combos.cs` 第 530 行经协调者准许一起改了。
- 来源是 `TRAIT` 的地方，名字都走 `TraitView117`：计分明细、逐项演出、加成来源、演出记录。
- 模拟器的两项检查，协调者要的：
  - 重新构建 `tools/balance_sim`：0 警告，0 错误。输出在 `artifacts/cache/v117/n1/sim/bin`。
  - `verify --n 10000`：差异 0，最大相对误差 3.32E-15；C53 期望 7 套构筑、1,071 个结果，差异 0。配置 p1.1.7，sha256 前 12 位 `a8a2566b3263`。命令的返回码是 1，只因为一万手太少，有 6 种组合没有抽到：C31 重复、C18 的 v115 颜色项、C155 钻石的高档、C25 钻石配 C146 钻石、八面骰配 C40 且有 7 或 8、八面骰连出七八个点。

## N1-B 特性牌

- 位置：对局、关卡预览、商店、战利品四处“我的卡牌”的最左边，物件名 `TraitCard117`。它不在卡牌名单里，栏位数、张数、编号都不变。
- 样子：深色底、金线框，和商店服务牌同一套素材，不是卡牌的米色纸和稀有度框。左上角“特性”，小格里两个字竖排。底板比卡牌的矩形缩进几个单位，和卡牌看得见的纸面一样大。
- 拖卡片拖到特性牌上，或者它右边的缝里，算放到第一张卡的位置，不会放到特性左边。
- 悬停和详情：标题“特性·卡名”，第一行“整局有效，不占栏位，不能出售”，下面是一星说明。会成长的写现在的读数，“返璞归真”“凡人”在场时跟着减半。
- 标准骰组：对局、预览、商店各三张图，改动前后逐像素相同，两档都比过。

## N1-C 新局面板

- 左边标题旁留了骰组的一句话说明（配置里的 `shortText`），格子里不再写。任务书的五行里没有它，但八面那句“商店里的新骰子有一半是八面骰”别处看不到。
- “最能说明它的一面”由 `NewRunView116.TellingFaces` 从骰子和特性推出来，不看骰组编号：只有两种点数的骰子画两面，有金面的画金面，八面骰画 1、3、5、7、8，特性是三三得九的画 2、2、5、5、1，其余画 1、2、3……
- 代价由 `NewRunView116.Cost` 拼：栏位和标准骰组不同才写栏位段，数字从配置读。写法在 N1B 改过，见下面。自带的代价按骰组编号查一张四行的表。
- 没开放的骰组，骰面和开放的一样清楚，只有格子变暗、字变淡：骰面也变淡的话，八面骰的数字对比度不到 4.5。
- “更多选项”用的是凸起的按钮，和随机种子的按钮一样。原先平涂的样子在 720p 量不到按钮边（`V114_RES01`）。
- 种子收进“更多选项”。填了种子就收不起来，换骰组也不会丢。填错时那句说明换成原来的错误提示。
- “开始会覆盖……”在“开始”按钮的正上方，不跟着“更多选项”收起来。
- 播放器自检和录像也要先按“更多选项”，四个文件已经改了，没有实际跑过播放器。

## N1-E 七件小事

| 条 | 结果 |
| --- | --- |
| 1 U08 | 加了“这一面点数 +1 / 上限 6，八面骰 8”，两档都放得下 |
| 2 选中骰子时的道具 | 只有金边消失；规则本来就不让用的照旧压暗加锁，写它自己的原因 |
| 3 “徒手”下的破咒符 | 能用时写“只能用破咒符”；过了第一次掷骰写“本关禁用”。用掉以后减益就解除了，别的道具都能用，所以标题只剩“道具 n / m” |
| 4 引导纸片 | 标题加两行正文整体居中，上下留白相当；正文只有一行时标题位置不变 |
| 5 旧夹具 | `V114_N1_L5RankText…` 改了。另外三项都读 `evidence/v116/balance/trace_p116_D1_5000.json`，没有动，见下面“发布时重录” |
| 6 规则文字 | 两项共用的那句期望改成配置里的新句子 |
| 7 结算动画的计时 | 布置完停两帧再开始计时，断言没改 |

**发布时重录**：`PLAY_V115_D06_AFormalFirstTierWin…`、`PLAY_V15_SE14_NormalMenuContinues…(100)`、`PLAY_V15_SE15_OrdinaryReceiptBlocks…`，还有归发布的 `PLAY_V26_ReleaseNavigationSmoke…`。

## 检查结果

代码提交 `6df1e9983`，PlayMode 和 EditMode 都在它上面跑。之后只改了一份测试（`a87be654e`，给精兵补一手不触发的），补跑 `PLAY_V117_N1_` 的 11 项，两档都通过。规则和对局宿主在 `9867afda2` 上跑，之后没有再改 `Core/`。Python 在 `9867afda2` 加未提交的 N1-C 上跑，之后没有再改 `tools/` 和配置。

| 检查 | 结果 |
| --- | --- |
| PlayMode 1080p 全量 | 645 项，通过 641，失败 4 |
| PlayMode 720p 受影响的用例 | 219 项，通过 216，失败 3 |
| EditMode 全量 | 9,748 项，通过 9,746，失败 2 |
| .NET 宿主 | 规则 5,658、对局 881、表现 3,033，全部通过 |
| Python | 927 项，1 项失败，1 项出错 |

没有通过的，都不是界面的问题：

- `PLAY_V115_D06_AFormalFirstTierWin…`、`PLAY_V15_SE14_NormalMenuContinues…(100)`、`PLAY_V15_SE15_OrdinaryReceiptBlocks…`：读 p1.1.6 的发布记录，等发布时重录。
- `PLAY_V26_ReleaseNavigationSmoke…`：归发布，报 “Invalid editor smoke prefix”。
- EditMode 的 `PlayerVerificationBindingTests.VERIFY_RecoveryRoleReport…` 两个参数：配置哈希和已发布的构建不同，发布时更新。
- Python 的 `test_v21_title_chars`（字体用字）和 `test_v21_linebreak_words`（保护词“开局”没有句子用到）：R1 已经记过，等文字定稿统一处理。标题字表仍缺“摆”“赛”。粗体字表缺“代”“套”“很”“想”“赛”，其中“代”“很”是新局面板带来的，画面上由后备字体显示，正常。

逐条对照任务书的验收：

| 条 | 结果 |
| --- | --- |
| N1-1 | 旧重载已删，搜索没有剩余，编译通过 |
| N1-2 | 五套骰组各有触发和不触发的一手（精兵要加到六颗骰子才不触发），名字和读数由 `PLAY_V117_N1_TheTraitIsNamedInTheScoreDetailsAndThePerformance`、`…TheTraitCardActsAsTheLeftmostCard` 核对。八面骰组开不了局，只查了文字（`V117TraitViewTests`），对局等 A2 接上后再查 |
| N1-3 | `…TheTraitCardStandsLeftOfTheCardsAndTakesNoSlot`、`…TheTraitCardIsNotDraggedSoldOrChosen`：不能拖、卖、选作目标，栏位和张数不变；拖牌到它左边落在第一格 |
| N1-4 | `…TheSevenSetsAreSeenWithTheirDiceTraitAndCost`：两档都清楚，格内的字互不重叠。“三种字号”不适用，见下 |
| N1-5 | `PLAY_V117_N1_TheSeedIsBehindMoreOptions` |
| N1-6 | 标准骰组的对局、预览、商店九张图，1080p 和 720p 改动前后都是 0 个像素不同 |
| N1-7 | 见上表 |
| N1-8 | 七条各有结果；原来因旧面板失败的 `V115_D05`、`W7D_`、`W8A_3`、`SC16_SE04` 六套风格、720p 的 `V114_RES01…` 两档都通过 |

`PLAY_V15_SE_EscapeFreezes…`：机器忙时随别的用例一起跑了五次（1080p 两次分组和一次全量，720p 两次分组），单独跑了三次，都通过。

## 截图

`evidence/v117/ui/n1/`，32 个画面，每个都有 1920x1080 和 1280x720 两张：

- 平面骰面：`flat-faces-assist-off`。
- 特性牌：`trait-ladder-play-empty`、`-play-four`、`-preview-four`、`-shop-four`、`-loot-four`，`trait-gold-play-ten`、`-shop-ten`；悬停 `hover-ladder-play`、`hover-gold-shop`；详情 `details-ladder-shop`；演出 `acts-red`；首领减半 `boss-B35`；标准骰组 `std-play-four`、`std-shop-four`。
- 新局面板：`newrun-locked`（新玩家），七套各一张，`newrun-more-open`、`newrun-seed-error`、`newrun-saved-run`。
- N1-E：`e1-u08-words`、`e2-items-one-die-selected`、`e3-items-title-charm`、`e3-items-title-rolled`、`f5-guide-play-default`、`f5-guide-4`。

## N1B 验收后的五处小修

| 条 | 做了什么 |
| --- | --- |
| B1 代价 | 起始和上限比标准骰组少得一样多时写“少 N 个卡牌栏位”，别的情况写两个数字。格子里一行放得下就一行，放不下在分号后面换行。720p 时“凑不出两组对子就没有加成”比格子宽一点，字横向压到约 95% |
| B2 高格子 | 13 件道具都用货架短句，两行。720p 时“本手提交的骰子”这样的七个字差一点放不下，文字区加宽了 4 个单位 |
| B3 单位 | 三处都走 `ActedCount117`。玩家看到的是 `Play11Score` 那一处；另外两处只有旧的结算面板会用到，没有带特性的用例 |
| B4 结算页 | 特性牌在“构筑”最左边，用的是 `DrawTraitCard117` 的小牌样式，卡牌整体右移一格，编号不变。“没有卡牌”写在它右边，和牌上下居中 |
| B5 削点 | “这一面点数 −1 / 下限 1”，两个数字和减号都从配置里的规则核对 |

检查在提交前的工作区上跑，跑完以后代码和测试没有再改。XML 在 `evidence/v116/unity/`，不入库。

| 检查 | 结果 | 文件 |
| --- | --- | --- |
| 表现宿主 | 3,033 项全部通过 | `artifacts/cache/v117/n1/dotnet/presentation-n1b.json` |
| EditMode：`V116NewRunViewTests`、`V117TraitViewTests`、`V117ShopZoneTests`、`V117FixesTests`、`V21Wrap…` | 50 项全部通过 | `nunit-20261225-185909.xml` |
| PlayMode 1280x720 受影响的用例 | 186 项，通过 183，失败 3 | `nunit-20261225-193540.xml` |
| PlayMode 1920x1080 同一批 | 186 项，通过 183，失败 3 | `nunit-20261225-201305.xml` |
| Python `test_v21*` | 9 项，1 项失败，1 项出错，和上一轮是同样两项 | 没有存档 |

- 两档没过的是同样三项：`PLAY_V115_D06_AFormalFirstTierWin…`、`PLAY_V15_SE14_NormalMenuContinues…(100)`、`PLAY_V15_SE15_OrdinaryReceiptBlocks…`。都读 p1.1.6 的发布记录，等发布时重录。
- PlayMode 的筛选：`PLAY_V117_`、`W7A_`、`W7D_`、`W8A_3`、`V115_D0`、`V115_U03`、`V114_CARD`、`V115_CARD`、`V114_PICK`、`V114_RES0`、`V114_MENU`、`V14_`、`V114_SH07`、`V13_`、`V16_`、`V15_SE`、`ART07_FINAL`、`ART07_RESULT`、`ART073`、`V21_FW`、`V24_SC16_SE04`、`V24_TX06`、`V24_CONTENT`、`EdgeScreens`。
- 标准骰组的六张结算页和一张结算条，和改之前的界面逐像素比过：每张最多 6 个像素不同，都只差 1 级（满级 255），看不出来。
- 没有跑：PlayMode 全量、EditMode 全量、规则和对局宿主、Python 其余用例。这一轮没有动 `Core/`、`tools/` 和配置。

截图加了这些，两档都有：`newrun-candidate-locked` 和 `newrun-candidate-<骰组>`（候选栏位），`tall-items-0` 到 `-4`（13 件道具的高格子，右边是精雕和削点），`result-row-std`、`result-row-pairs`（结算条），`result-ladder-{won,failed,stopped}-ten`、`result-gold-{won,failed,stopped}-empty`（三种结算页）。原有的新局面板和商店图也换成了新的。

候选栏位写进配置时，`V117TraitViewTests` 的 `V117_EverySetsCellNamesItsTraitAndItsSlots` 要跟着改：它把七套现在的栏位逐字写在期望里。

八面骰组的结算页没有查，它开不了局，等 A2。

## 没做的事和要协调者看的

- 另外五套风格没有铺。新局面板和特性牌的颜色都取自风格的色板，六套风格的自动检查见上，图没有逐张看过。
- 任务书 N1-4 写“三种字号”。字号设置在 V1.1 已经取消（启动时删掉 `art07.textScale`），只有一种。
- “全部 N 张”的排序面板里没有特性牌（协调者定：它不能排）。结算页的“查看构筑”打开的也是这个面板。
- `FaceName11` 把八面骰的面读成“骰面”，不是具体的面。它在 R1_NOTES 第 7 节写死六面的名单里，留给 A2。
- 特性牌演出时，角标会短暂盖住名字最后一个字。卡牌也是这样。
