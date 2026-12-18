# W7c 交接包：卡面与说明（钻石、唯一、多附魔）

你是实施者。协调者是主会话里的 Claude。请完整读完本文件再动手；事实以仓库文件为准，发现矛盾先停下列出。

## W7 的位置

方案 §9.4 的界面工作分四包，一次只有一个包在用 Unity 工程。顺序是 W7a（无尽，已交）→ **W7c（本包）** → W7b（商店与战利品）→ W7d（新局面板、大数写法、调试工作区）。先做卡面，是因为商店、战利品画面都要画钻石卡，卡面定了，W7b 的“看得见”断言就不用返工。全部做完是 CP1（用户看默认风格）。本包的界面文字是暂定稿，CP1 由用户定。

## 目标

规则与会话已经有星级、钻石读数、唯一卡和每张卡多个附魔（无尽里最多 5 个），卡面目录也有了 153 张钻石文字（W2T）。但界面仍把每张卡当一星画：卡面文字被配置的一星字段覆盖，附魔只读第一个（`enchantmentId`），没有钻石的卡框与星标，也没有“唯一”标签。本包做完后，玩家在每个画卡的地方都能一眼分清一星、钻石、唯一，看到一张卡的全部附魔；悬停与详情里能看到钻石效果；手册有一页讲星级、合成、唯一、骰组与无尽。1920×1080 与 1280×720 都看得见。

## 先读

1. `AGENTS.md`、`docs/STATE.md` 最上面的 V1.1.6 一节。
2. [DEV_PLAN.md](../DEV_PLAN.md) §4（钻石卡与唯一标签）、§9.4（界面要点：“界面不自己算规则”“测试要断言看得见”）、§10 的 U01、U03。
3. [RULES_DELTA.md](../RULES_DELTA.md) §2（星级与读数，2.3 成长读数）、§7（逐卡钻石效果）、§11（多附魔）。
4. [W2T_NOTES.md](../W2T_NOTES.md) 全文，尤其 §7 留给 W7c 的事；[DIAMOND_TEXT.md](../DIAMOND_TEXT.md)（钻石文字表）。
5. [M1A_NOTES.md](../M1A_NOTES.md) §5（界面只认第一个附魔、骰面概率）、[M1B_NOTES.md](../M1B_NOTES.md) §2（`MergeCopies`、`TryGrowthReading`）。
6. [W7A_NOTES.md](../W7A_NOTES.md) §3、§6（W7a 的做法与给后续包的提醒：用 `StageLabel116` 等辅助、术语豁免表按行号匹配、新字不在字表里）。
7. 现有界面：`UI/GameApp.Card11.cs`（卡面）、`UI/GameApp.Cards114.cs`（卡面目录、详情、徽标）、`UI/GameApp.V05.cs`（悬停说明）、`UI/GameApp.Modals.cs`、`UI/GameApp.Display111.cs`、`UI/GameApp.Controllers.cs`、`UI/GameApp.Art071Enchants.cs`；手册在 `UI/GameApp.V10.cs`。PlayMode 的可见性测试写法参考 `Tests/PlayMode/` 里 V114 卡面的用例与 W7a 的 `V116EndlessPlayModeTests`。

## 界面规格（协调者定，文字暂定）

**会话给什么，界面就画什么**：星级读 `ControllerInstance.star`；附魔读 `Enchantments()`（按获得顺序）；唯一读 `ControllerRules.IsUniqueController`；钻石读数（成长卡、昙花一现）问规则（`ControllerRules.TryGrowthReading` 或卡牌状态文字的现有入口，按星级）；持有的同名一星张数问 `ControllerRules.MergeCopies`。界面不自己数、不自己算倍数。缺接口时报告协调者，不要在界面里自己算。

**卡面**（手牌区的卡牌列、选关页与对局里的卡牌栏、商店货架、战利品、详情、调试工作区，凡是画卡面的地方）

