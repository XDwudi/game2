# W7b 交接包：商店与战利品（重复卡提醒、合成、钻石升级）

你是实施者。协调者是主会话里的 Claude。请完整读完本文件再动手；事实以仓库文件为准，发现矛盾先停下列出。

## W7 的位置

方案 §9.4 的界面工作分四包，一次只有一个包在用 Unity 工程：W7a（无尽，已验收）→ W7c（卡面与说明，已交）→ **W7b（本包）** → W7d（新局面板、大数写法、调试工作区）。全部做完是 CP1（用户看默认风格）。本包的界面文字是暂定稿，CP1 由用户定。

## 目标

规则与会话已经会自动合成（三张同名一星非唯一卡）、给出“钻石升级”战利品，并为每张货架卡与奖励卡算好重复卡提醒的数据；W7c 已经把钻石、唯一、多附魔画在卡面上。但商店和战利品还按 V1.1.5 的样子画：界面自己数栏位，会把能合成的第三张标成买不了；没有重复卡提醒；合成没有演出；钻石升级的选卡是占位画法；几处显示还按一星写死。本包做完后，玩家在商店和战利品里能看清“已有几张、买下会不会合成、合成后是什么”，买第三张时看到三张合成一张钻石卡，领钻石升级时能并排比较升级前后。1920×1080 与 1280×720 都看得见。

## 先读

1. `AGENTS.md`、`docs/STATE.md` 最上面的 V1.1.6 一节。
2. [DEV_PLAN.md](../DEV_PLAN.md) §4.1（自动合成）、§4.4（钻石升级）、§4.5（重复卡提醒，两档边框与角标的表）、§4.6、§9.4（商店、战利品两行；“界面不自己算规则”“测试要断言看得见”）、§10 的 R04、R05、U01、U02、U04、U05。
3. [RULES_DELTA.md](../RULES_DELTA.md) §3（合成）、§4（钻石升级）、§8（重复卡提醒要的数据）、§2.6（卖价）。
4. [M1B_NOTES.md](../M1B_NOTES.md) §2（合成的回执效果 `ControllersMerged`、`MergeEnchantmentKept`、`MergeEnchantmentCashed`、`MergeStateTaken`；`DuplicateCardViews`、`DuplicateCardViewOf`、`mergePreview`）、§4 的 M-04、M-05、§6 与 §13 留给界面的清单；[M1A_NOTES.md](../M1A_NOTES.md) §5（钻石升级的占位画法）。
5. [W7C_NOTES.md](../W7C_NOTES.md)（尤其给 W7b 的提醒：角标避开卡面上的“唯一”标签、星标与金线，角标放在稀有度框里面，一星卡悬停已经多了两行预览）与 W7c 的显示入口 `Runtime/Presentation/CardFaceView116.cs`、`UI/GameApp.Card116.cs`；[W7A_NOTES.md](../W7A_NOTES.md) §6、§8.1。
6. 现有界面：`UI/GameApp.Shop14.cs`（商店布局、`ShopAvailability14`、货架标题旁“先卖出一张再买”）、`UI/GameApp.Shop.cs`、`UI/GameApp.Art07Shop.cs`、`UI/GameApp.V05.cs`（`ControllerPurchaseText` 一带，“买下后：卡牌栏位 x → y · 共 n 张”）、`UI/GameApp.Loot15.cs`（战利品与钻石升级的占位）、`UI/GameApp.SettlementReceipt15.cs`、`UI/GameApp.Interact111.cs`、`UI/GameApp.Art07Effects.cs`（回执的演出）。

## 界面规格（协调者定，文字暂定）

**会话给什么，界面就画什么**：已有几张一星、有没有钻石、买下是否合成、合成预览都读 `DuplicateCardViews()` / `DuplicateCardViewOf()`；能不能买只问 `PurchaseError`（会合成的那张在栏位或卡牌数已满时也能买，规则细则 3-f）；卖出到账读 `GetControllerSalePrice` 加 `GetControllerSaleBonus`；合成的结果读回执效果。界面不自己数、不自己算。缺接口时报告协调者。

**重复卡提醒**（货架上的卡牌；首领奖励里“稀有卡牌”“附魔卡牌”的三选一）

