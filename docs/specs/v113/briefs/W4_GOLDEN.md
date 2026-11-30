# W4 交接包：p1.1.3 独立参考实现与黄金样例

你是独立方。你的参考实现用来和游戏的 C# 规则互相检验，所以**独立性是这个工作包存在的全部理由**。协调者是主会话里的 Claude。请完整读完本文件再动手。

## 独立性规则（硬性）

- **不要读** `DicePrototype/Assets/Game/Core/**`、`DicePrototype/Assets/Game/UI/**`、`DicePrototype/Assets/Game/Runtime/**`、`DicePrototype/Assets/Game/Tests/**`、`tools/balance_sim/*.cs`、`docs/specs/v113/TEST_CHANGES.md`，也不要用搜索工具在这些路径里查任何东西。`git log`/`git show`/`git diff` 也不要看这些路径的改动。
- 期望值只能来自规格文本和配置数据。不许运行游戏代码或它的测试宿主来“看看它算出多少”。
- 规格有歧义或算不下去时：**不要去看实现**。把问题写进 `docs/specs/v113/W4_OPEN_READINGS.md`（问题、你采用的读法、理由、受影响的样例编号），按你认为最贴合规格文字的读法继续。协调者会裁定；规格改了以后你再重生成。

## 输入（可以读）

| 文件 | 用途 |
| --- | --- |
| `docs/specs/v113/RULES_DELTA.md` | p1.1.3 规则增量，本包的主要依据。§11 列了最小覆盖，§12 是协调者的歧义裁定 |
| `docs/specs/v113/UPDATE_PROPOSAL.md` | 设计来源，含“用户决定”U1–U6（规格优先；两者不一致时以 RULES_DELTA 为准并记进 OPEN_READINGS） |
| `docs/specs/v112/RULES_DELTA.md`、`docs/specs/v111/RULES_DELTA.md` 及它们引用的旧规格 | p1.1.2 的完整计分规则 |
| `DicePrototype/Assets/Game/Data/P0Config.json`（p1.1.3）与 `tools/v113_config.py` | 数值。配置版本不是 p1.1.3 时停下来报告 |
| `tools/v112_golden.py` | 上一代独立参考实现，同样只按规格写的。**从它复制出发**，再按 p1.1.3 规格改 |
| `DicePrototype/Assets/Game/Data/GoldenScoresV112.json` | 旧样例。**只用它们的输入**保证覆盖面不缩水；期望值是旧规则算的，不能沿用 |
| `tests/test_v112_golden.py` | 上一代样例的 Python 测试写法 |
| `tools/v08_session_vectors.py`、`docs/specs/v111/W3B2_NOTES.md`、`docs/specs/v111/RULES_DELTA.md` §9.1 | 商店货架抽卡与附魔的规则和上一代独立脚本的写法（只用于下面第 2 条的 `shelf` 部分） |

## 交付

1. `tools/v113_golden.py`：独立参考计分器、纯规则函数与样例生成器，命令 `verify | write | check`（含义同 `tools/v112_golden.py`）。
   - 计分器在 p1.1.2 之上实现 RULES_DELTA v113 §6：C157 宁缺毋滥、C158 回旋镖（`n` 的定义、封印骰不算、`n = 0` 不记因子）、留白与控制欲的乘法部分、一条龙（×3 与顺子骰再计）、一马当先再计 2 次、压轴好戏去掉占满条件、红色共鸣（门槛 `minRedGroup` 与再计 2 次）、精兵简政的新倍数。C78、C79 退役：输入里出现它们视为非法输入。
   - 配置检查按 v113 §9：150 张卡（C78、C79 退役，C157、C158 新增）、稀有度计数、唯一卡列表、`removedUpgradeIds = ["U07"]`、L5 的 `picks = 2`。
