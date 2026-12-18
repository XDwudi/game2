# W8a 交接包：CP1 之前的默认风格美术与字体文字

你是实施者。协调者是主会话里的 Claude。请完整读完本文件再动手；事实以仓库文件为准，发现矛盾先停下列出。

## 位置

W7 的四包界面都已验收。方案 §9.5 的 W8 分两段：CP1 之前只做**默认风格**，CP1 签署后才推广到另外五套风格。本包是前一段，做完就出 CP1 审阅包。

## 目标

1. **“钻石升级”（L7）的战利品插画**，默认风格一张。现在 L7 没有插画：战利品卡与选卡页的右侧是一个写着“钻”的空框，`tests/test_v11_loot_jobs.py` 用 `ART_PENDING = {"L7"}` 标着，`PLAY_V17_DefaultLootIllustrationsInReceiptAndPicker` 因为只认 L1–L6 而失败。
2. **无尽入口的图**，默认风格一张，放进通关画面的“无尽模式”一块（W7a 做的块现在只有文字与按钮）。
3. **字表与断行**：本版的新字（骰组名、钻石、唯一、无尽、止步、亿、万亿等）重生成标题字表、粗体字表并重建静态字图；断行词表补新词；术语检查的规则读到骰组名。`tests/test_v21_title_chars.py` 的 5 项已知失败要因此消失。

## 先读

1. `AGENTS.md`、`docs/STATE.md` 最上面的 V1.1.6 一节、[DEV_PLAN.md](../DEV_PLAN.md) §9.5。
2. 美术：`.agents/skills/game-art-production/SKILL.md`（照它做），`docs/art/STYLE_GUIDE.md`（尤其 §4 插画规范、§4.4 主体描述的写法、§4.5 禁止），`docs/art/AI_ART_PIPELINE.md`（§4 调用、§5 审查清单、§7 文件与命名），`ArtSource/StyleKit/style_kit.json`。
3. 现有战利品插画的做法：`ArtSource/Art11/loot_subjects.json`（L1–L6 的主体）、`tools/art_v11/make_loot_jobs.py`、`ArtSource/Art11/default/loot/`、`DicePrototype/Assets/Art/Art11/Loot/illustration_L*.png`，以及它们在游戏里怎么被绑定与显示（找到 L1–L6 的接入点，L7 照做）。安装工具 `tools/art_v11/install_art.py` 与 `tools/art_v11/install_manifests/`（V1.1.5 的 `v115-install.json` 是最近的例子）。
4. L7 的含义：配置 `lootKinds` 的 L7（名称、说明），[RULES_DELTA.md](../RULES_DELTA.md) §4。
5. 界面：[W7A_NOTES.md](../W7A_NOTES.md)（通关画面的无尽一块，`UI/GameApp.Endless116.cs`）、[W7B_NOTES.md](../W7B_NOTES.md)（钻石升级选卡与 L7 卡的占位）。
6. 字体与断行：`tests/test_v21_title_chars.py`、`tests/test_v21_linebreak_words.py`，`DicePrototype/Assets/Game/Fonts/Themes/title_chars.txt`、`bold_chars.txt`，生成它们的工具（从测试与 `tools/v11_text/` 找到），`tools/v11_text/glossary_rules.json` 的 `configFields`，`UI/LineBreak21.cs` 与断行词表；V1.1.5 时怎么重生成字表、重建静态字图（`docs/specs/v115/` 与 `docs/tasks/P0-V115.md` 里有记录）。[M1A_NOTES.md](../M1A_NOTES.md) §5、[W7D_NOTES.md](../W7D_NOTES.md) §6 列了缺的字与词。

## 要做的

**L7 插画**

- 在 `loot_subjects.json` 加 L7 的主体（照 STYLE_GUIDE §4.4：只写物件、动作、关系，不写颜色；与 L1–L6 同一种写法，带 `cues`、`avoid`、`function`）。它要让人在小尺寸下认出“把一张卡升级”，不要画成钻石珠宝广告；不烘焙文字、星标或数字。
- 生成 job，`artgen verify-kit` 通过后 `artgen generate`；记录 `runValid` 为真才算候选。按审查清单逐项看；同一缺陷最多重抽两次，之后改用编辑或重写主体。整个包的生图次数控制在 8 次以内（两张图各最多 4 次），超了先停下报告。
- 装进游戏（默认风格的位置），去掉 `ART_PENDING` 里的 L7；L7 在战利品卡、选卡页、关卡卡的战利品行显示插画，不再是“钻”框。

**无尽入口的图**

- 一张小插画，主体是“通关之后继续往下走”的意象（例如一道通往更深处的台阶或门），同样走 artgen 与审查清单，同样不带文字。
- 放进通关画面“无尽模式”一块的左侧，块的大小与位置不变（W7a 的 `EndlessOfferRect116`），说明文字随之右移，1080p 与 720p 都不压字、不截断。

**字表与断行**

- 术语规则的 `configFields` 加上起始骰组的名称与说明；重生成标题字表与粗体字表，并在编辑器里重建静态字图（照 V1.1.5 的做法）。新字至少包括：骰组名（准、赤、阶、梯、海…）、钻、石、唯、无尽、止步、组、纪录、亿、万、约，以及 W2T 的钻石文字、W7 各包界面文字里新出现的字；以工具生成的结果为准。
- 断行词表补“无尽”“止步”“钻石”“亿”“万亿”“亿亿”等，让数字与单位、词不在行尾拆开；W7d 截图里赤红骰组的说明在“1、2、”处断行，修好它（数字列举不拆）。
- `python -m unittest tests.test_v21_title_chars tests.test_v21_linebreak_words` 全过。

## 范围（可写路径）

