# S1 交接包：商店重排与改名

你是实施者。协调者是主会话里的 Claude，负责范围、验收与集成。请完整读完本文件再动手；事实以仓库文件为准，发现矛盾先停下列出，不要挑一边。

用户 2026-12-24 已确认方案 [DEV_PLAN.md](../DEV_PLAN.md) 的 D1–D8。本包做的是 §3（商店重排、改名）。用户原话：“现在商店页面的布局有点凌乱，商店服务、道具不要并在一起，玩家难以区分。骰子购买和骰子升级也不要并在一起。”

## 目标

做完之后：商店里卡牌、牌型升级、道具、商店服务、买骰子、改骰面各占一区，看一眼就能分清；五个容易混的名字改掉。商品种类、数量、价格、购买规则、会话命令一律不变。

## 先读

1. `AGENTS.md`、`docs/STATE.md` 最上面的 V1.1.7 一节。
2. [DEV_PLAN.md](../DEV_PLAN.md) §3、§5 的 D6、§7 的 A5。
3. 示意图：[早期](../img/shop-early-1080.png)、[摆满](../img/shop-full-1080.png)、[720p 摆满](../img/shop-full-720.png)。示意图的网页源码在 `artifacts/cache/v117/mock/shop_full.html`、`shop_early.html`（不进 Git，只供量尺寸）。
4. 现行商店规格 `docs/specs/v11/SHOP_LAYOUT.md`（共同规则 §2.3、颜色 §10、字数与悬停仍然有效）；`docs/specs/v116/W7B_NOTES.md`（重复卡提醒、合成演出、栏位判断）。
5. 代码：`UI/GameApp.Shop14.cs`（`ShopLayout14`、`S14`、`Section14`、`ShopGoods14`、`ShopDiceCounter14`、`ShopOwnedDice14`、`ShopBuild14`）、`UI/GameApp.ShopFacePick14.cs`、`UI/GameApp.Pickers114.cs`、`UI/GameApp.ShopLoot116.cs`、`UI/GameApp.Card11.cs`、`UI/GameApp.Art07Shop.cs`、`UI/Art07ShopEntrance.cs`、`UI/GameApp.Art07Guide.cs`（引导指向商店里的对象）。

## 布局（1920×1080 参考单位；720p 用同一套数字）

| 分区 | 矩形 x, y, w, h | 内容 |
| --- | --- | --- |
| 顶栏 | 16, 12, 1888, 72 | 不变 |
| 卡牌 | 16, 92, 1404, 423 | 不变。没开的货架格画虚线空位 |
| 牌型升级 | 16, 523, 404, 396 | 2 项升级，竖排横条：牌型的骰子小图、名字、`Lv.1 ×5 → ×6.5`、按钮“升级”。下面一整条“指定升级” |
| 道具 | 428, 523, 616, 396 | 2–5 件，3 列 × 2 行方格：图标、名字、两行说明、按钮“购买”。没开的格画虚线空位。标题旁写“用一次就没 · 道具栏 3/5” |
| 商店服务 | 1052, 523, 368, 396 | 2 项，上下两块深色铭牌：图标、名字、说明、一个小标签、按钮“购买”。标题旁写“买下就生效” |
| 我的卡牌 + 我的道具 | 16, 927, 1404, 145 | 不变 |
| 买骰子 | 1432, 92, 472, 254 | 2 颗新骰子并排：骰子图、“点数和 N”、全部的面、按钮“购买”。标题旁写“我有 n/8 颗” |
| 改骰面 | 1432, 354, 472, 296 | 2 项改造，竖排横条，按钮“改造”。“自选改造 · 剩 N”按钮放在本区标题行右侧 |
| 我的骰子 | 1432, 658, 472, 306 | 不变（两行四列） |
| 下一关 | 1432, 972, 472, 100 | 不变，仍是整页唯一的强调色按钮 |

尺寸是起点，可以为了放得下微调，但六区的位置关系不能变，改了的数字写进 S1_NOTES。

## 做法要求

