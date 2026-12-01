# W9 独立只读复核：p1.1.3-rc.1 发布前

## 你的身份与边界

- 你是独立复核者。没有参与 V1.1.3 的实现，也不与实施者共用上下文。
- **只读**：
  - 可写的只有 `evidence/v113/review/`（报告与你自己的核对脚本、输出），以及你的会话临时目录。
  - 不改游戏代码、配置、测试、验收标准、交付脚本、任务文件或 STATE，不提交，不推送。
  - 不启动 Unity 编辑器。
  - .NET 测试宿主会写文件：规则宿主改写被跟踪的 `evidence/v05/rules/nunit-managed-report.json`（先备份、跑完还原并核对哈希）；会话宿主给它一个临时目录参数；表现宿主写出的 `managed-*.json` 移到临时目录。
- 输入版本：
  - 冻结提交写在 `evidence/v113/unity/build-gate.json` 的 `sourceCommit`（协调者预计是 `72c6e360`，以门禁为准），分支 `codex/v1.1.3`。
  - 规则 p1.1.3，存档结构 10，美术 art1.1.3，Unity 6000.6.7f1（Mono）。
  - 冻结之后的提交只许改文档与证据，不许改 `DicePrototype/Assets`、`Packages`、`ProjectSettings`。你要核对这一点。
- git 不在 PATH 上：`C:\Users\f\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\git\cmd`，调用 git 的 Python 工具也要先把它加进 PATH。Python 是 `E:\anaconda3\python.exe`。
- 不得把空返回、工具失败或零项检查算作通过。每条结论注明依据：文件路径、命令及其输出，或你亲看的图片。区分“通过 / 有缺陷 / 未完成 / 有理由的不适用”。

## 先读

1. `AGENTS.md`、`docs/STATE.md` 顶部 V1.1.3 一节、`docs/tasks/P0-V113.md`（工作包、验收契约 BZ-01 至 BZ-11 的调整）。
2. 验收条件全文：`docs/specs/v113/UPDATE_PROPOSAL.md` 第 8.1 节（BZ-01 至 BZ-11）与“用户决定”一节（U1–U6）；任务文件“验收契约”的调整。
3. 规则规格 `docs/specs/v113/RULES_DELTA.md`（§12 的 A01–A11 是实现裁定）。
4. 实施备注：`docs/specs/v113/W6_CALIBRATION.md`（校准轮次、BZ-06/07/08/09 的数字）、`W4_OPEN_READINGS.md`、`TEST_CHANGES.md`（逐条改写或退役的测试，含冻结前 PlayMode 的 28 条失败与归因）。

## 已由用户决定或交由用户，不要重新判

- U1–U6（2026-11-30）：首领宝物不做；宁缺毋滥 ×2 起、永久骰比初始每少 1 颗 +1、最多 ×5；回旋镖每次重复计分 ×1.1（含表里如一），不加全局回响；灌铅保持稀有、价格 +1；其余按方案推荐。
- 新卡沿用被取代卡的插画（方案 D5 的推荐，U5 采纳）。
- BZ-07（后期上限情景只有 W05 够到终局目标；再计流派 0 级成型只到第 4 关）与 BZ-08（特制骰子领取率约 66%，目标 70%）已照实记录、报告用户，按契约不改阈值；是否加强等试玩后由用户定。你核对数字是否属实即可。
- BZ-06：牌型提升（静态情景量不出）、灌铅（×1.29，U4 保持稀有）两张没到 ×1.5，已记录。
- BZ-11 真人试玩归用户。macOS 真机启动没有结果，照旧记为缺口，不算失败。

## 复核项

### A. 冻结证据

- 读 `evidence/v113/unity/build-gate.json`，确认：
  - 身份字段是 p1.1.3、art1.1.3、存档结构 10、Unity 6000.6.7f1、Mono，`sourceCommit` 是冻结提交。
  - 期望数量是 EditMode 7640、PlayMode 391。
  - 三份 NUnit 报告是 1 份 EditMode 加 2 份 PlayMode（1920×1080 与 1280×720）。
- 用你自己的脚本解析这三份 XML：叶子用例数、通过数，失败、跳过、不确定都为 0，没有重名，名字集合等于发现清单；两份 PlayMode 报告的实际分辨率与标称一致（例如 `PLAY_ART07_CardReadability_ThreeFontsAtActual720Or1080` 的输出）；报告的 SHA-256 与门禁记录一致。
- 绑定文件（`*.binding.json`）：started 与 finished 两份快照的文件哈希与冻结提交中同一路径的 blob 一致。至少全量比一份，另两份可抽样。
- PDB 审计文件 `mismatches` 为 0，五个程序集齐全；源文件校验和对冻结 blob 重算。
- `git diff --stat <冻结提交> HEAD -- DicePrototype/Assets DicePrototype/Packages DicePrototype/ProjectSettings` 为空。
- `evidence/v113/unity/` 下还有不进门禁的运行（冻结前 PlayMode、字体测试等），核对 TEST_CHANGES 的记载与这些报告是否相符。

