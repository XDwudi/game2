# W4 交接包：p1.1.2 独立参考实现与黄金样例

你是独立方。你的参考实现用来和游戏的 C# 规则互相检验，所以**独立性是这个工作包存在的全部理由**。协调者是主会话里的 Claude。请完整读完本文件再动手。

## 独立性规则（硬性）

- **不要读** `DicePrototype/Assets/Game/Core/**`、`DicePrototype/Assets/Game/UI/**`、`DicePrototype/Assets/Game/Runtime/**`、`DicePrototype/Assets/Game/Tests/**`、`tools/balance_sim/*.cs`、`docs/specs/v112/TEST_CHANGES.md`，也不要用搜索工具在这些路径里查任何东西。`git log`/`git show` 也不要看这些路径的改动。
- 期望值只能来自规格文本和配置数据。不许运行游戏代码或它的测试宿主来“看看它算出多少”。
- 规格有歧义或算不下去时：**不要去看实现**。把问题写进 `docs/specs/v112/W4_OPEN_READINGS.md`（问题、你采用的读法、理由、受影响的样例编号），按你认为最贴合规格文字的读法继续。协调者会裁定；规格改了以后你再重生成。

## 输入（可以读）

| 文件 | 用途 |
| --- | --- |
| `docs/specs/v112/RULES_DELTA.md` | p1.1.2 规则增量，本包的主要依据。§9 列了最小覆盖，§10 是协调者的歧义裁定 |
| `docs/specs/v112/UPDATE_PROPOSAL.md` | 设计来源（规格优先；两者不一致时以 RULES_DELTA 为准并记进 OPEN_READINGS） |
| `docs/specs/v111/RULES_DELTA.md` 及它引用的旧规格（`docs/specs/v11/RULES_DELTA.md`、`docs/specs/v10/RULES_SPEC.md`、`docs/specs/v09/RULES_SPEC.md`、`docs/specs/v08/RULES_DELTA.md`、`docs/specs/P0_v0.6.md`） | p1.1.1 的完整计分与钥匙串规则（v111 §8） |
| `DicePrototype/Assets/Game/Data/P0Config.json`（p1.1.2）与 `tools/v112_config.py` | 数值。配置版本不是 p1.1.2 时停下来报告 |
| `tools/v111_golden.py`、`tools/v10_golden.py` | 上一代独立参考实现，同样只按规格写的。**从 `tools/v111_golden.py` 复制出发**，再按 p1.1.2 规格改 |
| `DicePrototype/Assets/Game/Data/GoldenScoresV111.json` 与 `tools/balance_sim/baseline/GoldenScores*.json` | 旧样例。**只用它们的输入**（提交快照）保证覆盖面不缩水；期望值是旧规则算的，不能沿用 |
| `tests/test_v111_golden.py` | 上一代样例的 Python 测试写法 |

## 交付

1. `tools/v112_golden.py`：独立参考计分器、纯规则函数与样例生成器，命令 `verify | write | check`（含义同 `tools/v111_golden.py`）。
   - 计分器在 p1.1.1 的十步之上实现 RULES_DELTA v112 §4–5：`SealHighest`、`LevelsDown`、`MultiplierHalf`、`BaseAddHalf`（逐条向下取整，§4.7）、`PipFlip`（提交骰与留池骰，读印刷点数的效果不变）；删除 §3.5 列出的退役效果（输入里不会再出现它们的减益编号，出现即视为非法输入）。
   - 配置检查按 v112 §7.2：31 个减益、9 个退役编号、窗口与档位映射、`hint`、每周期基本候选至少 3 个、首领关目标的整除约束。
