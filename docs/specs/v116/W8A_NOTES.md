# V1.1.6 W8a 说明：默认风格的 L7 与无尽入口插画、字表与断行

任务书：[briefs/W8A_DEFAULT_ART_TEXT.md](briefs/W8A_DEFAULT_ART_TEXT.md)。开工提交 `7b535ee31`，分支 `codex/v1.1.6`。依据：[RULES_DELTA.md](RULES_DELTA.md) §4，[DEV_PLAN.md](DEV_PLAN.md) §9.5，[W7A_NOTES.md](W7A_NOTES.md)、[W7B_NOTES.md](W7B_NOTES.md)、[W7D_NOTES.md](W7D_NOTES.md) §6，[M1A_NOTES.md](M1A_NOTES.md) §5，[W2T_NOTES.md](W2T_NOTES.md) §7。没有改规则核心、会话、配置、生成器、卡面目录、规格文档与 `ArtSource/StyleKit/**`。插画都是 CP1 之前的候选，没有人选定；字与断行的结果按工具生成。

## 1 提交

| 提交 | 内容 |
| --- | --- |
| `eaaf3f489` | 字表与断行：术语规则读骰组名与说明；钻石文字进字表与断行语料；标题、粗体字表重生成，粗体与四套标题字图重烘；断行器的大数单位与“带单位的数字列举”；词表加 6 个词；EditMode `V116LineBreakTests`；`test_v11_glossary_check` 的钉值 |
| `5955efa74` | 两张插画：L7 的主体、job 与三次运行，无尽入口的 job 与一次运行；安装工具（按风格的奖励种类、`--endless`）；游戏内的两张 PNG 与 `.meta`；场景绑定与 `V11Setup`；通关画面无尽一块的图；Python、EditMode、PlayMode 的钉值与新用例 |
| 之后的提交 | 本文、TEST_CHANGES §4 的 W8a 一节、`evidence/v116/ui/w8a/` 的截图 |

## 2 任务书与仓库不一致的地方（先列出，再按下面的做法继续）

| 编号 | 任务书 | 仓库的事实 | 做法 |
| --- | --- | --- | --- |
| X-01 | 可写路径没有场景与编辑器脚本 | 默认风格的战利品图绑在 `Scenes/Bootstrap.unity` 的 `GameApp.lootIllustrations15`（`Editor/V11Setup.cs` 写入），运行时只能从这里拿到；`PLAY_V17` 断言这个数组里有 `illustration_L7` | 场景只加两行：数组末尾加 L7 的引用，新字段 `endlessIllustration116` 引用无尽入口图（直接改 YAML，没有让编辑器重存场景）。`V11Setup.Integrate` 改为绑 L1–L7 与无尽入口图，免得以后重跑它把 L7 丢掉 |
| X-02 | 重建静态字图只列 `Game/Fonts/**` | V1.1.5 的做法 `V21TitleFontSetup.BuildAll` 同时重烘粗体（`Game/Fonts/DiceChineseBold.asset`）与四套标题字图（`Resources/Themes/{sancai,comic,deco,glass}/Fonts/title.asset`）；EditMode `V21TitleFontAssetTests.FW02` 要求四套标题字图都有标题字表的每个字 | 照 V1.1.5 跑 `BuildAll`，四个 `title.asset` 随之重写（每个都是两次独立烘焙比对一致才写入） |
| X-03 | 生成字表的工具“从测试与 `tools/v11_text/` 找到” | 生成工具是 `tools/v21_title_chars.py`、`tools/v21_linebreak_words.py`，二者共用 `tools/v114_card_copy.sample_texts`；只有术语规则在 `tools/v11_text/` | `tools/v21_title_chars.py` 没改；`v114_card_copy.sample_texts` 加上卡面目录的钻石文字（W2T_NOTES §7 交代的）；`v21_linebreak_words.corpus` 加骰组说明与无尽三行 |
| X-04 | 只列了 `tests/test_v11_loot_jobs.py` | `tests/test_art_v11_install.py` 钉着“每套风格的战利品恰好 L1–L6、共 36 张”；`tests/test_v11_glossary_check.py` 钉着 `configFields` 的类别 | 照 `PLAY_V17` 的规矩改（TEST_CHANGES 的 W8A-02、W8A-03） |
| X-05 | “关卡卡的战利品行显示插画” | 关卡卡（选关页与对局里的首领卡）的战利品行对任何种类都只有文字，没有画插画的地方；“钻”框只出现在结算的战利品卡与选卡页 | 没有给关卡卡加插画（那是新界面）；L7 在关卡卡上照其他种类写“战利品 · 钻石升级：…”，新用例核对它看得见 |
| X-06 | 断行词表补“亿”“万亿”“亿亿” | 单字不能进词表（`LineBreak21` 构造时拒绝、`v21_linebreak_words.check` 也拒绝）；“万亿”“亿亿”只出现在运行时写出的数里，不在任何语料文字里，词表检查会判为失效词 | 在 `LineBreak21` 的“数与单位”规则里加单位 亿、万、万亿、亿亿（与组）：比词表更强（不可断，词表词在行数受限时还允许断开），也覆盖不带空格的写法 |
| X-07 | 断行词表补“无尽”“止步” | 今天用词表断行的段落里都没有这两个词（无尽一块与止步画面的字不折行，手册新页用 TMP 自己折行） | 语料加入无尽三行（手册新页与通关画面都用它们），两个词进词表；今天不改变任何画面，留给以后改成折行的地方 |