- **钻石卡**：在现有卡框上加一层钻石卡框，卡名旁或角上有星标（两颗星，或一个钻石形标记）。这层是固定几何（描边、角饰），用代码画，颜色取主题调色板，不新做贴图，不改 153 张插画。六套风格都要画得出来、不遮挡；只有默认风格在 CP1 定样，另外五套的最终观感在 W8。
- **一星卡**：保持现在的样子（不画“一星”标记，避免满屏星标）。
- **“唯一”标签**：唯一卡（一星和钻石都有）在卡面上有一个小标签“唯一”，位置固定，不压卡名、大字、小字与插画主体。
- **卡面文字**：钻石卡的大字、小字读目录的 `diamond`（W2T）；现在 `CardText114()` 会用配置字段覆盖目录的一星大字、小字，配置里没有钻石字段，所以钻石要直接读目录。三位小数（例如 ×1.375）照原样显示。动态读数（成长卡的当前值）照现有做法覆盖大字，但用钻石读数。
- **多附魔徽记**：一张卡最多 5 个附魔，徽记按获得顺序排，5 个时也全部看得见、不互相遮挡、不压卡面文字。主线里钻石卡最多 3 个（合成继承），一星卡最多 1 个。
- 全部读 `enchantmentId` 的地方改读 `Enchantments()`；逐处列在 W7C_NOTES（改了的、查过不用改的及原因），做法同 W7A_NOTES §3。

**悬停与详情**

- 一星的非唯一卡：在一星说明之后加一段“钻石效果预览”（目录 `diamond.effect`），写明“三张同名自动合成”。
- 一星的唯一卡：写“唯一 · 不能重复持有，不能合成；可由首领奖励‘钻石升级’升为钻石”，并显示钻石效果预览。
- 钻石卡：标明“钻石”，说明与细则读 `diamond` 的各字段。
- 持有的卡：同名一星非唯一卡持有 2 张时，这两张的悬停与详情都写“再有 1 张自动合成钻石”。
- 详情列出这张卡的全部附魔（名字与效果），不只第一个。
- 成长卡的读数在卡面、悬停、详情、计分明细四处一致（U03）。

**手册**：加一页“星级与合成”，四段：星级与自动合成（三张同名一星合成钻石、钻石不再合成）、唯一卡（整手乘法卡、只能由钻石升级升星）、起始骰组（六组各一句，读配置的骰组名与说明）、无尽模式（与 W7a 通关画面的三行一致）。

## 范围（可写路径）

- `DicePrototype/Assets/Game/UI/**`、`DicePrototype/Assets/Game/Runtime/**`（不含 `Runtime/Verification/**`）。
- `DicePrototype/Assets/Game/Tests/PlayMode/**`、`DicePrototype/Assets/Game/Tests/EditMode/Presentation/**`。
- `docs/specs/v116/W7C_NOTES.md`；`docs/specs/v116/TEST_CHANGES.md` §4 新增 W7c 一节（只写你改的既有断言）。
- `evidence/v116/ui/w7c/`（截图）。

## 不在范围内

- `Core/**`、配置、生成器、卡面目录 `CardText114.json`（钻石文字放不下或读起来有问题，写进 W7C_NOTES 报告协调者）、规格文档、字体文件与字表。
- W7b：货架与奖励的重复卡提醒、“购买即合成”预览、合成演出、钻石升级的选卡界面、商店自己数栏位的问题、M1B_NOTES §13 列的一星写死的显示（卖出金额、成长基金回执、临时骰道具、回心转意的次数、替罪羊剩余次数）。
- W7d：新局面板、大数写法（Q12）、调试工作区设星级。
- 美术贴图与生图（W8）、`Runtime/Verification/**`（W9）、模拟器。

## 验收

