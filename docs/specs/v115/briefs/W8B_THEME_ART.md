# W8B 任务书：三张新卡推广到另外五套风格，六套图标（Codex）

协调者：Claude。实施者：Codex（生图与美术流程）。分支 `codex/v1.1.5`：不要切换、不要提交、不要推送。

## 1 背景与输入

- V1.1.5 新增三张卡：C159 步步高升、C160 回音壁、C161 水涨船高。名称、卡面文字已写进 `DicePrototype/Assets/Game/Data/P0Config.json`。
- 用户 2026-12-07 在 CP1 签署（“Pass all”）：三张卡的名称，以及默认风格样张各自的 r03。审阅包见 `docs/specs/v115/CP1_REVIEW.md`；生成过程见 `ArtSource/AIConcepts/v115-newcards/REPORT.md`。
- 签署的默认风格原图已逐字节复制为生产源：`ArtSource/Art11/default/illustrations/<ID>/r03/`（含 `job.json`）。
  - 其中的 `record.json` 没有改，路径仍指向生成时的 `ArtSource/AIConcepts/v115-newcards/<ID>/r03/`。那时卡还不在配置里，所以 `content` 为空。
  - **默认风格不重画**，这三个文件夹不要改。
- 先例（照做，不另起一套）：V1.1.1 用同一条路加了 C154–C156、I13。读：
  - `docs/specs/v111/briefs/W8_ART.md` 与 `docs/specs/v111/W8_REPORT.md`；
  - `docs/specs/v11/W22A_SUBJECTS.md`；
  - `docs/specs/v11/W13A_CROPS.md`；
  - `tools/art_v11/`（`make_redraw_jobs.py`、`crops/make_crops.py`、`install_art.py`）；
  - `tools/art_gen/artgen.py`。
- 按 `AGENTS.md` 先读 `.agents/skills/game-art-production/SKILL.md`、`docs/art/STYLE_GUIDE.md`、`docs/art/AI_ART_PIPELINE.md`。

## 2 要做的

1. **主体表**：`ArtSource/Art11/subjects.json` 加 C159、C160、C161 三条，字段和写法照现有条目（如 C155）。
   - `subject` 取各自 `job.json` 的主体句，可以收紧措辞，只写物件、动作、关系。
   - `cues` 是必须保留的功能特征：
     - C159：骰子沿竹节一级比一级高；
     - C160：声波打到墙上折回骰子；
     - C161：船随水位升到刻度桩高处，下方有旧水位线。
   - `conflicts`、`notes` 写和相近旧卡的区别（W8A 列过：C29、C40、C107、C83、C08、C55、C66、C158、C65）。
   - `picture` 与 `pictureSha256` 指向上面的默认 r03 原图。
2. **五套风格的插画**（swiss、sancai、comic、deco、glass × 3 张 = 15 张）：
   - 用 `make_redraw_jobs.py` 写 job。主体参考必须是签署的默认 r03 原图，风格包用 `ArtSource/StyleKit/themes/<风格>/style_kit.json`。
   - 任务清单写到 `tools/art_v11/install_manifests/v115-<id>-jobs.txt`，格式同 `w8-c154-jobs.txt`。
   - 每次生成前跑 `artgen.py verify-kit`，不通过就停下报告。
   - 先完整做 **C159 的瑞士风格**一张作代表件，自检通过后再做其余 14 张。一次只生成一张，不并行。
   - 每张按 `AI_ART_PIPELINE.md` §5 自检。
   - INVALID_RUN 不得使用。同一缺陷最多重抽两次，之后改用编辑模式、重写主体，或列为未解决。
3. **图标**：六套风格各 3 个，共 18 个，默认风格也要。
   - 按 V1.1.1 W8 的实际做法裁切并烘焙：`make_crops.py` 的方法，必要时在其 `OVERRIDES` 写明理由。
   - 源图放 `ArtSource/Art11/<风格>/icons/icon_<ID>.png`，裁切表与审阅图放 `artifacts/cache/v115/art/`。
   - 默认风格用签署的 r03 原图。
4. **并排对照**：每张新图与同风格相邻的几张卡同尺寸并排，放 `artifacts/cache/v115/art/comparisons/<风格>/`。
5. **入库清单**：`tools/art_v11/install_manifests/v115-install.json`，格式同 `w8-install.json`。
   - 18 行（6 风格 × 3 张），`workPackage` 写 `W8B`，`rulesVersion` 写 `p1.1.5`，`removeAfterCoordinatorReview` 为空列表。
   - 默认风格三行的 `revision` 为 `r03`，`record` 为 `ArtSource/Art11/default/illustrations/<ID>/r03/record.json`。
   - 可以跑 `python tools/art_v11/install_art.py --batch tools/art_v11/install_manifests/v115-install.json --check` 并把结果写进报告。预计默认三行会因为记录里的路径是 AIConcepts 而被拒绝，协调者正在给安装工具加这一处的处理，你不要改 `install_art.py`。
6. **报告** `docs/specs/v115/W8B_REPORT.md`，内容包括：
   - 每张图的修订号、选用哪次、§5 清单逐项结论、LOOK 指标的原因、运行核对状态；
   - 对照图路径；
   - 额度：开始、结束、每张平均；
   - 遇到的环境问题；
   - 未解决或需要协调者或用户决定的事。
   - 如实写；不要把任何图称为“通过验收”。

## 3 规矩

- 只在这些位置新建或修改：
  - `ArtSource/Art11/{swiss,sancai,comic,deco,glass}/illustrations/{C159,C160,C161}/`；
  - `ArtSource/Art11/*/icons/icon_{C159,C160,C161}.png`；
  - `ArtSource/Art11/subjects.json`（只加这三条）；
  - `artifacts/cache/v115/art/`；
  - `tools/art_v11/install_manifests/v115-*`；
  - `docs/specs/v115/W8B_REPORT.md`。
- 不写 `DicePrototype/**`。入库、Unity 导入、字体与测试由协调者做。
- 不运行 Unity、Blender、模拟器或其他重负载。
- 不改代码、配置、规格、测试、风格包、锚点和别的卡的美术。
- 同一检出里协调者在改 `DicePrototype/Assets/Game/`、`tools/v21_*`、`tools/v115_*`、`tools/art_v11/install_art.py` 和 `docs/`（本报告除外），不要碰。
- 额度：先查当前可用额度。不够做完时，按“C159 五套 → C160 五套 → C161 五套 → 图标”的顺序做到哪算哪，写清做了哪些。不要为省额度降低自检标准。
- 生图不可用时停下，在报告里写明原因。

## 4 最后一条消息里报告

1. 做完了哪些（卡 × 风格），没做的及原因。
2. 代表件的自检结论和你做的调整。
3. 额度消耗。
4. 入库清单位置与 `--check` 的输出。
5. 需要协调者或用户决定的事。
