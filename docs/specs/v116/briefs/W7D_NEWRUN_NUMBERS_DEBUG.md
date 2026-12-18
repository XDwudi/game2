# W7d 交接包：新局面板、大数写法、调试工作区

你是实施者。协调者是主会话里的 Claude。请完整读完本文件再动手；事实以仓库文件为准，发现矛盾先停下列出。

## W7 的位置

方案 §9.4 的界面工作分四包，一次只有一个包在用 Unity 工程：W7a（无尽，已验收）→ W7c（卡面与说明，已验收）→ W7b（商店与战利品）→ **W7d（本包，最后一包）**。全部做完是 CP1（用户看默认风格）。本包的界面文字与大数写法是暂定稿，CP1 由用户看样例后定。

## 目标

会话已经支持六个起始骰组、按骰组的正式记录与解锁（M2），无尽目标逐组 ×4 涨得很快（W6），但新局面板只能开标准骰组，记录与“最高通关”读的是标准骰组；十几位的数照旧逐位写出，新局面板 720p 下五档的“终关目标”已经画出了框；调试工作区不能设星级、不能选骰组，附魔编辑只改第一个。本包做完后，玩家在新局面板上看得到每个骰组的六面骰子、补强说明与各自的难度阶梯和记录，并能选骰组开局；所有画面的大数按同一种写法（Q12），不溢出、不截断；调试工作区能摆出钻石卡、多附魔卡和任一骰组的对局。

## 先读

1. `AGENTS.md`、`docs/STATE.md` 最上面的 V1.1.6 一节。
2. [DEV_PLAN.md](../DEV_PLAN.md) §2.3 的 Q8、Q9、Q12，§5（起始骰组、记录与解锁），§9.4（新局面板、大数、调试工作区三行；“界面不自己算规则”“测试要断言看得见”），§10 的 S02、S04、S05、E08。
3. [RULES_DELTA.md](../RULES_DELTA.md) §9（起始骰组，9.3 记录与解锁）。
4. [M2_NOTES.md](../M2_NOTES.md) §6（**写给本包的清单**：新局面板要读的记录接口、新局命令带 `startingSetId`、读标准骰组的几处、按配置写死的几处、练习必须用标准骰组）。
5. [W7C_NOTES.md](../W7C_NOTES.md) §4 的 C-03、§7 与 §8（计分明细的倍数只到两位小数；给 W7d 的提醒：调试的附魔编辑只改第一个），[W7A_NOTES.md](../W7A_NOTES.md) §6（无尽数字长，大数写法要覆盖无尽关卡卡片、商店下一关、顶栏、止步画面；调试面板资源页的行位）、W7b 的 W7B_NOTES（它交回之后）。
6. 现有界面：`UI/GameApp.Art07NewRun.cs`、`UI/GameApp.Difficulty115.cs`（第 94 行一带“终关目标”）、`UI/GameApp.Records111.cs`、`UI/GameApp.Art07Guide.cs`、`UI/GameApp.V05.cs`、`UI/GameApp.Debug.cs`、`Runtime/GameApp.cs`（新局命令）、`Runtime/PlayerNumberFormat.cs`（**数字写成玩家文字的唯一入口**）、`Runtime/Presentation/CardFaceView116.cs`（`Decimal3`）。

## 界面规格（协调者定，文字与写法暂定，CP1 看样例）

**新局面板**

- 先选骰组，再选难度。六个骰组各一格：名字（配置 `displayName`）、补强或代价的一句话（`shortText`）、它的每一颗骰子用现有的立体骰子展示六个面（点数与红蓝；黄金、玻璃等照现有骰子画法），开局卡（阶梯的顺水推舟、人海的板凳深度）用小卡面或卡名标出。
- 每个骰组有自己的五档阶梯：已解锁到第几档、各档的最高通关（`FormalRecordStore` 的 `IsStartingSetUnlocked`、`HighestUnlockedTier`、`IsDifficultyUnlocked(set, tier)`、`HighestDifficultyClearedIn`）、各档的无尽最远。未解锁的骰组（标准骰组通关一档之前，Q9）与档位可以看、不能选，写明怎么解锁。
- 记住上次选的骰组与难度（玩家偏好）；新局命令带 `startingSetId`。练习固定用标准骰组，不受记住的骰组影响。
- 菜单的“最高通关”、难度解锁提示、`NoteFormalRecord111` 的比较按本局骰组读（M2_NOTES §6 第二条）。
- 按配置写死的显示改读会话与本局骰组（M2_NOTES §6 第三条：骰子数、每手可掷次数、栏位“开局 5 个，最多 7 个”）。

