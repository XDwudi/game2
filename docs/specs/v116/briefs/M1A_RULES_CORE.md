# M1A 交接包：p1.1.6 的配置契约、规则核心与钻石升级

你是实施者。协调者是主会话里的 Claude，负责范围、验收与集成。请完整读完本文件再动手；不要依靠任何聊天记录，事实以仓库文件为准，发现矛盾先停下列出。

## 目标

做完之后：游戏读 p1.1.6 的配置；卡牌有星级；规则核心按 [规则细则](../RULES_DELTA.md) 给钻石卡计分；首领奖励“钻石升级”能把一张卡升为钻石；唯一卡是 29 张；回旋镖有上限、留白用新数值。三张合成、会话一侧的钻石效果、骰组、无尽都**不在**本包里（见“不在范围内”）。

## 先读

1. `AGENTS.md`、`docs/STATE.md` 最上面的 V1.1.6 一节、`docs/tasks/P0-V116.md`。
2. `docs/specs/v116/RULES_DELTA.md`（全文）、`docs/specs/v116/DIAMOND_PARAMS.md`、`docs/specs/v116/DEV_PLAN.md` §9.1、§10、§14、`docs/specs/v116/TEST_CHANGES.md`。
3. `tools/v116_config.py`、`tools/v116_diamond.py`（配置从哪来）；`docs/specs/v115/RULES_DELTA.md`（现行规则）。
4. 试算副本可以当“落点参考”：`artifacts/cache/v116/sim116w0/src/Core/**` 与 `evidence/v116/balance/w0/sim_notes/README_W0.md`、`w0.diff`。它是可抛弃的试验，做法与规则细则有差别（规则细则 §13.2），**不要照抄**：钻石在正式实现里是“一个来源读钻石参数”，不是四个一星来源。
5. 工具与坑：`docs/specs/v115/DELIVERY.md`，方案 §14。

## 独立性

`tools/v116_golden.py` 是独立参考实现，它的作者没有读过 C#。你**不要读它的源码**；只把 `DicePrototype/Assets/Game/Data/GoldenScoresV116.json`（样例）与 `evidence/v116/rules/golden-provenance.json`、`docs/specs/v116/W4_NOTES.md`、`W4_OPEN_READINGS.md` 当输入。C# 与样例不一致时：先查规则细则的文字；文字清楚而某一方算错，修错的一方（样例错了不要改样例文件，报告协调者）；文字有歧义，停下来把问题写进报告，不要挑一边迁就。

样例文件的规模与新字段（来自 W4_NOTES 与 W4_OPEN_READINGS 的 G-03、G-06、G-14）：计分样例 3,175 份（V115 的 2,582 份原编号重算，其中 26 份因留白的新数值而变；新样例 D001–D593）、纯函数 17 类 415 条、货架 10 组。输入新增 `controllers[].star`、`controllers[].enchantmentIds`、`dice[].upFaceWeight`、`randomChoices[].position`；期望新增 `repeatedScores`、`repeatedScoresCounted`、`sourceStars`，改骰面计划新增 `pipDeltaByDie`、`copyFirstToIndices`、`dyeAllFacesRedIndices`。`GoldenScoresV116.json` 还没有 Unity 的 `.meta` 文件：照 `GoldenScoresV115.json.meta` 的格式补一个新 GUID 的 `.meta` 并提交，不要让编辑器自己生成后留在工作区里。

## 范围（可写路径）

| 路径 | 做什么 |
| --- | --- |
| `DicePrototype/Assets/Game/Data/P0Config.json`、`DicePrototype/Assets/Resources/Data/CardText114.json` | 只由 `python tools/v116_config.py --activate` 写出，不手改。生成器本身如需改动（例如契约要求的字段形状），改生成器并说明 |
| `DicePrototype/Assets/Game/Core/Rules/**` | 配置类、契约与校验（新字段：`diamondParameters`、`diamondLoot`、`diamondRules`、`startingSets`、`endless`、`L7`、29 张唯一卡、回旋镖的 `maxRepeatedScores`；`startingSets` 与 `endless` 本包只解析与校验，不使用）；卡牌实例的星级与附魔列表；技能来源带星级；按星级读参数；规则细则 §2、§6、§7 里在规则核心发生的全部效果（计分、再计、预算、概率、提交后的改骰面计划、计分说明）；卖价（§2.6） |
| `DicePrototype/Assets/Game/Core/Session/**` | 存档结构 12（星级、附魔列表的读写与校验；旧档静默清除照惯例）；周期计划里的 L7（§4-b、4-c）与领取（§4-d）；唯一卡 29 张（§5）；卖价相关的会话规则（§2.6-d 里“合成当店的上限”属于 M1B，不做）；调试工作区设星级的会话接口（界面不做）；为了让主线在 p1.1.6 下照常运行所必需的其他改动 |
| `DicePrototype/Assets/Game/Tests/**`、三个 .NET 宿主下的测试、`tests/**`、`tools/**` 里钉着旧事实的检查 | 更新被钉住的旧事实（逐条记入 TEST_CHANGES）；新增本包的测试 |
| `docs/specs/v116/TEST_CHANGES.md` §4、`docs/specs/v116/M1A_NOTES.md`（新建） | 实际改动与做法记录 |

附魔的数据结构由你定，要求只有：语义是“有序、每种至多一个、没有‘无附魔’”；现有只带一个附魔的行为逐字节不变。试算副本用的是“保留原字段 + 一个额外列表”，改动面最小，可以采用。

## 不在范围内（不要做，也不要顺手改）

