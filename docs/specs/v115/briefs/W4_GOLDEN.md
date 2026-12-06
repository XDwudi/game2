# W4 交接包：p1.1.5 独立参考实现与黄金样例

你是独立方。你的参考实现用来和游戏的 C# 规则互相检验，所以**独立性是这个工作包存在的全部理由**。协调者是主会话里的 Claude。请完整读完本文件再动手。

## 独立性规则（硬性）

- **不要读** `DicePrototype/Assets/Game/Core/**`、`DicePrototype/Assets/Game/UI/**`、`DicePrototype/Assets/Game/Runtime/**`、`DicePrototype/Assets/Game/Tests/**`、`DicePrototype/Assets/Game/Editor/**`、`tools/balance_sim/**`（含 `.cs` 与 `.py`）、`artifacts/cache/v115/**`（那里有一份试算用的规则实现副本）、`docs/specs/v115/TEST_CHANGES.md`，也不要用搜索工具在这些路径里查任何东西。`git log` / `git show` / `git diff` 也不要看这些路径的改动。
- 期望值只能来自规格文本和配置数据。不许运行游戏代码或它的测试宿主来“看看它算出多少”。
- 规格有歧义或算不下去时：**不要去看实现**。把问题写进 `docs/specs/v115/W4_OPEN_READINGS.md` 表格末尾（编号 G-01 起：问题、你采用的读法、理由、受影响的样例编号），按你认为最贴合规格文字的读法继续。协调者会裁定；规格改了以后你再重生成。

## 输入（可以读）

| 文件 | 用途 |
| --- | --- |
| `docs/specs/v115/RULES_DELTA.md` | p1.1.5 规则增量，本包的主要依据。§12 与 `W4_OPEN_READINGS.md` 是已定的读法 |
| `docs/specs/v115/UPDATE_PLAN.md` §4、§8.1 | 设计来源与样例覆盖要求（两者不一致时以 RULES_DELTA 为准并记进 OPEN_READINGS） |
| `docs/specs/v113/RULES_DELTA.md`、`docs/specs/v112/RULES_DELTA.md`、`docs/specs/v111/RULES_DELTA.md` 及它们引用的旧规格 | p1.1.4（= p1.1.3 规则）的完整计分规则 |
| `DicePrototype/Assets/Game/Data/P0Config.json`（p1.1.5）与 `tools/v115_config.py` | 数值。配置版本不是 p1.1.5 时停下来报告 |
| `tools/v113_golden.py` | 上一代独立参考实现，同样只按规格写的。**从它复制出发**，再按 p1.1.5 规格改 |
| `DicePrototype/Assets/Game/Data/GoldenScoresV114.json` | 上一版样例（与 V113 只差版本头）。**只用它们的输入**保证覆盖面不缩水；期望值是旧规则算的，不能沿用 |
| `tests/test_v113_golden.py` | 上一代样例的 Python 测试写法 |
| `tools/v08_session_vectors.py`、`docs/specs/v111/W3B2_NOTES.md`、`docs/specs/v111/RULES_DELTA.md` §9.1 | 商店货架抽卡规则（只用于 `shelf`） |

## 交付

1. `tools/v115_golden.py`：独立参考计分器、纯规则函数与样例生成器，命令 `verify | write | check`（含义同 `tools/v113_golden.py`）。
   - 计分器在 p1.1.4 之上实现 RULES_DELTA v115 §2–§7：散点成为可升级牌型（H 的散点项）、颜色从加成区移进 H、新牌型表、C29 叠加与所需长度、最长连续段 L、50 张改动卡、三张新卡 C159–C161、成长类别与“用成长前的值计分”、成长计划（哪些真实实例长多少，含 C148 的 r × 10 与 C161 的 25 × g）、再计事件与 C160、首领减益的连带（§7）。
   - 配置检查按 v115 §9：153 张卡（C159–C161 新增）、稀有度计数 29 / 92 / 32、唯一卡列表加 C159、14 个牌型含 `scatter`、颜色数值、`difficulties` 五档（§8.2 的全部校验条件）、`stages[]` 没有目标字段。