**大数写法（Q12：万、亿、万亿、亿亿，再大用 ×10ⁿ）**——只改 `PlayerNumberFormat` 这一个入口，各画面不自己拼单位。

- 整数部分小于 1 亿：照现在写（千位分隔，`86,000,000`）。
- 1 亿起按单位写：亿（10⁸）、万亿（10¹²）、亿亿（10¹⁶）；数字取最多 4 位有效数字、去掉末尾的 0（`7.4 亿`、`19 亿`、`4,100 亿`、`3.6 万亿`）。精确时不加记号；四舍五入过的前面加“约”（`约 41 亿`），与现有“约 …×10ⁿ”一致。
- 10²⁰ 起照现有的“约 m×10ⁿ”。
- 门槛（从 1 亿开始用单位）做成一个常量。CP1 要给用户看两种门槛的样例对照：从 1 亿起（默认）和从 100 万起用“万”（`180 万`、`8,600 万`）。样例表写进 W7D_NOTES，并截一张样例图。
- 倍数：恰好是千分位、不是百分位时写三位小数（`×1.375`，与 W7c 的 `Decimal3` 同一规则），其余照现在两位与“≈”。计分明细与得分条也照此写（W7c 的 C-03）。
- 现有“精确明细”里逐位写出的地方（`PlayerNumberFormat.Unlimited`）：放得下就照写精确值，放不下就用上面的写法；逐处列在 W7D_NOTES。
- 范围：目标、得分、差多少分、计分明细、高分牌与记录、商店的下一关、选关页、顶栏、结算、结束与止步画面、新局面板的“终关目标”（720p 现在出框，`PLAY_V24_SC16_SE04_*` 失败）。各处写法一致（E08）。

**调试工作区**：可以给卡牌设星级（一星 / 钻石；唯一卡也可以）；附魔编辑改整个附魔列表（主线一张卡最多 1 个、钻石合成继承的最多 3 个、无尽里最多 5 个，以会话的校验为准）；可以选骰组开新的调试对局。会话不接受的组合照会话给的原因写出，界面不自己判断。

## 范围（可写路径）

- `DicePrototype/Assets/Game/UI/**`、`DicePrototype/Assets/Game/Runtime/**`（不含 `Runtime/Verification/**`）。
- `DicePrototype/Assets/Game/Tests/PlayMode/**`、`DicePrototype/Assets/Game/Tests/EditMode/Presentation/**`。
- `docs/specs/v116/W7D_NOTES.md`；`docs/specs/v116/TEST_CHANGES.md` §4 新增 W7d 一节。
- `evidence/v116/ui/w7d/`（截图）。

## 不在范围内

- `Core/**`、配置、生成器、卡面目录、规格文档、字体文件与字表（新字由 W8 重生成字表；骰组名里的新字现在由动态字补上）。
- W7a、W7c、W7b 已做的画面（要改先报告；大数写法经 `PlayerNumberFormat` 自然生效的除外）。
- 美术与生图（W8）、`Runtime/Verification/**`（W9）、模拟器。

## 改动既有断言的规矩

大数写法是用户定的规则（Q12），会让一批既有用例里钉着逐位数字的断言变化。这类改动允许，但每一条都要写进 TEST_CHANGES §4：文件与用例、旧、新、依据 Q12。只改数字写法，断言的其余内容（位置、看得见、对比度）不变。与大数写法无关的既有断言不改；要改先问协调者。

## 验收

