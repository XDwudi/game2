# R1 交接包：骰子种类、特性与七套骰组的规则代码

你是实施者。协调者是主会话里的 Claude，负责范围、验收与集成。请完整读完本文件再动手；事实以仓库文件为准，发现矛盾先停下列出，不要挑一边。

用户 2026-12-24 已批准 [DEV_PLAN.md](../DEV_PLAN.md)。规则写在 [RULES_DELTA.md](../RULES_DELTA.md)，那是本包唯一的规则依据。

## 目标

规则内核、会话层、配置生成器和模拟器支持：六面骰与八面骰并存、不是卡牌的特性、七套骰组、存档结构 13。做完时，标准骰组的对局与 p1.1.6 逐步相同。

## 工作区

- 目录 `E:/agent_workspace/gpt/wt-v117-rules`，分支 `codex/v1.1.7-rules`，从 `codex/v1.1.7` 切出。所有读写都在这个目录里做；**不要写主目录 `E:/agent_workspace/gpt/game2`**，另一个代理正在那里改商店界面。
- **不要启动 Unity。** 只用 .NET 10 宿主和 Python。NUnit 的引用已经放在本工作区的 `DicePrototype/Library/PackageCache/` 下（不进 Git）。
- 环境：Windows PowerShell 5.1；Python 是 `E:\anaconda3\python.exe`，带中文的脚本写成文件再跑，先设 `$env:PYTHONIOENCODING='utf-8'`；git 不在 PATH，先把 `C:\Users\f\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\git\cmd` 加到 `$env:Path` 前面，提交用 `git commit -F <不带 BOM 的文件>`。
- 不要运行游戏本体，不要碰 `%USERPROFILE%\AppData\LocalLow\XDwudi`。不要在输出或文档里写出配置里的调试解锁口令。
- 只停止你自己启动的进程，按进程号停。

## 先读

1. `AGENTS.md`、`docs/STATE.md` 最上面的 V1.1.7 一节。
2. `docs/specs/v117/RULES_DELTA.md` 全文；`docs/specs/v116/RULES_DELTA.md` 第 2、3、4、9、12 节。
3. `docs/specs/v116/M1A_NOTES.md`、`M2_NOTES.md`、`M3_NOTES.md`：上一版怎么分段做、怎么证明旧行为没变、宿主怎么跑。
4. 代码：`DicePrototype/Assets/Game/Core/{Rules,Session}`、`Runtime/Presentation/{PresentationReceiptAdapter,NewRunView116}.cs`、`Runtime/FormalRecordStore.cs`、`tools/v116_config.py`、`tools/balance_sim`。

## 接口（按这个名字和形状做，后面的界面包和参考实现照它接）

```csharp
// GameConfig
public DieKindDefinition[] dieKinds;            // d6, d8
public DieKindDefinition KindOf(FaceState[] faces);      // 面不是完整一种时抛异常
public DieKindDefinition KindOfFace(string faceId);      // 按面编号判断
public int MaxPip(DieInstance die);
public string Opposite(string faceId);          // 两种骰子都支持

public sealed class DieKindDefinition {
    public string id, faceIdPrefix; public int faceCount, maxPip;
    public int[] redPips, pipRange, lowRange, highRange;
    public int highSumThreshold, smallSumThreshold, maxRepeatThreshold, sameColorThreshold;
}

// StartingSetDefinition
public string traitControllerId;   // 没有时是 ""
public int shopD8Percent;

// Models
public sealed class TraitState { public string definitionId; public ControllerDynamicState state; }
public TraitState trait;           // RunState 与 SubmissionSnapshot 都有；没有特性时为 null

// ControllerRules
public const string TraitSourceId = "TRAIT";
public static AbilitySource[] ResolveSources(ControllerInstance[] instances, MimicBinding[] bindings, IEnumerable<string> disabledIds, TraitState trait);
```

- `trait` 参数**不给默认值**，好让编译器列出每一处调用。`Core/` 和 `Runtime/Presentation/` 里的调用全部改掉。`UI/**` 归另一个代理，不要改；为了界面能继续编译，保留旧的三参数重载，标注“界面包换掉后删除”，并在报告里列出界面里的每一处调用。`Core/` 里不许再用旧重载。
- 成长计划里特性的条目用 `ownerInstanceId = "TRAIT"`。会话层按它写回 `s.trait.state.growth`。水涨船高不数它。
- 界面需要的只读查询：当前特性、特性现在的读数（与卡牌成长读数同一个函数）、计分明细里特性来源能认出来。
- 骰子种类由面编号决定，不加字段。`permanentSixFaceSum` 这个名字保留，含义是所有面之和。

## 做法要求

