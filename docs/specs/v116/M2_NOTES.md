# V1.1.6 M2 说明：起始骰组（会话、正式记录、解锁）

任务书：[briefs/M2_STARTING_SETS.md](briefs/M2_STARTING_SETS.md)。规则依据：[RULES_DELTA.md](RULES_DELTA.md) §9（全部）、12-c、13.1 的 A25；[开发方案](DEV_PLAN.md) §5、§10 的 S01–S05。改动过的既有断言列在 [TEST_CHANGES.md](TEST_CHANGES.md) §4 的 M2 一节。界面没有改动。

## 1 提交

| 提交 | 内容 |
| --- | --- |
| `5a53a2cce` | 先于任何规则改动：两局脚本对局（种子 31 一档、种子 32 五档，各 10 关 9 家店）与练习局的全部回执、每条命令后的完整状态与界面问到的数，在 `a2f8b1ef6` 的规则代码上录得三份摘要并钉住 |
| `31ae0322f` | 新局带骰组；骰子、开局卡、颜色等级、投掷预算、栏位起点与上限；存档校验；调试工作区；配置校验加一条；会话与规则的新测试 |
| `c9dbe16a2` | 正式记录 `schema` 2（`sets` 表、9.3-e 的读法）、解锁查询、无尽记录的读写；表现宿主的新测试；V1.1.5 的 4 条断言改为 `schema` 2 的文本 |
| `71f6d2dc9` 与之后一个提交 | 本文与 TEST_CHANGES §4（只有文档；后一个补 Unity 的结果） |

## 2 做法

