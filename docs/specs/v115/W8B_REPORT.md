# W8B 三张新卡的六主题美术

**状态 REVIEW，待独立审图和实机核对。** C159 步步高升、C160 回音壁、C161 水涨船高各交付五套重绘。默认主题使用用户 2026-12-07 CP1 签署的三张 r03。六主题各有三个紧凑图标，共 18 个。本批源图、图标、清单和静态证据已齐。输入为 `p1.1.5`、`codex/v1.1.5`，交接时源提交 `bb5ffbe59f28cb856ec2e7a174c55051c1de1492`。 [W8B 任务](briefs/W8B_THEME_ART.md) · [CP1 审阅包](CP1_REVIEW.md) · [W8A 过程](../../../ArtSource/AIConcepts/v115-newcards/REPORT.md)

## 1. 范围与核对

| ID | 方法与结果 | 责任人 |
| --- | --- | --- |
| W8B-01 | 对照签署原图、父目录下的 job 和卡文。主体表只新增 C159、C160、C161，旧条目逐项一致。三张默认 r03 原图及生产目录中的记录与 W8A 对应文件逐字节一致。15 个重绘 job 均引用各卡默认 r03。同卡任务列表各五行。 | Codex 核对，Claude 复核 |
| W8B-02 | 每次调用前由 `artgen verify-kit` 核对默认与用到的主题包，均得 `KIT_VERIFIED`。首件瑞士 C159 r02 完成静态自检、裁切和邻卡核对后继续。26 次新生成和 3 张签署原图的归档共 29 份记录，均由 `artgen recheck` 重验，调用、参考 SHA、提示词、透明请求和原图归档核对无异常。 | Codex 核对，Claude 复核 |
| W8B-03 | 逐图看原图、主题锚点、双底预览和 64 px。18 张选用原图均为 1254×1254 RGBA，alpha 范围 0–255。逐图构图、题意、LOOK 及弃用原因见下文。 | Codex 自检，Claude 独立审图，用户决定风格认可 |
| W8B-04 | 按 W13a 裁切并烘焙 18 张 160×160 RGBA 图标，查看 48、32 px 双底图。按裁切表重烘的 18 张 PNG 全部逐字节一致，边缘最大 alpha 为 4。 | Codex 核对，Claude 复核 |
| W8B-05 | 18 行清单覆盖 36 个唯一目标。安装器已进入目标对比，退出码 1，列出尚待安装的目标。实机 D1、D2 待协调者在 1080p、720p 验证。 | Claude 入库、导入及运行，用户判定体验 |

[主体表](../../../ArtSource/Art11/subjects.json) · [C159 任务](../../../tools/art_v11/install_manifests/v115-c159-jobs.txt) · [C160 任务](../../../tools/art_v11/install_manifests/v115-c160-jobs.txt) · [C161 任务](../../../tools/art_v11/install_manifests/v115-c161-jobs.txt) · [核对记录](../../../artifacts/cache/v115/art/verification.json)

## 2. 代表件与逐图自检

瑞士 C159 r01 的上下留白约为 1%。以 r01 为编辑目标，统一缩小主体并留出画布边距，四骰、竹节、钴蓝叶和短动作线都留在 r02。r02 宽 73.6%、高 84.8%，64 px 双底仍读得出高低四层。紧凑图标裁框改为源图像素 `(61, 61, 1132)`，保留短动作线和整段竹底。B1–B5 按瑞士风格包及邻卡核对，C1–C3 以配置和 CP1 题材核对。r02 的记录复验无异常，随后继续其余 14 张。 [首稿](../../../artifacts/cache/v115/art/comparisons/swiss/C159-r01.png) · [选用稿](../../../artifacts/cache/v115/art/comparisons/swiss/C159-r02.png) · [双底审查单](../../../ArtSource/Art11/swiss/illustrations/C159/r02/review_sheet.png)

以下公共逐项结论适用于表内 18 张，个别观察列在各行。B1–B5 的三彩釉、金属与玻璃表现按各主题冻结风格包评估。