## 3 生图（两张图合计 4 次，上限 8 次）

工具：`python tools/art_gen/artgen.py`（artgen-1.2），本机 Codex CLI `codex-cli 0.179.0-alpha.5.1`（ChatGPT 登录，`image_generation` 为 true），代理模型记录为 `gpt-6.3-astra`，图像工具按 record 的写法是内置 `image_gen.imagegen`。每次生成前 `artgen verify-kit` 都是 `KIT_VERIFIED`（style-kit-1.1，锚点与样板图 SHA 不变；`ArtSource/StyleKit/**` 没有动）。周额度读数四次前后都是 29%（只有整数）。四份记录都用 `artgen recheck` 复验过：r01、r03 与无尽 r01 没有问题，r02 仍是下面那一条。

| 图 | 运行 | 方式 | 结论 | 说明 |
| --- | --- | --- | --- | --- |
| L7 | `ArtSource/Art11/default/loot/L7/r01` | 新画 | VALID，不选 | 主体对，但卡画成了一块厚板（侧面约占宽的六分之一），与 L1、L2 的薄卡不同，小尺寸像一块砖或一部手机。按审查清单做一次有针对性的修改 |
| L7 | `…/L7/r02` | 编辑 r01：只把卡变薄 | **INVALID_RUN**，不得使用 | Codex 代理在调用里写的是 `referenced_image_paths: load("refs")`（变量），不是字面路径，工具核不到调用传了哪些参考图（生成记录里模型实际收到的两张图的 SHA 是对的，但规则要求两边都能核）。原因在调用写法，不在图，所以同样的编辑再跑一次；没有看这张图 |
| L7 | `…/L7/r03` | 同 r02 的编辑 | VALID，**选用** | 卡变成薄卡，钻石、金爪、镊子、两笔青色动作线、网点都保留 |
| 无尽入口 | `ArtSource/Art11/default/endless/r01` | 新画 | VALID，**选用** | 一圈石块围成的井口，螺旋石阶向下转进看不见底的深处，一颗骰子停在最上一级，两笔青色弧线顺着台阶往下 |

编辑运行时 `job.json` 临时加了 `edit` 一节，跑完逐字节复制为 `r02/job-at-generation.json`、`r03/job-at-generation.json`（record 的 `jobSha256` 就是它），再把 `job.json` 还原为 `make_loot_jobs.py` 写出的样子（`tests.test_v11_loot_jobs` 要求两者相同），与 V1.1.5 W8B 的编辑运行做法一致。

### 3.1 主体描述