1. **怎么分清**：靠形状和标题色两样，不只靠颜色。道具是方格、标题条偏紫；服务是深色铭牌、标题条偏棕金；骰子两区标题条偏绿；牌型升级与卡牌沿用现在的标题条。颜色只能由当前风格色板里的颜色调出来（SH-09 的源码扫描要继续通过），六套风格都要读得清。
2. **服务的小标签**写“本局永久”或“立即生效”。永久的是 O01、O02、O05、O06、O07、O08、O10；立即生效的是 O04、O09、O11。O03（加入骰子）现在归在新骰子里，请核对服务货架会不会出现它；会出现就按“立即生效”处理并写进报告。
3. **按钮的动词**：买东西写“购买”，牌型升级写“升级”，骰面改造写“改造”。买不了时照旧写原因（还差 N、道具栏已满、先领战利品……）。金币图标加数字的写法不变。
4. **货品的去向不变**：每件商品点开的详情、悬停、选面流程、选牌型流程、满 8 颗时的替换流程都照旧，只搬位置。选面时的遮罩要盖住新的分区，被选的骰子与面板仍在遮罩上面。
5. **不要按六个面写死**。下一步会加八面骰：骰子图与面的缩略图请按 `faces.Length` 循环，8 个面时排成 4×2。面里画点数的函数先沿用现在的，八面骰怎么画由后面的包做。
6. **对象名保持不变**：`Offer_*`、`Buy_*`、`OfferAvailability_*`、`Product_*`、`ShopItem_*`、`Controller_*`、`OwnedDie_*`、`LeaveShop`、`RefreshControllers`、`Study`、`ViewCycle`、`ViewGifts`、`Pause`、`Handbook`，测试、回放和演出按名字找它们。原来的 `ShopProducts` 拆成几个新根节点时，把查它的代码与测试一起改，新名字写进报告。
7. **调试工作区**可以摆出比正常更多的商品和骰子：放不下就翻页，沿用现有的翻页按钮，不允许重叠或截断。
8. **首领战利品页**（`DrawLootPage15`）与商店共用几个函数，外观不能被本包改坏。
9. 点击区不小于 60 单位（720p 下 40 像素），字放在底图画出的边框以内，完整句子放不下时不显示半句，都照 SHOP_LAYOUT §2.3。
10. **入场演出**（`Art07ShopEntrance`）按新分区重排，时长不变。
11. 新手引导里指向商店对象的步骤，改版后仍要指在对的东西上。引导的内容改写是下一包的事，本包只保证指向不断。

## 改名

| 编号 | 现名 | 新名 | 短文同时改 |
| --- | --- | --- | --- |
| O01 | 道具增加 | 扩充道具栏 | 道具栏多 1 格（最多 5 格） |
| O08 | 扩充栏位 | 扩充卡牌栏 | 卡牌栏位多 1 个（最多 7 个） |
| O06 | 增加道具 | 道具多摆一件 | 每家店多摆 1 件道具（最多 5 件） |
| O05 | 增加控制 | 卡牌多摆一张 | 每家店多摆 1 张卡牌（最多 6 张） |
| I06 | 增加提交 | 加赛一手 | 本关多提交 1 次 |

- 名字存在配置里，配置由生成器写，不手改 JSON。请新建 `tools/v117_config.py`（组装）和 `tools/v117_text.py`（本版的文字改动表），写法照 `tools/v116_config.py`：从 `v116_config.build()` 取底，套上文字表，支持 `--out`、`--diff-rules`、`--check`、`--activate`。底稿要核对 p1.1.6 发行配置的 SHA-256。
- **`configVersion` 与 `saveSchemaVersion` 本包不改**（仍是 p1.1.6 / 12），规则那一包会升。`v117_config.py` 留一个清楚的位置给后面的规则改动（另一个模块 `v117_rules.py`，由规则包建）。
- 其他句子里提到旧名的地方也要改：配置里别的说明、`CardText114.json`、界面写死的文字、手册、引导、战利品、测试期望。注意卡牌 C21 也叫“增加提交”，它不改名。GoldenScores 样例文件与历史证据里的旧名不动。
- 短文上限 28 个字，`details` 里与新短文重复的话删掉；数值不许变。
- 新字若不在现有字体里要报告，不要自己换字体。

## 可写路径

- `DicePrototype/Assets/Game/UI/**`，以及因此必须动的 `DicePrototype/Assets/Game/Runtime/**`（不含 `Runtime/Verification/**`，那里若按旧名字找商店对象，允许改对象名，逐处写进报告）。
- `DicePrototype/Assets/Game/Data/P0Config.json`、`DicePrototype/Assets/Resources/Data/CardText114.json`，只由 `python tools/v117_config.py --activate` 写出。
- `tools/v117_config.py`、`tools/v117_text.py`、`tests/test_v117_config.py`；`tests/**` 里钉着旧名字或“生成器是 v116_config”的检查。
- `DicePrototype/Assets/Game/Tests/**`。
- `docs/specs/v117/S1_NOTES.md`、`docs/specs/v117/TEST_CHANGES.md`（新建）；`evidence/v117/ui/s1/`（截图）。

## 不在范围内

- `Core/**`（规则与会话）。界面缺接口就报告，不要自己算规则。协调者正在同时写八面骰与骰组的规则细则，另一个工作树里可能有人改 `Core/**`。
- 八面骰的画法、骰组特性牌、新局面板、新手引导的内容、转盘、开发水印、道具在对局里的提示、其余文字修正（都是后面的包）。
- 规格正文与方案（发现问题写进报告）、美术贴图与生图、字体文件、模拟器。
- 不推送、不切分支、不改 `main`；不启动正式的游戏本体（它和用户的真实存档共用目录）。