| §5 | 选用稿的自检结论 |
| --- | --- |
| A1 | 逐张看原图，无文字、数字、卡框或界面元素。C161 的刻度为无数字短口。 |
| A2 | 逐张核对真实 alpha，以及浅、深双底上的边缘。无底板、棋盘格或连续白雾。 |
| A3 | 选用主体完整并有留白。默认 C159 保留 CP1 已签的窄上下留白。C159 的四骰与同一根竹竿合成一个主体，四颗都可辨。 |
| A4 | 64 px 双底均能辨认竹节骰、石墙骰或盆船刻度桩。各卡细线及旧痕的余量见逐图栏。 |
| A5 | 各图均为一张独立插画。 |
| B1 | 对照各主题锚点和邻卡。默认使用硬边平涂与网点，瑞士用均匀黑线和平面几何，三彩用圆润釉线，漫画用粗墨线及暗面网点，黑金用金边珐琅，玻璃以铅线分片。 |
| B2 | 按各主题色板分配材质与动作色。每个 LOOK 的具体原因见下一节。 |
| B3 | 骰子与主要物件采用略俯视的三分之四视角。高光分布沿各主题锚点，默认与瑞士的投影为硬边。 |
| B4 | 选用的非默认骰均采用该主题的圆角硬质表现与中性深色骰点。CP1 默认图保留阴面的反色浅点。 |
| B5 | 逐张看主题允许的材质范围。三彩保留釉光和开片，黑金保留金属反射带，玻璃保留片内透光。无独立光晕、场景背景、像素或拟真渲染。 |
| C1 | 三个题材分别保留逐节抬高、碰壁折回、船随较高水面上浮且保留旧水痕的关系。逐图细节见下表。 |
| C2 | 未画计分数字或指定牌型。C159 的四层骰子以混合点数表现高差。 |
| C3 | 与同主题旧卡同尺寸比较。C159 对照 C29、C40、C107、C83，C160 对照 C66、C158、C65、C156，C161 对照 C83、C08、C55、C156。画面题材及主要物件组合可区分。 |
| D1 | 未运行。商店卡、详情和紧凑槽交协调者实机核对。 |
| D2 | 未运行。相邻卡的静态对照已提供，实机并排交协调者核对。 |