- **命令与状态**：`SessionCommand.startingSetId`（新局用，空即 `std`，不认识的编号拒绝，提示 `GameSession.UnknownStartingSet`）；`RunState.startingSetId`（存档结构仍是 12）。`GameConfig.StandardSetId`、`GameConfig.StartingSetIds`（六个编号，配置校验与正式记录共用）、`StartingSet(id)`、`IsStartingSet(id)`、`StartingColorLevel(set, colorId)`。
- **开局（`GameSession.CreateRun`）**：骰子由 `DiceFactory.CreateFromSet` 按骰组的 F01–F06 生成（权重 1、无纹理、非黄金、非玻璃），编号 D001 起，与原来相同；颜色等级取骰组的值；栏位起点取骰组的；开局卡逐张建实例（编号、一星、无附魔、状态全 0），飘忽不定照购买的做法从效果随机流抽颜色（现在的六组都不送它），然后经 `GrantController` 放进卡牌列。之后照旧排周期计划、准备第一关。标准骰组因此改由 `startingSets[std]` 生成骰子；配置校验新加一条，要求 `diceDefinition` 正是“骰组骰子”的样子（F01–F06 顺序、权重 1、无纹理、非黄金、非玻璃），所以两者逐字段相同（规则测试 `V116_Sets_ADieOfTheStandardSetIsTheStandardDie` 逐字段比对）。新得到的骰子仍由 `diceDefinition` 与现行规则生成（9.1-d）。
- **投掷预算**：`ControllerRules.RollBudget` 加最后一个可选参数 `setRollsDelta`，与投掷附魔加在同一处（`3 + 附魔 + 骰组 + 首领的增减`，不低于 1，再加本关道具的次数）；首领的固定投掷次数（`RollsFixed`）直接返回，压过它。会话里四处调用都传本局骰组的值：关卡预览、每手开始、破咒符解除减益时的前后差（所以解除“孤掷”后精兵骰组回到 4 次）。
- **栏位**：扩充栏位（O08）可买的条件改为“当前栏位数小于本局骰组的上限”（9.1-g），货架生成也用同一判断，所以人海骰组到 6 个栏位后不再出现 O08。
- **宁缺毋滥**（9.1-f）：没有改，仍读配置的 `initialDiceCount`；测试确认精兵骰组读成 ×3、人海骰组 ×2。
- **存档校验**：骰组编号必须是配置认识的（空也拒绝）；栏位 = 骰组起点 + 购买次数，且不超过骰组上限；正式对局的颜色等级不低于骰组的起始等级（颜色等级只升不降）。调试对局的栏位与等级豁免照旧，骰组编号仍须合法。
- **调试工作区**：`CreateDebugWorkspace(config, store, source, startingSetId)` 的空白工作区按给定骰组开局（缺省标准）；从对局复制的工作区沿用该局的骰组；工作区里对局结束后的新局可以带骰组；调试场景加 `startingSetId`（空即保留工作区的），场景的栏位购买次数按场景骰组的起点与上限算；导出场景带骰组。场景里换骰组不重发骰子、卡牌与等级（这些由场景本身给出），只改变投掷预算与栏位的读法。
- **练习**：`GameApp.BeginTutorial` 没有改。它的新局命令不带骰组，所以是标准骰组；会话测试照它的做法开局并断言。
- **正式记录（`Runtime/FormalRecordStore.cs`）**：
  - 写出：`{"schema":2,"historicalHighestHandScore":…,"highestDifficultyCleared":<标准骰组>,"sets":{"std":{"highestDifficultyCleared":n,"endless":{"D3":4}},"red":{…},…}}`。六个骰组按配置顺序全部写出；无尽只写打过的难度（值大于 0）。已有文件照 V1.1.5 的做法原位替换自己的四个成员，缺的成员按 schema、分数、档位、sets 的顺序加在最前面，其他成员保留。
  - 读取：见 §3 的 R-01 至 R-09。每个值只升不降；V1.1.5 的锁文件、合并（写入时取文件与内存各值的较大者）、1 MiB 上限、损坏文件不转为备份等规则对 `sets` 同样适用。
  - `NoteRun` 记本局骰组的档位（没有骰组的 `RunState` 算标准骰组，配置不认识的骰组不记）；`ClearedByLastNote` 是这个骰组的档位，新增 `ClearedSetByLastNote` 说明是哪个骰组。`RaiseEndless(set, difficulty, stages)` 只升不降，供 M3 的流程调用。`HighestDifficultyCleared`、`IsDifficultyUnlocked(tier)` 仍是标准骰组的（老调用方不变）。
  - 界面以后只读这几个查询：`IsStartingSetUnlocked(set)`（9.3-a）、`HighestUnlockedTier(set)`（骰组未开放为 0，否则 1 至 5）、`IsDifficultyUnlocked(set, tier)`（9.3-b）、`HighestDifficultyClearedIn(set)`、`EndlessStagesCleared(set, difficulty)`；静态的 `TryParseSets(text, …)` 给出一个文件文本里各骰组的读法。
- **会话不拦未开放的骰组**：与 V1.1.5 规则增量 8.3 对难度的做法相同（“会话只校验 id 存在；未解锁的档不能选由界面拦住”）。会话不读正式记录。

## 3 规则细则没有逐字写到、由我取了读法的地方（请协调者裁定）