2. `DicePrototype/Assets/Game/Data/GoldenScoresV113.json`：样例文件。
   - **`cases`（计分）**：`GoldenScoresV112.json` 的每一个输入都在新规则下重算并收进来。输入里有 C78 或 C79 时剔除，并在来源记录里逐条列出；其余照原输入按新规则重算（C47、C64、C65、C69、C103、C142、C151 的旧样例期望值会变）。新增样例覆盖 RULES_DELTA v113 §11 里所有计分条目和 §6 的每个“例”。每个新计分效果至少：一个有效果的样例、一个不触发或为零的样例、与百变模仿一个交互样例、与凡人（B29）一个样例。
   - **`functions`（纯规则函数）**：
     - `handCapacity`：输入卡列（实例编号、卡牌编号、存活）、百变模仿绑定、本关失效名单、本手失效名单、首领减益编号、扩容符次数、是否调试，输出本手提交栏格数（§2）。覆盖：没有加格卡；缴械分别抽中增加提交、大量提交、简化提交、复制它们的百变模仿；扩容符后再抽中；窄门叠加；上限 8。
     - `handUpgradeLegal`：输入牌型或颜色编号、当前等级、永久骰数，输出是否可升级（§3）。覆盖 13 个牌型与 2 个颜色的满级 / 未满级，以及七豹子、八豹子、四对子、六豹子在永久骰数不够与刚好够时。
     - `altarGrowth`：输入被卖卡编号，输出成长值增量（§6.2，基础价 × `growthEvent`，不含附魔加价）。覆盖全部稀有度的几张卡。
     - `specialDiePipRanks`：输入全部永久骰的印刷点数（每颗 6 个），输出点数排名（§7：次数降序、点数降序；没出现的点数不排名；没有永久骰时排名只有 6）。
     - 继续保留 `GoldenScoresV112.json` 里仍属于 p1.1.3 规则的纯函数（窗口候选、手失效候选、`stageScoreAfter`、`rollToll`）并按新配置重算。
   - **`shelf`（商店货架）**：按 v111 RULES_DELTA §9.1（抽卡权重、低价保底、附魔按周期的票）与 p1.1.3 配置（卡牌顺序、出现权重、唯一卡），重算种子 1、0、20261030、4294967295 在第 1 周期与第 3 周期第一家商店的 4 张货架卡（`编号:附魔` 逗号连接）。商店随机流的初始状态是 `xorshift32(seed ^ 0xC8013EA4)`，抽票方法以 `tools/v08_session_vectors.py` 与 W3B2 记录为准。这 8 组向量会写进 C# 测试，替换上一代的值。
   - 文件头写：规则与配置文件的 SHA-256、读法摘要（指向 OPEN_READINGS）、字段说明 `fieldNotes`。
3. `evidence/v113/rules/golden-provenance.json`：规格与配置的 SHA-256、样例总数、按来源与按效果的覆盖计数、被剔除的旧输入清单（编号与原因）。
4. `tests/test_v113_golden.py`：`check` 一致性、样例总数下限、覆盖断言、手算断言（RULES_DELTA v113 §2 与 §6.1 的“例”直接写成断言）。
5. 规格的某个“例”按规格正文算不出它写的数，是规格的错误：记进 `W4_OPEN_READINGS.md` 并在报告里置顶，**不要让样例迁就那个数**。

## 不在范围内

- 不改任何游戏代码、C# 测试、旧样例文件、配置、生成器、规格。C# 一侧怎么读你的文件由协调者另做。
- 不做整局模拟、替换购买、特制骰子生成（随机流）、存档恢复的样例。

## 环境与提交

- Windows PowerShell 5.1（没有 `&&`、`||`；`R` 是 PowerShell 内置别名，不要拿来命名函数）。Python：`E:\anaconda3\python.exe`。git：`C:\Users\f\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\git\cmd\git.exe`（不在 PATH 上；提交可能要一两分钟，属正常）。
- JSON 用 `encoding='utf-8'` 写、`'utf-8-sig'` 读。
- 仓库测试：`E:\anaconda3\python.exe -m unittest tests.test_v113_golden -v`。
- 分小块提交，只 `git add` 你自己的交付路径（上面 1–4 与 `docs/specs/v113/W4_OPEN_READINGS.md`）。提交信息写到临时文件（无 BOM）用 `git commit -F`，最后一行加 `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`。不推送、不切分支。提交前先 `git status`，确认没有把别人的改动带进去（同一个检出里协调者同时在改测试与模拟器）。

## 最后的报告（中文）

1. 提交清单；四个交付各自的规模（代码行数、样例数）。
2. 样例来源统计与剔除清单的摘要。
3. `W4_OPEN_READINGS.md` 的条数，最需要协调者裁定的几条放前面；规格里算不对的“例”单独列出。
4. `verify`、`check` 与 `tests.test_v113_golden` 的实际运行结果；`shelf` 的 8 组向量原文。
5. 一句声明：你有没有读过独立性规则禁止的任何路径。如果误读了，说明读了什么、可能污染了哪些样例。