| 卡 · 主题 | 选用修订与运行 | A3 / A4 · 宽 × 高与可读性 | B1 / B2 · 材质和配色 | C1 / C3 · 功能与辨认线索 | 对照 |
| --- | --- | --- | --- | --- | --- |
| C159 · default | [r03](../../../ArtSource/Art11/default/illustrations/C159/r03/record.json) · VALID | 83.2% × 97.4%。上、下各约 1.3% 留白，沿用签署图 | 石油青硬边、浅网点和青蓝竹叶 | 四颗骰依次落在可见竹节，竖向轮廓与阶梯、折尺、弯藤和船分开 | [邻卡](../../../artifacts/cache/v115/art/comparisons/default/C159-r03.png) |
| C160 · default | [r03](../../../ArtSource/Art11/default/illustrations/C160/r03/record.json) · VALID | 93.6% × 86.2%。回程箭尖细，64 px 可读石墙与两道弧 | 象牙压顶、石油青墙身和珊瑚色回程 | 两道弧共用墙面碰点，短弧指回同一颗骰，与残像、回旋镖、舞台分开 | [邻卡](../../../artifacts/cache/v115/art/comparisons/default/C160-r03.png) |
| C161 · default | [r03](../../../ArtSource/Art11/default/illustrations/C161/r03/record.json) · VALID | 83.3% × 86.5%。64 px 船和桩可读，旧水痕偏细 | 青蓝水面与石油青阴影，象牙刻度桩 | 同一水面抬起盆船，水下剖面露出两道旧水痕，与有桨船、阶梯船和量杯分开 | [邻卡](../../../artifacts/cache/v115/art/comparisons/default/C161-r03.png) |
| C159 · swiss | [r02](../../../ArtSource/Art11/swiss/illustrations/C159/r02/record.json) · VALID | 73.6% × 84.8%。局部缩小后上下留白均约 7.6%，64 px 仍可数四层 | 象牙竹节和骰面、钴蓝叶与动作线、黑硬影 | 同一根竹竿的节点逐级抬高，四骰交错可辨 | [邻卡](../../../artifacts/cache/v115/art/comparisons/swiss/C159-r02.png) |
| C160 · swiss | [r01](../../../ArtSource/Art11/swiss/illustrations/C160/r01/record.json) · VALID | 92.2% × 87.7%。64 px 可读墙口、墙面碰点和回弧 | 米白砖面、黑缝和硬边投影，钴蓝去程与信号红回程 | 墙包围单骰，红弧从右侧墙面折回骰面 | [邻卡](../../../artifacts/cache/v115/art/comparisons/swiss/C160-r01.png) |
| C161 · swiss | [r01](../../../ArtSource/Art11/swiss/illustrations/C161/r01/record.json) · VALID | 86.2% × 92.4%。64 px 可辨盆船、竖桩及两段灰色旧痕 | 黑线、象牙桩、钴蓝水与红船箍 | 单条高水面接船底并横过刻度，灰色旧痕在下方 | [邻卡](../../../artifacts/cache/v115/art/comparisons/swiss/C161-r01.png) |
| C159 · sancai | [r04](../../../ArtSource/Art11/sancai/illustrations/C159/r04/record.json) · VALID | 77.0% × 94.0%。最终上下各约 3% 留白，64 px 四层仍分开 | 铜绿竹叶与竹竿、琥珀釉节、铁红果簇，侧骰点修成深褐 | 竖竹四节和骰子的位置保留，釉滴与花藤的辨认线索不同 | [邻卡](../../../artifacts/cache/v115/art/comparisons/sancai/C159-r04.png) |
| C160 · sancai | [r01](../../../ArtSource/Art11/sancai/illustrations/C160/r01/record.json) · VALID | 93.5% × 86.5%。64 px 两弧仍可辨，琥珀回程弱于漫画版 | 铜绿墙体、奶油裂釉砖沿和骰面，钴蓝去程、琥珀回程 | 蓝弧落进右内墙，琥珀弧弯回同一颗骰 | [邻卡](../../../artifacts/cache/v115/art/comparisons/sancai/C160-r01.png) |
| C161 · sancai | [r01](../../../ArtSource/Art11/sancai/illustrations/C161/r01/record.json) · VALID | 84.4% × 91.4%。64 px 船和刻度分开，铜绿旧痕加粗 | 奶油釉面和铜绿釉痕，钴蓝水面与铁红船箍 | 船底在同一钴蓝水线上，下面分出两道铜绿旧潮痕 | [邻卡](../../../artifacts/cache/v115/art/comparisons/sancai/C161-r01.png) |
| C159 · comic | [r02](../../../ArtSource/Art11/comic/illustrations/C159/r02/record.json) · VALID | 74.4% × 89.4%。局部缩小后动作线和竹底有留白，64 px 四层可辨 | 粗墨线、黄色环节、蓝色竹叶与限在暗面的网点 | 四骰顺单根竹竿上行，与斜阶、折尺和绕行藤蔓分开 | [邻卡](../../../artifacts/cache/v115/art/comparisons/comic/C159-r02.png) |
| C160 · comic | [r01](../../../ArtSource/Art11/comic/illustrations/C160/r01/record.json) · VALID | 93.8% × 86.1%。64 px 黄色碰点与红色回弧仍能分开 | 蓝砖平涂、粗墨线和暗面网点，黄碰点、红回弧 | 青蓝来波到黄色碰点，红弧折回骰子 | [邻卡](../../../artifacts/cache/v115/art/comparisons/comic/C160-r01.png) |
| C161 · comic | [r01](../../../ArtSource/Art11/comic/illustrations/C161/r01/record.json) · VALID | 85.2% × 93.0%。64 px 能区分高水线、桩和旧痕 | 冷蓝水、红船箍，桩与骰暗面使用黑色网点或排线 | 盆船贴着水脊，桩上带刻口和两道下方水痕 | [邻卡](../../../artifacts/cache/v115/art/comparisons/comic/C161-r01.png) |
| C159 · deco | [r02](../../../ArtSource/Art11/deco/illustrations/C159/r02/record.json) · VALID | 73.3% × 86.8%。局部缩小后顶部射线和竹根完整，64 px 四个象牙骰各自可辨 | 深青珐琅、金包边和硬反射带，红果作小面积点缀 | 金箍竹节接住依次升高的四个骰子 | [邻卡](../../../artifacts/cache/v115/art/comparisons/deco/C159-r02.png) |
| C160 · deco | [r01](../../../ArtSource/Art11/deco/illustrations/C160/r01/record.json) · VALID | 92.9% × 84.0%。64 px 围墙与骰子清楚，金边回弧略细 | 象牙砖帽、金属包边与深青珐琅，红色珐琅折回 | 金圆点在内墙上连接去、回两道弧，原位骰清楚 | [邻卡](../../../artifacts/cache/v115/art/comparisons/deco/C160-r01.png) |
| C161 · deco | [r01](../../../ArtSource/Art11/deco/illustrations/C161/r01/record.json) · VALID | 86.9% × 92.3%。64 px 可见水线之下两段旧痕 | 金边、象牙珐琅桩、深青波脊和局部深红船箍 | 水脊承托盆船，旧痕与刻口在桩上交替 | [邻卡](../../../artifacts/cache/v115/art/comparisons/deco/C161-r01.png) |
| C159 · glass | [r06](../../../ArtSource/Art11/glass/illustrations/C159/r06/record.json) · VALID | 80.8% × 83.7%。r06 只向侧面展开叶扇，保持 r05 约 84% 高度，64 px 四层可辨 | 钴蓝、天蓝叶片与竹竿，琥珀竹节、宝石红点缀、烟黑骰点 | 四个浅色骰依次落在同一根竖竹的琥珀节上 | [邻卡](../../../artifacts/cache/v115/art/comparisons/glass/C159-r06.png) |
| C160 · glass | [r01](../../../ArtSource/Art11/glass/illustrations/C160/r01/record.json) · VALID | 92.7% × 85.6%。64 px 红回弧和墙口可读，深色底上蓝色去程稍弱 | 暗铅线分出蓝墙和象牙玻璃砖帽，红宝石回弧 | 同一面墙上红点连接蓝色去程和折回骰子的红弧 | [邻卡](../../../artifacts/cache/v115/art/comparisons/glass/C160-r01.png) |
| C161 · glass | [r01](../../../ArtSource/Art11/glass/illustrations/C161/r01/record.json) · VALID | 82.8% × 89.1%。64 px 可辨琥珀桩、蓝水面与下方灰褐旧痕 | 琥珀为桩和盆船，蓝玻璃为水，骰体保持浅色 | 盆船贴同一水脊，刻度桩下段有两道旧水痕 | [邻卡](../../../artifacts/cache/v115/art/comparisons/glass/C161-r01.png) |