- L7（`ArtSource/Art11/loot_subjects.json`）：“一张竖立的空白卡，卡面正中一个小爪托镶着一颗切割钻石，一把镊子从右上方还碰着钻石，像刚镶好，钻石旁两笔短火花”。`cues`：只有一张卡的轮廓（与 L1、L2 的三张卡扇区分）；钻石是平顶、尖底、几条直棱的切割钻石轮廓，96 像素下认得出；只有爪托用奖励金色，卡面除钻石外空白。`avoid`：任何星形、第二张卡、戒指项链皇冠或首饰展示盒、锤与砧（C60 是锤砧）、箭头与 V 形（L3 用了两道 V 形）、卡上的记号与文字。`function`：“一张卡上正被镶进一颗切割钻石，表示把一张卡升为钻石”。没有写颜色。
- 无尽入口（`ArtSource/Art11/default/endless/job.json`，不在配置里，所以没有 `contentId`）：“一段螺旋石阶向下转进一个圆形竖井，井底看不见，井口一圈低矮石块，一颗骰子停在井沿最上一级像要往下走，两笔弧形动作线顺着台阶往下；台阶转出视线之外，读作没有尽头”；骰子是不透明象牙色、墨色点。禁止：门、城门、梯子、箭头；石圈以外的地面与景物；井里的光束、发光、火焰；人物；石块上的记号、数字、文字。避开 C29（骰子一级一级往上爬的直楼梯）。

### 3.2 审查清单（AI_ART_PIPELINE §5）

L7 r03：

| 项 | 结论 | 原因 |
| --- | --- | --- |
| A1 无文字、数字、卡框、界面件 | 通过 | 卡面空白，只有钻石 |
| A2 真透明 | 通过 | 纸色底与毛毡底都没有白边，浅色毛边 0 |
| A3 完整、不贴边、宽 70–95% | **LOOK，接受** | 主体宽 65.3%（71 张已交付的最小值 67.6%，差 0.023，在 0.03 容差内）、高 85.7%。主体是一张竖立的卡，本来就窄；游戏里放在正方形框里按比例显示。与 L1–L6 并排时 L7 显得小一号（见 §3.3） |
| A4 64 像素认得出 | 通过 | 64 像素下仍是“一张卡 + 一颗蓝色钻石” |
| A5 单张 | 通过 | — |
| B1 描边、平涂、网点 | 通过 | 与锚点同样粗细的墨线；网点只在侧面阴影与卡面右下（L2 的卡面也是这样） |
| B2 色彩角色 | **LOOK（象牙 67.3%），接受** | 指标的范围上限是 58.1%。主体就是一张象牙色的空白卡，L2 是 59.3%；红、蓝、金都只是点缀（青 8%、金 1.5%），金色只在爪托 |
| B3 三分之四俯视、光从左上 | 通过 | 阴影面在右侧与上沿 |
| B4 骰子 | 不适用 | 画里没有骰子 |
| B5 无渐变、发光、写实 | 通过 | 钻石是平涂刻面加一块高光 |
| C1 联想到配置的效果 | 通过 | “选 1 张一星卡升为钻石卡”：一张卡正被镶上钻石 |
| C2 不当规则示意 | 通过 | 没有星标、数字 |
| C3 不撞车 | 通过 | L1 是三张卡扇与六角星宝石，L2 是三张卡扇与圆章；已有插画里的钻石只出现在风筝形状（菱形）与 U 类“环形底座上的钻石徽记”，都不同 |
| D1、D2 实机 | 见 §6 | 截图 `evidence/v116/ui/w8a/l7-receipt-*`、`l7-picker-*` |

无尽入口 r01：