| 编号 | 问题 | 采用的读法 | 影响 |
| --- | --- | --- | --- |
| R-01 | 9.3-e“文件缺失、不是合法 JSON、schema 大于 2 时按只有标准骰组一档处理”与 V1.1.5 的备份机制 | 照 V1.1.5（方案 §5.3“沿用严格读法”）：先读备份，备份健全就用备份；两者都不健全才是“只有标准骰组一档”。损坏或更新版本的文件在下一次正式记录时被覆盖，且不转为备份 | 照字面不读备份的话，一次损坏会丢掉备份里的全部记录 |
| R-02 | `schema` 不是 1、2 的其他写法（0、负数、小数、字符串、写两次） | 都按损坏（与大于 2 同样处理）；没有 `schema` 读作 1 | V1.1.5 只写过 1 |
| R-03 | `schema` 2 文件里 `sets.std` 缺失或不健全 | 标准骰组读顶层 `highestDifficultyCleared`（它按 9.3-c 就是标准骰组的记录），不读作“没有记录” | 照“按没有记录处理”的字面读，顶层的档位会在下一次写入时被降成 0 |
| R-04 | `sets.std` 健全但与顶层不同 | 照 9.3-c“以 sets.std 为准”，下一次写入时顶层改成与它一致 | **风险**：玩家回到 V1.1.5 通关更高一档时，旧版只改顶层（它保留不认识的 `sets`）；回到 V1.1.6 后这次通关读不到，下一次写入还会把顶层降回去。取两者较大的读法可以避免，但与“以 sets.std 为准”不符，所以没有采用 |
| R-05 | `sets` 不是对象、或写了两次 | `schema` 2 文件按损坏；`schema` 1 文件里的 `sets` 不读 | 9.3-e 只写了逐骰组的宽松读法，`sets` 整体的类型错误按顶层成员的严格读法 |
| R-06 | “这个骰组按没有记录处理”的范围 | 整个骰组（档位与无尽一起）没有记录，当：项不是对象；档位不是 0–5 的整数；`endless` 不是对象；无尽某个已知难度的值不是 0 至 2^31−1 的整数；同一骰组、同一成员或同一难度写了两次。项里不认识的成员忽略；无尽里不认识的难度编号不论值是什么都忽略 | — |
| R-07 | 无尽的值 0 | 合法，等于没有打过；写入时不写 | 10.4-b 只在更大时更新，游戏不会写出 0 |
| R-08 | 写入时 `sets` 里不认识的骰组编号 | `sets` 由内存整体重写，六个骰组全部写出，不认识的编号与项里不认识的成员不保留（顶层其他成员照旧保留） | 以后的版本若增加骰组编号而不升 `schema`，回到本版写一次会丢掉它们 |
| R-09 | 缺少的成员加在哪里 | 文件开头，按 schema、分数、档位、sets 的顺序 | 只影响文本顺序 |
| R-10 | 标准骰组没有通关时，别的骰组已有记录（只有改文件才会出现） | 记录照读照写，但这个骰组不开放；开放后它的阶梯从自己的记录起算 | — |
| R-11 | 查询里的空编号、不认识的编号 | 空（null 或 ""）算标准骰组，与新局命令一致；不认识的编号不开放、档位 0 | — |
| R-12 | 正式记录收到的对局没有骰组编号（V1.1.5 的调用方式与测试） | 算标准骰组；配置不认识的编号什么都不记（与不认识的难度相同） | — |
| R-13 | 开局卡在新局回执里 | 新局命令的回执本来就清空开局时的随机记录与效果（周期计划的抽取也不在回执里），所以开局卡只在状态里看得到，不加效果记录；飘忽不定若被送出，颜色的抽取记为 `C45Acquire` | 标准骰组的新局回执逐字不变 |
| R-14 | 精兵骰组的 +1 与沉默（附魔失效）、首领的投掷增减 | 沉默只去掉投掷附魔的次数，不去掉骰组的；首领的增减照加；“不低于 1”对两者之和起作用 | 9.2 只写了“与投掷附魔同样进预算、固定投掷次数压过它” |
| R-15 | 存档校验里“骰组的起始数值与状态一致” | 正式对局：栏位按骰组算；颜色等级不低于骰组的起始等级。开局骰子与开局卡不校验（它们在对局中会变） | 一局标准存档把骰组改成深蓝会被拒（全蓝等级 0 低于 2）；反过来可以 |
| R-16 | 调试工作区“会话接口可以选骰组” | 见 §2 的三条路径；场景换骰组只改预算与栏位的读法 | — |

**协调者裁定（2026-12-14，规则细则 13.1 的 A29）**：R-01–R-03、R-05–R-07、R-09–R-16 照采纳。改了两条，代码与测试由协调者改（TEST_CHANGES §4 的 M2-05–M2-07）：