## 3. LOOK 指标与未选稿

非默认锚图带底色，指标以锚图整幅为参照，故透明占比和主体宽、高的差异都先结合轮廓与留白看。各选用稿的宽与高见上表。首版 C159 的纵向留白即使没有触发高指标，也按实际图返工。LOOK 为定位项，原始取值、上下限和散列在各版本 `review_metrics.json` 与[核对记录](../../../artifacts/cache/v115/art/verification.json)。

| 选用稿 | LOOK 指标 | 颜色及边缘归因 |
| --- | --- | --- |
| C159 · default r03 | — | 无标记。 |
| C160 · default r03 | — | 无标记。 |
| C161 · default r03 | — | 无标记。 |
| C159 · swiss r02 | 深色 27.8%、透明 77.5%、宽 73.6%、高 84.8% | 黑线、规则硬影与中性黑点占比高，钴蓝保留在叶及动作线。 |
| C160 · swiss r01 | 深色 27.9%、象牙 63.7%、其他色 8.3%、透明 52.9%、宽 92.2%、高 87.7% | 大面积无彩砖墙和骰面抬高象牙，黑砖缝与投影抬高深色。无锚板红斜底，其他色占比低。 |
| C161 · swiss r01 | 深色 26.5%、其他色 18.3%、透明 68.2%、宽 86.2%、高 92.4% | 墨线、刻度及桩脚硬影抬高深色。其他色低是因为色块集中在钴蓝波线、红箍和灰色旧痕。 |
| C159 · sancai r04 | 珊瑚 4.3%、其他色 40.4%、透明 68.8%、宽 77.0%、高 94.0% | 铁红果簇计入珊瑚色分类，铜绿竹竿和叶扇计入其他色。釉滴和奶油骰面保持主题分工。 |
| C160 · sancai r01 | 珊瑚 1.3%、其他色 30.1%、透明 48.9%、宽 93.5%、高 86.5%、浅缘 4.5% | 铜绿墙砖计入其他色，暖釉交界附近计入珊瑚色分类。浅缘来自奶油釉帽与釉面反光，双底未见持续白边。 |
| C161 · sancai r01 | 珊瑚 3.4%、其他色 23.9%、透明 67.6%、宽 84.4%、高 91.4%、浅缘 7.6% | 铁红船箍推高珊瑚色分类，铜绿旧痕与钴蓝水列入其他色。浅缘是釉边、波线和亮面高光，双底未见持续白边。 |
| C159 · comic r02 | 深色 36.3%、透明 75.0%、宽 74.4%、高 89.4% | 深色来自粗墨线、蓝色暗部和网点，黄色节点与象牙骰在邻卡对照中仍分开。 |
| C160 · comic r01 | 深色 33.1%、象牙 38.5%、透明 51.1%、宽 93.8%、高 86.1% | 蓝砖与墨网合计抬高深色，象牙集中在墙帽和骰体，比例低于带背景的锚板。 |
| C161 · comic r01 | 深色 36.9%、其他色 14.8%、透明 70.3%、宽 85.2%、高 93.0% | 网点、排线和墨线抬高深色，波面多级蓝和红船箍带来其他色偏离。 |
| C159 · deco r02 | 深色 36.8%、琥珀 31.4%、透明 74.6%、宽 73.3%、高 86.8% | 深青珐琅和低光面计入深色，连续金箍、叶缘和扇形射线计入琥珀色。 |
| C160 · deco r01 | 深色 27.5%、琥珀 27.4%、透明 53.8%、宽 92.9%、高 84.0%、浅缘 6.5% | 深青墙面计入深色，金属收边和波线计入琥珀色。浅缘来自金属高光及象牙砖顶，双底无连续白雾。 |
| C161 · deco r01 | 深色 23.3%、琥珀 35.8%、透明 65.2%、宽 86.9%、高 92.3%、浅缘 5.6% | 深青水带及桩侧抬高深色，金线集中于船箍、旧潮痕边和桩边。浅缘来自金边及波峰象牙反光，双底无连续白雾。 |
| C159 · glass r06 | 深色 33.6%、透明 76.1%、宽 80.8%、高 83.7% | 钴蓝暗片、通长铅线及中性烟黑骰点抬高深色，蓝色由暗铅分片。 |
| C160 · glass r01 | 深色 26.5%、透明 51.1%、宽 92.7%、高 85.6% | 钴蓝砖墙的深片、砖缝铅条和烟黑骰点推高深色。 |
| C161 · glass r01 | 深色 28.1%、象牙 8.8%、透明 71.1%、宽 82.8%、高 89.1% | 深琥珀下段与铅色分界计入深色，象牙局限于骰体和少量波峰。 |