| 项 | 结论 | 原因 |
| --- | --- | --- |
| A1 | 通过 | 石块上没有记号 |
| A2 | 通过 | 两种底都干净，浅色毛边 0 |
| A3 | 通过 | 宽 84.1%、高 87.3%；左上角的骰子与动作线离边缘有余量 |
| A4 | 通过 | 64 像素下读得出“井口、台阶、骰子” |
| A5 | 通过 | — |
| B1 | 通过 | 墨线、平涂；网点只在石块的阴影面与井壁 |
| B2 | 通过 | 深色 48.6%、象牙 45.8%，青 2% 只在动作线上，没有金 |
| B3 | 通过 | 俯视略斜；石块的阴影面在下方与右侧 |
| B4 | 通过 | 圆角象牙骰子、墨色点（点数没有含义） |
| B5 | 通过 | 井里是平涂的深色，没有发光 |
| C1 | 通过 | 不是配置内容；意象是“通关之后继续往更深处走”：台阶转进看不见底的井 |
| C2 | 通过 | 没有数字 |
| C3 | 通过 | 与 C29 的“骰子往上爬的直楼梯”方向、形状都不同；与城门、旋转门、暗门骰盒也不同 |
| D1、D2 | 见 §6 | 截图 `evidence/v116/ui/w8a/won-endless-offer-*` |

### 3.3 不满意之处（给 CP1）

- L7 是一张竖卡，主体比 L1–L6 窄（65% 对 80–95%），并排看小一号。游戏里战利品图从不并排出现（结算卡与选卡页各一张），所以没有再抽；若 CP1 要它“满一些”，可以把卡画成稍斜、或在卡后加一个台座（再生成一次）。
- L7 的卡在 r03 里仍有一点厚度（右侧一条窄边），比 L1、L2 的卡厚一点。
- 钻石是蓝色（模型取的点缀色）。W7c 的钻石卡框若在 CP1 改色，这里可能要跟着改。
- 无尽入口图在 720p 的无尽一块里约 75 像素见方，台阶还看得出，骰子很小。

### 3.4 装进游戏

- L7：`tools/art_v11/install_art.py --loot --styles default` 先查记录（`runValid`、修订号、存档路径、`jobPath`、内容编号、SHA-256、1254 见方透明 RGBA），再逐字节复制 r03 为 `DicePrototype/Assets/Art/Art11/Loot/illustration_L7.png`，`install_manifests/default-loot.json` 多一行 L7。工具改为按风格决定奖励种类：默认风格 L1–L7，另外五套仍是 L1–L6（`loot_ids`），推广时把 L7 加进它们即可；`install()` 清理五套风格目录时也认 `illustration_L7`、`illustration_endless` 这两个名字（今天这些目录里还没有）；`make_crops.py` 跳过 L7（与 L1–L6 一样不做卡牌图标）。
- 无尽入口图：同一工具新加 `--endless`，同样的记录与 SHA 检查，复制为 `DicePrototype/Assets/Art/Art11/Endless/illustration_endless.png`，清单 `install_manifests/default-endless.json`。放法照默认风格的战利品图：PNG 在 `Assets/Art/Art11/` 下的一个目录，`.meta` 抄 `illustration_L1.png.meta` 的导入设置（精灵、512、mipmap、三线性），换新 GUID，在 `Bootstrap` 场景的 `GameApp.endlessIllustration116` 上绑定；界面先问当前风格的 `ContentArt("illustration_endless")`（推广后五套风格放在 `Resources/Themes/<风格>/Art/illustration_endless.png` 即可），没有就用默认的，并像战利品图一样记一条 `W15_MISSING_ART <风格>/illustration_endless default`。
- 两张图的 `.meta` 是手写的（抄 L1 的设置、换 GUID 与精灵 ID），没有让编辑器生成后留在工作区。L7 的导入规则由 `V11ThemeImport`（`Art/Art11/Loot/illustration_L[0-9]+`）照旧套用；无尽入口图不在这条规则里，靠 `.meta` 本身的设置，EditMode `W22iArtImportTests.V114_DefaultContentUsesTheSameSamplingAtEveryResolution` 现在也核对它。

## 4 字表、静态字图与断行

### 4.1 字表