- **R-04 改为取较大的**：`sets.std` 健全时，标准骰组的档位取它与顶层中较大的一个。降级回 V1.1.5 通关的档位不再丢失；正常情况下两者相等，不受影响。9.3-c 已照改。
- **R-08 改为保留不认识的骰组**：`schema` 2 文件里 `sets` 下不认识的骰组编号，写入时照原文（键、冒号、值）接在六个骰组之后。已认识的骰组项里不认识的成员仍不保留。以后的版本要按骰组存新数据，用新的骰组编号或新的顶层成员。

## 4 运行结果（本机，2026-12-14）

| 验收项 | 命令 | 结果 |
| --- | --- | --- |
| 基线（`a2f8b1ef6`，开工前） | 三个宿主 | 规则 5,346、会话 732、表现 2,914，全过 |
| M2-1 配置与生成器 | `python tools/v116_config.py --check` | 一致 |
| M2-1 规则宿主 | `RulesNUnitValidation.csproj`（提交 `31ae0322f`；之后没有改规则宿主编译的文件） | 5,350 / 5,350（+4） |
| M2-1 会话宿主 | `SessionValidation.csproj`（同上） | 745 / 745（+13） |
| M2-1 表现宿主 | `PresentationValidation.csproj`（提交 `c9dbe16a2`） | 2,967 / 2,967（+53） |
| M2-1 Python | `python -m unittest tests.test_v116_golden tests.test_v116_config` | 15 项全过；本包没有改 Python 文件 |
| M2-2 S01 与标准骰组逐字节 | `V116_S01_EverySetStartsWithItsDiceCardsLevelsRollsAndSlots`、`V116_TheStandardSetStartsAndPlaysExactlyAsBeforeStartingSets`、`V116_NamingTheStandardSetStartsTheSameRunsAsNamingNone` | 通过（摘要在规则改动前录得，改动后不变；写明 `std` 与不写相同） |
| M2-3 骰组效果 | 会话宿主的 `V116StartingSetSessionTests` | 通过 |
| M2-4 S03 | 表现宿主的 `V116SetRecordTests`（40 种损坏或异常文件各一例，另有备份、缺失、旧文件等） | 通过 |
| M2-5 S05 | `V116_S05_TheOtherSetsOpenWhenTheStandardSetClearsAnyTier`、`V116_S05_EverySetClimbsItsOwnLadder` | 通过 |
| M2-6 S04 | `V116_S04_PracticeStartsAStandardRun`（另：练习局的录制摘要不变） | 通过 |
| M2-7 Unity EditMode | 见 §5 | 9,194 项，9,192 通过，2 失败（已知的 2 项） |

变异检查（临时改代码、跑宿主、再用 `git checkout --` 改回，没有提交）：

- 会话：骰组的投掷恒为 0、扩充栏位按配置的 7 个、去掉颜色等级下限的校验，三处一起改，会话宿主 5 项失败（S01、精兵、人海、存档拒绝、调试工作区）。
- 正式记录：`schema` 大于 2 当作 2 读、同一骰组写两次时取后一项，两处一起改，表现宿主 4 项失败（schema 3、远大于 2、骰组写两次、读备份的 schema 3）。

## 5 Unity EditMode

`Unity.exe -batchmode -projectPath DicePrototype -executeMethod DiceCraft.Editor.V072BatchTests.RunEditMode`，提交 `c9dbe16a2` 的代码（之后只改了文档），报告 `evidence/v115/unity/nunit-20261214-065840.xml`（未入库）：9,194 项，9,192 通过，2 失败。两处失败都是 `PlayerVerificationBindingTests.VERIFY_RecoveryRoleReportBindsActualConfigWithoutReplayInitialization`（比对未入库的 p1.1.5 构建身份文件，M1A_NOTES §5，与本包无关）；没有新增失败。基线（M1B-2 的 9,124）+70：会话 13、规则 4、表现 53，全部通过。两个录制用例在 Unity 里也得到与 .NET 宿主相同的三份摘要（各约 10 秒）。运行后按惯例 `git checkout --` 了 `DicePrototype/Assets/Game/Fonts/DiceChineseFallback.asset`。PlayMode 没有跑（任务书要求）。

