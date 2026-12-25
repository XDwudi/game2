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