- 术语规则 `tools/v11_text/glossary_rules.json` 的 `configFields` 加 `startingSets: [displayName, shortText]`。术语检查读到的配置字符串 1,279 → 1,291（6 个名称、6 条说明），违规仍只有 HEAD 上就有的 `GameApp.V05.cs` 一条，允许项 23、失效允许项 1，都不变。
- `tools/v114_card_copy.sample_texts` 在全部一星字段之后加上每张卡的 `diamond` 字段（卡面角标与短句、效果、提示、细则；一星的次序不变，`menuOnly` 没有钻石文字）。字表与断行语料都经它读入。
- `python tools/v21_title_chars.py --write`：标题字表 685 → **692** 字，新增 **准 梯 海 石 赤 钻 阶**；粗体字表 1,095 → **1,109** 字，新增 **亿 决 唯 悬 摆 梯 海 石 签 话 赤 远 追 钻**。没有去掉的字。任务书列的字都在粗体字表里（准赤阶梯海钻石唯无尽止步组纪录亿万约），其中 唯、纪、亿、约 只进粗体字表（工具认为没有用在标题角色的文字里，标题字体缺字时经回落链画出）；无、尽、止、步、组、录、万 原来就在两张表里。`fonts_manifest.json` 不变。
- 静态字图：Unity 批处理 `-executeMethod DiceCraft.Editor.V21TitleFontSetup.BuildAll`（日志 `artifacts/cache/v116/w8a/unity-fonts-1.log`）：`V071_FONT_READY … required=1109 boldCharacters=1129 atlasCount=2 … regularAtlasUnchanged=True`；四套标题字图各烘两次、比对一致后写入：三彩 677 字、漫画 678 字、黑金 676 字、玻璃 692 字（前三套缺的符号与“回”照旧走粗体回落）。重写的文件：`Game/Fonts/DiceChineseBold.asset`、`Resources/Themes/{sancai,comic,deco,glass}/Fonts/title.asset`。`DiceChineseFallback.asset` 每次运行前后都还原，没有提交。

### 4.2 断行

- 词表 `Resources/Data/LineBreakWords.json` 249 → **255** 词，新增：**钻石、无尽、止步、开局、顺水推舟、板凳深度**（后三个出自骰组说明：新局面板用整词断行画它们）。“亿”“万亿”“亿亿”没有进词表，见 §2 的 X-06。
- 语料（`tools/v21_linebreak_words.corpus`）加骰组说明与无尽三行（`EndlessView116.OfferRules`，从源码按 `OfferRules =` 一段读出，像读 `V21WrapMatrix.cs` 的 `FaceLines` 一样）；钻石文字经 `sample_texts` 进来。`python tools/v21_linebreak_words.py`：255 个词都在 2,035 条语料里出现。
- `UI/LineBreak21.cs`：
  - “数与单位”的单位加 **亿亿、万亿、亿、万、组**（Q12 的大数单位与无尽的组；原来有空格的“3.4 亿”已因空格处不断而不拆，现在不带空格的“1.4亿”“第3组”也不拆）。
  - 新规则 **带单位的数字列举**：`1、2、4点`、`第1、3、5、7格`、`第 2、4 颗`、`1、4 点` 这样“几个数用顿号隔开、后面跟同一个单位”的一段整体不可断（与数和单位一样，不会因行数上限放开）。不带单位的列举（`1 配 6、2 配 5、3 配 4`、`1→2、3→4`、`1、2、3、4、6 之一`）照旧可以在顿号后断开。这修好了 W7d 截图里赤红骰组说明在“1、2、”处断行。
- EditMode `V21WrapTests`（FW-11 等 17 项，卡面、提示、细则与面板在各风格各宽度下的断行）在新规则下全过。

## 5 界面代码

- `UI/GameApp.Endless116.cs`：通关画面的无尽一块（`EndlessOfferRect116` 不变，仍是 (64, 932, 1824, 136)）左侧画入口图 `EndlessOfferPicture116`，112 设计单位见方、上下居中、距左 24；标题与三行规则从 24 + 112 + 16 = 152 起，宽度相应减少 128（1376 → 1248，最长的一行约 700 单位，仍远放得下）。没有图时（场景没绑定）文字照旧从 24 起。图按比例显示、不接收点击。
- `UI/LineBreak21.cs`：见 §4.2。
- L7 的绑定只在场景（§2 X-01）；`GameApp.Loot15` 原来就按名字在 `lootIllustrations15` 里找 `illustration_<种类>`，有了 L7 就不再画“钻”框，代码没有改。