## 6 留给界面（W7）的事

- 新局面板：读 `FormalRecordStore` 的 `IsStartingSetUnlocked`、`HighestUnlockedTier`、`IsDifficultyUnlocked(set, tier)`；新局命令带 `startingSetId`（现在 `Runtime/GameApp.cs` 第 129 行只带 `difficultyId`）；玩家偏好记住上次的骰组（9.3-d，本包没做，偏好在界面一侧）。
- `UI/GameApp.Difficulty115.cs` 的 `DifficultyUnlocked115` 与菜单“最高通关”（`UI/GameApp.Records111.cs` 第 69 行）读的是标准骰组；`NoteFormalRecord111`（同文件第 47–51 行）拿本局骰组的 `ClearedByLastNote` 和标准骰组的 `HighestDifficultyCleared` 比较，非标准骰组通关时要改用 `ClearedSetByLastNote` 与 `HighestDifficultyClearedIn`。
- 按配置写死的显示：`UI/GameApp.Art07NewRun.cs` 第 56–57、96 行（“初始 N 颗骰子”“每手最多掷 N 次”、按 `initialDiceCount` 画的骰子）、`UI/GameApp.Art07Guide.cs` 第 58 行（每手可掷次数）、`UI/GameApp.V05.cs` 第 23 行（栏位“开局 5 个，最多 7 个”）与第 49–50 行（没有对局时的骰子数）。有对局时应读会话的 `InitialRolls`、`State.controllerSlots` 与本局骰组的上限。
- 练习必须继续不带骰组（或明确带 `std`），即使新局面板记住了别的骰组。
- 骰组名称与说明在配置的 `displayName`、`shortText`（CP1 定名）；标题字表缺“准、赤、阶、梯、海”是已知的 Python 失败（W8）。
- 开局卡（阶梯骰组的顺水推舟）在新局回执里没有效果记录（R-13），界面如要演出“获得开局卡”，从状态里读。

## 7 留给模拟器（`--start-set`）与其他工作包的事

- 模拟器的副本要照本包：骰子按骰组的面生成；颜色等级；`setRollsDelta` 进投掷预算、被 `RollsFixed` 压过、破咒符解除时还回来；O08 的可买与上架按骰组上限；开局卡一星、无附魔、状态 0；宁缺毋滥仍按 5 颗。同一种子下骰组不改变周期计划与随机流（测试断言了这一点），对拍时可以利用。
- M3：无尽结束时调用 `RaiseEndless(本局骰组, 本局难度, 打过的无尽关数)`，只对正式对局（与 `NoteRun` 相同的豁免）。
- W9：`tools/replay_v115.py` 第 197 行给回放预置的正式记录是 `schema` 1，本版读作标准骰组，标准骰组的回放不受影响；交付工具升到 p1.1.6 时可以改写成 `schema` 2。

## 8 风险

- ~~R-04（旧版通关的标准骰组档位在新版读不到）是照规格字面实现的，有降级再升级的玩家时会出现。~~ 已由协调者改为取较大的（§3 末尾的裁定）。
- 正式记录的读法在 V1.1.5 经过六轮复核加固；本包改了它的读写核心（成员扫描改成通用的对象扫描、写入改成四个成员）。V1.1.5 的全部相关用例（表现宿主里 `V115DifficultyRecordTests`、`V111RecordsTests`）在改动后原样通过，只有 4 条“写出的确切文本”的断言按 `schema` 2 改写。
- 标准骰组的“逐字节相同”由三份录制摘要证明，覆盖新局、20 关的过关与结算、18 家店的购买（含 O08、研习、刷新、卖出）与练习局；没有覆盖无尽与调试工作区的新局（调试工作区的对局编号含随机 GUID）。
- 界面没有任何改动，所以现在从界面只能开标准骰组的局；W7 接上之前，非标准骰组只在会话测试与调试接口里跑过。PlayMode 没有跑（任务书要求）。