| 持有的同名卡 | 这张卡的表现 |
| --- | --- |
| 没有 | 无 |
| 1 张一星 | 静态描边；角标“已有 1 张” |
| 2 张一星 | 流光边框，比上一档明显；角标“购买即合成钻石”（奖励里是“选择即合成钻石”） |
| 只有同名钻石卡 | 角标“已有钻石”，不加边框特效 |

- 同时持有钻石与一星时按一星张数显示。唯一卡持有时会话不会再给出，不涉及。
- 边框是固定几何，用代码画，颜色取主题调色板；每一档都有文字角标，不只靠颜色。流光在演出速度各档下都看得见，不挡点击、不影响操作时序。
- 买下或卖出之后，同一家店里其他同名卡的边框与角标立刻更新。
- 角标放在稀有度框里面，避开 W7c 的“唯一”标签、钻石星标与金线。

**“购买即合成”的预览**：`wouldMerge` 的卡，悬停与详情里写合成后的钻石效果（目录 `diamond`）、留下的附魔、折现的金币、取用的成长值（与钻石读数）、卡牌数的变化（“买下后：共 n → n − 1 张，空出 1 个栏位”）。不弹确认框，没有手动合成按钮。

**栏位与“买得了吗”**：`ShopAvailability14`、货架标题旁的“先卖出一张再买”、`ControllerPurchaseText` 的“买下后”与“已有 n 张同名卡牌；买下后共 n+1 张，每张各自生效”都改成按会话说：会合成的那张写合成后的张数，不再说“已满”。

**合成的演出**：买下第三张（或选中奖励里的第三张）后，三张飞到留下的那张的位置变成钻石卡，另两张消失；回执写明“三张 ×× 合成钻石 ××”与留下、折现的附魔。演出在各档速度（含“立即”）下结果相同，能跳过；跳过后画面与看完相同。

**钻石升级（L7）的选卡**：候选是持有的全部一星卡（唯一卡也可以），每张并排显示升级前（一星）与升级后（钻石）的效果（目录的一星与 `diamond`），候选多时分页或滚动，不能互相遮挡（M1A 的占位在候选多于 5 张时会遮挡）。没有一星卡时只能折现，写明原因。选中后走同样的“变成钻石”的演出（一张卡，不飞）。

**一星写死的显示**（M1B_NOTES §13，逐条处理并列在 W7B_NOTES）：卖出金额加上钻石回收大王的 3 金币；成长基金回执的“卖价 +3”（钻石是 +12）；临时骰子道具的可用判断（钻石雇佣兵）；回心转意的“每手 1 次”“本手的免费次数已用”（钻石每手 2 次，读 `UnlockView.freeUnlocksLeft`）；关卡预览里钻石替罪羊“还剩几次”（`StageEntryView.scapegoatUsesLeft`）；`RecycleBonus`、`ScapegoatKept` 两种效果的回执文字。

**另外**：720p 商店里“遥控骰子”只有标题、没有说明文字（W7a 截图里看到的既有排版问题，1080p 正常），一并修好。

## 范围（可写路径）

- `DicePrototype/Assets/Game/UI/**`、`DicePrototype/Assets/Game/Runtime/**`（不含 `Runtime/Verification/**`）。
- `DicePrototype/Assets/Game/Tests/PlayMode/**`、`DicePrototype/Assets/Game/Tests/EditMode/Presentation/**`。
- `docs/specs/v116/W7B_NOTES.md`；`docs/specs/v116/TEST_CHANGES.md` §4 新增 W7b 一节（只写你改的既有断言）。
- `evidence/v116/ui/w7b/`（截图）。

## 不在范围内

- `Core/**`、配置、生成器、卡面目录、规格文档、字体文件与字表。
- W7c 已做的卡面画法（要改先报告）；W7d：新局面板、大数写法（Q12）、调试工作区设星级与附魔列表。
- 美术贴图与生图（W8；钻石升级的战利品插画也是 W8，`PLAY_V17`、`PLAY_V23` 因为 L7 还没有插画而失败，留给 W8，不要改它们的期望）、`Runtime/Verification/**`（W9）、模拟器。

## 验收