下列 11 个修订保留原图与证据，均没有选用。除表内返工项外，A1、A2、A4、A5、B1、B3、B5、C1–C3 的观察与同主题选用稿一致。未另列的 A3、B2 或 B4 项没有发现额外阻塞。D1–D2 均未运行。

| 卡 · 主题 | 记录与运行 | §5 处置 | LOOK 及原因 | 对照 |
| --- | --- | --- | --- | --- |
| C159 · swiss | [r01](../../../ArtSource/Art11/swiss/illustrations/C159/r01/record.json) · VALID | A3 返工。高度 98.1%，上下约 1% 留白，r02 缩小整组。 | 深色 28.0%、透明 69.2%、宽 88.3%。深色来自四颗骰的墨线、黑点和硬影。 | [邻卡](../../../artifacts/cache/v115/art/comparisons/swiss/C159-r01.png) |
| C159 · sancai | [r01](../../../ArtSource/Art11/sancai/illustrations/C159/r01/record.json) · VALID | A3、B4 返工。高度 98.2%，侧暗面有浅色点。 | 琥珀 27.7%、其他色 41.0%、透明 67.3%、宽 82.9%、浅缘 3.3%。琥珀来自节箍与顶端动作线，其他色主要为铜绿釉，浅缘在釉面高光附近。 | [邻卡](../../../artifacts/cache/v115/art/comparisons/sancai/C159-r01.png) |
| C159 · sancai | [r02](../../../ArtSource/Art11/sancai/illustrations/C159/r02/record.json) · VALID | B4 返工。退开画布边缘后仍有浅色侧骰点。 | 琥珀 31.8%、其他色 40.8%、透明 74.6%、宽 71.0%、高 84.1%、浅缘 3.7%。琥珀集中在滴釉和节点，其他色主要为铜绿，浅缘集中在釉边。 | [邻卡](../../../artifacts/cache/v115/art/comparisons/sancai/C159-r02.png) |
| C159 · sancai | [r03](../../../ArtSource/Art11/sancai/illustrations/C159/r03/record.json) · VALID | B4 返工。三颗已改深褐，第三颗骰的侧面漏画一点。 | 其他色 39.8%、透明 69.5%、宽 76.6%、高 93.6%。其他色主要是铜绿竹叶与竹竿。 | [邻卡](../../../artifacts/cache/v115/art/comparisons/sancai/C159-r03.png) |
| C159 · comic | [r01](../../../ArtSource/Art11/comic/illustrations/C159/r01/record.json) · VALID | A3 返工。高度 99.3%，动作线和竹底距边约 4–5 px。 | 深色 36.5%、透明 69.0%、宽 84.5%。深色来自厚墨线、点阵与钴蓝暗部。 | [邻卡](../../../artifacts/cache/v115/art/comparisons/comic/C159-r01.png) |
| C159 · deco | [r01](../../../ArtSource/Art11/deco/illustrations/C159/r01/record.json) · VALID | A3 返工。高度 97.8%，顶部射线距边 11 px。 | 深色 39.1%、琥珀 22.5%、透明 68.0%、宽 85.4%。深色集中在青珐琅，琥珀集中在金边、竹节和射线。 | [邻卡](../../../artifacts/cache/v115/art/comparisons/deco/C159-r01.png) |
| C159 · glass | [r01](../../../ArtSource/Art11/glass/illustrations/C159/r01/record.json) · VALID | A3、B2、B4 返工。纵向留白窄，竹竿黄绿偏离色板，侧暗面有浅色点。 | 深色 44.4%、透明 68.5%、宽 83.5%。大块深玻璃和铅条推高深色分类。 | [邻卡](../../../artifacts/cache/v115/art/comparisons/glass/C159-r01.png) |
| C159 · glass | [r02](../../../ArtSource/Art11/glass/illustrations/C159/r02/record.json) · VALID | B2、B4 返工。留白改善，黄绿玻璃和浅侧骰点仍在。 | 深色 41.5%、透明 76.2%、宽 72.1%、高 85.7%。深色主要为铅线、深黄绿玻璃和骰子侧暗面。 | [邻卡](../../../artifacts/cache/v115/art/comparisons/glass/C159-r02.png) |
| C159 · glass | [r03](../../../ArtSource/Art11/glass/illustrations/C159/r03/record.json) · VALID | B4 返工。竹竿改为钴蓝，侧暗面仍是浅色点。 | 深色 37.2%、透明 75.7%、宽 72.4%、高 86.2%。深色来自墨线、钴蓝和反色侧面。 | [邻卡](../../../artifacts/cache/v115/art/comparisons/glass/C159-r03.png) |
| C159 · glass | [r04](../../../ArtSource/Art11/glass/illustrations/C159/r04/record.json) · VALID | A3 返工。侧骰点已改深色，缩放漂移使上下留白又接近 1%。 | 深色 32.5%、透明 69.2%、宽 82.1%。深色为铅线、钴蓝暗片和骰点。 | [邻卡](../../../artifacts/cache/v115/art/comparisons/glass/C159-r04.png) |
| C159 · glass | [r05](../../../ArtSource/Art11/glass/illustrations/C159/r05/record.json) · VALID | A3 返工。纵向空间已恢复，横宽缩至 66.5%，两侧叶扇失去跨度。 | 深色 32.7%、透明 77.9%、宽 66.5%、高 83.7%。深色为铅线与钴蓝暗片，宽度 LOOK 同时反映实际叶扇偏窄。 | [邻卡](../../../artifacts/cache/v115/art/comparisons/glass/C159-r05.png) |