## 6 验收

PlayMode 都用 `powershell -File tools/unity_windowed_tests.ps1 -GameView <尺寸> -Filter <片段> -Log artifacts/cache/v116/w8a/<日志>`（窗口运行），报告在 `evidence/v115/unity/`（未入库）。每次 Unity 运行前后都 `git checkout --` 了 `Fonts/DiceChineseFallback.asset`；运行期间没有生图。受影响用例重写的 `evidence/v116/ui/w7a`、`w7b`、`w7c`、`w7d` 截图在提交前都已还原；规则宿主没有改写 `evidence/v05/rules/nunit-managed-report.json`。

受影响的既有用例的片段（21 个）：`PLAY_W8A_,PLAY_V17_,PLAY_V23_,PLAY_V15_SE,PLAY_V114_N1,PLAY_W7B_,PLAY_W22I_,PLAY_W7A_,PLAY_ART07_Result,PLAY_ART07_RESULTROWS,PLAY_V115_D0,PLAY_W20X_02,PLAY_V21_,PLAY_V11_TEXT_,PLAY_W7D_,PLAY_V24_SC16,PLAY_V114_A12,PLAY_V114_RES01,PLAY_W7C_,PLAY_V13_,PLAY_V114_CARD`（战利品与结算、通关画面、字形与标题字体、断行与卡面文字、新局面板与难度、分辨率与托盘骰子）。

