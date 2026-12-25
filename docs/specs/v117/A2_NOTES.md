# A2 八面骰显示：实施记录

任务书：`briefs/A2_D8_VIEW.md`。分支 `codex/v1.1.7-d8`，起点 `b7f1c62c7`。

## 1. 六面骰对照（A2-1）

- 走查用例：`Tests/PlayMode/V117D8BaselinePlayModeTests.cs` 的 `PLAY_V117_A2_1_SixSidedWalk`。六套风格，每套 21 张：主界面、新局面板、没掷的骰子、十颗骰子（黄金、光滑、粗糙、玻璃、临时、加权都有）、骰子页三张、样式说明、本局结束、商店、选面三步；另有只渲染牌桌相机的 8 张：静置、斜放、掷骰的 5 个固定时刻、掷完。
- 环境变量 `DICECRAFT_A2_LABEL` 决定输出目录 `artifacts/cache/v117/a2/d6/<标签>/<分辨率>/`，比对用 `evidence/v117/ui/a2/a2_compare.py`。
- 改动前先录两遍（`before-a`、`before-b`），互相比对，得到不改代码时的差异。

## 2. 写死六面的地方

行号是起点 `b7f1c62c7` 的。“N1-D”是平面骰面，由另一个包先做。

### 2.1 立体骰子

| 位置 | 写死的内容 |
| --- | --- |
| `Runtime/DiceTable.cs` 23 | 骰面网格缓存按 6 个点数开数组 |
| `Runtime/DiceTable.cs` 43–49 | 每颗骰子 6 个面的渲染器、颜色、键、外观标记 |
| `Runtime/DiceTable.cs` 83 | 落桌高度按圆角立方体算 |
| `Runtime/DiceTable.cs` 122、123 | 面法线表 6 个；`FaceIndex` 夹在 0–5 |
| `Runtime/DiceTable.cs` 203、204 | 没掷时在 6 个面里取一个朝上；朝上姿势只管法线，不管数字方向 |
| `Runtime/DiceTable.cs` 245 | 骰体网格只有一个 |
| `Runtime/DiceTable.cs` 250–257、304–309 | 按 6 面循环；大于 6 点抛异常（八面骰组一开局就报错的原因）；面的物体名 `Face_F01`–`Face_F06` |
| `Runtime/DiceTable.cs` 407、424 | 朝向相机的面、动画取样用的骨架 |
| `Runtime/DiceTable.Appearance114.cs` 79、112 | 清缓存、写外观标记按 6 面 |
| `Runtime/DiceTable.Mesh114.cs` 73–86 | 点阵只到 6 点；加权小三角按正方形的面摆 |
| `Runtime/DiceTable.Style073.cs` 49–51、67、75–95 | 转向某一面、求正对的面、点选面（按立方体求交） |
| `Runtime/Shaders/Dice114Body.shader` 32、46–53 | 外观标记 6 个；按坐标主轴判断属于哪一面 |
| `Runtime/Shaders/Dice114Body.shader` 高光、金边 | 高光位置和金边按正方形的面写 |
| `UI/Art073DieView.cs` 132、`UI/GameApp.Art073DiceLibrary.cs` 39 | 自己循环 6 个法线求正对的面 |
| `UI/GameApp.Art07Effects.cs` 701、718、719 | 整颗改玻璃固定看 F02；改造回执的骰子朝向只管法线 |
| `UI/GameApp.Art07PostEffects.cs` 58–75、139 | 计分后改面按 6 面逐面比较，前后种类不同会错位 |
| `UI/GameApp.Art07PostEffects.cs` 155–160 | 碎裂后留下的轮廓按立方体的 8 个角算 |
| `Runtime/Presentation/Art07FaceTransition.cs` 61–66、72 | 只取 `Face_F01`–`F06`；上限 192 = 32 颗 × 6 面 |
| `Runtime/Presentation/Art07UpgradeSurface.cs` | 选面预览里盖住旧面的那一块是正方形，边长 0.63 |
| `UI/GameApp.Art07NewRun.cs` 209–235 | 托盘里的骰子按网格包围盒的 8 个角算大小，八面骰会算大 |

### 2.2 点数上限和选项