2. `DicePrototype/Assets/Game/Data/GoldenScoresV115.json`：样例文件，**结构与 `GoldenScoresV114.json` 相同**（同样的顶层键、`cases` / `functions` / `shelf` 的字段与字段名），只改版本相关的头字段：`schema` 改为 `v115-golden-1`，配置版本 p1.1.5。若新规则需要新的期望字段（例如 H 的散点项与颜色项、L、Lreq、再计事件数、C160 的基础分），**加字段而不是改已有字段的含义**，并在 `fieldNotes` 里说明。
   - **`cases`（计分）**：`GoldenScoresV114.json` 的每一个输入都在新规则下重算并收进来（快照里的配置版本改为 p1.1.5；保留原编号与来源标签，便于对照）。输入在新配置下不合法时剔除，并在来源记录里逐条列出原因。新增样例至少覆盖 UPDATE_PLAN §8.1 的清单：散点各等级；颜色在 H 里（含被 NoRed / NoBlue 取消、C18 两项相加）；50 张改动卡与 3 张新卡各至少一条触发与一条不触发（有边界的再加一条边界）；成长卡“用成长前的值”与成长计划；简单顺子 0–3 张 × 连续段 2–6；步步高升配一条龙、回旋镖；观众席上限的边界（留池 0 / 2 / 3 / 7 颗、百变模仿）；回音壁配封印骰与 BaseAddHalf；“恰好”条件的葫芦与四条；RULES_DELTA §12 R-01…R-13 每条至少一个样例；§7 每条减益与新规则的交互至少一个样例。
   - **`functions`（纯规则函数）**：保留 `GoldenScoresV114.json` 里的各类函数并按新配置重算（`handUpgradeLegal` 现在有 14 个牌型含 `scatter`）。新增 `requiredStraightLength`：输入 C29 生效来源数 k（0–4），输出所需长度（§3.1）。
   - **`shelf`（商店货架）**：同 v113 的 8 组向量（种子 1、0、20261030、4294967295 × 第 1 周期与第 3 周期第一家商店），按 p1.1.5 配置（153 张卡、唯一卡加 C159）重算。
   - 文件头写：规则与配置文件的 SHA-256、读法摘要（指向 OPEN_READINGS）、字段说明 `fieldNotes`。
3. `evidence/v115/rules/golden-provenance.json`：规格与配置的 SHA-256、样例总数、按来源与按效果（按卡）的覆盖计数、被剔除的旧输入清单（编号与原因）。
4. `tests/test_v115_golden.py`：`check` 一致性、样例总数下限、覆盖断言（50 + 3 张卡各有触发与不触发）、手算断言（RULES_DELTA v115 §5 C159 的例子、§4.3 C148 的例子、R-12 的例子直接写成断言）。
5. `docs/specs/v115/W4_NOTES.md`：做法、读法、与 v113 参考实现的差异清单、剔除清单摘要、仍需协调者裁定的点。
6. 规格的某个“例”按规格正文算不出它写的数，是规格的错误：记进 `W4_OPEN_READINGS.md` 并在报告里置顶，**不要让样例迁就那个数**。

## 不在范围内

- 不改任何游戏代码、C# 测试、旧样例文件、配置、生成器、规格正文（`W4_OPEN_READINGS.md` 只在表格末尾追加 G- 行）。C# 一侧怎么读你的文件由协调者另做。
- 不做整局模拟、会话级事件（千锤百炼的卡牌改骰面成长、囤积居奇的用道具成长、难度解锁）、随机流、存档恢复的样例。

## 环境与提交

- Windows PowerShell 5.1（没有 `&&`、`||`；`R` 是 PowerShell 内置别名，不要拿来命名函数）。Python：`E:\anaconda3\python.exe`。git：`C:\Users\f\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\git\cmd\git.exe`（不在 PATH 上；提交可能要一两分钟，属正常）。
- JSON 用 `encoding='utf-8'` 写、`'utf-8-sig'` 读。
- 仓库测试：`E:\anaconda3\python.exe -m unittest tests.test_v115_golden -v`。
- 分小块提交，只 `git add` 你自己的交付路径（上面 1–5 与 `docs/specs/v115/W4_OPEN_READINGS.md`）。提交信息写到临时文件（无 BOM）用 `git -c maintenance.auto=false -c gc.auto=0 commit -F <文件> -- <路径>`，最后一行加 `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`。不推送、不切分支。提交前先 `git status`，确认没有把别人的改动带进去（同一个检出里协调者同时在改代码、测试与模拟器）。如果 git 报 `index.lock` 存在，等 30 秒再试，不要删它。
- 不要运行 Unity、模拟器或其他重负载进程。

## 最后的报告（中文）

1. 提交清单；交付各自的规模（代码行数、样例数）。
2. 样例来源统计与剔除清单的摘要。
3. `W4_OPEN_READINGS.md` 新增的条数，最需要协调者裁定的几条放前面；规格里算不对的“例”单独列出。
4. `verify`、`check` 与 `tests.test_v115_golden` 的实际运行结果；`shelf` 的 8 组向量原文。
5. 一句声明：你有没有读过独立性规则禁止的任何路径。如果误读了，说明读了什么、可能污染了哪些样例。