| 编号 | 方法与运行 | 结果 |
| --- | --- | --- |
| W8A-1 | L7 的记录：`r03/record.json` `runValid: true`，审查清单 A–D 见 §3.2；`install_art.py --loot --check` 37 张一致 | 通过 |
| W8A-1 | `python -m unittest tests.test_v11_loot_jobs`（含新加的 2 项） | 在 130 项的一组里全过（见下） |
| W8A-1 | PlayMode `PLAY_V17_DefaultLootIllustrationsInReceiptAndPicker`：1080p（`playmode-1080-affected-1.log`，`nunit-20261219-001029.xml`）、720p（`playmode-720-affected-1.log`，`nunit-20261219-003517.xml`） | 两档都通过 |
| W8A-1 | PlayMode `PLAY_W8A_1_…`：关卡卡的战利品行、结算的战利品卡、选卡页 | 1080p 第一轮失败（测试自身的错：`CycleView()` 每次返回新对象，`IndexOf` 得 −1，找 `CycleCard-1`）；改用同一个列表后 1080p 重跑 3 / 3（`playmode-1080-w8a-2.log`，`nunit-20261219-001401.xml`），720p 在受影响的一轮里通过。图的稳定像素：1080p 结算 4,550、选卡页 14,599；720p 2,146、6,478 |
| W8A-2 | 无尽入口图的记录：`endless/r01/record.json` `runValid: true`，审查清单见 §3.2；`install_art.py --endless --check` 一致 | 通过 |
| W8A-2 | PlayMode `PLAY_W7A_` 四个（`AssertEndlessOffer116` 现在也核对图） | 1080p、720p 都 4 / 4 |
| W8A-2 | PlayMode `PLAY_W8A_2_…`（块的矩形不变、每段字不截断、不小于 13 像素、不压图、图有稳定像素） | 两档都通过；图在 1080p 112 像素见方（6,899 个稳定像素）、720p 74.7 像素（3,100） |
| W8A-3 | `python -m unittest tests.test_v21_title_chars tests.test_v21_linebreak_words` | 9 / 9（开工时 5 项失败） |
| W8A-3 | 静态字图重建：`V21TitleFontSetup.BuildAll`（§4.1）；EditMode `V21TitleFontAssetTests` 9 项、`V21WrapTests` 17 项、新的 `V116LineBreakTests` 17 项、`W22iArtImportTests` 4 项（`unity-editmode-targeted-1.log`，`nunit-20261218-234738.xml`） | 47 / 47 |
| W8A-3 | PlayMode `PLAY_W8A_3_…`（六个骰组的说明是配置的文字，TMP 画的行就是断行器的行，赤红的“1、2、4点”在同一行）；截图 `newrun-sets-*` | 两档都通过 |
| W8A-4 | 三个宿主：规则 `RulesNUnitValidation.csproj`、会话 `SessionValidation.csproj`、表现 `PresentationValidation.csproj`（`artifacts/cache/v116/w8a/*-host.json`） | 5,454 / 5,454、770 / 770、3,008 / 3,008 |
| W8A-4 | Unity EditMode 全量 `-executeMethod DiceCraft.Editor.V072BatchTests.RunEditMode`（`unity-editmode-full-1.log`，`nunit-20261219-005529.xml`） | 9,381 项：9,379 通过，2 失败，都是已知的 `PlayerVerificationBindingTests.VERIFY_RecoveryRoleReportBindsActualConfigWithoutReplayInitialization`（构建身份还是 p1.1.5，等 W9） |
| W8A-4 | PlayMode 受影响的一轮，1080p（`nunit-20261219-001029.xml`） | 146 项：138 通过，8 失败：`PLAY_V23` 五套风格 5 项、`PLAY_W22I_04`、`PLAY_W22I_05`（都是五套风格没有 L7 的图，见 TEST_CHANGES W8a 一节）与 `PLAY_W8A_1`（测试的错，见上，已改，重跑通过） |
| W8A-4 | PlayMode 受影响的一轮，720p（`nunit-20261219-003517.xml`，已含 `PLAY_W8A_1` 的修正） | 146 项：139 通过，7 失败，就是 `PLAY_V23` 五项、`PLAY_W22I_04`、`PLAY_W22I_05` |
| W8A-4 | 术语检查 `python tools/v11_glossary_check.py --report-only` | 违规 1 处（HEAD 上就有的 `GameApp.V05.cs`），允许项 23、失效允许项 1，与开工时相同；没有新增条目 |
| W8A-4 | Python：`tests.test_v11_loot_jobs`、`test_v11_glossary_check`、`test_v116_diamond_text`、`test_v21_linebreak_words`、`test_v21_title_chars`、`test_v114_text_audit`（git 放进 PATH） | 130 / 130 |
| W8A-4 | Python：`tests.test_art_v11_install`、`test_art_v11_crops`（提交 `5955efa74` 之前的同一份代码） | 27 / 27 |
| W8A-4 | Python：`test_art_v11_glass`、`_deco`、`_comic`、`_sancai`、`test_v115_delivery_packages`、`test_package_v11`、`_v111`、`_v112`、`_v113` | 286 / 286（git 放进 PATH，2,124 秒） |
| W8A-5 | 截图 `evidence/v116/ui/w8a/`：`l7-receipt`、`l7-picker`、`l7-stage-card`、`won-endless-offer`、`newrun-sets`，各 1920x1080 与 1280x720 | 10 张；我逐张看过：图都在框里、没有遮挡、字没有被截断，赤红骰组说明在“；”处换行；截图前测试断言了没有淡入淡出的弹窗、提示条、悬停与演出层（`SettleW8a116`） |

PlayMode 全量没有跑（任务书：不跑全量）。

## 7 给 CP1 与五套风格推广

给 CP1（用户看）：