| 位置 | 写死的内容 |
| --- | --- |
| `UI/GameApp.Boss112.cs` 199 | 乾坤颠倒翻面按 7 减 |
| `UI/GameApp.Modals.cs` 229、256、267 | 精雕上限、重铸可能的点数、大数多来影响概率的判断 |
| `UI/GameApp.Modals.cs` 380 | 按点数合并的概率只列 1–6 |
| `UI/GameApp.Modals.cs` 572、605 | 遥控骰子默认 6 点、只能选 1–6 |
| `UI/GameApp.ShopFacePick14.cs` 263、334、336 | 精雕上限和文字、重铸可能的点数 |
| `UI/GameApp.ShopFacePick14.cs` 21、22、32–36、75 | 骰子名字的颜色词、数量词按 6 面；大点、小点、重复用的是六面骰的门槛 |
| `UI/GameApp.Debug.cs` 332–348 | 调试页只列 6 个面、点数在 1–6 里循环 |
| `UI/GameApp.Play11.cs` 491 | 骰池小结的“6 点 N 颗”：只有幕后推手 C71 用，规则只认 6 点，**不用改** |

### 2.3 面条、版式

| 位置 | 写死的内容 |
| --- | --- |
| `UI/GameApp.Art073DiceLibrary.cs` 95 | 骰子页的面条从 x 876 起、每格 64、间隔 32，八个面放不下 |
| `UI/GameApp.Art073DiceLibrary.cs` 112 | 相对的面只写了六面骰的三对 |
| `UI/GameApp.Art07NewRun.cs` 136–153 | 每颗骰子的面分上下两行、每行 3 个 |
| `UI/GameApp.Modals.cs` 360–381 | 概率表按 6 行高度排 |
| `UI/GameApp.Art07Presentation.cs` 142–146 | 不是 6 面就不写整颗复制的前后对照 |
| `UI/GameApp.Shop117.cs` 540、328，`UI/GameApp.Shop14.cs` 660 | `FacePips117`、`HandNumbers117`、`FaceStrip14`：N1-D |

### 2.4 文字

| 位置 | 写死的内容 |
| --- | --- |
| `UI/GameApp.Text11.cs` 21–25 | `FaceName11` 只认 F 开头的编号，E03 会写成“骰面” |
| `UI/GameApp.Art073DiceLibrary.cs` 130、`UI/GameApp.Play11.cs` 653 | “查看你每颗骰子的六个面。” |
| `UI/GameApp.Modals.cs` 298、327、331 | “按六个面分别显示”“拖动旋转查看六个面” |
| `UI/GameApp.Modals.cs` 401、`UI/GameApp.Art07ScoreDrawer.cs` 65、`UI/GameApp.Art073Shop.cs` 45 | “六面合计”“六面和” |
| `UI/GameApp.Modals.cs` 520、523，`UI/GameApp.Art07Effects.cs` 312 | “六面复制到”“六面全部染红”“被复制了六面” |
| `UI/GameApp.Art07Effects.cs` 412、449，`UI/GameApp.Shop117.cs` 216 | 大数多来的“6 点” |

### 2.5 查过，不改

- `UI/GameApp.Debug.cs` 323“全部恢复标准六面”：它确实把每颗骰子换成标准六面骰。想要八面骰，用调试台“新建空白组合试验”里的八面骰组。
- `UI/GameApp.Art07.cs` 220：计分条的 6 格是六个计分项，不是骰面。
- `UI/GameApp.Card11Gallery.cs` 111、119、184：美术走查页的假数据，玩家看不到。
- `Runtime/Presentation/Art07PrefabView.cs` 127–132、`Editor/Art07AssetLibrary.cs` 209–215、353–368：v0.7 的 `dice_view` 预制体，游戏里没有用到，只有 `Art07AssetLibraryPlayModeTests` 用。
- `Editor/Art07AssetLibrary.cs` 387–393：碎裂用的 6 块碎片，不是 6 个面。
- `UI/GameApp.Art073StyleLegend.cs` 32、33：样式说明页用六面骰举例。
- `Runtime/Verification/**`：走查和录像工具，都用六面骰组。

## 3. 模型朝向的实测

用 2 和 3 的数字网格各摆一面，在 Unity 里正对着看（全部八个数字也看过），结论写进 `V117D8GeometryTests` 的 `V117_A2_NumeralsReadTheRightWay`。