## 4. 紧凑图标与并排图

调用 `make_crops.py` 的 `crop_one`、`bake_icon`、`table_text` 和审查绘制，沿用 W13a `alpha-core-1`、3% 边距与预乘 alpha Lanczos。14 个需扩大裁框的条目将坐标和理由传给脚本的内存 `OVERRIDES`，仓库脚本文件无改动。C159 保留四节、叶扇、顶部动作线和竹底。C160 的瑞士和三彩扩大裁框以免切墙端。C161 六套保留高水线、桩体和两道旧痕。最终在双底的 32 px 图标里可区分三张卡的主轮廓。C160 的回箭和 C161 的旧痕在该尺寸比 64 px 细，实机应复看。 [覆写位置与理由](../../../artifacts/cache/v115/art/crops/overrides.json) · [18 图标双底总览](../../../artifacts/cache/v115/art/crops/review-all-icons.png) · [邻卡对照目录](../../../artifacts/cache/v115/art/comparisons/)

| 主题 | C159 置信度 | C160 置信度 | C161 置信度 | 裁切原始数据 |
| --- | --- | --- | --- | --- |
| default | 0.6237* | 0.7558 | 0.8385* | [裁切表](../../../artifacts/cache/v115/art/crops/default.json) |
| swiss | 0.8068* | 0.6829* | 0.7351* | [裁切表](../../../artifacts/cache/v115/art/crops/swiss.json) |
| sancai | 0.6791* | 0.7128* | 0.7574* | [裁切表](../../../artifacts/cache/v115/art/crops/sancai.json) |
| comic | 0.7207* | 0.7638 | 0.6777* | [裁切表](../../../artifacts/cache/v115/art/crops/comic.json) |
| deco | 0.7827* | 0.7877 | 0.7278* | [裁切表](../../../artifacts/cache/v115/art/crops/deco.json) |
| glass | 0.8653* | 0.7610 | 0.7787* | [裁切表](../../../artifacts/cache/v115/art/crops/glass.json) |