| 编号 | 条件 | 方法 |
| --- | --- | --- |
| W7C-1 | 钻石卡在每个画卡面的地方都有钻石卡框与星标，一星卡没有；唯一卡有“唯一”标签；钻石卡的大字、小字是目录 `diamond` 的；1080p 与 720p 都看得见（在框里、不被遮住、不压卡面文字），钻石卡框与一星卡框之间有可测的像素差别 | PlayMode（默认风格两档窗口；钻石卡框与唯一标签另在六套风格各跑一次 1080p） |
| W7C-2 | 多附魔：1、3、5 个附魔的卡，徽记全部看得见、顺序与 `Enchantments()` 一致；全部读 `enchantmentId` 的地方逐处处理并列清单 | PlayMode + EditMode；W7C_NOTES 清单 |
| W7C-3 | 悬停与详情：一星非唯一、一星唯一、钻石、持有两张同名一星，四种情形的文字与上面的规格一致；详情列出全部附魔 | PlayMode + EditMode |
| W7C-4 | U03：35 张成长卡的钻石版，卡面、悬停、详情、计分明细四处读数一致，且等于规则的钻石读数 | EditMode 逐张；PlayMode 抽 3 张 |
| W7C-5 | 手册新页：四段都在，两档窗口看得见，能翻到 | PlayMode |
| W7C-6 | 回归：三个验证宿主全过；Unity EditMode 全量只有已知的 2 项失败（`PlayerVerificationBindingTests`）；PlayMode：本包新用例与受影响的既有用例（卡面、悬停、详情、手册、商店货架与战利品里画卡面的用例）在 1080p 与 720p 都过 | 运行记录 |
| W7C-7 | 给 CP1 的截图（默认风格，1080p 与 720p 各一张）：钻石成长卡、钻石唯一卡、5 个附魔的卡、一星卡悬停里的钻石效果预览、带 3 个附魔的钻石卡详情、手册新页；另加一张六套风格钻石卡的并排总览（1080p） | `evidence/v116/ui/w7c/` |

## 环境与限制

- 同 `docs/specs/v116/briefs/M1A_RULES_CORE.md` 的“环境”一节。另外：
  - PlayMode 只能窗口运行：`powershell -File tools/unity_windowed_tests.ps1 -GameView 1920x1080 -Filter "<名字片段,逗号分隔>" -Log <日志>`，720p 用 `-GameView 1280x720`。
  - 无头编译检查：`E:\unity\6000.6.7f1\Editor\Unity.exe -batchmode -projectPath DicePrototype -executeMethod DiceCraft.Editor.V072BatchTests.Discover -logFile <日志>`；EditMode 全量：`-executeMethod DiceCraft.Editor.V072BatchTests.RunEditMode`。
  - 每次 Unity 运行前后 `git checkout -- DicePrototype/Assets/Game/Fonts/DiceChineseFallback.asset`。
  - 不跑 PlayMode 全量（协调者最后自己跑）。
  - 没有模拟队列在跑；同一时间只有你在用这个 Unity 工程。
- 验证宿主：`DicePrototype/Assets/Game/Core/Rules/Validation~/RulesNUnitValidation.csproj`、`Core/Session/Validation~/SessionValidation.csproj`、`Runtime/Presentation/Validation~/PresentationValidation.csproj`，用 `dotnet run --project <csproj> -c Release -- <输出.json>`。
- 术语检查 `python tools/v11_glossary_check.py --report-only` 不能增加条目；它的豁免表按行号匹配，改 `GameApp.Play11.cs` 等文件的行数前先看 W7A_NOTES §6。
- 做完一块就提交（只加自己的路径），不推送、不切分支。估计用量不够时停在干净的提交上，把做完的与没做的写进 W7C_NOTES。

## 最后的报告（中文）

1. 提交清单与每一块做了什么。
2. 验收表逐条的实际结果（命令、通过数；没跑的写“未运行”及原因）。
3. 改动的既有断言（详表在 TEST_CHANGES §4）。
4. 你取了读法、需要协调者裁定的地方。
5. 读 `enchantmentId` 的位置清单的摘要；钻石文字在卡面上放不下或读起来有问题的卡。
6. 给 W7b、W7d 的提醒。