- 两张插画都是 AI 实施者自审过的候选，没有人选定。截图在 `evidence/v116/ui/w8a/`：`l7-receipt-*`（结算的战利品卡）、`l7-picker-*`（钻石升级的选卡页，左侧奖励栏）、`l7-stage-card-*`（关卡卡的战利品行，只有文字）、`won-endless-offer-*`（通关画面的无尽一块）、`newrun-sets-*`（新局面板，赤红骰组的说明已不在“1、2、”处断开），每张 1920x1080 与 1280x720 各一份。
- 请看：L7 比 L1–L6 窄、钻石是蓝色（§3.3）；无尽入口图在 720p 约 75 像素见方，骰子很小；无尽一块的文字右移 128 单位后仍是一行一条。
- 字表随 CP1 定名再生成一次即可（工具、命令与重烘步骤见 §4.1；`DiceChineseFallback.asset` 不提交）。
- 断行：数字列举的新规则只认“后面跟同一个单位”的列举；CP1 若把骰组说明或钻石文字改成别的写法，跑一次 `V116LineBreakTests` 与 `V21WrapTests` 就知道。

给五套风格推广（CP1 之后）：

- L7：在 `ArtSource/Art11/<风格>/loot/L7/` 照 `make_loot_jobs.py --theme <风格>` 写 job（它会把默认风格的 `illustration_L7.png` 作为主体参考）；`install_art.py` 的 `STYLE_LOOT_IDS` 给五套风格也改成 L1–L7，`--loot` 装进 `Resources/Themes/<风格>/Art/illustration_L7.png`；`w23-rollout.json` 若继续用，要给 L7 加钉。然后改这些钉着 L1–L6 的断言（按 `PLAY_V17` 的规矩）：`PLAY_W22I_04`、`PLAY_W22I_05`（`Enumerable.Range(1,6)`）、`W22iArtImportTests` 的 `StyleLoot` 与 `W22i_EveryInstalledPictureIsImportedLikeTheSwissTrialImages`（`Range(1,6)`、`Content+7+6`）、`test_art_v11_install` 的 `kinds` 与散列数、`test_art_v11_install` 的 `illustration_L{1..6}` 目录清单；`PLAY_V23` 不用改，五套都有 L7 就过。
- 无尽入口图：放 `Resources/Themes/<风格>/Art/illustration_endless.png`，界面会先用它（`ThemeRegistry.Current.ContentArt`）。`install_art.py --endless` 今天只装默认风格；`W22iArtImportTests` 的五套风格目录“只有卡图、徽记与 L1–L6”的计数要同时加上它。
- 打包脚本（`tools/package_v115.py` 一类，W9 从它复制）的原生资源清单写着每套风格 `illustration_L1–L6`：W9 要加 L7 与 `Art/Art11/Endless/illustration_endless.png`。

## 8 没做的

- 五套风格的 L7 与无尽入口图（CP1 之后，任务书不在范围内）。
- `docs/STATE.md` 不在本包的可写路径里，由协调者更新。

## 协调者复核（2026-12-18，提交到 `3eaf097fb`）

结论：**W8a 验收通过**（协调者复核）。两张插画是候选，选定在 CP1 由用户做。

- **超出任务书路径的改动（§2 的 X-01 至 X-07）都采纳**：场景 `Bootstrap.unity` 只多两行（L7 的插画引用与 `endlessIllustration116`），`Editor/V11Setup.cs` 同步绑定七张奖励图与无尽图并在缺图时报错；四套风格的标题字图是 V1.1.5 同一个重烘入口必然重写的；两个 Python 测试的钉值按 `PLAY_V17` 的规矩登记；生成工具实际在 `tools/v21_*`、`tools/v114_card_copy.py`。都是完成任务书目标所必需的最小改动。
- **生图**：两张合计 4 次（上限 8 次）；L7 的 r02 是 INVALID_RUN（参考图的传法核不到），保留未用；选用 L7 r03、无尽 r01。协调者看了游戏内的结算卡（L7）与 720p 通关画面的无尽一块：L7 在小尺寸下读得出“把卡升级”；无尽图在 720p 偏小但认得出。
- **重跑**：三个宿主 5,454 / 770 / 3,008 全过（`3eaf097fb`）。Python 全套见 STATE。
- **PlayMode**：子代理报受影响 146 项，720p 只剩 7 项（`PLAY_V23` 五套风格、`PLAY_W22I_04`、`_05`，都要等五套风格的 L7），与协调者 12-18 全量里的这一组相同。