- **数字网格**：没有镜像，没有倒。导入后的网格数据字头朝 +Y、正面朝 −Z。FBX 在节点上留了一个绕 X 轴 90° 的旋转，代码直接取网格，不用那个节点。
- **固定修正**：绕字头方向转半圈，`Quaternion(0, 1, 0, 0)`，把正面转到 +Z（骰面的外法线）。没有用负缩放。
- **主体里的 `Face_E..` 标记不能用**，任务书的提醒是对的，只是方向不同：实测对调的是前后（z），不是左右。E01 的标记落在 E05 的位置，E03 的落在 E07。代码按 `face_map_d8.json` 的表摆面，不读标记。
- 白模前后、左右都对称，不受影响。

## 4. 各条做法要求

| 条 | 结果 | 用例（没写文件名的在 `V117D8ViewPlayModeTests`） |
| --- | --- | --- |
| 1 种类问规则层 | `DiceTable.ShapeOf117` 用 `KindOfFace`，界面用 `KindOf`、`MaxPip`、`Opposite`。没有改 `Core/**` | 全部 |
| 2 数字正着看 | 面的法线和字头方向是 `DieShape117` 的常量，与 `face_map_d8.json` 逐项核对。落定、没掷、锁定、转到某一面时字头朝屏幕上方，偏转沿用现有的小角度 | `V117_A2_FaceTableIsTheModelsFaceMap`、`V117_A2_AFaceTurnedUpIsLevelAndUpright`、`PLAY_V117_A2_2_EveryFaceLandsUprightWithItsNumber`、`…_2_NumeralsStandUprightAtRestLockedAndInPreview` |
| 3 掷骰和落定 | 沿用两段片段和时长。落定后离桌面 0.004，与六面骰相同。滚动中六面骰的角最多压进桌面 0.016，八面骰的角更长，原来会压进 0.044，现在碰到桌面就从角上滚过去，不会低于桌面 | 同上；`V117_A2_SupportHeightIsTheReachOfTheBody`（公式与网格最多差 0.00062） |
| 4 风格与各种面 | 着色器用各风格原有的参数。**六套风格的代码都接上了，只有默认风格看过画面** | `PLAY_V117_A2_4_FinishesOfAnEightSidedDie`（`V117D8PicturesPlayModeTests`） |
| 5 数字颜色 | 红蓝不变，金面加墨边，玻璃上加浅色边，和现有的点一样 | 同上 |
| 6 平面缩略图 | 用 N1-D 的 | `V117FlatFacePlayModeTests`（N1-D） |
| 7 骰子页 | 写“八面骰 · 相对的面：1 和 8、2 和 7、3 和 6、4 和 5”；左边列表也写“八面骰”；按点数的概率分两列 | `PLAY_V117_A2_3_BothKindsOnEveryScreen` |
| 8 骰子复制换种类 | 模型只在计分后的那一步换一次，不闪回；普通、快速、减少动态、重播都查过 | `PLAY_V117_A2_8_ACopyOfTheOtherKindChangesTheModelOnce` |
| 9 破碎 | 沿用现有碎片。碎片很小、是玻璃的蓝色，看不出来自哪种骰子，没有不对的地方。第三颗起留下的轮廓按八面体的外形算 | `PLAY_V117_A2_9_AnEightSidedGlassDieShatters` |
| 10 热区 | 与六面骰逐颗相等，画出来的骰子在热区里面 | `PLAY_V117_A2_10_HotZonesAreAsLargeAsOnASixSidedDie` |
| 11 性能 | 见第 6 节 | `PLAY_V117_A2_11_TenEightSidedDiceDrawAsFast` |

从新局面板选八面骰组、打完一手、进商店：`PLAY_V117_A2_TheEightSidedSetPlaysFromTheNewRunPanelToTheShop`，用真按钮走。

看过画面后改的三处：

- **转到某一面的角度**。六面骰的角度（−17°/21°，缩略图 −27°/33°）用在八面骰上，旁边那一面比选中的面更正对人（0.87 对 0.75），数字还横着。八面骰改用自己的角度（20°/18°）：选中的面 0.89，其次 0.60，字正，受光，和躺在桌上的样子一致。六面骰的角度没有动。
- **战利品卡**。八个面分两行时，骰子被挤到 36 像素，“点数和”也没了。改用商店那种紧凑的 4×2 小块，骰子大小与六面骰相近，“点数和”回来了。
- **选面第二步的骰子**。八面骰立着比六面骰高，尖角压到了标题条。这一步有两行骰面时，骰子缩小一点放进自己的框里；六面骰没有动。