| 编号 | 条件 | 方法 |
| --- | --- | --- |
| W7B-1 | U04：货架卡与奖励卡在“没有”“已有 1 张”“已有 2 张”“只有钻石”四种情况下的边框与角标各不相同且正确；两档边框之间有可测的像素差别；买下或卖出后同店其他同名卡立刻更新；1080p 与 720p 看得见，六套风格各跑一次 1080p | PlayMode |
| W7B-2 | U05：界面显示的四个字段与会话的 `DuplicateCardView` 一致（四种持有情况 × 货架与奖励；买卖之后） | EditMode + PlayMode |
| W7B-3 | R04 的界面一侧：栏位已满、卡牌 10 张已满时，会合成的那张显示可买并能买下，买下后状态正确；不会合成的照旧不能买并写原因；三处文字不再自己数 | PlayMode |
| W7B-4 | U02：“购买即合成”的预览（效果、附魔、折现、成长值、张数）与合成后的实际结果一致；合成演出在各档速度下结果相同，跳过与看完相同 | PlayMode |
| W7B-5 | R05 的界面一侧：钻石升级的选卡含唯一卡；升级前后并排；候选 8 张以上不遮挡；没有一星卡时只能折现并写原因 | PlayMode |
| W7B-6 | 一星写死的显示逐条改对，每条至少一个用例 | EditMode 或 PlayMode；W7B_NOTES 清单 |
| W7B-7 | 回归：三个验证宿主全过；Unity EditMode 全量只有已知的 2 项失败；PlayMode：本包新用例与受影响的既有用例（商店、战利品、回执、结算、悬停）1080p 与 720p 都过（已知与本包无关的失败要写明原因） | 运行记录 |
| W7B-8 | 给 CP1 的截图（默认风格，1080p 与 720p 各一张）：四种重复卡提醒并排的货架、“购买即合成”的悬停、合成演出中间一帧与结束、钻石升级的选卡、修好的 720p 商店 | `evidence/v116/ui/w7b/` |

## 环境与限制

- 同 `docs/specs/v116/briefs/M1A_RULES_CORE.md` 的“环境”一节。另外：
  - PlayMode 只能窗口运行：`powershell -File tools/unity_windowed_tests.ps1 -GameView 1920x1080 -Filter "<名字片段,逗号分隔>" -Log <日志>`，720p 用 `-GameView 1280x720`。
  - 无头编译检查：`E:\unity\6000.6.7f1\Editor\Unity.exe -batchmode -projectPath DicePrototype -executeMethod DiceCraft.Editor.V072BatchTests.Discover -logFile <日志>`；EditMode 全量：`-executeMethod DiceCraft.Editor.V072BatchTests.RunEditMode`。
  - 每次 Unity 运行前后 `git checkout -- DicePrototype/Assets/Game/Fonts/DiceChineseFallback.asset`。
  - 截图前确认没有在淡入淡出的弹窗、提示条或演出层（W7c 吃过一次亏）。
  - 不跑 PlayMode 全量（协调者最后自己跑）。没有模拟队列在跑；同一时间只有你在用这个 Unity 工程。
- 验证宿主：`DicePrototype/Assets/Game/Core/Rules/Validation~/RulesNUnitValidation.csproj`、`Core/Session/Validation~/SessionValidation.csproj`、`Runtime/Presentation/Validation~/PresentationValidation.csproj`，用 `dotnet run --project <csproj> -c Release -- <输出.json>`。
- 术语检查 `python tools/v11_glossary_check.py --report-only` 不能增加条目；它的豁免表按行号匹配，改 `GameApp.V05.cs`、`GameApp.Play11.cs` 的行数前先看 W7A_NOTES §6。
- 做完一块就提交（只加自己的路径），不推送、不切分支。估计用量不够时停在干净的提交上，把做完的与没做的写进 W7B_NOTES。

## 最后的报告（中文）

1. 提交清单与每一块做了什么。
2. 验收表逐条的实际结果（命令、通过数；没跑的写“未运行”及原因）。
3. 改动的既有断言（详表在 TEST_CHANGES §4）。
4. 你取了读法、需要协调者裁定的地方。
5. 一星写死的显示的处理清单摘要。
6. 给 W7d、W8 的提醒。