1. **先做表再改规则**：把 `Core/` 里所有写死六个面的位置列成一张表（文件、行、现在的意思、怎么改或为什么不用改），放进 `docs/specs/v117/R1_NOTES.md`。搜索词至少包括 `6`、`36`、`21`、`F0`、`maxPipValue`、`permanentSixFaceSum`、`facesPerDie`、`1..6` 范围的循环。协调者已知的点见文末，但那不是全部。
2. **标准骰组逐步相同（R-1）是硬条件。** 没有八面骰和特性时，随机数的使用次数和顺序都不许变。请写一个对照宿主：把 `cba211f97` 的规则内核和新内核编进同一个程序的两个程序集（或两个进程各写日志），同样的种子和操作，逐步比对规范化后的状态。至少 200 局机器人完整对局，加上 V1.1.6 现有的重放记录。允许不同的字段要列成白名单。
3. **现有黄金样例逐字段不变（R-3）。** 出现例外就停下来报告，不要改样例。
4. 会受影响的读法都在 RULES_DELTA 第 2.2–2.5 节。表里没有、而你发现八面骰会改变结果的卡，停下来列出，不要自己定。
5. 八面骰和特性的新测试：第 9.1 节的每一条都要有对应的单元测试；会话层测试覆盖跨种类复制、同名卡不上架（货架、刷新、L1、L2、滥竽充数）、读档校验的正反例、旧骰组记录原文保留、偏好里失效的骰组读作标准。
6. **独立参考样例由别人做**（只读规则文档写的 Python 实现）。你不要写它，也不要根据自己的实现生成样例当证据；只要给对拍留好入口：能读一份 JSON 输入、输出全部计分字段（沿用现有黄金测试的格式，加上八面骰的面编号与 `trait`）。
7. 配置由生成器写：新建 `tools/v117_rules.py`，提供 `apply(data, catalog)`，改版本号、结构号、`dieKinds`、`startingSets`、C34 的目标点数，以及 RULES_DELTA 第 5 节的文字。`tools/v117_config.py` 和 `tools/v117_text.py` 由商店包新建，正在主目录里做，里面的 `apply_rules(data, catalog)` 就是给你的钩子。它提交之前，你在自己的工作区用一个临时组装脚本（放 `artifacts/cache/v117/r1/`，不提交）；它提交之后协调者会告诉你合并。
   - 第 5 节的文字表是按现行句子写的；短句上限 28 个字，超了就停下来报告。
   - 钻石文字和 `CardText114.json` 里同样的说法也要改，前后对照写进 `docs/specs/v117/R1_NOTES.md`。
8. 模拟器：`Fast.cs`、`Runner.cs` 跟随规则；加第 8-b 节的统计。快速计分与内核逐手相同，用八面骰组和每套特性骰组各跑一批来证明。正式校准不归你。
9. 发布脚本里的版本号（`Editor/PrototypeBuild.cs`、验证巡览的白名单）不要动，集成时统一改。
10. 分段提交，每段都能编译、宿主测试通过。提交信息末尾加一行 `Co-Authored-By: Claude Opus 5.6 <noreply@anthropic.com>`。不要推送。

## 可写路径

`DicePrototype/Assets/Game/Core/**`、`DicePrototype/Assets/Game/Runtime/Presentation/**`、`DicePrototype/Assets/Game/Runtime/FormalRecordStore.cs`、`DicePrototype/Assets/Game/Runtime/Verification/ReplayState116.cs`（如需新版，另建 `ReplayState117.cs`）、`DicePrototype/Assets/Game/Tests/EditMode/**`、`DicePrototype/Assets/Game/Data/**`、`DicePrototype/Assets/Resources/Data/CardText114.json`（配置与文字只由生成器写）、`tools/v117_rules.py`、`tools/balance_sim/**`、`tests/**` 里因规则改动必须动的检查、`docs/specs/v117/R1_NOTES.md`、`docs/specs/v117/R1_TEST_CHANGES.md`。

不要改：`UI/**`、`RULES_DELTA.md`、`DEV_PLAN.md`、`docs/STATE.md`、历史证据、已有黄金样例文件。对规则有疑问写进报告的“待定”，不要改规则文档。

## 验收

| 编号 | 条件 | 证据 |
| --- | --- | --- |
| R1-1 | RULES_DELTA 第 9 节的 R-1、R-3、R-4、R-5、R-6 | 命令、数量、结果写进 R1_NOTES |
| R1-2 | 规则、会话、表现三个宿主全部通过 | 总数、通过数；发现数为 0 算失败 |
| R1-3 | `tests/` 里受影响的 Python 测试通过 | 同上 |
| R1-4 | 改过期望的旧测试逐条登记 | `R1_TEST_CHANGES.md`：测试、旧值、新值、依据的规则条目 |
| R1-5 | 配置能从生成器逐字节重建 | `--check` 的输出 |

不许删失败的测试，不许放宽阈值，不许用跳过代替通过。没跑的写“未运行”和原因。

## 已知的六面写死点（不全）

- `ConfigValidation.cs`：94 行 `maxPipValue == 6`、101–103 标准骰与对面、327–346 骰组、392–401 `ValidateRange`、`Opposite`、`ValidateFaces`；26 行骰组编号；85 行版本号。
- `Models.cs`：`DiceFactory.CreateStandard`、`CreateFromSet`。
- `ScoreCalculator.cs`：47–48 与 84（点数颠倒，提交骰和留池骰）、487（C126）、C127 写点数、C119、C118、C26、648 与 663（冻结快照校验）、683（`DieFacts.Complete`）。
- `ScoreExplanation.cs:35`、`ProbabilityCalculator.cs:58`。
- `GameSession.Shop.cs`：504–523 特制骰子（两次镀金抽签写死 6、5）、598–626 新骰与报价、669 精雕。
- `GameSession.Submission.cs`：184–205 骰子复制、235 与 345–349 改点上下限、477 拔苗助长、694 遥控骰子、700 大数多来。
- `GameSession.cs`：523 明星点数；380–427 开局。`GameSession.Validation.cs`：238、320、493。
- 同名卡不上架要改的地方：`ControllerCandidates`、`AddLoot` 的 L1 与 L2、`ApplyStageEndControllers` 的 C112。

## 报告

最后给协调者一份简短报告：做了什么、每条验收的结果和数字、改了哪些接口、界面里还要改的调用清单、待定问题、没做的事。细节放 `R1_NOTES.md`。
