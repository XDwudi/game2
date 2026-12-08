# W9R 任务书：V1.1.5 冻结版本独立只读复核

你是 V1.1.5 冻结版本的**独立复核者**。你没有参与本版开发。

- 本版实施方：
  - Claude 协调会话（规则、配置、界面、测试、冻结）；
  - Codex 的 W8A、W8B（美术）与 W9A、W9B（规则用例、交付脚本）会话；
  - W4、W5、W5B、W9C 子代理。
- 按 `AGENTS.md`，复核者只读。你分别给出**规格符合性**与**制作质量**两个结论，并核查实际运行的证据。
- 结论只有四种：通过、有缺陷、未完成、有理由的不适用。空返回、工具失败、零项检查都不能算通过。

## 1 冻结版本与输入

| 项 | 位置 |
| --- | --- |
| 冻结提交 | `codex/v1.1.5` 的 `d8f2debdfe7afa3ab2b9ac4a9517e8c0823603c1`。之后只有文档提交，`DicePrototype/`、`tools/`、`tests/` 不变；请用 `git diff --stat d8f2debd HEAD -- DicePrototype tools tests` 核对。此前作废的两个冻结点 `0969f915`、`e32d2a7f` 及其原因见 TEST_CHANGES 的运行记录与 DELIVERY，可一并检查处理是否得当。成品画面右下角的 “Development Build” 字样来自构建配置（`m_Development: 1`），V1.1.4 发行包相同 |
| 方案与验收条件 | `docs/specs/v115/UPDATE_PLAN.md`，§11 的 V115-* 各条，标“复核者”的由你判定 |
| 规则细则与读法 | `docs/specs/v115/RULES_DELTA.md`、`W4_OPEN_READINGS.md` |
| 用户的 CP1 决定 | `docs/specs/v115/CP1_DECISION.md`、`CP1_REVIEW.md`、`CP1_INDEX.json`（签署文件的散列） |
| 校准 | `docs/specs/v115/W6_CALIBRATION.md`、`evidence/v115/balance/` |
| 测试改动登记 | `docs/specs/v115/TEST_CHANGES.md`、`TEST_CHANGES_RULES.md`，含冻结的运行记录 |
| 美术 | `docs/specs/v115/W8B_REPORT.md`；`ArtSource/Art11/<风格>/illustrations/C159–C161/`；`tools/art_v11/install_manifests/v115-install.json`；开发记录 `docs/tasks/P0-V115.md` 中的协调者复核与裁切说明 |
| 冻结与交付的做法 | `docs/specs/v115/DELIVERY.md` |
| 门禁 | `evidence/v115/unity/build-gate.json`（绑定 NUnit、发现名单、PDB 核对、宿主与分辨率矩阵） |
| 宿主 | `evidence/v115/hosts/<本次目录>/hosts.json` |
| 分辨率矩阵 | `evidence/v115/review/matrices.json`，指向六份 `report.json` 与原图 |
| 构建与包 | `evidence/v115/unity/build-*.json`、`evidence/v115/packages/*.json`、`Releases/` 下的两个 ZIP |
| 成品回放 | `evidence/v115/replays/final/index.json` |

协调者会在交付时把以上实际路径与散列整理成一份 `artifacts/cache/v115/review/inputs.json`，你以它为准。

## 2 要做的

1. **逐条判定 §11 中由复核者负责的 V115-*。** R01–R06、D01–D07、U01–U03、T01、A01、S01、B01–B11、Z01–Z03，共 33 条。T02、A02、X01 归用户。
   - 每条写方法、看了哪些原件或运行结果、结论。
   - “复核者报告、用户判断”的 B07、B08、B10：核对报告与数据一致即可。用户已在 CP1 签署 B06 贴线（见 CP1_DECISION）。
2. **自己打开原图**，不要只看汇总：
   - 新局面板（矩阵 `01-new-run`）：六套风格，至少看 1280×720、1920×1080 与一个超宽或 4K 尺寸。核对五个选项不重叠、文字在框内、按整词断行、未解锁的置灰、同屏只有一个强调色按钮。
   - 三张新卡：六套风格的插画与紧凑图标，在商店、详情和紧凑槽里，取矩阵或回放的实图。
   - 牌型表里的散点行、颜色写成“牌型倍率”（U01）；计分明细（U02）。
   - 回放：一档六套风格、三档默认各一局；选难度的一步，以及通关后解锁下一档。
3. **复算**：
   - 用只读命令自己跑一遍：`python tools/v115_config.py --check`、`--diff-rules`（对照 RULES_DELTA 与方案 §4、§5），`python tools/v115_golden.py check`。
   - 抽查黄金样例的手算；配置里五档 24 关的目标与 1.5 倍高压。
   - 核对门禁里的 NUnit 数量与发现名单逐名一致（EditMode 8,211，两档 PlayMode 各 562）。
4. **测试改动**：抽查 `TEST_CHANGES.md` 的登记，例如 T-026、T-036、T-043、T-045。确认没有删测试、降阈值或缩范围来让测试通过；与本版无关的断言没有减少（Z02）。
5. **规则层源码**：`Core/Rules`、`Core/Session` 里没有方案否决的分支，包括小顺或大顺、再计加分、线性回旋镖、把顺子长度改成 4 的开关（R06）。

## 3 规矩

- **只读。**
  - 不改代码、配置、测试、证据、美术、文档、提交或审批记录。
  - 不运行 Unity、Blender、模拟器、构建或打包。
  - 可以运行不写仓库的检查命令：上面列出的，以及 `install_art.py --check`、`--batch … --check`、`v21_linebreak_words.py`、`v11_glossary_check.py`。
  - 临时文件只写 `artifacts/cache/v115/review/`。
- **唯一的交付文件**是 `evidence/v115/review/final.md`，格式照 `evidence/v114/review/final.md`：
  - 开头写两个结论与一句理由；
  - 表头写日期、冻结版本、复核者身份（你的会话 id）、实施方、独立性声明、版本绑定（配置散列、门禁散列）；
  - 然后是原图复验与发现（编号、复现方法、影响、原件链接），V115-* 逐条表，最后是剩余缺口。
- 发现缺陷时写清复现方法，不要自己修。macOS 真机启动、Gatekeeper、Metal 画面本版照旧没有条件验证，记为缺口，不当作通过。
- 不虚构任何运行、截图或结论。拿不准的写“未完成”并说明缺什么。

## 4 最后一条消息里报告

1. 两个结论。
2. 每个发现的一句话摘要。
3. `final.md` 的 SHA-256。