## 验收

| 编号 | 条件 | 方法 |
| --- | --- | --- |
| S1-1 | 六区互不混放：每件商品只出现在自己的分区。覆盖开局商店、道具 5 件、服务 2 项、卡牌 6 张、骰子满 8 颗 | PlayMode，断言每个 `Offer_*` 落在哪个分区矩形里 |
| S1-2 | 任意两件商品、按钮、标题不重叠；文字不截断、不出底图边框；点击区不小于 60 单位 | PlayMode，1080p 与 720p，六套风格各一次“摆满”的店 |
| S1-3 | “下一关”仍是唯一的强调色按钮；颜色只用色板 | 现有 SH-09 等检查继续通过，新区块纳入检查 |
| S1-4 | 购买、升级、改造、自选改造、指定升级、删除骰子、满员替换、刷新、赠礼、首领战利品的流程照旧可用；重复卡提醒与合成演出照旧 | 现有 PlayMode 用例加必要的新用例 |
| S1-5 | 五个新名字处处一致，仓库里（历史证据与样例除外）没有把旧名用在这五样东西上 | 新增一项 Python 检查 |
| S1-6 | `python tools/v117_config.py --check` 一致；`--diff-rules` 没有任何非文字差异 | 命令输出写进报告 |
| S1-7 | 三个 .NET 宿主、`python -m unittest discover -s tests`、Unity EditMode 全量全过；与商店有关的 PlayMode 用例 1080p 与 720p 全过 | 运行记录 |
| S1-8 | 截图：默认风格 1080p 与 720p 的“开局商店”和“摆满的商店”，其余五套风格 1080p 各一张“摆满的商店”，选面流程一张 | `evidence/v117/ui/s1/`；你自己逐张看过，写下看到的问题 |

不删失败的测试、不放宽阈值。既有断言要改时，逐条写进 `TEST_CHANGES.md`（文件、旧值、新值、依据方案哪一条）。

## 环境

- Windows PowerShell 5.1（没有 `&&`）。Python：`E:\anaconda3\python.exe`，含中文的脚本写进文件再跑。git 不在 PATH：`C:\Users\f\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\git\cmd\git.exe`，提交信息写进无 BOM 的临时文件用 `-F`。Unity：`E:\unity\6000.6.7f1\Editor\Unity.exe`。
- 无头编译检查：`Unity.exe -batchmode -projectPath E:\agent_workspace\gpt\game2\DicePrototype -executeMethod DiceCraft.Editor.V072BatchTests.Discover -logFile <日志>`；EditMode 全量把方法换成 `V072BatchTests.RunEditMode`。
- PlayMode 只能开窗口跑：`powershell -File tools/unity_windowed_tests.ps1 -GameView 1920x1080 -Filter "<名字片段,逗号分隔>" -Log <日志>`，720p 用 `-GameView 1280x720`。不跑全量 PlayMode，协调者最后跑。
- 每次 Unity 运行前后执行 `git checkout -- DicePrototype/Assets/Game/Fonts/DiceChineseFallback.asset`；规则宿主会改写 `evidence/v05/rules/nunit-managed-report.json`，提交前同样还原。
- **这台机器上还有另一个项目 game3 的 Unity、Codex、Blender 进程，不是你的，一律不要停。**只停你自己启动的进程，按进程号停。`unity.exe serve` 是 Unity Hub 的，也不要动。
- 三个 .NET 宿主：`Core/Rules/Validation~/RulesNUnitValidation.csproj`、`Core/Session/Validation~/SessionValidation.csproj`、`Runtime/Presentation/Validation~/PresentationValidation.csproj`，`dotnet run --project <csproj> -c Release -- <输出.json>`。
- 测试里有几处用反射按固定参数个数调用私有方法（`DrawControllerFullBody07`、`Icon`、`QueueNotice07`），不要给它们加可选参数。`[TestCase]` 不用数组参数。
- 工作区里有大量与你无关的未跟踪文件，提交只加自己的路径。做完一块就提交，每块都能编译。提交信息最后一行按你自己的模型署名 `Co-Authored-By`。用量不够时停在干净的提交上，把做完的和没做的写进 S1_NOTES。

## 最后的报告（中文，尽量短）

1. 提交清单，每块一句话。
2. 验收表逐条的实际结果：命令、通过数；没跑的写“未运行”和原因。
3. 改了哪些既有断言（条数与类别，详表在 TEST_CHANGES）。
4. 与本文件不同的做法、需要协调者裁定的地方。
5. 截图里你看到但没有解决的问题。
6. 给后面几包（引导、文字修正、八面骰画法、骰组特性牌）的提醒。