| 编号 | 条件 | 方法 |
| --- | --- | --- |
| W7D-1 | S02：新局面板选骰组与难度；未解锁的看得到、不能选，写明怎么解锁；六面骰子、补强说明、阶梯与记录都与配置和正式记录一致；六套风格、1080p 与 720p 都看得见 | PlayMode |
| W7D-2 | S04：练习固定标准骰组（记住了别的骰组时也是）；新局命令带 `startingSetId`，开出来的对局是所选骰组 | PlayMode |
| W7D-3 | S05 的界面一侧：标准骰组通关一档后其余骰组开放；每个骰组各自的阶梯与“最高通关”；菜单与解锁提示按本局骰组 | EditMode + PlayMode |
| W7D-4 | E08：十几位以上的数在所有画面写法一致、不溢出、不截断（含无尽第 30 组以后的目标与得分）；`PLAY_V24_SC16_SE04_*` 720p 通过；三位小数的倍数各处一致 | EditMode（`PlayerNumberFormat` 的边界：9 位、13 位、17 位、21 位，精确与四舍五入，负数，倍数）+ PlayMode（六套风格 × 两档窗口） |
| W7D-5 | 调试工作区：设星级、改附魔列表、选骰组开局；会话拒绝时写原因 | PlayMode |
| W7D-6 | 回归：三个验证宿主全过；Unity EditMode 全量只有已知的 2 项失败；PlayMode：本包新用例与受影响的既有用例（新局面板、菜单、记录、调试面板，以及大数写法影响到的全部用例）1080p 与 720p 都过（已知与本包无关的失败要写明原因） | 运行记录 |
| W7D-7 | 给 CP1 的截图（默认风格，1080p 与 720p 各一张）：新局面板（骰组 + 难度阶梯）、锁着的骰组、大数样例图（两种门槛对照）、无尽第 30 组以后的选关页与止步画面、调试工作区的星级与附魔列表 | `evidence/v116/ui/w7d/` |

## 环境与限制

- 同 `docs/specs/v116/briefs/M1A_RULES_CORE.md` 的“环境”一节。另外：
  - PlayMode 只能窗口运行：`powershell -File tools/unity_windowed_tests.ps1 -GameView 1920x1080 -Filter "<名字片段,逗号分隔>" -Log <日志>`，720p 用 `-GameView 1280x720`。
  - 无头编译检查：`E:\unity\6000.6.7f1\Editor\Unity.exe -batchmode -projectPath DicePrototype -executeMethod DiceCraft.Editor.V072BatchTests.Discover -logFile <日志>`；EditMode 全量：`-executeMethod DiceCraft.Editor.V072BatchTests.RunEditMode`。
  - 每次 Unity 运行前后 `git checkout -- DicePrototype/Assets/Game/Fonts/DiceChineseFallback.asset`。
  - 截图前确认没有在淡入淡出的弹窗、提示条或演出层，并断言这一点。
  - 不跑 PlayMode 全量（协调者最后自己跑）。同一时间只有你在用这个 Unity 工程。
- 验证宿主：`DicePrototype/Assets/Game/Core/Rules/Validation~/RulesNUnitValidation.csproj`、`Core/Session/Validation~/SessionValidation.csproj`、`Runtime/Presentation/Validation~/PresentationValidation.csproj`，用 `dotnet run --project <csproj> -c Release -- <输出.json>`。表现宿主里钉着逐位数字的用例同样按“改动既有断言的规矩”处理。
- 术语检查 `python tools/v11_glossary_check.py --report-only` 不能增加条目；它的豁免表按行号匹配，改 `GameApp.V05.cs`、`GameApp.Play11.cs` 的行数前先看 W7A_NOTES §6。
- 做完一块就提交（只加自己的路径），不推送、不切分支。估计用量不够时停在干净的提交上，把做完的与没做的写进 W7D_NOTES。

## 最后的报告（中文）

1. 提交清单与每一块做了什么。
2. 验收表逐条的实际结果（命令、通过数；没跑的写“未运行”及原因）。
3. 改动的既有断言（按“依据 Q12”与其他分开数；详表在 TEST_CHANGES §4）。
4. 你取了读法、需要协调者裁定的地方。
5. 大数写法的样例表（两种门槛）。
6. 给 W8、W9 的提醒。