星号为人工裁框。低分项主要来自画幅占用大、瘦长题材或细节密集。逐图查看裁切表与小尺寸，优先保留本卡可识别的关系。

## 5. 额度与工具环境

- 生成前的会话周额度为已用 **43%**、剩余 **57%**。开工前和批末取自 10,080 分钟窗口的本机会话用量事件，采样时间分别为 UTC 15:53:56 和 16:36:42，读数均为已用 **43%**。26 次生成在该读数上显示总增量 **0 个百分点**，每次可见平均增量 **0.00 个百分点**。会话读数无法分辨每张图片的实际扣量。
- Windows 上用 Python 3.11.4、Pillow 9.4.0、NumPy 1.24.3、SciPy 1.10.1 与 `artgen-1.2`。Codex CLI `0.171.0-alpha.13.2` 的登录状态及功能查询均卡在主目录解析。采用 W8/W8A 已使用的会话内置 `image_gen.imagegen` 路线，按序单张生成。每次将真实调用和图像服务事件归档，两个锁定输入以及编辑目标在各自记录中按 SHA 核对。首次瑞士调用脚本在发出请求前遇到语法错误。
- 代表件只有一张时，W13a 的相似度表因没有图标配对而报错。代表件用脚本的尺寸预览绘制，完成三卡后重跑各主题全套图标审阅输出。
- 裁框记录的一次路径变量误用覆盖了瑞士 C156 的 Unity PNG。我随即还原 Git 中的原件，复核其 SHA-256 为 `95ed2b4cbd45e96f7dade0ba1c3a1b6b2fe58faa7084903e3ec4d838ebb55c9c`，与 V1.1.1 入库记录一致，Git 无该路径的差异。裁框记录随后写入 W8B 缓存，完整检查已重跑。
- 默认和五套风格包为 `style-kit-1.1` 与各主题 `0.2`。按任务分工，Unity、Blender、模拟器和游戏测试未运行。

## 6. 安装清单与交接

[入库清单](../../../tools/art_v11/install_manifests/v115-install.json) 写明工作包 `W8B`、规则 `p1.1.5`、18 行映射和空移除清单。默认三行引用生产源 r03 的 `record.json`。与任务书预估的旧路径拒绝相比，当前协调者版本的安装器已能解析这三条签署记录。本次实际输出为 36 行 `DIFFERS ...: not the listed source`。

```text
BATCH_CHECK_FAILED W8B 36
退出码 1
```

复现命令为 `python -B tools/art_v11/install_art.py --batch tools/art_v11/install_manifests/v115-install.json --check`。 [完整检查输出](../../../artifacts/cache/v115/art/install-check.txt)

协调者可复核图稿并入库，随后在 1080p 和 720p 看商店、详情、紧凑槽和邻卡。优先核对默认 C159 窄上下留白在槽内的表现、C160 小尺寸回弧，以及 C161 船底与旧水痕的区分。五套重绘的风格认可和最后采用由人工决定。W8B 的文件锁与版本状态由协调者统一登记。