- 三张自动合成、重复卡提醒的数据、合成当店的回收价上限（M1B）。
- 只在会话里发生的钻石效果：再来三次、砍价高手、杂货郎、铁匠铺、百宝袋、雇佣兵、替罪羊、滥竽充数、点化、无心插柳、招兵买马、拔苗助长、大事化小、回收大王、成长基金、聚宝盆、各张金币卡的结算、牌型提升的升级、回心转意的次数等（M1B）。这些卡在本包结束时如果被升成钻石，会话一侧仍按一星执行；在 M1A_NOTES 里列出清单。
- 起始骰组、无尽、多附魔的获得途径（M2、M3）；界面、文字表、美术（W7、W8）；模拟器（W5）；`tools/v116_golden.py` 与样例文件；规格正文与方案（发现问题写进报告）。
- 不推送，不切分支，不改 `main`。

## 做法上的硬要求

1. **一星规则零变化**：现有的一星行为除回旋镖上限、留白数值外逐字节不变。黄金样例里一星样例的期望值与 V115 相同（例外清单在 `golden-provenance.json`）。
2. **分小块提交**，每一块都能编译、三个 .NET 宿主与 Python 测试全过，提交信息写清做了什么。建议的次序：
   1. 配置类、契约、校验接受 p1.1.6；激活配置；更新钉住版本、唯一卡名单、奖励种类等旧事实的测试。此时星级恒为 1，L7 已在奖励表里，所以周期计划与领取（或最小可用的实现）要同时到位，不能留下会崩的路径。
   2. 星级与附魔列表的数据结构、存档结构 12、校验。
   3. 按星级读参数的统一入口；A、B、U 类；成长读数；首领减半；百变模仿；错乱乘积按位置；卖价。
   4. 回旋镖上限、留白数值。
   5. X 类在规则核心里的效果，逐张。
   6. 钻石升级的排期与领取的完整规则与测试；唯一卡 29 张的测试。
   7. 黄金样例 V116 接入规则宿主与 Unity 测试，全量对拍。
3. 改 `ControllerInstance`、`RunState` 的字段后，克隆、序列化、存档校验、回执、调试工作区五处一起改。测试用反射调用的私有方法不能加可选参数（`DrawControllerFullBody07`、`Icon`、`QueueNotice07`）。`[TestCase]` 不用数组参数。
4. 不删失败的测试、不放宽阈值。既有断言要改，必须能指到规则细则的条目，并记入 TEST_CHANGES §4（文件、条数、旧值、新值、依据）。
5. 表现层（`Runtime/**`、`UI/**`）只做“能编译、现有测试通过”所必需的最小改动（例如新奖励种类没有图标时用现有的占位路径，并在 NOTES 里标明是占位）。不做新界面。

## 验收（你自己先跑，结果写进报告；协调者会复跑）

| 编号 | 条件 | 方法 |
| --- | --- | --- |
| M1A-1 | 游戏配置与生成器一致 | `python tools/v116_config.py --check` |
| M1A-2 | 规则宿主全过，含黄金样例 V116 全量对拍（`cases`、与规则核心有关的 `functions`、`shelf`），0 处不一致 | `dotnet run --project DicePrototype/Assets/Game/Core/Rules/Validation~/RulesNUnitValidation.csproj -c Release -- <out.json>` 与 `CoreRulesValidation.csproj` |
| M1A-3 | 会话宿主全过：原有用例加上 L7 排期（1,000 个种子的周期计划：第 1、2 周期没有 L7，全局至多 2 个，第 4–7 周期至少 1 个，相邻周期不同种；保底抽取在第 8 周期的减益之后）、领取（含唯一卡、没有一星卡、领取前卖卡）、唯一卡 29 张、存档结构 12 往返与非法状态被拒 | `SessionValidation.csproj` |
| M1A-4 | 表现宿主全过 | `PresentationValidation.csproj` |
| M1A-5 | Python 测试全过（`python -m unittest discover -s tests`）；`tools/quality_check.py` 相关检查通过 | 同左 |
| M1A-6 | Unity EditMode 全过（先确认没有编辑器开着；用仓库里现成的批处理入口，见 DELIVERY.md） | 批处理 |
| M1A-7 | TEST_CHANGES §4 与 M1A_NOTES 完整；没有范围外的改动 | 协调者读 diff |

PlayMode 本包不跑；如果你有把握某些 PlayMode 用例会因本包而变（钉了配置版本、奖励种类数、唯一卡名单的），在 NOTES 里列出来，留给 W7。

## 环境

- Windows PowerShell 5.1（没有 `&&`、`||`）。Python：`E:\anaconda3\python.exe`。git：`C:\Users\f\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\git\cmd\git.exe`（不在 PATH；提交信息写进无 BOM 的临时文件用 `-F`）。Unity：`E:\unity\6000.6.7f1\Editor\Unity.exe`。.NET SDK 10。
- 规则宿主会改写被跟踪的 `evidence/v05/rules/nunit-managed-report.json`：提交前 `git checkout --` 它。
- 提交只 `git add` 你自己改的路径；提交前看 `git status`，工作区里有大量与你无关的未跟踪文件（旧发行包、美术草稿），不要加进去。提交信息最后一行按你自己的模型署名 `Co-Authored-By`。
- 不要运行模拟器或其他重负载；同一个 Unity 工程同时只允许一个编辑器进程。

## 最后的报告（中文）

1. 提交清单与每一块做了什么。
2. 验收表逐条的实际结果（命令、通过数；没跑的写“未运行”及原因）。
3. 黄金样例对拍中遇到的不一致与处理（改了哪一方、依据）；需要协调者裁定的歧义。
4. 改动的既有断言数量与类别（详表在 TEST_CHANGES §4）。
5. 本包结束时“升成钻石后会话一侧仍按一星执行”的卡的清单；占位资源清单；你认为 M1B 要注意的事。