合并 N1-C 之后：新局面板的骰盘原来先用平面骰面占位（`DrawFlatTray117`），已经换成立体骰子，朝上的面与右边骰组格子里画的相同（1、3、5、7、8）。N1 留给 A2 验的八面骰组特性（散兵游勇，触发和不触发各一手）加进了 `V117TraitPlayModeTests`。

## 5. 六面骰逐像素比对（A2-1）

同一场景、同一镜头，六套风格共 126 张，1080p。“不同”指至少有一个像素的一个通道不同。

**结论：没有发现 A2 改动六面骰画面。但两次录制做不到零差异**，同一份代码录两遍，126 张里也有 66–71 张差几百个像素，绝大多数只差 1–2 级。所以下面用“同一份代码录两遍”的差异作对照。

| 比对 | 完全相同 | 不同 | 一张里最多差的像素 | 126 张里差超过 2 级的像素 | 最大差（0–255） |
| --- | --- | --- | --- | --- | --- |
| 起点录两遍（`before-a`、`before-b`，改动前） | 57 | 69 | 556 | 32 | 8 |
| 起点隔半天再录（`before-a`、`start-exact-a`） | 61 | 65 | 433 | 32 | 11 |
| 起点录两遍，时刻准确（`start-exact-a`、`-b`） | 60 | 66 | 518 | 3 | 5 |
| **起点 → A2（`b9a4d6ec9`，合了 N1-A/B）** | 56 | 70 | 462 | 1 | 3 |
| **主线 `6df1e9983`（没有 A2）→ 合并后 `b82f07224`，第一遍** | 43 | 83 | 716 | 29 | 11 |
| **同上，第二遍** | 37 | 89 | 601 | 31 | 11 |
| **同上，再合一次主线之后（`e6d504ba0`）** | 54 | 72 | 544 | 26 | 7 |
| `b82f07224` 录两遍 | 55 | 71 | 525 | 4 | 8 |

- 716 和 601 都是 `default-22-table-roll-790`，每个像素只差 1 级。它比同一份代码录两遍的最大值（556）多，超过 2 级的没有。
- 最后一次合并之后只能和**主线单独录的一遍**比，不能和起点比：主线自己改了新局面板（N1-C，6 张 `02-new-run`）和道具行（N1-E，6 张 `04-ten-dice`）。
- 起点与主线之间，另有 5 套风格的 `22-table-roll-060` 差最多 84 级（每张 23–47 个像素差超过 2 级）。**没有 A2 代码的主线单独录就有**，不是 A2 带来的。画面是走查里两颗骰子互相穿过、顶面一样高的地方。那几个主线提交没有改画骰子的文件，为什么会变，没有查出来。
- 走查原来设掷骰时刻时，有些帧会差一个浮点舍入，现在等到时刻准确的一帧才录（`A2ExactFrame`）。表里 `before-a`、`before-b` 是改之前录的，其余都是改之后录的。

## 6. 性能（做法 11）

同一次运行里六面、八面交替 8 轮，每轮 120 帧，取中间值；十颗骰子里有黄金、光滑、粗糙、玻璃。上限是 1.15 倍。

| 运行 | 分辨率 | 六面 ms | 八面 ms | 倍数 | 各轮 |
| --- | --- | --- | --- | --- | --- |
| `d8-2` | 1080p | 2.307 | 2.296 | 0.995 | 0.955–1.077 |
| `d8-1080` | 1080p | 1.922 | 1.934 | 1.006 | 0.871–1.078 |
| `walk-ui` | 1080p | 2.378 | 2.511 | 1.056 | 1.008–1.093 |
| `full-1080`（全量） | 1080p | 2.454 | 2.527 | 1.030 | 0.906–1.171 |
| `merged-1080` | 1080p | 1.910 | 2.149 | 1.125 | 0.896–1.294 |
| `full-1080-b`（全量） | 1080p | 2.264 | 2.522 | 1.114 | 0.802–1.311 |
| `d8-720` | 720p | 1.830 | 1.927 | 1.053 | 0.992–1.296 |
| `final-720` | 720p | 2.051 | 2.106 | 1.027 | 0.868–1.242 |
| `last-1080` | 1080p | 2.126 | 2.086 | 0.981 | 0.776–1.198 |