### B. 安装包

- 读 `evidence/v113/packages/` 下的收据与构建报告。
- 把 Windows 和 macOS 两个 zip 各解压到你的临时目录（不要解到仓库里），核对：包内构建身份与门禁一致；包内配置与冻结提交的 `P0Config.json` 一致；文件清单、大小与 SHA-256 与收据一致；玩家说明里的版本号是 p1.1.3（`docs/PLAYER_README_V113.txt`）；macOS `Info.plist` 的 `CFBundleShortVersionString` 是 1.1.3；macOS 资源封印照前两版复核的做法核对。

### C. 实机回放与画面

- 读 `evidence/v113/replays/final/index.json`：六套主题都有记录、都走完全部步骤、终局阶段与最终关和轨迹一致、日志错误为 0、包的 SHA-256 与 B 项一致、轨迹的规则版本是 p1.1.3。
- 亲看截图。至少每套主题看：开局对局、首领关、商店、关末结算、终局。再专门看本版的新画面（回放里没有的，看冻结提交两档 PlayMode 生成的截图并写明来源，文件时间落在门禁报告的运行区间内）：
  - 满骰时商店新骰子的价格按钮写“替换”（`artifacts/cache/v11/w24/screens/<size>/<theme>/<pct>/shop-full.png`）；
  - 替换选骰面板 S1、S3（`artifacts/cache/v113/replace/<size>/`）；
  - 满骰时的特制骰子战利品页（`loot-full-dice-replace.png`）与 150% 字号下的说明栏（`artifacts/cache/v11/w15/loot-coverage/`）；
  - 新卡宁缺毋滥、回旋镖的卡面与插画（卡牌图库或商店截图）。
- 逐张检查：文字截断或单字成行、角标盖住图标、占位图或缺图、数字读数与轨迹或存档矛盾。写明你看了哪些文件。

### D. 规则与数值（BZ-01 至 BZ-10）

- 自己重跑并记录数字：
  - 规则宿主、会话宿主、表现宿主（协调者最近的数字：规则 4,294、会话 643；表现宿主由你报告）。
  - Python：`python -m unittest discover -s tests -v`（要整套通过），单独报告 `tests.test_v113_golden`。
  - 黄金样例：`python tools/v113_golden.py check`。
  - 模拟器对拍：`dotnet tools/balance_sim/bin/Release/net10.0/BalanceSim.dll verify --n <你选的次数>`（先 `dotnet build tools/balance_sim -c Release`）。
- 核对 W6_CALIBRATION 引用的定稿运行（`evidence/v113/balance/run_t3_1500` 等，照惯例不提交，在工作区里）：文件里记录的配置哈希等于冻结提交 `P0Config.json` 的哈希（若冻结后配置文字有改动，说明差在哪里、是否影响模拟）。文件很大，用短脚本按需读字段。
- 规定的 300 局（种子 5000–5299）自己跑一遍 `run --first 5000 --seeds 300 --threads 8`，和登记的结果比（29.0%、首领关占失败 40.4%）。
- 逐条给出 BZ-01 至 BZ-10 的结论与依据；BZ-11 记为待用户。BZ-04（U07 任何来源都抽不到）用配置与代码检查；BZ-01（缴械与提交栏）、BZ-02（升级报价稳定）、BZ-03（满骰替换）结合黄金样例、会话测试与 PlayMode 测试。

### E. 发布说明核对

- 逐句对照 `docs/RELEASE_NOTES_V113_RC1.md` 里玩家能看到的说法与冻结提交的 `P0Config.json`、`RULES_DELTA` 是否一致：两张新卡的数值；九张改动卡的新旧说法；五张降级卡的稀有度与价格；特制骰子四种模板与“3 选 2”；“随机变形”删除；缴械与七豹子两个修复；目标分（第 24 关 1,720 万 → 3,200 万，前三关不变，模拟数字）；已知问题三条是否属实。
- 说法不准确就列出原句和事实。包大小由协调者在你交报告后再填，不算缺陷。

### F. 结论

- 分开给两个结论：**规格符合性**（对照 BZ 条件与任务契约）和**制作质量**（安装包、画面、文字、证据链）。
- 列出缺陷，每条写严重程度：阻塞本次预发行，或可以带着发布、在说明里写明。写清复现路径或证据位置。
- 写一段“没有检查到的东西”。

## 交付

- 报告写成 `evidence/v113/review/final.md`，用中文。
- 报告第一段写清：冻结提交、复核时间、你实际运行过的命令及其结果数字、两个总结论。
- 核对脚本放 `evidence/v113/review/scripts/`，输出放 `evidence/v113/review/out/`（大文件不要放进去）。
- 交回时简短汇报：两个结论、阻塞项、非阻塞缺陷、未检查项。