- `ArtSource/Art11/loot_subjects.json`、`ArtSource/Art11/default/loot/L7/**`、`ArtSource/Art11/default/endless/**`（新建，无尽入口图的 job 与 rNN）。
- `DicePrototype/Assets/Art/Art11/Loot/illustration_L7.png`（与 .meta）、无尽入口图在游戏里的位置（照默认风格同类图的放法，写明）。
- `tools/art_v11/**`（装图清单与必要的小改）、`tests/test_v11_loot_jobs.py`（去掉 `ART_PENDING` 的 L7）。
- `DicePrototype/Assets/Game/Fonts/**`（字表与重建的静态字图；`DiceChineseFallback.asset` 仍然每次运行前后还原，不提交）、`tools/v11_text/**`、断行词表所在的文件。
- `DicePrototype/Assets/Game/UI/**`（L7 插画的绑定、无尽一块的图、断行）、`DicePrototype/Assets/Game/Tests/PlayMode/**`、`DicePrototype/Assets/Game/Tests/EditMode/Presentation/**`。
- `docs/specs/v116/W8A_NOTES.md`、`docs/specs/v116/TEST_CHANGES.md` §4 新增 W8a 一节；`evidence/v116/ui/w8a/`（截图）。

## 不在范围内

- 另外五套风格的 L7 与无尽图（CP1 之后）。`PLAY_V23_ThemedLootInReceiptAndPicker`（五套风格）在那之前仍会失败，不要改它的期望。`PLAY_W22I_04_ThemeArtLoadTimeAndTextureMemory`、`PLAY_W22I_05_SwitchingStylesReleasesThePreviousStylesArt` 同样断言战利品恰好 L1–L6（12-18 的 PlayMode 全量里失败）：查清它们要的是默认风格还是六套风格的 L7；默认风格有了 L7 就能过的，按 `PLAY_V17` 的规矩改为 L1–L7 并登记；要六套风格才能过的，留到推广时，写明原因。
- `Core/**`、配置、生成器、卡面目录、规格文档、`ArtSource/StyleKit/**`（锚点与 kit 的改动由用户决定）。
- 钻石卡框、重复卡提醒等固定几何件（W7 已用代码画，观感在 CP1 定）。

## 改动既有断言的规矩

`PLAY_V17` 断言战利品恰好 L1–L6：默认风格有了 L7 插画后改为 L1–L7（依据 RULES_DELTA §4），写进 TEST_CHANGES。字表重生成后若有钉着字数或字表散列的断言，照实更新并逐条登记。其余既有断言不改；要改先问协调者。

## 验收

| 编号 | 条件 | 方法 |
| --- | --- | --- |
| W8A-1 | L7 插画：`record.json` 的 `runValid` 为真，审查清单 A–D 逐项写结论（LOOK 项写原因）；装进游戏；战利品卡、选卡页、关卡卡战利品行在 1080p 与 720p 看得见；`tests.test_v11_loot_jobs` 全过；`PLAY_V17` 两档都过 | 记录、Python、PlayMode、截图 |
| W8A-2 | 无尽入口图：同样的生成记录与审查；通关画面的无尽一块在 1080p 与 720p 不压字、不截断；`PLAY_W7A_` 四个用例两档都过 | 记录、PlayMode、截图 |
| W8A-3 | 字表与断行：`tests.test_v21_title_chars`、`tests.test_v21_linebreak_words` 全过；静态字图重建；赤红骰组说明不在数字列举中间断行 | Python、PlayMode、截图 |
| W8A-4 | 回归：三个验证宿主全过；Unity EditMode 全量只有已知的 2 项失败；PlayMode：本包新用例与受影响的既有用例（战利品、通关画面、字形与断行、新局面板）1080p 与 720p 都过（已知的 `PLAY_V23` 写明原因）；术语检查不增加条目 | 运行记录 |
| W8A-5 | 给 CP1 的截图（1080p 与 720p 各一张）：L7 的战利品卡与选卡页、通关画面的无尽一块、新局面板（断行修好后） | `evidence/v116/ui/w8a/` |

## 环境与限制

- 同 `docs/specs/v116/briefs/M1A_RULES_CORE.md` 的“环境”一节。另外：
  - 生图走 `python tools/art_gen/artgen.py`，经本机 Codex CLI；先看 `codex login status` 与 `image_generation` 是否可用，不可用就停下报告，不要换路线、不要改走付费接口。生图会用到用户的额度，控制在上面写的次数内。
  - PlayMode 只能窗口运行：`powershell -File tools/unity_windowed_tests.ps1 -GameView 1920x1080 -Filter "<名字片段,逗号分隔>" -Log <日志>`，720p 用 `-GameView 1280x720`。PlayMode 运行期间不生图。
  - 每次 Unity 运行前后 `git checkout -- DicePrototype/Assets/Game/Fonts/DiceChineseFallback.asset`；规则宿主会改写 `evidence/v05/rules/nunit-managed-report.json`，提交前 `git checkout --` 它；别的包的截图被受影响用例重写时，提交前还原。
  - 截图前确认没有在淡入淡出的弹窗、提示条或演出层，并断言这一点。不跑 PlayMode 全量。同一时间只有你在用这个 Unity 工程。
- 做完一块就提交（只加自己的路径），不推送、不切分支。用量不够时停在干净的提交上，把做完的与没做的写进 W8A_NOTES。只结束你自己启动的进程。

## 最后的报告（中文）

1. 提交清单与每一块做了什么。
2. 两张图各生成了几次、用了哪一次、审查清单的结论（含不满意之处）；图的路径。
3. 验收表逐条的实际结果（命令、通过数；没跑的写“未运行”及原因）。
4. 改动的既有断言（详表在 TEST_CHANGES §4）。
5. 字表新增了哪些字、断行词表新增了哪些词。
6. 给 CP1 与五套风格推广的提醒。