2. `DicePrototype/Assets/Game/Data/GoldenScoresV112.json`：样例文件，三部分。
   - **`cases`（计分）**：`GoldenScoresV111.json` 的每一个输入都在新规则下重算并收进来。输入的 `modifierId` 是已退役减益（B01、B03、B04、B07、B08、B14、B15、B18、B23）时剔除，并在来源记录里逐条列出；其余减益（含换了机制或数值的 B05、B11、B24、B25、B29、B31、B32、B34、B35、B37、B39）照原输入按新规则重算。新增样例覆盖 RULES_DELTA v112 §9 表里所有属于纯计分函数的条目，以及 §4 每个“例”。每个新计分效果至少：一个有效果的样例、一个效果为零或不触发的样例、与同名叠加或百变模仿各一个交互样例。样例字段沿用 `GoldenScoresV111.json` 的结构（输入与期望输出）。
   - **`functions`（纯规则函数）**：
     - `windowCandidates`：输入周期（1–8）与已用减益编号列表，输出按 Ordinal 排列的候选编号（RULES_DELTA §2 第 1–3 步，含放宽）。至少覆盖：8 个周期各自的空列表；第 6、7 周期需要放宽到 d = 1 的情形；放宽到 d ≥ 2 的情形（构造已用列表）；放宽到“全部还没有的常规减益”的情形；第 8 周期。
     - `handDisableCandidates`：输入卡列（实例编号与存活标记）与本关失效名单，输出候选实例编号（§4.4）。
     - ~~`submissionDiceLimit`：输入提交栏容量、上一次提交颗数、独木桥是否生效，输出上限（§4.6）。~~ 2026-11-29 独木桥第二版（RULES_DELTA §3.5 末段、§4.6，用户决定“Redesign it again”）删除了 `ShrinkingSubmissions`，此项改为 `stageScoreAfter`：输入提交前的本关得分、这一手的得分（十进制整数串）与独木桥是否生效，输出提交后的本关得分（生效时取较大者，否则相加；精确比较，含超过 64 位的数）。登记见 `docs/specs/v112/TEST_CHANGES.md` 的 2026-11-29 一节。
     - `rollToll`：输入本手已投次数、过路费是否生效、金额，输出下一次投掷的费用（§4.2）；并给出“钱包 w 时这次投掷是否被拒绝”。
   - **`unlock`（钥匙串，遗留 L6）**：按 RULES_DELTA v111 §8（及 v1.1.2 未改动这一点）写一个只覆盖“撤回已锁定的骰子”的小状态模型，输入一手的状态（已锁顺序、是否已掷、免费撤回是否已用、是否有有效的回心转意来源、库存里每把钥匙串的剩余次数、徒手是否生效）和一串撤回命令，输出每条命令的结果（接受或拒绝及原因类别、使用的来源、撤回后的锁定顺序、每把钥匙串剩余次数、钥匙串是否离开库存）。至少覆盖：3 → 2 → 1 → 0 并离开库存、跨关保留（新关的同一状态里次数不变）、徒手禁用钥匙串但不禁用免费撤回、免费撤回先于钥匙串、多把钥匙串先用最早的、撤回后其余骰子保持原顺序、撤回最后一颗、没掷过时拒绝。
   - 文件头写：规则与配置文件的 SHA-256、你采用的读法摘要（指向 OPEN_READINGS）、字段说明 `fieldNotes`。
3. `evidence/v112/rules/golden-provenance.json`：规格与配置的 SHA-256、样例总数、按来源（旧输入各多少、新增多少）与按效果的覆盖计数、被剔除的旧输入清单（编号与原因）。
4. `tests/test_v112_golden.py`：`check` 一致性、样例总数下限、覆盖断言（每个新计分效果有生效与不生效样例；每个纯函数的上述情形都在）、手算断言（RULES_DELTA v112 §4.1–4.8 的每个“例”直接写成断言）。
5. 如果规格的某个“例”按规格正文算不出它写的数，这是规格的错误：记进 `W4_OPEN_READINGS.md` 并在报告里置顶，**不要让样例迁就那个数**。

## 不在范围内

- 不改任何游戏代码、C# 测试、旧样例文件、配置、生成器、规格。C# 一侧怎么读你的文件由协调者另做。
- 不做整局模拟、商店、存档恢复的样例。

## 环境与提交

- Windows PowerShell 5.1（没有 `&&`、`||`）。Python：`E:\anaconda3\python.exe`。git：`C:\Users\f\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\git\cmd\git.exe`（不在 PATH 上）。
- JSON 用 `encoding='utf-8'` 写、`'utf-8-sig'` 读。
- 仓库测试：`E:\anaconda3\python.exe -m unittest tests.test_v112_golden -v`。
- 分小块提交，只 `git add` 你自己的交付路径（上面 1–4 与 `docs/specs/v112/W4_OPEN_READINGS.md`）。提交信息写到临时文件（无 BOM）用 `git commit -F`，最后一行加 `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`。不推送、不切分支。提交前先 `git status`，确认没有把别人的改动带进去（同一个检出里协调者同时在改模拟器 `tools/balance_sim/`）。

## 最后的报告（中文）

1. 提交清单；四个交付各自的规模（代码行数、样例数）。
2. 样例来源统计与剔除清单的摘要。
3. `W4_OPEN_READINGS.md` 的条数，最需要协调者裁定的几条放前面；规格里算不对的“例”单独列出。
4. `verify`、`check` 与 `tests.test_v112_golden` 的实际运行结果。
5. 一句声明：你有没有读过独立性规则禁止的任何路径。如果误读了，说明读了什么、可能污染了哪些样例。