九次都没有超过上限，最高两次是 1.125 和 1.114，离上限不远，单轮有超过 1.15 的。机器上同时有别的任务，八轮之间差得很大，这些数字说明不了八面骰到底慢多少。**发布前最好在机器空着的时候再量一次。**

## 7. 测试

| 范围 | 提交 | 结果 |
| --- | --- | --- |
| PlayMode 全量，1080p | `2deabf09c` | 655 个，651 通过，4 失败 |
| EditMode 全量 | `2deabf09c` | 9753 个，9751 通过，2 失败 |
| PlayMode 受影响的，720p | `b82f07224` | 33/33 |
| PlayMode `PLAY_V117_` 全部，1080p | `e6d504ba0` | 38/38 |
| PlayMode `PLAY_V117_N1_TheTrait…`，720p | `e6d504ba0` | 5/5 |
| 三个 .NET 宿主（规则、会话、显示） | `e6d504ba0` | 5658/5658, 881/881, 3033/3033 |

`2deabf09c` 之后只改了两个 PlayMode 测试文件：走查的录制时刻，和合并主线 `76abe9675` 带来的 `V117TraitPlayModeTests.cs`。产品代码没有变，所以两个全量没有在 `e6d504ba0` 上重跑。PlayMode 全量在 720p 没有跑过。

没过的 6 个：

- PlayMode：`PLAY_V115_D06_AFormalFirstTierWin…`、`PLAY_V15_SE14_NormalMenuContinues…(100)`、`PLAY_V15_SE15_OrdinaryReceiptBlocks…`、`PLAY_V26_ReleaseNavigationSmoke…`。前三个读 p1.1.6 的记录文件，`TEST_CHANGES.md` 的 N1 一节写明等发布时处理；第四个在 `S2_NOTES.md` 的已知名单里。
- EditMode：`VERIFY_RecoveryRoleReportBindsActualConfigWithoutReplayInitialization` 两个。`BuildIdentity.json` 不进 git，这个副本里用的是从主目录复制来的 p1.1.6 那一份，和现在的配置对不上。发布构建会重新生成它。

`PLAY_V114_SH07_SixThemes…` 在较早的一次全量（`18ddbe822`）里失败过一次，之后的一次全量和两次受影响范围都通过。差的是文字下面 3–39 个还在变的像素，像是机器忙时淡入没有结束，没有查实。

改过的旧期望在 `TEST_CHANGES.md` 的 A2 一节。

## 8. 截图

在 `evidence/v117/ui/a2/`，文件名末尾是分辨率。只有默认风格。

- `default-finishes-*`：各种面放在一起，近看和十颗骰子时的实际大小。
- 新局面板 `01`，没掷 `02`，对局两种混放 `03`，骰子页 `04`–`06`，五颗八面骰 `08`，遥控骰子 `09`，复制换种类之后 `11`，本局结束 `12`，商店和“我的骰子” `13`，选面 `15`–`17`，替换 `20`、`21`，战利品 `22-loot`，掷骰途中 `22-table-roll-420`，转到选中的面 `32`，破碎 `41`。
- `a2_compare.py` 是第 5 节的比对，`a2_sheets.py` 拼上面的合图。

## 9. 要协调者定的

1. 替换骰子那一步的文字没有写种类：“第 2 颗 · 蓝面多 → 蓝面多 · 三个 2”，只有上面的图看得出是六面换八面。要不要写上“八面骰”？
2. 八面骰画出来比六面骰宽约一成，热区相同。要不要缩到一样宽？
3. 玻璃八面骰上的蓝色数字靠浅色边才看得清，和六面玻璃骰的蓝点一样。要不要两种一起加强？

## 10. 没有做的

- 另外五套风格：代码接上了，掷骰、落定的用例六套都跑，但**没有看过画面**，也没有截图。等这一轮看过再铺。
- A2-4 只有默认风格的一张。
- 加权小三角与六面骰的一样小，没有放大。
