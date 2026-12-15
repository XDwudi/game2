# 当前项目状态

## V1.1.6 开发中（2026-12-12 开工）

状态：**主线曲线定稿并写进配置（1,500 局确认通过）；M2（起始骰组）与 W5B（模拟器支持骰组）已验收；M3（无尽）在做**（2026-12-14）。CP0 已确认，W1、W2、W4、M1A、M1B-1、M1B-2、W5A、M2、W5B 完成。用户 2026-12-12：“全部按建议，此外，增强一下留白这张卡。”游戏配置已是 p1.1.6（存档结构 12）。Claude 统筹，Opus 子代理与 Codex 协助。分支 `codex/v1.1.6`，起点 `2836ca08`，没有推送。[任务契约与开发记录](tasks/P0-V116.md)

- 内容：钻石卡（三张同名卡自动合成二星、首领奖励“钻石升级”、整手乘法卡全部唯一）、重复卡边框提醒、6 个起始骰组、通关后的无尽模式与多附魔。
- 文档：[开发方案第三稿](specs/v116/DEV_PLAN.md)（CP0 定稿在 §2.5）、[试算报告](specs/v116/W0_TRIAL.md)、[规则细则](specs/v116/RULES_DELTA.md)、[钻石参数表](specs/v116/DIAMOND_PARAMS.md)、[钻石卡总览](specs/v116/DIAMOND_TABLE.md)、[测试改动表](specs/v116/TEST_CHANGES.md)。
- 用户已定：方案 §2.1 的 D1–D21、§2.3 的 Q1–Q15、§2.5 的 P1–P12 与四条读法。
- 用户 2026-12-13：“测试完毕后，进入V1.1.6开发，全部按推荐进行。”据此：留白定为每个空栏位 +1.5、×1.5，不改机制；规则细则 §13.1 的 A18–A21 与 A7、A9 照写定的读法执行（方案 D21）。现在没有等用户决定的事，下一个检查点是 CP1。
- 已完成：W0 试算、W1 规则细则（经独立复核）、W2 候选配置生成器、W4 独立参考实现与黄金样例（协调者复跑通过；3,175 份计分样例，R10 成对样例里没有钻石低于三张的）。
- M1A（配置契约、星级与附魔列表、规则核心的钻石计分、钻石升级、唯一卡 29 张）：与独立样例 3,175 份对拍 0 处不一致；协调者复跑规则宿主 5,262、会话宿主 682、表现宿主 2,914 全过。[做法记录](specs/v116/M1A_NOTES.md)
- M1B-1（三张自动合成、存档不变量、合成当店的回收价上限、重复卡提醒的数据）：样例 `mergeResult`、`sellPrice` 对拍 0 处不一致；协调者复跑规则宿主 5,279、会话宿主 709、表现宿主 2,914 全过。[做法记录](specs/v116/M1B_NOTES.md)
- M1B-2（21 张卡在会话一侧的钻石效果、钻石回收大王的 3 金币）：函数向量对拍 0 处不一致；协调者复跑规则宿主 5,346、会话宿主 732、表现宿主 2,914 全过。
- W5A（模拟器跟随 p1.1.6）：协调者复跑 `verify` 40 万手通过；三档 300 局通关率 49.3%（目标 30%），通关局完成合成 31.1%。[做法记录](specs/v116/W5A_NOTES.md)
- W6 主线曲线（[校准记录](specs/v116/W6_CALIBRATION.md)）：第 1–7 关不动，第 8 关起逐关加大上调（第 24 关目标 8,600 万 / 1.4 亿 / 2.6 亿 / 4.3 亿 / 18 亿）。**1,500 局确认通过**：通关率 48.1 / 41.2 / 29.8 / 17.7 / 3.7%（目标 50 / 40 / 30 / 20 / 5，容差 ±3，四档靠近下沿）；首领关占失败 42–44%、一至四档第 8 关前失败 2.5–4.5%、最低单关通过率达标；三档流派多样性同点 55.3%（≤ 65%，V1.1.5 是 53.9%）；三档通关局完成过合成 38.3%。曲线已写进 `tools/v116_config.py` 并重生成配置（`4f23fdb5a`），黄金样例的无尽目标随之更新。
- W6 的其他结论：逐卡升钻幅度三类的中位都在 B08 范围内；回旋镖上限降到 16、12 次几乎无效，偏强的是再计类钻石本身（建议维持上限 20，曲线定稿后用 1,500 局看流派多样性 B12）；经济卡钻石不改：开局送卡的对照里经济类 53–79%、计分类 48.5–76%，同一范围；1,500 局的正常对局里，第一次钻石升级给经济卡的局通关率在五档都比给其他卡的低 6–20 个点；修了模拟器里一处钻石概率偏移的估算错误。
- M2（起始骰组的会话、正式记录 `schema` 2、解锁查询）：标准骰组开局与改动前逐字节相同（规则改动前录下的三份摘要不变）；协调者复跑规则宿主 5,350、会话宿主 745、表现宿主 2,967 全过。读法 R-01–R-16 登记为规则细则 13.1 的 A29，其中两条由协调者改：标准骰组档位取 `sets.std` 与顶层中较大的（降级回 V1.1.5 通关的档位不丢）、不认识的骰组写入时照原文保留；改后表现宿主 2,968 全过。界面还没接，新局面板只能开标准骰组（W7）。[做法记录](specs/v116/M2_NOTES.md)
- W5B（模拟器 `run` / `trace --start-set`，模拟器自己算的投掷预算读本局骰组，每手自检，`verify` 覆盖六个骰组）：协调者用自己的构建复跑 `verify` 40 万手 0 差异、覆盖无缺口；标准骰组 8 局与 W6 队列（M2 之前的代码）实际跑出的同种子 8 局逐局相同，所以校准中的主线曲线对新代码仍然适用；五个骰组各 4 局按规则细则 9.2 手写的期望逐项核对全对。机器人不会按骰组改打法（阶梯骰组常早早卖掉开局的 C83），骰组校准时要考虑。[做法记录](specs/v116/W5B_NOTES.md)
- 进行中：M3 无尽模式与多附魔（子代理，任务书 `docs/specs/v116/briefs/M3_ENDLESS.md`；界面不在内）；骰组校准第一轮（W6 第 3 步：五个非标准骰组 × 一档、三档 × 300 局，种子 5000–5299，`binE` 即 `4f23fdb5a` 的模拟器，两条队列各 10 线程，12-14 晚开始，约 8–9 小时；期间不能跑 PlayMode）。
- 下一步：骰组校准看 B05–B07（平价：一档 50 ± 8、三档 30 ± 7；一档 ≤ 60%；骰组指向），需要时调骰组的补强数值再跑；M3 验收后做模拟器的 `--endless` 与无尽曲线（B10、B11）；W7 界面与 CP1。
- **界面与规则不一致（W7 必须处理）**：商店界面自己数栏位，栏位满或 10 张满时会把“会合成的第三张”标成买不了，而会话接受这笔购买；合成的回执、重复卡提醒的数据还没有界面使用。另有几处显示还按一星写死（卖出金额不含钻石回收大王的 3 金币、成长基金“卖价 +3”、临时骰子道具的可用判断、回心转意“每手 1 次”），清单在 M1B_NOTES。
- **当前已知未过的测试**（都不改断言）：Python `tests/test_v21_title_chars.py` 5 项（新字不在标题字表里，CP1 定名后重生成，W8）；Unity EditMode 2 项（构建身份文件还是 p1.1.5，等 W9 的交付脚本）。PlayMode 自 p1.1.6 激活以来没有跑过。
- **过渡状态**：钻石升级没有插画、奖励面板是占位画法（W7、W8）；骰组的补强数值与无尽曲线还是 CP0 的初值，没有校准。
- 文件锁：`artifacts/cache/v116/w6/` 归协调者的校准队列（`binE` 不能重建或覆盖）。M3 进行期间 `DicePrototype/Assets/Game/Core/**`、`Runtime/FormalRecordStore.cs`、`Tests/EditMode/**`、`tools/balance_sim/ConfigValidationRelaxed.cs`、`docs/specs/v116/M3_NOTES.md`、`artifacts/cache/v116/m3/` 归它写，Unity 工程由它串行使用。模拟队列在跑期间不要启动 Unity 的 PlayMode。
- 已知缺口：试算没有实现“扩大范围”类的钻石效果（下限估计），正式实现后要重做逐卡幅度检查；骰组的流派指向没有统计；无尽止步中位 2 组，低于目标的 3 组，留到校准；规则细则修改后的条目没有再做一轮独立复核。
- V1.1.5 第七轮复核修复在本地分支 `codex/v1.1.5-r7-fixes`，没有并入本版，是否并入由用户决定。

## V1.1.5 开发中（2026-12-06 开工）

状态：**预发行 `p1.1.5-rc.1` 已公开**（2026-12-12，[下载页](https://github.com/XDwudi/game2/releases/tag/p1.1.5-rc.1)），按用户决定以冻结 `ad76e25c` 发布，第 7 轮复核的发现（F19–F21）作为已知问题（[R7_DECISION](specs/v115/R7_DECISION.md)）；CP2 待用户试玩。标签指向交付提交 `70f5450e`；Windows 与 macOS 两个 ZIP 上传后已从远端重新下载，字节数与 SHA-256 都与本地成品一致（[发布收据](../evidence/v115/delivery/github-release-p1.1.5-rc.1.json)）。用户指示按[V1.1.5 方案](specs/v115/UPDATE_PLAN.md)开发，Claude 统筹并负责规则、配置、模拟、校准与界面，Codex 负责新卡生图，独立参考实现由不读游戏代码的子代理完成。分支 `codex/v1.1.5`，起点 `ba9c7ba8`。[任务契约与开发记录](tasks/P0-V115.md)

- 方案 §2.2、§2.3 中没有单独答复的 R1–R4、Q2–Q8 按方案推荐执行，逐条列在任务契约里；新卡与难度的名称、新卡插画、“恰好”条件、老玩家解锁在 CP1 请用户确认。
- 已完成并提交：[规则细则](specs/v115/RULES_DELTA.md)与[实施读法](specs/v115/W4_OPEN_READINGS.md)；配置生成器 `tools/v115_config.py`（p1.1.5、存档结构 11、五档难度曲线为方案 §5.2 的初值）；规则与会话核心（散点与颜色进牌型倍率、简单顺子叠加、50 张改动卡、3 张新卡、成长与连携事件、按本局难度取目标）；正式记录加最高通关难度；新局面板的难度选择与对局中的难度显示；[卡面文字草稿](specs/v115/CARD_TEXT.md)。
- 测试：规则宿主 4,580/4,580（含新增的难度校验反例 3 项）、表现宿主 2,856/2,856、会话宿主 642/643（余 1 个 24 关流程用例，等 W6 定稿的一档曲线）。Python 全套只剩一组失败：另外五套风格缺三张新卡的插画（`test_art_v11_install`，等 W8B）；标题字表与断行词表已在 CP1 后重生成，`test_v21_*` 与术语检查通过；新增 `tests/test_v115_config.py` 把仓库里的配置绑定到生成器。Unity 无头编译与测试发现通过。黄金用例改读 W4 的独立参考文件 `GoldenScoresV115.json`（2,582 份，新增 271 份全部手算核对），C# 与独立参考逐字段一致；对拍发现并改正一处实现问题（水涨船高的成长计划没有按卡列顺序）。Codex 按规则正文手算改写 138 个规则用例，与实现没有分歧。改写逐条登记在 [TEST_CHANGES](specs/v115/TEST_CHANGES.md) 与 [TEST_CHANGES_RULES](specs/v115/TEST_CHANGES_RULES.md)。PlayMode 新增难度选择 3 个用例，1080p 与 720p 均通过。
- **PlayMode 全量（2026-12-07，未冻结）**：1080p 552 通过、10 失败；720p 553 通过、9 失败。
  - 两轮共有的 9 个是 CP1 后的美术待办：缺 C159–C161 的插画与图标，内容数 184 → 187。
  - 1080p 多出的 1 个是提示条用例的计时余量，单独运行与 720p 全量都通过，冻结运行再观察。
  - 此前诊断的 104 个失败已处理：
    - 协调者修了练习开局与锁定难度卡对比度两处缺陷（`2c269f5d`）。
    - W9C 子代理把钉住 p1.1.4 数值的用例按规则推出新期望，并修了难度卡小字在 720p 过小的问题（F-002）。
    - 协调者逐个手算复核，通过（[W9C_NOTES](specs/v115/W9C_NOTES.md)，TEST_CHANGES T-026…T-042）。
  - 玩家说明 `docs/PLAYER_README_V115.txt` 已写，发布说明待构建后写。
- W5 模拟器已跟随新规则并通过协调者复核（自编译 `verify` 40 万手 0 差异，70 条新规则计数都不为 0；[W5_NOTES](specs/v115/W5_NOTES.md)）；W5B 加了搭配试算（复核通过）。W4 已完成，其 9 条读法已裁定（[W4_OPEN_READINGS](specs/v115/W4_OPEN_READINGS.md)）。
- **W6 五档曲线已定稿**（[W6_CALIBRATION](specs/v115/W6_CALIBRATION.md)，2026-12-07）：1,500 局通关率一至五档 48.2 / 42.1 / 30.5 / 20.5 / 4.4%，首领关占失败、第 8 关前失败、最低单关通过率全部达标；搭配试算 B09（75 / 14 组）、B11（0.992）通过；三档主线 B05、冷门卡 B10（12 张）通过。**B06 颜色占升级次数贴线**：按终局等级算 19.6%，只数购买与战利品事件 20.2%（限 20%），交用户判断，颜色数值未改。B08 送卡开局 17 组：与同难度的 p1.1.4 规则基线比，14 组全部不少于（方案原表是旧目标下的数字，直接比只有 4 / 11 组不少于，已在校准记录写明）。配置已按定稿曲线重新生成（`TARGETS_PROVISIONAL = False`），黄金文件只更新了配置散列，三个宿主 4,580 / 643 / 2,856 全过。
- 界面按方案 §9.1 逐项补漏（加成规则说明、回放的颜色、囤积居奇与见好就收的数值写法），新增 PlayMode：散点与颜色（U01）、计分明细（U02）、难度显示（D06 A 部分），成长卡四处一致扩到 35 张。
- **CP1 已签署**（2026-12-07，用户答复“Pass all”）：三张新卡的名称、文字与默认风格插画 r03，50 张改动卡的文字表，五档难度的名称、说明与面板，四条规则读法 R1、Q5、Q7、O-01，以及贴线的 B06。签署内容与审阅包各文件的散列见 [CP1_DECISION](specs/v115/CP1_DECISION.md)，索引见 `specs/v115/CP1_INDEX.json`。审阅包保持签署时的字节。
- CP1 之后：
  - 默认风格的三张插画已逐字节复制为生产源 `ArtSource/Art11/default/illustrations/<ID>/r03/`；安装工具认可这三条签署样张（`SIGNED_DRAFTS`，`fcc75e13`）。
  - **W8B 已入库**：Codex 做了另外五套风格的 15 张插画与六套 18 个图标（[W8B_REPORT](specs/v115/W8B_REPORT.md)）。
    - 协调者看过六风格总览，没有 A、B 类缺陷，予以入库；五套风格的观感认可在 CP2 由用户判断。
    - 三彩的人工裁框达到每套 10 个的上限，所以只保留 C159，C160、C161 改用自动方框。
    - 入库、裁切表、Unity 导入与绑定都完成，内容数 184 → 187（T-045）。
    - EditMode 全量 8,209 通过，余 2 个是构建身份，冻结时重写。
    - 原先 9 个美术待办 PlayMode 用例在 1080p 与 720p 都通过，难度用例两档也都通过；难度说明在两档窗口都按整词断行。
  - 断行词表删去 3 个失效词（四对子、当作、相等），加 18 个词：卡面里被断开的“成对”“明星”“别的”，与难度说明的用词。试过把“牌型倍率”整体加进去，最窄的桌面宽度放不下，反而断在“牌/型”中间，已撤回（断在“牌型/倍率”之间可以接受）。难度说明改用词表断行。
  - 标题字表 685 字、粗体字表 1,095 字已重生成，粗体与四套标题图集已重烘。
  - EditMode 全量 8,208 通过、3 失败：两例是构建身份仍为 p1.1.4，冻结时重写；一例是 FW-11，由“牌型倍率”引起，撤回后断行与标题字体两组 26 项全过。
- **冻结进行中**（做法见 [DELIVERY](specs/v115/DELIVERY.md)，逐轮结果见 TEST_CHANGES 的运行记录）。
  - 第一个冻结点 `0969f915`：
    - EditMode 8,211/8,211。
    - PlayMode 720p 562/562。1080p 第 1 轮有一例被 Unity 授权在线确认的弹窗挡住超时，重跑 562/562。
    - 六套风格 × 11 档分辨率巡检全部 PASS。
    - 宿主：.NET 三个全过；Python 有 6 例失败，原因是协调者改 CP1 检查时漏改了一个发布夹具。
  - 修好夹具后冻结点前移到只改了 `tests/` 与文档的新提交。在 `e32d2a7f` 上重写身份，重跑巡检与宿主，门禁通过。
  - 构建前读构建入口发现 F-003：发行内容检查仍要求 150 张卡、13 个牌型。改为 153、14 后先出了 Windows 与 macOS 开发构建，都成功。冻结点再前移，全部测试、巡检与宿主重跑。
  - **最终冻结 `d8f2debd`**：
    - EditMode 8,211/8,211；PlayMode 1080p、720p 各 562/562。
    - 六套风格 × 11 档巡检全部 PASS。
    - 宿主：规则 4,580、会话 643、表现 2,856、Python 783。
    - PDB 0 不符，门禁绑定 10,357 个文件。
    - Windows 与 macOS 构建成功并打包：444.30 MiB、482.84 MiB。
    - 解压 Windows 包回放：一档六风格、三档默认，全部 RunWon，解锁记录正确，日志错误 0。
  - **独立复核第 1 轮：REWORK。** 由一个没参与开发的 Codex 只读会话复核（[报告](../evidence/v115/review/round1-d8f2debd.md)）。
    - 规格符合性“有缺陷”，制作质量“未完成”；33 项中 28 项通过。
    - **F01（D04）已决定：维持静默**（2026-12-08，用户答复“Keep silent”；[F01_DECISION](specs/v115/F01_DECISION.md)）。
      - V1.1 时用户明确要求“版本更新后旧档自动删除，不再提醒”（`specs/v11/DEV_PLAN.md` G6），并有用例守护。
      - V1.1.5 方案 §1.3、§5.4、D04 与 RULES_DELTA §8.3 误写成“清除并提示”，是协调者起草时的错误，已勘误。代码与测试不改。
    - F02–F05 已补：
      - W9D（Codex）补了 16 张卡的 18 个边界用例与 10 个连携会话用例；
      - 协调者补了三个 PlayMode 用例：新卡在六风格的实机图、散点与颜色在货架和战利品、19 张新成长卡的真实成长四处一致。
      - 托管宿主与新用例在两档窗口都通过。
    - `d8f2debd` 作废，它的包、收据与回放移到各自的 `superseded-d8f2debd/` 目录。
  - **重新冻结 `a145dca2`**（F01 勘误后黄金文件重绑方案散列，2,582 个用例不变）：
    - EditMode 8,239/8,239；PlayMode 1080p、720p 各 565/565，都一次通过。
    - 六套风格 × 11 档巡检全部 PASS；宿主规则 4,598、会话 653、表现 2,856、Python 783；PDB 0 不符；门禁绑定 10,509 个文件。
    - 构建 Windows `fa8c37e4…`、macOS `2c69dfc9…`；ZIP 465,873,833 / 506,299,450 字节。
    - 解压 Windows 包回放：一档六风格、三档默认，全部 RunWon，解锁记录正确，玩家日志没有异常。
  - **独立复核第 2 轮：规格符合性通过，制作质量有缺陷**（新的 Codex 只读会话 `01a25683…`，[报告](../evidence/v115/review/round2-a145dca2.md)）。第 1 轮 F01–F05 全部关闭。
    - F06：领取散点战利品（Lv.0 → Lv.2）后，已领取的卡读成“Lv.2 → Lv.4”。货架上买下的升级行同样读出下一级。V1.1.4 起就有。
    - 修正 F-004：已领取的卡写“已升级：当前 Lv.N”加当前倍率，已买的行写“当前 Lv.N · ×M”或“当前 N 级 · 牌型倍率 +X”。U01 用例加断言（六套风格、两档窗口通过），`PLAY_V15_SE01_SE07` 里钉住旧写法的断言按 T-046 改严。
    - `a145dca2` 作废，它的包、收据与回放移到各自的 `superseded-a145dca2/` 目录。
  - **重新冻结 `7cbb7a85`**（F-004 与 T-046 之后）：
    - EditMode 8,239/8,239；PlayMode 1080p、720p 各 565/565，都一次通过。
    - 六套风格 × 11 档巡检全部 PASS；宿主规则 4,598、会话 653、表现 2,856、Python 783；PDB 0 不符；门禁绑定 10,653 个文件。
    - 构建 Windows `5dbedb81…`、macOS `cb0ba19e…`；ZIP 465,873,843 / 506,299,559 字节。
    - 解压 Windows 包回放：一档六风格、三档默认，全部 RunWon，解锁记录正确，玩家日志错误 0。
  - **独立复核第 3 轮：规格符合性有缺陷，制作质量有缺陷**（新的 Codex 只读会话 `01a25ea5…`，[报告](../evidence/v115/review/round3-7cbb7a85.md)）。33 项中 32 项通过，F01–F06 的文字部分全部关闭。
    - F07（D03）：正式记录的读法只看首尾大括号再用正则取值，一个分隔符坏掉（逗号变句点）的文件仍读成通关四档、五档可选。修正 F-005：整份文件必须是一个合法的 JSON 对象，两个值只取对象自己的成员，键名按解码转义后的文字认，写回按位置替换；18 种损坏与任意合法写法各有用例。
    - F08：买下的升级行留在货架上，价格按当时状态重报，散点、全红各花 2 金币却显示“3 已购买”。同类问题也在一买就涨价的服务、买 O02 后的道具。修正 F-006：商品记下实付（`paidPrice`），会话对已卖出的商品按实付报价，外观不变；存档校验加一条。
    - 托管宿主：会话 658/658、表现 2,875/2,875；EditMode 全量 8,263/8,263；读价格或难度记录的 121 个 PlayMode 用例 1080p、720p 都通过（1080p 第一次有 1 个源文件不变检查失败，是我在运行中改了文件，改完重跑 121/121）。
    - `7cbb7a85` 作废，它的包、收据与回放移到各自的 `superseded-7cbb7a85/` 目录。
  - **重新冻结 `b8b8d2e2`**（F-005、F-006 之后）：
    - EditMode 8,263/8,263；PlayMode 720p 565/565 一次通过。
    - 1080p 前两轮因 Unity 窗口不在前台各有 1、2 例失败（DRAG02 的右键取消一步、资源诊断），不是产品缺陷；测试不改，机器空闲时第 3 轮 565/565，进门禁的是这一轮。
    - 六套风格 × 11 档巡检全部 PASS；宿主规则 4,598、会话 658、表现 2,875、Python 783；PDB 0 不符；门禁绑定 10,801 个文件。
    - 构建 Windows `a021583d…`、macOS `d78a74db…`；ZIP 465,875,711 / 506,301,450 字节。
    - 解压 Windows 包回放：一档六风格、三档默认，全部 RunWon，解锁记录正确，玩家日志错误 0。
  - **独立复核第 4 轮：规格符合性有缺陷，制作质量有缺陷**（新的 Codex 只读会话 `01a26283…`，[报告](../evidence/v115/review/round4-b8b8d2e2.md)）。33 项中 32 项通过，F01–F06 关闭。
    - F09（D03）：对象后的换页符、字符串里一个坏字节的记录文件仍读成通关四档，正式通关后还被轮换成备份；坏主文件回退到备份后，没升高记录的通关不会修复它。修正 F-007：严格 UTF-8、只认 JSON 空白；文件不保存当前记录时，下一次正式记录就写入。
    - F10：存档恢复时接受与购买回执不符的实付（2 金币买的可读成 2,147,483,647）。修正 F-008：已买商品的实付必须等于它那条 Buy 命令回执里的价格，回执的金币也要对得上。
    - 冻结前另派子代理做只读对抗检查，又修了三处：调试工作区豁免看错标志、写入可能把读不到的完好记录降低、回执连同实付一起改仍能通过。新测试在旧代码上都失败、修正后通过。
    - DRAG02 的右键一步按 T-047 固定送进 Game 视图，免得窗口焦点再让 1080p 失败。
    - 修正后：会话 661/661、表现 2,892/2,892、EditMode 8,283/8,283；PlayMode 720p 全量 565/565（对抗检查修正前），最终代码上的 121 个相关用例 1080p 全过。
    - `b8b8d2e2` 作废，包、收据与回放移到 `superseded-b8b8d2e2/`。
  - **重新冻结 `e5e91620`**（F-007、F-008 与 T-047 之后）：
    - EditMode 8,283/8,283；PlayMode 1080p、720p 各 565/565，都一次通过（DRAG02 在 1080p 通过）。
    - 六套风格 × 11 档巡检全部 PASS；宿主规则 4,598、会话 661、表现 2,892、Python 783；PDB 0 不符；门禁绑定 10,941 个文件。
    - 构建 Windows `61739fa2…`、macOS `0da91f17…`；ZIP 465,877,474 / 506,302,974 字节。
    - 解压 Windows 包回放：一档六风格、三档默认，全部 RunWon，解锁记录正确，玩家日志错误 0。
  - **独立复核第 5 轮：规格符合性有缺陷，制作质量有缺陷**（新的 Codex 只读会话 `01a2643e…`，[报告](../evidence/v115/review/round5-e5e91620.md)）。33 项中 31 项通过，F01–F08、F10 关闭，F09 原复现通过。
    - F11–F13（D03）：主文件被别的程序占着、读不到时，写入仍用备份的较低值替换了它；恰好 1 MiB 的完好记录写回时多一个换行，超过读入上限；读入后才损坏的主文件，没升高的正式记录不修复。修正 F-009：读文件分不存在、完好、损坏、打不开，打不开的不替换、待能读时取较高值写；写出的文件不超过上限；每次正式记录核对主文件，坏了、删了或被降低就写回。
    - 冻结前另派子代理做对抗检查，又修了：合法 JSON 嵌套 32 层以上被当成损坏；百万位分数写出读不回的文件；每次记录都解析长分数（Mono 上可达每条命令 15 秒）；读入时被占用的文件要等下一次正式命令才读到。需要外部程序同时干预的几项风险记在 F-009。
    - F14（Z02）：三条读关卡目标的改写没登记，补为 T-048。协调者随后逐段核对、又派只读子代理对照两份登记，另找到 5 处同类漏登并补进 T-048，几处写得不够具体的登记补注。
    - 修正后：表现宿主 2,908/2,908、EditMode 8,299/8,299；相关的 121 个 PlayMode 用例 1080p 全过。
    - `e5e91620` 作废，包、收据与回放移到 `superseded-e5e91620/`。
  - **重新冻结 `6baca956`**（F-009 与 T-048 之后；跑宿主前三个 .NET 项目完整重建）：
    - EditMode 8,299/8,299；PlayMode 1080p、720p 各 565/565，都一次通过。
    - 六套风格 × 11 档巡检全部 PASS；宿主规则 4,598、会话 661、表现 2,908、Python 783；PDB 0 不符；门禁绑定 11,079 个文件。
    - 构建 Windows `5bc1fa44…`、macOS `ec638acf…`；ZIP 465,878,638 / 506,304,267 字节。
    - 解压 Windows 包回放：一档六风格、三档默认，全部 RunWon，解锁记录正确，玩家日志错误 0。
  - **独立复核第 6 轮：规格符合性有缺陷，制作质量有缺陷**（新的 Codex 只读会话 `01a265d0…`，[报告](../evidence/v115/review/round6-6baca956.md)）。33 项中 31 项通过，D03 与 Z02 有缺陷；F01–F14 关闭。
    - F15（D03）：同时开的两份游戏（或一个进程里的两个记录对象）同时写记录，较晚的替换用它先前读到的内容，把另一份刚写的档位换回去，都报成功。修正 F-010：写入从读到替换全程持有记录旁的锁文件，读入也等对方写完。
    - F16（Z02）：T-002 写“四个钉值”，旧测试实有七个。已补列。
    - F17：1280×720 下小点数格的边框只有 2/3 像素，底边、右边缺笔（V1.1.4 起就有）。修正 F-011：边框与另外七处 1 单位的细线都至少 1 个屏幕像素（1080p 不变）。
    - F18：通关后的整局结果页留着最后一关的达标小勾（玩家也会看到）；回放在首领结算单揭示中发 Continue，结算单的按钮留在结果页。修正 F-012：结果页把印章图层设为透明（从结果页重播上一手照常显示）；揭示在页面离开后不再动那一页；回放像玩家一样等揭示结束；顺带修了达标后经主菜单继续时小勾消失的旧问题。
    - 冻结前另派子代理做了两轮对抗检查：第一轮找到锁文件删除时另一份写入直接失败的缺陷，已改为锁文件不删；第二轮在 Windows（.NET 与 Mono）上没有静默降低或写入失败。剩余风险：macOS 上两个进程同时开时不互斥（Mono 只在进程内执行独占打开，没有 Mac 可验证）；第一次写入之前读入不取锁（只影响显示）。
    - 新增 EditMode 6 例、PlayMode 5 例（登记见 TEST_CHANGES）。表现宿主 2,914/2,914，EditMode 8,305/8,305，PlayMode 720p 全量 569/569（最后的小改前），新增五例两档都通过；新用例在旧代码上都失败。
    - `6baca956` 作废，包、收据与回放移到 `superseded-6baca956/`。
  - **重新冻结 `ad76e25c`**（F-010 至 F-012 与 T-002 补列之后）：
    - EditMode 8,305/8,305；PlayMode 1080p、720p 各 570/570，都一次通过。
    - 六套风格 × 11 档巡检全部 PASS；宿主规则 4,598、会话 661、表现 2,914、Python 783；PDB 0 不符；门禁绑定 11,247 个文件。
    - 构建 Windows `03aed95c…`、macOS `f9a8a7fe…`；ZIP 465,880,726 / 506,306,471 字节。
    - 解压 Windows 包回放：一档六风格、三档默认，全部 RunWon，解锁记录正确，玩家日志错误 0。七局的结果页都没有上一关的达标小勾与结算单按钮。
  - **独立复核第 7 轮：规格符合性有缺陷，制作质量有缺陷**（新的 Codex 只读会话 `01a267ef…`，[报告](../evidence/v115/review/round7-ad76e25c.md)）。33 项中 31 项通过，D03 与 Z02 有缺陷；F17 的复查未完成（手册分隔线缺像素原件）。
    - F19（D03）：锁文件打不开时写入不加锁照常进行并报成功，两份游戏同时写会互相换回；macOS 的 Mono 下两个进程之间没有互斥。
    - F20：一笔购买连同它自己的回执一起改，读档仍接受。
    - F21（Z02）：六张卡不再检查“两张启用的同名卡都不触发”，T-015 没有写明。
    - 协调者写好了修正并在冻结前验证（EditMode 8,308 全过，相关 PlayMode 两档通过，三个宿主全过；对抗检查指出 F20 的修正挡不住一致改写之后所有回执与钱包）。
  - **用户决定（2026-12-12）：以 `ad76e25c` 发布，发现作为已知问题，不改代码、不再复核**（[R7_DECISION](specs/v115/R7_DECISION.md)）。修正保留在本地分支 `codex/v1.1.5-r7-fixes`（`e5d3210a`），登记草稿在 `artifacts/cache/v115/r7fix/register-draft.md`；以后采用要重新冻结并独立复核。发布说明加了“已知问题”一节。
  - 发布经 `evidence/v115/delivery/publish_p115_with_user_decision.py` 运行冻结的发布工具：只把“两个复核结论都通过”换成“结论照实为有缺陷、并有用户的发布决定”，其余检查照常。
  - **已发布**：推送 `codex/v1.1.5`（`70f5450e`，不推 `main`），`p1.1.5-rc.1` 公开，计划散列 `db8fb6d0…`；两个附件远端下载复核一致（Windows `ee7beb04…`、macOS `2f1fe53e…`）。下一步：CP2 由用户试玩（T02、A02、X01、其余五套风格观感）；以后是否采用 `codex/v1.1.5-r7-fixes` 的修正、F20 是否做读档重跑，另行决定。
  - **风险（已缓解）**：Unity 授权客户端曾报 “Access token is unavailable”。2026-12-10 上午的运行日志里它在启动后又成功刷新了访问令牌；若再出现失败，需要用户在 Unity Hub 重新登录。
- 文件锁：`Game/Core/**`、`Game/UI/**`、`Game/Data/**`、`tools/v115_*`、`tools/art_v11/install_art.py` 归 Claude；W8B 期间 `ArtSource/Art11/<五套>/illustrations/C159–C161`、`ArtSource/Art11/*/icons/icon_C159–C161.png`、`subjects.json` 的三条、`tools/art_v11/install_manifests/v115-*`、`artifacts/cache/v115/art/` 归 Codex。Unity 编辑器写操作只由 Claude 串行执行；Codex 生图期间不跑 PlayMode 窗口测试。
- 依据：四轮方案与候选细则在 `docs/specs/v115/`。试算数值来自仓库外的模拟器副本（本机 `artifacts/cache/v115/sim115r4/`，不入库），正式数值以 W5、W6 在真实规则上的实测为准。

## V1.1.4 预发行已公开，CP2 待用户试玩

冻结提交 `529cc34b198bb70c1293716e8f128985e4f64547`。用户指定的独立会话对规格符合性、制作质量均给出“通过”。§14 共 49 项，复核者负责的 41 项全部通过。其余 8 项由用户判定，其中 5 项已在 CP1 签署。GitHub 预发行 `p1.1.4-rc.1` 已公开，标签指向交付提交 `a7a59ff964e57b6ab5fb3d7bacb8a14758e1b790`。Windows 与 macOS 两个 ZIP 已分别从远端回下载，字节数及 SHA-256 均与本地成品一致。CP2 待用户判断六主题骰子识别度（D09）、不同窗口的实际观感（S08）并完成试玩（R06）。[公开下载页](https://github.com/XDwudi/game2/releases/tag/p1.1.4-rc.1) · [发布收据](../evidence/v114/delivery/github-release-p1.1.4-rc.1.json) · [独立复核报告](../evidence/v114/review/final.md)

EditMode 7,642/7,642，1080p、720p PlayMode 各 555/555。六主题、十一档窗口共 990 张巡检原图。Windows x64 与 macOS Universal 均已构建并核验压缩包。Windows 解压成品跑完六主题、186 张实图的回放。macOS 已核对 x86_64 与 arm64，真机启动、Gatekeeper 和 Metal 画面待验证。[冻结门禁](../evidence/v114/unity/build-gate.json) · [Windows 收据](../evidence/v114/packages/DicePrototype-p1.1.4-win-x64.zip.json) · [macOS 收据](../evidence/v114/packages/DicePrototype-p1.1.4-macos-universal.zip.json) · [Windows 回放](../evidence/v114/replays/final/index.json)

附录 14 卡的 168 张悬停原图中，五套非默认主题的 140 张沿用了默认货架背景。独立复核用这些图核对浮窗自身的字形、边界和首句，并用正式 W4 相册和成品商店核对整页配色。C116“招兵买马”按用户决定沿用已签卡文，普通首领奖励与第 24 关最终首领直接结算的区别已记入开发记录。[复核证据及范围](../evidence/v114/review/final.md) · [版本开发记录](tasks/P0-V114.md)

## V1.1.4 商店修复已完成开发验证

产品提交 `876534eb22a1aace567c72cfed689a64b0e8394d` 已通过六主题、十一档窗口的商店专项，77/77 项通过。两种货架、两个选择器共 264 个场景，7,992 组文字在关窗后全部恢复，24,288 次按钮或命中区域测量未发现错位。另用正式分辨率巡检的入口重拍 8 个窗口、24 张商店和弹窗页。Windows 默认主题开发包 GUID `5d83f000654a432c891d16c5eebcb5be` 在种子 5000 下完成新局后的 237 条操作和 31 张实图，终局为轨迹规定的 `RunFailed`。两种选择器下方均可读完整容量行，关窗后货架回到原位。[逐窗证据](../evidence/v114/review/rework-876534eb.json) · [实机读图](../artifacts/cache/v114/production/rework-4261bb11-issues/text-review/matrix-player/index.html) · [开发包回放](../artifacts/cache/v114/production/rework-4261bb11-issues/development-player-876534eb/checked.json)

卡牌、规则与存档配置保持 CP1 签署值。新文字清单核对 54 个生产来源，术语检查覆盖 139 个文件、3,599 个字符串。商店源新增的 `Face` 是查找卡面子物体的键。C116 的最终首领例外已按用户决定记入任务。发行验证以该产品的新冻结提交、双平台构建和独立复核为准。[C116 决定与开发记录](tasks/P0-V114.md) · [文字检查记录](../artifacts/cache/v114/production/rework-4261bb11-issues/text-review/results/876534eb22a1aace567c72cfed689a64b0e8394d/receipt.json)

## V1.1.4 分辨率巡检返工

冻结 `4261bb11ce4f29b3b9d48f5440554229940d4f1a` 已完成 7,642 项 EditMode 和 1080p、720p 各 555 项 PlayMode，均零失败、零跳过。十骰性能七组共 2,520 帧，独立 4× 与 1× 的中位数差为 +0.0012 ms。默认主题 1920×1080 的分辨率原图仍显示一处障碍：打开“指定升级”或“自选改造”后，纸面上方本来完整可读的“卡牌栏位 0/5 · 共 0/10 张”被整行隐藏。原五控件专项覆盖货架卡名、短句和服务标题，容量计数未在其内。此候选进入 REWORK，保留矩阵用于跨尺寸比对，停止后续打包发布。[原图对照](../artifacts/cache/v114/production/freeze-4261bb11-issues/development-readers/matrix-label-review/default-1920-capacity.png) · [冻结处置](../artifacts/cache/v114/production/freeze-4261bb11-pipeline/disposition.json) · [十骰原始帧](../evidence/v114/performance/4261bb11/README.md)

扩展专项从真实的种子 5000 商店和另一组商品布局打开两个选择器，分别采集实际画面、原位强制显示、同姿撤纸、关闭后四态。1080p 原实现中，默认、瑞士、三彩和玻璃共 16 次误隐容量行。首轮四边修复在同窗通过六主题，1600×900 瑞士轻摆货架的“道具”仍然消失。原位有纸和无纸时，两字都能画出 132、126 个相同的像素。2560×1440 的“道具 0/2”则真的有一处笔画落入纸面。4K 中另外发现前景按钮的运动干扰了后台文字测量。原图、逐字计数和各次测试分别保留。[容量与分类原图记录](../artifacts/cache/v114/production/rework-4261bb11-issues/text-review/two-native-reds.json) · [1440p 纸边笔画](../artifacts/cache/v114/production/rework-4261bb11-issues/text-review/native-1440-one-pixel-original.json) · [4K 前景干扰](../artifacts/cache/v114/production/rework-4261bb11-issues/text-review/native-4k-original.json)

历史候选 `4261bb11` 的六主题矩阵已收齐 66 窗、990 页，47,808 项文字的实墨最低 13 像素。逐图复核发现原有完整文字被误隐 56 次，另有 134 次是本来会露残笔的词被整体遮住。`876534eb` 的六主题十一档专项恢复了全部 56 个原误隐点。在正式巡检入口重拍的八窗中，20 个可直接重现的原误隐点全部恢复，484 个近纸词与逐字专项的显隐一致。[旧冻结逐项归因](../artifacts/cache/v114/production/freeze-4261bb11-issues/development-readers/matrix-review/REWORK.md) · [八个原场景的修复比对](../artifacts/cache/v114/production/freeze-4261bb11-issues/picker-four-edges/readback/tilted-edges-matrix-probes.json)

## V1.1.4 独立复核与返工（2026-12-04）

修订产品提交 `a867caa135ee35ad99000c267c7882dc1c178b1a` 已在 Windows x64 开发包完成黑金主题种子 5000 的 237 个新局后命令，共 31 张实际画面。构建 GUID 为 `82e79e1adde140abab34fbf039687ffb`。实包的高亮提交可读出“回车”，两处弹窗均保留完整的“升级与服务”，首槽短句关闭前后的画面可定位。T01 扫描 139 个文件、3,599 个字符串，T02 严格核对 54 个入口，均无未决。2,311 个计分样例仅版本头第 49 字节变化，规则差异为零。下一轮以新的冻结提交重跑完整测试、双平台构建、解压回放及独立复核。[开发包回放](../artifacts/cache/v114/production/rework-09e88c70-issues/development-player-a867caa1/checked.json) · [Windows 成品实图](../artifacts/cache/v114/production/rework-09e88c70-issues/development-player-a867caa1/visual-review/shop-crops.png) · [可复核的产品来源与专项记录](../evidence/v114/review/rework-a867caa1.json)

冻结提交 `09e88c705e2e8cae47708c6c08fa49ebcc3ca732` 已完成双平台出包。用户指定的独立 Codex 会话核对 §14 的 49 项及附件，规格符合性、制作质量均判定为“有缺陷，未通过”。本候选进入 REWORK，未推送预发行。[独立报告原文](../evidence/v114/review/09e88c70.md)

实图复现三个问题。黑金主题高亮提交和免费撤回按钮中的“回”显示为实心块，Windows 包也可见。六套风格的指定升级和自选改造纸面边缘留下不完整的货架文字。附件点名的 14 张卡首句均与签署表一致，但原相册没有提供逐卡悬停图。返工分别追查标题字体字形、纸面遮挡判定和逐卡取证；上一轮底排拖动提示已在六主题两档完整显示。[黑金操作栏](../artifacts/cache/v114/production/freeze-09e88c70-issues/album-review/index.html) · [附录 A 逐卡要求](specs/v114/CARD_FACE_TEXT.md)

返工专项已在 720p、1080p 读到黑金按钮“回”的两个内部空区。最终字体烘焙与旧资源相比只少一个 80 字节的字符映射，其余字段和图集逐字节一致。14 张卡在六主题两档留下 168 张真实悬停原图，共查 3,612 个字元，首句最低实墨分别为 14 和 16 像素。货架首轮修复曾隐藏本可完整显示的“2233”。修订后，选择器保留打开时的货架姿态，边缘短词可在原有书写区内轻移。720p、1366×768、1080p 共 21/21 项通过，360 组文字全部在关窗后恢复。[字体原图](../artifacts/cache/v114/production/rework-09e88c70-issues/deco-hotkey/pilot-both-native.png) · [重烘比对](../artifacts/cache/v114/production/rework-09e88c70-issues/deco-hotkey/qa-repeat-baked-asset.json) · [168 张悬停实图](../artifacts/cache/v114/production/rework-09e88c70-issues/fourteen-hover/final-a867caa1/index.html) · [货架专项结果](../artifacts/cache/v114/production/rework-09e88c70-issues/shop-background/final-native/index.json)

该候选 EditMode 7,642/7,642，PlayMode 两档各 542/542，四组离线测试分别通过 4,294、643、2,573 和 718 项。全矩阵 66 窗 990 页，47,998 条文本最低实墨为 13 px；完整相册 1,044 对。Windows 解压成品六主题各执行 237 个新局后的命令，各有 31 张实图，结果与含新局的 238 条轨迹一致。Windows x64 压缩包 461,670,170 字节，macOS Universal 502,057,127 字节；Mac 真机尚未验证。两平台构建报告里的 1,140 张插画从 2,271,835,136 降至 633,187,876 字节。归档中的十骰七组原始 CSV 可独立复算。[正式阶段记录](../artifacts/cache/v114/production/freeze-09e88c70-pipeline/stages.json) · [十骰逐帧数据](../evidence/v114/performance/09e88c70/README.md) · [Windows 插画明细](../evidence/v114/packages/illustrations-09e88c70/windows/1140-illustrations.csv) · [Mac 插画明细](../evidence/v114/packages/illustrations-09e88c70/macos/1140-illustrations.csv)

## V1.1.4 开发记录（2026-12-03）

`4b9253d0` 的规则、会话、表现与 Python 全套分别通过 4,294、643、2,573、718 项。首次门禁调用的旧审计工具没有输出 DLL/PDB 配对字段，门禁实际失败。改用上一版本使用的 CodeView 审计工具，同一旧候选的五对 DLL/PDB 和 363 个源码文档全部匹配，重新执行的门禁绑定 9,801 份文件。旧候选因底排拖动提示进入返工，未用于出包。新候选需要独立的全套门禁结果。[四组宿主](../evidence/v114/hosts/freeze-4b9253d0/hosts.json) · [首次审计](../evidence/v114/unity/freeze-4b9253d0-pdb.json) · [配对审计](../evidence/v114/unity/freeze-4b9253d0-dll-pdb-20261204-012007-405014.json) · [补验门禁归档](../artifacts/cache/v114/production/freeze-4b9253d0-pipeline/historical-gate/inventory.json)

产品提交 `f1dd0d76` 修复底排调序提示。提示跟随抓点，下方放不下时显示在卡片上方；沿窗口四边移动时，两行始终落在纸面和可视区内。720p、1080p 两档专项各通过 9/9。六主题共 24 个边缘姿态、384 个字元均检出实墨，恢复原图后像素一致。相册同槽补采中，默认 720p 两行字高均为 13 px，瑞士 1080p 均为 19 px，可读出“提交栏 3 → 4 格”和“百变模仿 → 深蓝”。两张实图对应产品提交；全量窗口、十二份相册与发行构建待重新验证。[专项及两份新旧原图](../artifacts/cache/v114/production/rework-4b9253d0-issues/drag-geometry/README.md) · [文字审查证据](../artifacts/cache/v114/production/rework-4b9253d0-issues/text/f1dd0d76/receipt.json)

候选 `4b9253d0` 进入 REWORK。六主题两档相册的 `drag/02-moving` 显示，底排卡牌调序时，后果提示纸条越出窗口下沿，12/12 个画面都无法读完整文字。现有 DRAG03 已核对会话报价与提示字符串，漏查了屏内位置。保留原始绑定与裁切图，暂停该候选的发行构建。在独立工作区验证下方有空间时维持原布局、底部不足时移到卡上方，以及靠近左右边缘时整条提示仍可见。[12 窗原图清单](../artifacts/cache/v114/production/freeze-4b9253d0-issues/album-review/drag-bottom.json) · [同位置裁切](../artifacts/cache/v114/production/freeze-4b9253d0-issues/album-review/drag-moving-all.jpg) · [返工记录](../artifacts/cache/v114/production/freeze-4b9253d0-pipeline/c09-rework.json)

`4b9253d0` 已冻结。三份已签文字表核对完成，139 个文件中的 3,599 个文字字段通过术语检查。与 p1.1.3 比对，规则差异为零，含 2,311 个计分黄金样例的文件仅版本头相差一个字节。EditMode 7,642/7,642，1080p 与 720p PlayMode 各 536/536，三组均零跳过。六套主题共 66 个窗口、990 幅原图全部通过。47,998 条可见文本最低实墨字高 13 px，默认主题指定四档墨线的最大过渡均为 2 px。342 次放大分别追到桌布和封面托盘，相关原件及登记原因可逐窗查看。4K 和超宽使用编辑器离屏画面。[严格文字复核](../artifacts/cache/v114/production/freeze-4b9253d0-text/t02/review.md) · [规则与黄金样例](../artifacts/cache/v114/production/freeze-4b9253d0-text/rules.json) · [编辑器 NUnit](../evidence/v114/unity/nunit-20261203-203020.xml) · [1080p](../evidence/v114/unity/nunit-20261203-213753.xml) · [720p](../evidence/v114/unity/nunit-20261203-223737.xml) · [六主题逐页原图与测量](../artifacts/cache/v114/production/freeze-4b9253d0-issues/matrix-review/index.html) · [本次流水线](../artifacts/cache/v114/production/freeze-4b9253d0-pipeline/stages.json)

十骰正式 D10 满足 0.5 ms 的退化上限。1080p 全量窗口相对历史原版为 +0.0050 ms，同一冻结源独立 1× 到 4× 为 +0.0070 ms。同机依次运行原版 1×、新版 4×、原版 1×，中位帧时间依次为 1.9762、1.5694、1.5967 ms，每窗 360 个前台帧。原版独立工作区的四个着色器导入指纹与历史工程有差异，已核对着色器源码、依赖文件、导入包和窗口绑定。此前开发候选的超预算结果和同机专项的第一轮原件保留在各自目录。[七组原始 CSV 与复算说明](../evidence/v114/performance/4b9253d0/README.md) · [正式比较与原件](../artifacts/cache/v114/production/freeze-4b9253d0-perf/paired/qualification.json) · [第一轮三窗复算](../artifacts/cache/v114/production/freeze-e0d3878d-issues/perf-full/align-preflight/pilot-4b9253d0.json) · [导入指纹核验](../artifacts/cache/v114/production/freeze-e0d3878d-issues/perf-full/legacy-environment/A1-DIAGNOSIS.md)

产品提交 `8e615caf` 的六主题逐页实测在 720p、1080p 各通过 7/7，均零跳过。另在两个窗口分别单跑三张骰子商品的左右轻摆专项，各 1/1。54 张逐标签原图复算后，两个窗口所有实墨都在标题框内，还原时 RGB 零漂移；720p 保留字号 24、实际行墨 16 px。三张标题均保留纸面净空，松开后轻摆继续。接下来将同一候选交同机原版对照与完整冻结验证。[720p 七项](../evidence/v114/unity/nunit-20261203-200705.xml) · [1080p 七项](../evidence/v114/unity/nunit-20261203-201412.xml) · [原图与离线复算](../artifacts/cache/v114/production/rework-8e615caf-issues/loot-names/README.md)

战利品专项 `b1cc370b` 在 720p 固定同一轻摆姿态并单独隐藏、恢复每行标题，复现了第一、第二张特制骰子卡上的浅墨越界。合计 3 个像素，还原漂移为 0。已将品名两侧各扩入纸面留白 2 个设计单位，准备复测相反的轻摆姿态，以及六主题原窗口。[原始反例](../evidence/v114/unity/nunit-20261203-195629.xml) · [每个像素与原图](../artifacts/cache/v114/loot-name-ink/b1cc370ba3d56c31e63dc5bfd825e28c4685acd3/1280x720/)

`e0d3878d` 已修复四套主题生成器，7 个原失败测试按完整重生成流程全部通过。新冻结源 EditMode 7,642/7,642、1080p PlayMode 535/535。720p PlayMode 为 534/535。默认战利品 L5 的“金面 6 · 蓝面多”首字有一处浅墨落在原文字框边界附近，两次实图中的卡片轻摆姿态不同。保留原始图、蓝边及纸面颜色测量，增加同一实际姿态的独立文字显隐与还原取证。十骰 1080p 长测中位 2.4457 ms，同机独立短窗 1× 为 2.4711 ms、4× 为 2.2957 ms，比历史原版 1.5756 ms 高；同期旧版对照待测。[7 项复测](../artifacts/cache/v114/production/freeze-e0d3878d-issues/theme-schema/receipt.json) · [1080p](../evidence/v114/unity/nunit-20261203-184154.xml) · [720p](../evidence/v114/unity/nunit-20261203-194958.xml) · [字形与纸面原图](../artifacts/cache/v114/production/freeze-e0d3878d-issues/loot-default/ink/README.md) · [十骰短窗原件](../artifacts/cache/v114/production/freeze-e0d3878d-issues/perf-full/isolated-20261203-195034-540968/result.json)

候选 `2873f967` 在构建门禁进入 REWORK。EditMode 7,642/7,642，1080p 与 720p PlayMode 各 535/535，均零跳过。六主题 66 个窗口共 990 页通过，47,998 次文本测量的最低实墨为 13 px。六主题两档相册的 1,044 对新旧图已按同槽位配齐。规则、会话、表现宿主分别通过 4,294、643、2,573 项。Python 718 项中 7 项失败，涉及漫画、黑金、玻璃及瑞士主题的警示底色字段重生成和结构检查。两平台构建尚未开始。[Python 原始日志](../evidence/v114/hosts/freeze-2873f967/python.log) · [六主题逐窗记录](../artifacts/cache/v114/production/freeze-2873f967-issues/matrix-history/README.md) · [六主题相册对照](../artifacts/cache/v114/production/freeze-2873f967-issues/album-preflight/final-preview/index.html) · [冻结阶段记录](../artifacts/cache/v114/production/freeze-2873f967-pipeline/stages.json)

`0fe72e38` 的商店专项在 1366×768、1280×720、1920×1080 各通过 6/6，零跳过。三档均经过打开、选择重绘、取消和实际购买。指定升级与自选改造打开时，背景商品名残字消失，相邻标题五字仍可读。关闭后原商品名完整恢复。购买对子升级实扣 3 金币，自学使用数加一。三档共 24 个状态均留下三帧取证。产品提交 `b92d57c4` 以来仅调整取图用例，三份文字表及规则复核通过。此版本进入再次冻结验证。[1366×768](../evidence/v114/unity/nunit-20261203-122546.xml) · [720p](../evidence/v114/unity/nunit-20261203-122703.xml) · [1080p](../evidence/v114/unity/nunit-20261203-122820.xml) · [原失败窗口的 15 页复测](../artifacts/cache/v114/resolution/after/rework-b92d57c4-swiss-picker/1366x768/) · [文字与黄金样例](../artifacts/cache/v114/production/freeze-0fe72e38-text/rules.json)

`b92d57c4` 在瑞士 1366×768 重跑全部 15 页通过，两个弹窗的原残字已清除。普通商店整张原图逐像素一致，旁边“升级与服务”五字的墨迹在两种弹窗均完整。三档另跑商店专项各为 5/6，新加入的三帧检查在商品牌开始轻摆后捕获了不同姿态。720p、1366×768 发生在关闭弹窗后，1080p 发生在普通商店。现改为采集三帧时保持商品当下姿态，随后恢复，以复测刷新、取消和实际购买。[瑞士原窗复测](../evidence/v114/unity/nunit-20261203-121917.xml) · [1366×768 专项](../evidence/v114/unity/nunit-20261203-122032.xml) · [720p 专项](../evidence/v114/unity/nunit-20261203-122144.xml) · [1080p 专项](../evidence/v114/unity/nunit-20261203-122259.xml)

候选 664c14dc 补齐三彩、漫画、黑金、玻璃各 11 档诊断，44 个窗口、660 页全部通过。合计六主题 66 个窗口、990 页原图，唯一未通过的窗口是瑞士 1366×768 的两个商店弹窗。已接入局部修复，弹窗只在遮住一段背景文字中的完整字符时收起剩余片段，关闭后恢复。待真实窗口验证。[三彩](../artifacts/cache/v114/resolution/after/diagnostic-664c14dc-sancai/REPORT.md) · [漫画](../artifacts/cache/v114/resolution/after/diagnostic-664c14dc-comic/REPORT.md) · [黑金](../artifacts/cache/v114/resolution/after/diagnostic-664c14dc-deco/REPORT.md) · [玻璃](../artifacts/cache/v114/resolution/after/diagnostic-664c14dc-glass/REPORT.md)

冻结候选 `664c14dc` 的 EditMode 为 7,642/7,642，1080p 和 720p PlayMode 各为 534/534，零跳过。用例名与实际发现逐项一致。十骰性能对照各采 360 帧，旧版至新版 4× MSAA 的中位耗时从 1.5756 增至 1.5826 ms，增量 0.0070 ms，预算为 0.5 ms。默认风格 11 档共 165 页完成，最低实墨 13 像素。瑞士的 165 页中，1366×768 的指定升级、自选改造面板边缘各露出下层商品名“三条带一对”的 2 个像素。该候选停在分辨率巡检。其余四主题的补充诊断另行归档。[EditMode](../evidence/v114/unity/nunit-20261203-084510.xml) · [1080p](../evidence/v114/unity/nunit-20261203-094745.xml) · [720p](../evidence/v114/unity/nunit-20261203-104720.xml) · [十骰性能对照](../artifacts/cache/v114/production/freeze-664c14dc-perf/paired/20261203-104758-713161/result.json) · [默认 11 档](../artifacts/cache/v114/resolution/after/freeze-664c14dc-default/REPORT.md) · [瑞士逐帧诊断](../artifacts/cache/v114/production/freeze-664c14dc-issues/swiss-contour/README.md)

`a4090993` 的 720p 与 1080p 卡面专项各通过 23/23，均零跳过。六主题商店与终局的 24 组复制目标均完整，720p 整行高 14–15 像素，瑞士商店由 12 升至 15 像素；1080p 为 19–20 像素。24 组显隐还原帧逐字采样一致。三份签署文案表复核通过，`→` 仍只在图块排版前识别复制目标，玩家看到完整卡名。此产品提交与本轮记录进入冻结验证，下一步按真实发现清单执行 EditMode 及两档 PlayMode 全量。[720p NUnit](../evidence/v114/unity/nunit-20261203-083244.xml) · [1080p NUnit](../evidence/v114/unity/nunit-20261203-083601.xml) · [三帧原件与逐字测量](../artifacts/cache/v114/production/rework-a4090993-issues/ink/) · [文案复核](../artifacts/cache/v114/production/rework-a4090993-issues/text/README.md)

`7e0497d2` 的卡面专项在 1080p 通过 23/23，在 720p 通过 22/23，均零跳过。三彩、漫画、黑金商店的五字目标已完整落在底条内。六套主题的商店和终局共 24 组，逐字比较显示、隐藏、还原三帧，204 个字形均有墨迹。瑞士 720p 商店的“状元插金花”整行实测 12 像素，低于 13 像素，继续返工。同期的三份文案表通过严格核对，2,311 条计分黄金样例仅配置版本号一字节变化。[720p NUnit](../evidence/v114/unity/nunit-20261203-082353.xml) · [1080p NUnit](../evidence/v114/unity/nunit-20261203-082707.xml) · [逐帧原件](../artifacts/cache/v114/mimic-tile/7e0497d2487966aaf75ffb8d2bcb8853b179dd05/) · [规则逐字节核对](../artifacts/cache/v114/production/freeze-7e0497d2-text/rules.json)

产品提交 `49842720` 的 720p、1080p 专项分别为 17/23、18/23。两档都通过了玻璃卡名角色、六主题构筑图块净空、十卡排版及六种终局的检查。瑞士 C45 保留 19.5 号字和 13 个字形，1080p 的行间空白由 9 行像素调整到 5 行，底部由 0 行增加到 2 行。六主题的四字终局图块均通过。五字商店图块仍在返工，720p 的三彩、漫画、黑金实图检出数值文字横向越出底条；另有检查在卡牌轻摆时比较了不同参照点的坐标。[720p 实机](../evidence/v114/unity/nunit-20261203-081207.xml) · [1080p 实机](../evidence/v114/unity/nunit-20261203-081515.xml) · [C45 实墨](../artifacts/cache/v114/production/freeze-bc89c0ad-issues/compact-leading/after-C45.json) · [六主题图块原件](../artifacts/cache/v114/mimic-tile/4984272097c98a71d279b1dacf0bf16945f6e91f/)

冻结候选 `bc89c0ad` 在 Unity 6000.6.7f1 完成 EditMode 7,642/7,642、1080p PlayMode 523/523、720p PlayMode 520/523，均零跳过。720p 的三个失败是五字复制目标的数值条与图标框不同宽、彩绘玻璃卡名的字体角色检查、瑞士满载商店的构筑图块高度。保留三份原始 NUnit、各自的程序集绑定与失败画面。此候选处于 REWORK。[编辑器全量](../evidence/v114/unity/nunit-20261202-192221.xml) · [1080p 全量](../evidence/v114/unity/nunit-20261202-202510.xml) · [720p 全量](../evidence/v114/unity/nunit-20261202-212418.xml) · [三项失败详情](../artifacts/cache/v114/production/freeze-bc89c0ad-issues/all-720-failures.json)

## V1.1.4 开发记录（2026-12-02）

产品提交 `4a0af27a` 的卡面与历史回归专项在 720p 通过 12/12，在 1080p 通过 6/6，均零跳过。720p 的 C05 短句完整印出 11/11 个字符，TMP 溢出与截断标志均已清除。CT04 在两档各量完默认、瑞士两种风格合计 20 张卡。另有六主题的结算全屏巡检和真实鼠标干扰后的卡牌画廊检查在 720p 通过。正式冻结继续按完整发现清单执行。[720p 实机](../evidence/v114/unity/nunit-20261202-191144.xml) · [1080p 实机](../evidence/v114/unity/nunit-20261202-191325.xml) · [原图与纸面测量](../artifacts/cache/v114/production/rework-2fec168d-issues/card/after/4a0af27a/) · [最终文字核对](../artifacts/cache/v114/production/rework-2fec168d-issues/text-4a0af27a/README.md)

`2fec168d` 在 1920×1080 和 1280×720 实跑同一组 18 项，每档通过 17 项，均零跳过。两档各测 35 个骰子投影，遮挡及还原变化均为零。六主题战利品通过，瑞士、玻璃的八枚实测序号字高为 14–16 px，八个卡牌实例解除姿态保持后都恢复轻摆。余下两项分别是瑞士 1080p 十张牌中 C45 的纸面边界、720p 四张牌中 C05 的短句行盒。原图、原始报告与返工分别保留。[1080p NUnit](../evidence/v114/unity/nunit-20261202-185543.xml) · [720p NUnit](../evidence/v114/unity/nunit-20261202-190031.xml) · [逐像素复算](../artifacts/cache/v114/production/rework-2fec168d-issues/paired/)

冻结候选 `c17de601` 的原生发现为 EditMode 7,642、PlayMode 523，各自留存发现时的五份实际程序集身份。全量 EditMode 7,642/7,642，1080p 全量 PlayMode 517/523，均零跳过。六个失败分别出现在手牌、最大容量引导、十张牌的序号文字盒，漫画骰子边缘的扫光，以及瑞士、玻璃主题的构筑图块轻摆。此候选停在 REWORK。修复把序号 19 号字所需约 27.51 设计单位的行盒置于原圆心，并让像素对照拍到同一动画姿态。随后在两档真实窗口验证。[测试发现](../evidence/v114/unity/freeze-c17de601-discover/) · [EditMode 全量](../evidence/v114/unity/nunit-20261202-174526.xml) · [1080p 全量](../evidence/v114/unity/nunit-20261202-184726.xml) · [六个失败及原始消息](../artifacts/cache/v114/production/freeze-c17de601-issues/all-failures.json) · [序号原图](../artifacts/cache/v114/production/freeze-c17de601-issues/ordinal/four-real-ordinals-1to1.png)

产品提交 `5d3350d9` 的 720p 卡面回归通过 8/8，零跳过。标准、紧凑、图块卡及终局构筑通过，三彩 C21 新建和复用卡面都印出完整短句。六主题核对 90 枚数值徽章与 54 次真实指针点击。15 页窗口巡检通过。默认商店“点数和 26”的两个末位从只剩 3 px、2 px 的可见笔画恢复为各 13 px。最终发布另行绑定冻结测试、发行包和独立结论。[八项 NUnit](../evidence/v114/unity/nunit-20261202-173316.xml) · [六主题徽章原件](../artifacts/cache/v114/value-badge-ink/5d3350d9a5018c3c1a5b7658d12754c0e5f25275/) · [骰子商品逐字与原图](../artifacts/cache/v114/sh07/71b2ad28-20261202-171813984/)

`edffeba4` 的 720p 商店与战利品专项通过 11/16。四种实际入口的卡牌浮窗、六主题战利品、普通商店、留有奖励时离店及黑金／玻璃选面确认文字均通过。余下五项集中在紧凑卡角标、图块显示长复制目标，以及测试画廊在换主题时被提前销毁。本轮保留了逐字实测原图和失败收据。[十六项 NUnit](../evidence/v114/unity/nunit-20261202-172908.xml)

`71b2ad28` 的 720p 快速复测通过 5/9，零跳过。六套主题对普通和同名骰子均读到了完整副标题，按真实报价买入并核对了六面，另存有画廊长商品名的原图。压力关末行、漫画封面墨线、手牌失效提示与十张牌下的长数值牌也通过。继续返工紧凑卡、标准卡的插画空间、浮窗段距和新建卡的首次指针检测。[九项 NUnit](../evidence/v114/unity/nunit-20261202-171949.xml) · [商店六风格实图](../artifacts/cache/v114/sh07/71b2ad28-20261202-171813984/)

720p 全量窗口诊断在 `a3da3240` 完成。521 项中通过 495 项、失败 26 项，零跳过及未定项，用时 3,448.746 秒。源码、编辑器程序集和实际窗口绑定一致。原始界面证据另存 2,666 份。集中返工覆盖小窗卡面、商店骰子、附魔标题和压力关末行；卡牌浮窗中标题和数值行的布局框相交 1 个设计单位，漫画按钮的两处墨线仍需复测。[全量 NUnit](../evidence/v114/unity/nunit-20261202-171217.xml) · [原图与测量索引](../artifacts/cache/v114/window-history/diagnostic-a3da3240-720-full/native-files.json)

本地版本分支 `codex/v1.1.4`，配置 p1.1.4、存档结构 10。CP1 已批准五套风格推广、三份文字表、全量内容插画与局部字号重排。六套风格已接入，当前处于实机验证和返工阶段。用户指定由未参与开发的 Codex 会话只读复核冻结版本，分别判断规格符合性与制作质量。[CP1 签署](specs/v114/CP1_DECISION.md) · [冻结与复核安排](specs/v114/DELIVERY.md) · [开发记录](tasks/P0-V114.md)

- 720p 专项 `a3da3240` 为 19/34，零跳过。六套封面的两种存档状态均满足 4.5∶1，黑金分别为 6.01∶1、8.09∶1。自选改造 U06 的 38 个非空字形均实印，四区为 15–16 px。15 页分辨率巡检的原始 issues 列表均为空；另一套实机巡检检查到骰子商品总点数被价格按钮盖住、卡牌数值牌与序号圆片的纸面不够宽或高、部分构筑标题与图块相碰。这些问题及 C21 紧凑短句正在修复。独立发布复核仍待冻结。[720p 专项](../evidence/v114/unity/nunit-20261202-161201.xml) · [U06、卡面和封面实图](../artifacts/cache/v114/production/screenwalk-rework/round2/a3da3240/after-1280x720/review.json)
- 1080p 集中复测 `b68a9f80` 通过 30/33。六主题战利品、封面字体角色、真实交易和锁定动画均通过。瑞士主题得分与警告角标的最低亮度对比从 1.05∶1 升至 2.51∶1，最近一对颜色的 CIEDE2000 色差由 1.5 升至 22.6。剩余三项为黑金封面“一”的细笔画、插画矩形的浮点舍入与两套主题的 C21 紧凑短句；前两项在其后的 720p 专项通过。[1080p 复测](../evidence/v114/unity/nunit-20261202-155936.xml) · [六主题角标读数](../artifacts/cache/v114/production/freeze-866-badges/b68a9f80-1080/value-warning-badges.txt)
- 候选 `86609144` 的 EditMode 7,642/7,642 通过。1080p 全量 PlayMode 用时 3,580.134 秒，493/521 通过，28 项失败，零跳过。返工包括封面主按钮字重、漫画角标纸面、紧凑卡和自选改造的排字、四种风格的警告色、超量锁定提示、战利品序号及旧窗口用例。[全量窗口结果](../evidence/v114/unity/nunit-20261202-153322.xml) · [编辑器结果](../evidence/v114/unity/nunit-20261202-143227.xml)
- 首次冻结候选 `7b04bb2f` 的 EditMode 为 7,642/7,642，PlayMode 实际发现 521 项。窗口回归发现旧断言仍使用改版前的选面文案与模拟缺图主题的牌面尺寸。按已签文字和真实回退入口核对后，1080p 原失败项通过 9/9。[全量 EditMode](../evidence/v114/unity/nunit-20261202-134312.xml) · [九项复测](../evidence/v114/unity/nunit-20261202-135624.xml)
- 实际购买后，C52 在原商店的卖价受实付 1 金币封顶，离店后恢复为 2 金币。通用详情一度丢失售价分项；现已在“交易”段显示基础价、成长和聚宝盆，持有卡浮窗也显示同店上限。C41 的实测样例为 14 = 4 + 6 + 4。720p 的五项交易与浮窗用例通过 5/5。[原失败](../evidence/v114/unity/nunit-20261202-135000.xml) · [720p 窗口回归](../evidence/v114/unity/nunit-20261202-140124.xml)

- Windows 开发包第二轮使用 `8e602ab5` 和种子 5000。238 步实际操作产生 31 张图，核对了 1,731 个文字字段。两张新增截图显示商店的“指定升级”和“自选改造”。回到商店后的状态及第 12 关终局与原回放一致。[回放结果](../artifacts/cache/v114/production/dev-windows-tour-02/checked.json)
- 修复紧凑货架、弹窗背景残字和概率小数点后，默认主题在 720p、768p、900p、1440p 各采 15 页，实际最低字高分别为 13、13、13、15 px，四档面板、按钮和卡框墨线的最大过渡均为 2 px。1366×768 的六行概率各自留下 8–10 个小数点墨迹像素。四档骰子描边经五行原图与黑白标定复算，归一化宽度极差 0.1771 设计像素。[四档巡检](../artifacts/cache/v114/resolution/after/dev-optics2-default/REPORT.md) · [文字复核](../artifacts/cache/v114/production/text-check-60cd96aa/reconciled/review.md)

- 六套主题的 1080p 骰子与浮窗专项首轮通过 30/37。修正唐三彩黄金面的骰点外圈、瑞士金面反射与图鉴取证方法后，六主题材质、主题切换和封面复测 38/38。唐三彩骰点外圈对比度从 2.38∶1 提升至 6.70∶1。六主题共 48 个图鉴状态在还原帧均稳定，十二种有档或无档的封面共复核 1,218 个可见字形，最低对比 4.97∶1。[首轮失败](../evidence/v114/unity/nunit-20261202-114356.xml) · [复测 NUnit](../evidence/v114/unity/nunit-20261202-115729.xml) · [六主题实图](../artifacts/cache/v114/theme-rollout/swiss-review/final115729-six-styles-native.png)
- 五个推广主题的改前原图已采齐。720p 和 1080p 每主题、每档各 87 幅，共 870 幅。每组保留四个用例的 NUnit、源码和程序集绑定、字体与原图散列。[推广审阅页](../artifacts/cache/v114/theme-rollout/review/index.html) · [原始收据](../artifacts/cache/v114/theme-rollout/matrix/before)
- 开发版全量 EditMode 通过 7,639/7,642。三项失败涉及旧版结算图标采样约定及本机构建身份。修复后，原三项逐项复测 3/3，冻结后另行重跑全套。[全量首次记录](../evidence/v114/unity/nunit-20261202-113411.xml) · [原失败项复测](../evidence/v114/unity/nunit-20261202-124841.xml)
- 六套几何专项首轮 34/42。修复牌骰间距、锁定槽压边和黑金阴影后通过 42/42。六主题封面的牌与骰最小间距均超过 17 个设计单位，黑金骰底附近 668 个样本中，301 个达到 8% 的暗化门槛。720p 的指定升级、自选改造和全页字形检查复测 2/2。[几何首轮](../evidence/v114/unity/nunit-20261202-122342.xml) · [几何复测](../evidence/v114/unity/nunit-20261202-124409.xml) · [弹窗复测](../evidence/v114/unity/nunit-20261202-124542.xml)
- Windows 开发包 `9f17c822` 按种子 5000 完成新局及后续 237 个指令，第 12 关结束，核对 29 张原图及 1,463 个显示字段。新版成品回放另加指定升级与自选改造两张实图。对照 V1.1.3 的原生构建报告，1,140 张相同路径和 GUID 的插画数据由 2,271,835,136 字节降至 633,187,876 字节。最终 ZIP 大小随冻结构建记录。[开发包回放](../artifacts/cache/v114/production/dev-windows-tour-01/checked.json) · [逐主题构建用量](../artifacts/cache/v114/production/packed-illustrations/windows-dev/theme-totals.csv)

- 推广实测（2026-12-02）。每套正式风格有 190 张内容插画，合计 1,140 张。编辑器已逐项验收内容插画、徽章与紧凑图，4/4 项通过。全部插画各级数据为 624,957,868 字节，六套编辑器纹理对象合计 1,250,981,848 字节。发行包体另测。正式卡面配置与 150 份浮窗已落地，补齐“自选改造”弹窗标题后，字表含 682 个标题字和 1,090 个粗体字。720p 实机的 150 张卡、16 种成长、骰面与旧版回归九项全部通过。[Unity 插画验收](../evidence/v114/unity/nunit-20261202-110530.xml) · [开发记录](tasks/P0-V114.md)
- 默认风格 720p 修复后，十五页的 724 个可见文字对象最低 13 px，273 条墨线剖面最大 2 px，逐项结果为零问题。无存档与有存档的菜单原生截图分别测 102 和 101 个字，720p 最低对比 4.615，1080p 为 5.449；1080p 此开发轮运行期间有其他源码改动，正式冻结须复跑。[720p 原图及测量](../artifacts/cache/v114/resolution/after/signed-ui-smoke-02/REPORT.md) · [菜单逐字测量](../artifacts/cache/v114/menu-ink/default)
- 十一档改前、改后各 165 页。44 次点击命中，300 个外侧遮罩点均按预期变色。骰宽相对差由 11.111% 降至 0.000037%，轮廓宽差为 0.5 设计像素，达到上限。十二张样例插画编辑器纹理对象占用从 144.0 降至 31.6 MiB。4K 默认托盘实测放大 1.600 倍，原件像素能力与处置已归档。4K 和超宽使用编辑器离屏画面。[正式巡检](../artifacts/cache/v114/resolution/after/cp1-v3/REPORT.md) · [分辨率独立复核](../cache/v114/res-work/upscale/after-cp1-v3/INDEPENDENT.md) · [插画原图对比](../artifacts/cache/v114/resolution/cp1-compare/index.html)
- S04 留有 954 条逐对象观测，包含标点、裁切和完整小字。720p 商店类别约 10 px、槽号 9 px。提高图集采样或锐度后仍低于 13 px。S07 留有 30 条，含 18 条超宽测线和 12 条缺少可归属测线的页面分类。默认材质从 1× 到 4× 的十骰帧时间中位数增加 0.0059 ms，预算 0.5 ms。[小字实拍](../artifacts/cache/v114/font-sampling-trial/window-01-review/review.md) · [墨线原生像素](../artifacts/cache/v114/dice/edge-check/final-v3/REVIEW.md) · [十骰帧时间](../artifacts/cache/v114/dice/visual-review/d10-final-20261202-034520-301/REVIEW.md)
- 隔离候选 `f40799d9` 的规则、会话、表现宿主分别通过 4,294、643、2,573 项。Python 全套 687/687。两组均保存完整运行日志，源版本与逐项结果已经核验。[宿主与 Python 结果](../evidence/v114/cp1-hosts/f40799d9/hosts.json)
- M02 原有封面文字用例在 720p 和 1080p 各通过 1/1，设计字色对背景的最低比值为 5.45∶1。720p 原图有个别细字着墨不足，包含主按钮及两张正面卡的短句。具体字符和坐标已留存。[封面文字实测](../artifacts/cache/v114/dice/visual-review/m02/REVIEW.md)
- 协调者串行使用 Unity 取证。六套十一档巡检、冻结全量回归、双平台构建、Windows 解压回放与独立只读复核完成后方可预发行。CP2 由用户试玩，macOS 真机启动尚未验证。

### 立项与早期验证

已从 `cd0dd745` 建立 `codex/v1.1.4`。任务、准备度、责任人与验收入口见 [P0-V114](tasks/P0-V114.md)。启动时两个规格文件、方案交接段落与旧缓存均已保留。W0 已通过 Windows 上 Unity 6000.6.7f1 的 EditMode 基线（7,640/7,640，跳过 0，314.88 秒），原始 NUnit 与源码绑定保存在本机 `evidence/v114/unity/nunit-20261201-173419.*`。表现宿主已恢复编译并通过 2,573 项。当时 W10 进入 IMPLEMENTING，开发前配置仍为 p1.1.3、存档版本 10。首轮 1920×1080 全量 PlayMode 用时 3,306.493 秒，386/388 通过、2 项旧字号枚举计数失败。已修正并保留原报告，复跑时由 W10 验证者独占原工程编辑器。另建了本地集成分支 `codex/v1.1.4-cp1`，用于保存默认样例源码。默认风格样例与文案均待 CP1 实机审阅。

### W10 窗口与默认样例验证

- W10 修改前后的界面公用同一组采集用例。在修正卡牌画廊复用和切页时机后，1080p 改前取证 5/5，87 张实机图的尺寸和哈希均已核对；两轮取证失败的 NUnit 记录一并保留。十骰场景在 1080p、MSAA 1×、窗口持续聚焦下采到 360 帧，帧时间中位数 1.5271 ms，P95 1.6860 ms。[成功轮次](../evidence/v114/unity/nunit-20261201-193102.xml)
- W10 的 Python 全套 645/645。默认样例候选配置在实际 .NET 宿主通过 7,510 项（规则 4,294、会话 643、表现 2,573）。用临时存档验证了旧版本槽位及备份的清理，以及相同版本正常恢复。参见[开发记录](tasks/P0-V114.md)。
- 720p 修改前另采 15 页。确认完整显示的关卡序号墨迹高 10–11 px，商店分类可低至 8–10 px。原测量还包括装饰字形、仅在滚动视口边缘露出的行，以及弹窗下被错归给后台的文字。原始 244 条字号记录全部保留。贴图的 967 次缩小告警按实际资源追溯后，对应 42 个 UI 素材和 25 张内容插画。[窗口数据](../evidence/v114/unity/w10-720-res-smoke-a-measures.json) · [实际字形裁切](../artifacts/cache/v114/glyph-attribution/crop-evidence.png) · [贴图归属](../artifacts/cache/v114/res05-smoke/REPORT.md)
- W10 在同一提交 `3593dc62` 的 720p 全量通过 394/394，失败、跳过和不确定均为 0，用时 3,150.085 秒。[NUnit](../evidence/v114/unity/nunit-20261201-202825.xml) · [87 张截图绑定](../evidence/v114/unity/w10-720-full-a-albums.json)。1080p 全量亦通过 394/394，用时 3,289.720 秒，两档源码与程序集在各自运行前后一致。[1080p NUnit](../evidence/v114/unity/nunit-20261201-212441.xml)。该轮结束后，原项目转入 W1 独立窗口验证。小字号另提请用户决定是否准许在图集优化仍达不到 13 px 时局部改排。当前尚无 CP1 签署、RC 构建或发布记录。


### 默认样例的源码与验证范围

早期默认样例源码在本地分支 `codex/v1.1.4-cp1` 集成。游戏代码截至 `1d47809c`，其后审阅哈希校验及文案记录截至 `33409eda`。样例配置为 p1.1.4、存档结构为 10，普通卡面限定十二张，默认封面另读 C48。Core、Runtime、Editor、EditMode 与 PlayModeTests 五个程序集离线编译通过；编译记录见 `artifacts/cache/v114/integration-compile/cover-unlock-1d47809c8f5d/checks.json`。开发分组和提交号见 [P0-V114](tasks/P0-V114.md)。后续已完成 Unity 默认模型、材质与字体导入，实测进展见本节开头与开发日志。


## V1.1.4 立项交接原始记录（开发进度见上）

**2026-12-01 用户提出 V1.1.4 的意见**：封面左侧重排、骰子陷进桌面、骰子画法与黄金材质、卡面简化与成长值同步与浮窗、自选改造与指定升级的设计、文字精简、掷骰与提交分成固定按钮、玩家视角审计；同日追加“我的构筑”拖动卡牌时卡片跟随鼠标。用户说明本版由 Claude 写详细计划、之后交 Codex 实施。

**同日用户批准**：“都按推荐，加一个要求，文字缩放功能不要了，但是要保证在不同分辨率下显示效果最佳，更新一下方案，我准备交给codex开发了。”D1–D6 按推荐定，新增 D7（取消文字缩放；各分辨率下的显示质量，方案 §12A）。

交付两份文档，都在工作树里、**没有提交**：

- [V1.1.4 更新方案](specs/v114/UPDATE_PLAN.md)：各条意见的原因（截图与代码位置）、工作包 W0–W10、每包的做法与要改的测试、验收条件 V114-*、风险、给 Codex 的工作规则。
- [附录 A 卡面文字表](specs/v114/CARD_FACE_TEXT.md)：150 张卡的数值角标与卡面短句（新写，待用户确认）。脚本核对过：150 个 ID 与卡名和 p1.1.3 配置一一对应，短句都不超过 16 字。

状态与限制：

- **没有改动任何游戏文件、配置、测试或工具，没有占用 Unity 写锁，没有运行游戏。** 现状来自三次只读代码调查与约 40 张已有的实机截图（`evidence/v113/replays/final/`、`artifacts/cache/v11*`）。
- 已确认的原因：骰子中心放在 y=0、桌面在 y=−0.58，尺寸超过 1.16 的骰子穿进桌面；黄金面只有四条细条加一个金环；数值角标直接画在插画左上角、没有预留行；“我的构筑”图块按旧规格不画数值；操作栏只有一个主按钮位；拖动卡牌时跟着鼠标的是一块文字面板。
- 没有验证的：方案里封面的默认风格坐标是按截图估的起始值；骰子的着色参数、卡面与界面文字都是提案；“换风格后骰面颜色残留”是读代码得出的，没有实机验证。动画节奏、音效、手感没有审计。分辨率部分的现状（界面件贴图按 4K 画、不带多级渐远纹理；测试只在 1080p 与 720p 两档跑）取自代码与规格，“细线发虚、小字不清”是按取样比例推断的，方案要求先巡检再改。
- **已定**：D1 配置升 p1.1.4、只改文字；D2 骰子按方案方向做；D3 不重画托盘；D4 采用卡面文字表；D5 做配重记号；D6 不动 Development Build 角标；D7 取消文字缩放。
- **仍要等用户的**：检查点 CP1（默认风格的实机样例：骰子画法、封面构图、卡面与浮窗、三份文字表、分辨率对照）；插画导入设置是否全量改（方案 §12A.3）；CP2 试玩。
- **下一步**：Codex 按方案 §16 开工：建分支 `codex/v1.1.4`（自 `codex/v1.1.3` @ `cd0dd745`）与任务契约 `docs/tasks/P0-V114.md`，先做 W0、取消文字缩放、W1、W6。两份方案文档还没有提交，开工时一并提交。
- 文件锁：无。

## V1.1.3 卡牌、商店与流派强度（REVIEW，p1.1.3-rc.1 已发布）

**2026-12-01 已发布试玩候选版**：[p1.1.3-rc.1](https://github.com/XDwudi/game2/releases/tag/p1.1.3-rc.1)（预发行）。
- 标签指向 `a809097d`，构建源为冻结提交 `f361ba20`。
- 两个包上传后由发布工具重新下载，SHA-256 与本地一致：Windows `8c720323…`（930,269,673 字节，313 个文件），macOS `aae654ed…`（970,661,509 字节，315 个文件）。
- 发布收据在本机 `evidence/v113/delivery/github-release-p1.1.3-rc.1.json`（SHA-256 `a155adc4…`），照前例不提交；`evidence/v113/` 下的 NUnit 报告、包收据、回放与复核报告同样不提交。
- 分支 `codex/v1.1.3` 已推送。Unity 工程写锁未占用，编辑器已退出，`DiceChineseFallback.asset` 每次运行后已还原。
- **下一步**：用户试玩 p1.1.3-rc.1，并就下面“待用户决定”的几项定方向；下一版先修“下一版要修”所列各项。

**2026-11-30 用户确认方案并开工**，修改 U1–U6 记在[方案](specs/v113/UPDATE_PROPOSAL.md)“用户决定”一节：首领宝物先不做；宁缺毋滥改为 ×2、永久骰比初始每少 1 颗 +1（最多 ×5）；不加全局回响，改为稀有卡回旋镖（每次重复计分 ×1.1，含表里如一）；灌铅不降级、价格 +1；其余按推荐。分工：重要任务 Claude 亲自做，简单任务和生图交给 Codex，Claude 验收。分支 `codex/v1.1.3`（自 `98e3644d`），任务契约 [P0-V113](tasks/P0-V113.md)，规则规格 [RULES_DELTA](specs/v113/RULES_DELTA.md)，测试改动逐条记在 [TEST_CHANGES](specs/v113/TEST_CHANGES.md)。

### 进度（2026-12-01）

| 包 | 状态 | 说明 |
| --- | --- | --- |
| W1 规格 | 完成 | 方案、用户决定、RULES_DELTA（歧义 A01–A11）、任务契约 |
| W2 配置 | 完成 | `tools/v113_config.py` 生成 p1.1.3（150 张卡、稀有 31 张、U07 删除、L5 两件、O03 文字改为满骰替换）；目标取 W6 第 t3 轮，`TARGETS_PROVISIONAL = False`；配置 SHA-256 `3f7b0721…` |
| W3 规则与会话 | 完成 | 按手提交栏、升级合法性、新骰替换、特制骰子、C157/C158 与改动卡；四个纯函数提出到 `ControllerRules`（黄金对拍用）；祭坛：卖祭坛本身不成长（A10） |
| W4 黄金样例 | 完成 | 独立参考实现两轮（含 A07 调试局截断、C69 新样例 Z096–Z102）：2,311 份计分样例、171 条纯函数、8 组货架；规则宿主 4,294/4,294、会话宿主 643/643 |
| W5 模拟器 | 完成 | 快速计分与核心 30,000 手 0 差异；机器人会替换最弱骰 |
| W6 校准 | 完成 | 见 [W6_CALIBRATION](specs/v113/W6_CALIBRATION.md)。t3 目标（第 7–24 关在 t2 基础上 ×1.10，第 24 关 3,200 万）：种子 5000–5299 通关 29.0%、首领关占失败 40.4%；1,500 局 32.3% / 41.5%（BZ-09 通过）。BZ-06 29/31、BZ-07 部分不通过、BZ-08 不通过（66%），见下方“待用户决定” |
| W7 界面 | 完成 | 满骰买骰/领骰走整颗选择替换、“替换”按钮字、详情页“换掉一颗”、升级行“现在打不出”、回旋镖 ×1.1^n、缴械失效卡悬停、祭坛成长记录；测试改动 T-UI-01–18 |
| W8 美术与文字 | 完成 | C79/C78 插画按新编号改名为 C157/C158（沿用已获采纳），U07 美术删除；图标裁切表与安装清单（`reusedFrom`）更新；字体图集重烘（`74f954d4`） |
| W9 冻结与发布 | 进行中 | 见下方冻结链 |

### W9 冻结链（冻结提交 `f361ba20`，2026-12-01）

- 第一个冻结候选 `72c6e360` 的 macOS 打包被 L2 检查拒绝（`CFBundleShortVersionString` 仍是 1.1.2）。`f361ba20` 只把 `bundleVersion` 改为 1.1.3 并加了复核任务书与发布说明草稿，所有门禁运行在它上面重做；`72c6e360` 构建的 Windows 包与收据已删除。
- 全量测试零失败零跳过：EditMode 7,640/7,640（`nunit-20261201-101610.xml`）；PlayMode 1920×1080 为 391/391（`nunit-20261201-130044.xml`，同一提交的第一次 1080 运行 390/391，失败的是计时用例 `PLAY_W20X_00`，原样重跑通过，记在 TEST_CHANGES“冻结运行记录”），1280×720 为 391/391（`nunit-20261201-141812.xml`）。
- PDB 审计：5 个程序集、333 个源文件，0 处不符（`pdb-f361ba20.json`）。门禁 `evidence/v113/unity/build-gate.json` 通过，绑定 8,160 个文件。
- 两个平台门禁构建成功（构建报告 `build-windows-eb9e1333….json`、`build-macos-2d30369f….json`）。包：Windows `8c720323…`（930,269,673 字节，313 个文件），macOS `aae654ed…`（970,661,509 字节，315 个文件）。
- 回放：轨迹 `evidence/v113/replays/trace-p113-5000-full.json`（种子 5000，第 12 关首领关失败）在 Windows 包上六主题回放，每套 237 步、日志错误 0、终局与轨迹一致（`evidence/v113/replays/final/`）。协调者看了战利品、商店与终局截图（默认、三彩、玻璃、漫画）。
- 独立只读复核（`evidence/v113/review/final.md`，SHA-256 `dd3a969c…`，绑定在发布说明里）：两个结论都是“有缺陷”，**没有阻塞项**。
  - 复核者自己重跑：规则宿主 4,294、会话宿主 643 全过；表现宿主 2,573 全过（但仓库里的工程要先改一条路径才能编译，见 N2）；Python 全套 636 条通过；黄金样例检查通过；`verify` 30 万次 0 差异；规定 300 局（种子 5000–5299）29.0% 通关、首领关占失败 40.4%，与登记的 t3 运行逐值 53,480 个 0 不符。门禁、三份报告、绑定快照、PDB、两个包（628 个文件、macOS 封印与两个切片的签名、`CFBundleShortVersionString` 1.1.3）、回放全部核对一致。
  - 规格符合性：BZ-04、BZ-05、BZ-09 通过；BZ-01–03 规则与会话层通过，PlayMode 部分覆盖不完整（N3：没有用例真正完成一次满骰替换，缴械改格数没有画面断言）；BZ-06、BZ-07、BZ-08 未达标但数字属实（已在下面报告用户）。
  - 缺陷与处理：N1 特制骰子说明“点数取你骰面最多的点数”只对同组第一颗同点骰成立（规则：第 k 颗取第 k 多的点数）——发布说明已改准，游戏内文字写入已知问题，下一版改配置；N2 表现宿主 `PresentationValidation.csproj` 仍引用改名前的 `V112GoldenTests.cs`（在冻结范围内，下次冻结前修）；N4 W6 记录“与 t3 逐项相同”的说法已改准；N5 发布说明两处措辞已改；N6 `Assets/InitTestScene*` 325 对仍在（V1.1.2 Q6 遗留，不进构建）；N7 冻结前三次复查已补记到 TEST_CHANGES。

**待用户决定**（试玩后）：
- BZ-07：后期上限情景只有 W05（4 骰宁缺毋滥）够到第 24 关；W06、W09、W19、W20 停在第 21–22 关；再计流派 0 级成型只到第 4 关。是否加强。
- BZ-08：特制骰子领取率 66.2%（目标 70%）；没满 8 颗时 87%，满 8 颗时 43%。是否加强后期的特制骰子。
- BZ-06：牌型提升（静态情景量不出）、灌铅（×1.29，U4 保持稀有）没到 ×1.5。
- BZ-11 真人试玩归用户；macOS 真机启动照旧没有结果。V1.1.2 遗留 Q1–Q3 照旧。

**下一版要修**（不影响本次预发行）：N1 游戏内特制骰子说明；N2 表现宿主路径；N6 删 `InitTestScene*`；`PLAY_W20X_00` 计时容差（32 位浮点，见 TEST_CHANGES 冻结运行记录）；N3 补一个满骰完成替换与缴械改格数的 PlayMode 断言。

### 方案阶段记录（2026-11-30）

2026-11-30 用户提出 V1.1.3 的 12 条意见（两张预算卡换机制、缴械与大量提交的 BUG、留白与红色共鸣加强、七豹子升级报价消失、再计机制、减骰流派强度、满骰买骰、稀有卡定位、首领宝物与强力骰子、删随机改骰面、整理流派强度），要求先出方案，同意后开发。

交付 [V1.1.3 更新方案](specs/v113/UPDATE_PROPOSAL.md)：两个 BUG 的原因已在代码里确认（提交栏入关时固定；升级合法性按商店当时的提交栏格数）；卡牌 6 张换机制或新增、6 张稀有降罕见；再计新规则“回响”；9 种首领宝物与新特制骰子；14 个流派的现状与处理；待决定 D1–D14。

- **没有改动任何游戏文件、配置、测试或仓库里的模拟器，没有占用 Unity 写锁，没有提交。**
- 方案里的“改动后”数字来自会话临时目录里的模拟器副本（快速计分模型加试算开关，编译仓库现行规则核心，配置 SHA-256 `879f1cac…`），是估算；正式数值以开发时 W5、W6 在真实规则上的实测为准。
- （方案阶段的“下一步”已由用户当天的答复完成。）V1.1.2 的三个待决问题（沉默窗口、L5 同名叠加、终局目标）仍按用户 11-30 的答复等试玩后定（D14）。

## V1.1.2 首领减益重做（REVIEW，p1.1.2-rc.1 已发布）

**2026-11-30 已发布试玩候选版**：[p1.1.2-rc.1](https://github.com/XDwudi/game2/releases/tag/p1.1.2-rc.1)（预发行）。
- 标签指向 `f5cb8764`，构建源为冻结提交 `28fe6af6`。
- 两个包上传后由发布工具重新下载，SHA-256 与本地一致：Windows `d3e93f7d…`（934,241,082 字节，313 个文件），macOS `e4d1539d…`（974,627,541 字节，315 个文件）。
- 发布收据在本机 `evidence/v112/delivery/github-release-p1.1.2-rc.1.json`，照前例不提交；`evidence/v112/` 下的 NUnit 报告、包收据、回放与复核报告同样不提交。
- 分支 `codex/v1.1.2` 已推送。Unity 工程写锁未占用，编辑器已退出，`DiceChineseFallback.asset` 每次运行后已还原。

**W9 冻结链（Claude 串行实跑，冻结提交 `28fe6af6`）：**
- 全量测试零失败零跳过：EditMode 7347/7347（`nunit-20261129-225802.xml`）；PlayMode 1920×1080 为 391/391（`nunit-20261130-001934.xml`），1280×720 为 391/391（`nunit-20261130-013714.xml`），两份的分辨率实测用例都写着本档分辨率。之前两次全量的失败（9 条、2 条）逐条归因与修正见 [TEST_CHANGES](specs/v112/TEST_CHANGES.md) W9 两节。
- PDB 审计：5 个程序集、332 个源文件，0 处不符。门禁 `evidence/v112/unity/build-gate.json` 通过，绑定 8158 个文件。
- 两个平台的门禁构建都成功；macOS 包内 `CFBundleShortVersionString` 为 1.1.2（L2）。
- 回放：轨迹 `evidence/v112/replays/trace-p112-5000-full.json`（种子 5000，第 12 关首领关失败）在 Windows 包上六主题回放，每套 222/222 步、日志错误 0、终局与轨迹一致（`evidence/v112/replays/final/`）。协调者看了三套主题的关卡情报、首领对局、战利品、商店与终局截图。
- 独立只读复核（`evidence/v112/review/final.md`，SHA-256 `84a99af6…`）：两个结论都是“有缺陷”，**没有阻塞项**。
  - 复核者自己重跑：三个宿主 4100 / 636 / 2481 全过，Python 全套 590 条通过，`verify` 30 万次 0 差异，规定 300 局（种子 5000–5299）31.0% 通关、首领关占失败 42.5%，与登记结果逐值 0 不符；证据链、两个包（含 macOS 资源封印与签名）、回放全部核对一致。
  - 规格符合性：BY-02 至 BY-09 通过；**BY-01 在冻结配置上有一格出界**（沉默第 7 周期 61.3%，上限 60%；登记的全矩阵是 11-28 旧配置，W6 没有在冻结配置上重测）。L11、D7 ② 的记录已补（`f5cb8764`）。
  - 制作质量：发布说明三句不准（“首领图鉴”、目标“越往后提高得越多”、“失败都集中在首领关”），已改；手册牌型表在削级类减益下仍写原等级倍率，写为已知问题。
  - 协调者逐条核实了 BY-01 与发布说明的说法（配置、代码与截图），结论与复核者一致。处理与遗留见任务文件“未决事项”。

**待用户决定**（任务文件未决事项 Q1–Q3）：
- 沉默第 7 周期出界：是否把窗口缩为 3–6（要改配置并重新冻结）。用户 2026-11-30 答复“Decide after playtest”，试玩后再定。
- L5 同名叠加超出的 6 张卡怎么处理。
- 1,500 局通关率 33.7%：终局目标是否再提高（试玩后）。
- BY-10、L13 是真人试玩，归用户。macOS 真机启动照旧没有结果。

**下一步**：用户试玩 p1.1.2-rc.1；按上面的决定准备 rc.2。下次冻结前先删掉工程里累积的 `Assets/InitTestScene*`（Q6）。

**2026-11-28 用户答复“Use the defaults”：方案第 6 节 D1–D10 全部取推荐方案。** 分支 `codex/v1.1.2`（自 `24726e6e`）。任务契约 [P0-V112](tasks/P0-V112.md)，规则规格 [RULES_DELTA](specs/v112/RULES_DELTA.md)（W1）。

**2026-11-29 进度（Claude，已由上面的 W9 结果取代）。** 提交到 `0aee07ad`，工作包表见 [P0-V112](tasks/P0-V112.md)。

- 用户决定：独木桥**重新设计**（第二版 `BestHandOnly`：本关得分取单手最高分，实测损失 68%–70%，用户看数后保留）；万籁俱寂改为**附魔失效 + 出头鸟**（原设计各轮 75%–77% 超容差，四个候选实测后用户选定，60%）。两处都记在 RULES_DELTA §3.5 末段。
- 黄金样例：两次都由独立子代理按规格重生成（2,219 条）；规则宿主 4,100、会话宿主 636、表现宿主 2,481、Python 黄金 25 全部通过；模拟器对拍 20 万次 0 差异。
- 校准（[W6_CALIBRATION](specs/v112/W6_CALIBRATION.md)）：t4 目标定稿候选——首领关 4,000 / 2.1 万 / 8 万 / 30 万 / 96 万 / 380 万 / 1,720 万，普通、高压关第 10–23 关十处上调（理由：只降首领目标时首领关一直占失败 53%）。t4 种子 5000–5299 通关 31.0%、首领关占失败 42.5%（BY-07 通过）。1,500 局确认运行（含万籁俱寂第二版）在跑，BY-08 用它判。
- W5b 流派机器人与 L5 同名叠加：[W5B_L5_NOTES](specs/v112/W5B_L5_NOTES.md)。流派成型率很低（0.5%–27.5%），BX-16 只有成长流派可判，未达到；同名叠加 6 张超出（就要奇数最明显），**处理方式待用户决定**。
- L10：Python 套件修好（v111 生成器指向基线配置、断词表删 11 个死词）。字体已重烘（`0aee07ad`）。
- Unity：EditMode 批处理 7,345 通过、2 失败（构建身份绑定测试，要等发布链的 identity 步骤，预期）。**PlayMode 还没跑**（要等模拟结束）。独立只读代码复核在跑。
- 下一步：确认运行出数 → 关 `TARGETS_PROVISIONAL` → 冻结链（identity → Discover → Edit → Play 1080 / 720 → PDB → 门禁 → 构建 → 打包 → 回放 → 独立复核 → 发布说明 → p1.1.2-rc.1 发布与推送）。

**2026-11-28 下午进度。** W1–W3、W5a 已提交（规则、配置、会话层、模拟器）。会话宿主 618/618；规则宿主的 106 条失败全是等 W4 重生成的旧黄金样例。W4（独立黄金样例）与 W7（界面）由子代理在同一检出里进行；W6 第 0 轮模拟在跑。新代码**还没有在 Unity 里运行过**。规格新增裁定 A10：缴械抽中的卡在入关技能与关末结算时照常起作用。

### 方案阶段记录（2026-11-27）

用户 2026-11-27 实机试玩 p1.1.1-rc.1 后要求：写出 V1.1.2 的更新内容（V1.1.1 遗留问题 + 首领减益深入改造：削弱过强的、替换影响小或不有趣的），并总结现在全部游戏内容及其强度与价格；先写内容，确认后再开发。

交付两份文件（都是提案，**没有改动任何游戏文件、配置或测试，没有占用 Unity 写锁，没有提交**）：
- [V1.1.2 更新方案](specs/v112/UPDATE_PROPOSAL.md)：遗留问题 L1–L13；首领减益重做（出现窗口取代档位；39 → 31 个：删 9、新增 1、换机制 9、调数值 3；不再有按位置失效的减益；终局拉平到 40%–70% 并上调第 24 关目标，粗算约 1,100–1,200 万）；验收 BY-01–BY-10；开发步骤 W1–W9；待决定 D1–D10。
- [内容总览与强度评估](specs/v112/CONTENT_SUMMARY_P111.md)：150 张卡、13 种道具、11 项服务、11 种骰面改造、5 种附魔、39 个首领减益、6 种战利品的机制与实测强度，价格评估与调整候选 P1–P9。

本次新跑的模拟（输出在 `evidence/v112/balance/`，照惯例不提交）：现行配置的减益对照实验 300 局（损失中位数与复核者结果逐项相同，另得逐周期数据）、探针 1（能用现有效果表达的改动）、全矩阵（30 个常规减益在第 1–7 周期全部可抽）、`cards` 3000 手、`scen` 2000 手。候选配置在 `tools/balance_sim/candidates/v112_boss_probe1.json`、`v112_boss_matrix.json`（未提交）。

（方案阶段的“下一步”已由 2026-11-28 的答复完成。）

## V1.1.1 平衡性更新（REVIEW，p1.1.1-rc.1 已发布）

**2026-11-27 已发布试玩候选版**：[p1.1.1-rc.1](https://github.com/XDwudi/game2/releases/tag/p1.1.1-rc.1)（预发行）。
- 标签指向 `5e9c12e8`，构建源为冻结提交 `9609b414`。
- 两个包上传后由发布工具重新下载，SHA-256 与本地一致：Windows `d173dda6…`，macOS `ab0c048a…`。
- 发布收据在本机 `evidence/v111/delivery/github-release-p1.1.1-rc.1.json`，照 V1.1 做法不提交。
- 分支 `codex/v1.1.1` 已推送。Unity 工程写锁未占用。

**下一步**：
- 用户安排真人试玩（BX-13）。
- 下一个 rc 修商店“全蓝 / 全红”升级行的说明显示，并把 macOS 包的 `bundleVersion` 改为 1.1.1。
- 数值返工等试玩反馈再定：首领减益强度 BX-04、调序后损失 BX-18、W5b 流派机器人、BX-11 与 BX-15 的证据、Q7 的口径。
- 详见任务文件 Q7、Q9。

2026-11-25 开工：用户确认 D12–D20 全部按推荐，要求开发 V1.1.1，并把每关目标分重新设置。分工由用户明确：Claude 做重要工作并把关，Codex 与 Opus 子代理只做生图和简单任务。分支 `codex/v1.1.1`（自 `36731c5d`）。任务契约、工作包状态、未决事项见 [P0-V111](tasks/P0-V111.md)。

**进度（2026-11-25 晚）。** 已完成并提交：方案与任务契约、起手精确计算脚本（W0）、规则增量规格 [RULES_DELTA](specs/v111/RULES_DELTA.md)（W1）、配置生成器 `tools/v111_config.py`（W2）、规则层（W3a）、会话层的关内行为（W3b-1）与商店、道具、解锁命令、存档结构 8（W3b-2）、独立黄金样例 2157 条（W4）、C# 计分与独立样例的对拍（W4b）、新美术的源文件（W8，未入库）。对拍结果：首次运行 2152 条全部一致，没有改 C# 计分。现在规则宿主 3982 条全过，会话宿主 616 条全过（协调者重跑）。这些数字都来自 .NET 宿主，**新代码还没有在 Unity 里跑过**。

**2026-11-26 更新。** 模拟器已升级（W5a）；每关目标分已校准定稿（W6，末关 700 万，通用机器人 300 局通关率 30.3%，过程见[方案](specs/v111/BALANCE_PLAN.md) §25）；界面显示（W7a）与新交互（W7b）的代码已提交。规则宿主 3982 条、会话宿主 616 条、表演宿主 2419 条全过。**界面的全部改动只编译过，没有在 Unity 里运行或看过。** 当时进行中（下午已完成：独立样例随定稿配置重生成 `4a99653e`、24 关流程测试恢复 `9d2b091f`）；未完成：界面与文字（W7，界面多处仍按旧公式显示）；美术入库与实机查看（W8）；Unity 全量测试、独立复核、出包与发布（W9）。

**2026-11-26 下午（窗口预留2 的 Fable 周额度用完，改由 Opus 5.5 会话接手）。** 24 关流程测试已恢复“真实计分通关”的含义（`9d2b091f`，任务文件 Q3 已解决），协调者审过改动并重跑会话宿主 616 条全过。定稿配置的 300 局存证跑完：91 局通关（30.3%），与校准用的 t4 逐字段一致，已按哈希登记。下一步是 Unity 集成与首次实跑（W9a，[交接包](specs/v111/briefs/W9A_UNITY_INTEGRATION.md)）。

**2026-11-27 凌晨（W9a 实施者交回，协调者已复核）。** 协调者复核：三份 NUnit 报告按程序重数，总数、通过、失败、跳过与下文一致，无重名测试；绑定文件里的 7508 个文件哈希与当前工作区逐个相同，`6b9c7965` 之后只改了文档；读档修复只在运行时存档适配器里把 `JsonUtility` 写出的空串还原成 null，规则与会话层未动，由三条既有 PlayMode 测试覆盖；亲看了 `art-shop-swiss`、`unlock-by-key-ring-text150`、`play-glass-after` 三张截图，结论与实施者一致。看图留下的缺陷与取舍见任务文件 Q8。实施者原话如下。 W8 新美术已入库并绑定（48 个文件、72 个旧文件移除，裁切表六套 185 条），四套标题字体与粗体图集已重烘。Unity 里首次全量：EditMode 7146/7146，PlayMode 1920×1080 与 1280×720 最后一次各 378/378（同一提交 `6b9c7965`，零失败零跳过）。修了四处界面缺陷与一处存档读取缺陷（读档后打开得分明细报错），改写的测试登记在 [TEST_CHANGES](specs/v111/TEST_CHANGES.md) W9a 一节；逐条归因、看图结论、留给协调者的事见 [W9A_NOTES](specs/v111/W9A_NOTES.md)。本机未跟踪的 `Resources/BuildIdentity.json` 只刷新了配置字段，出包前要用切换后的交付工具重写。Unity 工程写锁已释放（编辑器已退出）。

**2026-11-27 用户决定**：BX-03 第三条门槛记为 84.5%，数值不动（`c2b67bfc`）；调试口令入口保持隐藏；新美术风格认可，按现状出包；W9a 看图留下的五处取舍连同 C155 缺陷全部在冻结前修。

**2026-11-27 冻结批次（W9b，进行中）。** 门禁切到 p1.1.1、存档结构 8、art1.1.1（`7dc1648d`）；交付、打包、发布、回放脚本由 V1.1 版派生（`f91c2cc2`，只改版本身份与路径，派生测试 23/23）。界面六处由 Opus 子代理修完（`d9354845`–`9609b414`，[W9B_UI_NOTES](specs/v111/W9B_UI_NOTES.md)），协调者审了代码并亲看五张 720p 150% 截图。冻结提交 `9609b414`，全部由协调者串行实跑：
- 全量测试零失败零跳过：EditMode 7147/7147（`nunit-20261127-113833.xml`）；PlayMode 1920×1080 为 382/382（`nunit-20261127-125755.xml`），1280×720 为 382/382（`nunit-20261127-141305.xml`）。报告在 `evidence/v111/unity/`，照 V1.1 做法不提交。
- PDB 审计：5 个程序集、327 个源文件，0 处不符。
- 门禁 `evidence/v111/unity/build-gate.json` 通过，绑定 8130 个文件。
- 两个平台的门禁构建都成功，已打包：`Releases/p1.1.1/DicePrototype-p1.1.1-win-x64.zip`（934,217,499 字节，313 个文件），`DicePrototype-p1.1.1-macos-universal.zip`（974,576,501 字节，315 个文件）。
- 回放轨迹 `evidence/v111/replays/trace-9609b4143a2d-5000.json`（种子 5000，377 步，24 关通关）。六主题在 Windows 包上回放，都走完 24 关，结果 RunWon（`evidence/v111/replays/final/`）。
- 两次窗口运行后都还原了 `DiceChineseFallback.asset`，新生成的两对 InitTestScene 已删。Unity 编辑器已退出。
- 独立只读复核已交（`evidence/v111/review/final.md`）：
  - 证据链、两个包、包内身份、回放全部核对通过，复核者自己重跑三个宿主与模拟器对拍也一致。
  - 规格符合性：未完成。BX-04、BX-18 复核者自测不达标；BX-11、BX-15 缺证据；W5b 未做。
  - 制作质量：有缺陷。发布说明有五处事实错误，协调者已核实并改正；商店“全蓝”升级行的说明不显示或断词，属 V1.1.1 新引入。
  - 详见任务文件 Q9。

**用户 2026-11-27 决定（Q9）**：商店行缺陷带着发布，下一个 rc 再修；数值缺口照常作为试玩版发布，并在说明里写明。数值返工等真人试玩（BX-13）的反馈再定。发布说明加了“已知问题”一节（商店行、偏重的首领减益、macOS 版本号），并写入复核报告的哈希。

**待用户决定**（任务文件 Q7）：“实力 ÷ 目标”门槛的口径与 40% 线；BX-16 等 W5b 流派机器人。BX-13 真人试玩归用户。

以下两段是开工前的方案阶段记录。

### 方案阶段（2026-11-24 至 11-25）

2026-11-25：用户确认方案第 12 节的 D1–D11“全部按推荐”，同时指出分数压缩过头，并追加四点（提高卡牌强度与养成速度、弱卡换机制、商店骰面培养过慢、新增可用 3 次的解锁道具），仍要求先出方案后开发。Claude 已在[同一份方案](specs/v111/BALANCE_PLAN.md)里追加第 15–24 节（R2）：目标线与上限分开（乘法卡恢复面值、加成卡与基础分卡上调约五成、成长卡取消上限、三张乘法成长卡、牌型等级上限 12 且降价）、四张弱卡保留名字与插画换机制、骰面培养（每店自选 2 次、一次改两面、镀金加权重、黄金面改为加成）、新道具钥匙串、前紧后松的难度曲线。R2 有 D12–D20 九项待用户决定；其中 D13 取代 D4 的“上限”，D20 更正了初稿少算的美术数量（每张新卡要六套主题各一张插画和图标）。**仍然没有改动任何游戏文件、配置或测试；没有占用 Unity 工程写锁。** R2 里只有镀金现状与权重概率是按配置和代码算的，其余数值是初值、未经模拟。方案与本文件的改动都没有提交。下一步：等用户对 D12–D20 的答复，再写 `RULES_DELTA` 与任务文件。

以下是 2026-11-24 的初稿记录。

2026-11-24，用户在试玩 p1.1.0-rc.1 后确认分析报告的问题一到四与实测体验一致，并下达 V1.1.1 平衡性更新的八条指令（先出方案，确认后开发）。Claude 已写出[方案](specs/v111/BALANCE_PLAN.md)：计分新增加成区、降低全蓝全红与红组入门档、成长卡四参数规则、移除三张玻璃卡并提供五张新卡候选、流派机器人与阶段快照测法、附魔出现率按周期变化、三个失效类减益改造。方案第 12 节有 11 项待用户决定。**没有改动任何游戏文件、配置或测试；没有占用 Unity 工程写锁。** 颜色部分有起手精确计算支撑（脚本尚在会话临时目录，未入库），其余数值为初值，未经模拟。下一步：等用户对 D1–D11 的答复，再写 `RULES_DELTA` 与任务文件。

## V1.1 试玩候选版（REVIEW）

### 11 月 24 日 macOS「已损坏」修复

用户反馈首发 macOS 包无法打开。与 p1.0.0 和原生构建逐件对照后确认，打包器在 Unity 签名之后追加了六份字体许可证及其索引。r2 先装入这七个文件，再用同一 Unity 版本重新签名。独立复核覆盖最终 ZIP 内全部资源及两架构的 61,692 个代码页，未封印资源为零，可执行代码与冻结构建逐字节相同。打包专项 23/23，全量 Python 480/480，均零跳过。[签名对照](../artifacts/cache/v11/mac-repair/independent/REVIEW.md) · [全量回归](../artifacts/cache/v11/mac-repair/python-full-20261124T074823Z/result.json)

原发布标签和 macOS 下载地址现提供 r2，附件 ID 为 `786228099`，共 969,967,631 字节。GitHub 完整回读的 SHA-256 为 `6563468883172950f5863f74478199a08f1dfa4cfbb7fee456c3543ae14ed0be`。旧附件已从发行页撤下，本地留存原件供对照。GitHub 的账户计费限制使 Intel 和 Apple 芯片的 macOS 检查作业均未启动。Finder 首次打开仍待真机验证。此试玩包使用 ad hoc 签名，尚未经 Apple 公证。[下载 macOS 修复包](https://github.com/XDwudi/game2/releases/download/p1.1.0-rc.1/DicePrototype-p1.1.0-macos-universal.zip?revision=2) · [替换附件收据](../evidence/v11/delivery/github-release-p1.1.0-rc.1-macos-r2.json) · [原生作业记录](https://github.com/XDwudi/game2/actions/runs/45353085931)

### 最终冻结与交付

冻结提交 `e7917cd0` 已通过完整 EditMode **2,482/2,482**，1080p、720p 实机各 **367/367**，均零失败、零跳过。五个程序集与 310 份源码核对一致，正式构建门禁绑定 8,074 个输入。Windows x64 和 macOS Universal 两包均已生成，Windows 成品六套各完成种子 5000 的一轮回放。两次历史候选及返工反例保持独立归档。[本次门禁](../evidence/v11/unity/build-gate.json) · [编辑器](../evidence/v11/unity/nunit-20261124-010740.xml) · [1080p](../evidence/v11/unity/nunit-20261124-022459.xml) · [720p](../evidence/v11/unity/nunit-20261124-033728.xml) · [912 张实机图](../artifacts/cache/v11/review-20261123/rollout-final/pages/final/e7917cd05e2232f34ecc995664f601914eb3c10f/index.html)

Windows 成品六套各执行 243 步，包含新建对局及 242 条后续命令，到达指定的第 18 关。实际留存 174 张原图和 8,786 项同帧文字。独立对照 78 张选关、对局和结算原图，上版「白干」的 12 处错误均已修正。完整 Python 回归 **478/478**。真实 Mac 启动、初见玩家读卡和关卡辨识仍待实测。六套最终结算画面待用户过目。Unity 工程写锁已释放。[六套成品回放索引](../evidence/v11/replays/final/index.json) · [全量 Python](../artifacts/cache/v11/w26-staging/python-full-20261124T035302Z/result.json) · [真人材料](../artifacts/cache/v11/w25/human-review/开始.md)

W25 逐项复核 36 个验收条件，33 项工程与实测条件通过，AX-10 已由用户批准，TX-05 读卡和 AX-04 关卡辨识待真人。成品第 23 帧主动悬停奖励卡时，详情框接触红色说明末端约 1–2 像素，金额和按钮完整可见。[独立总审](../evidence/v11/review/final.md)

W26 已于 2026-11-24 完成交付。GitHub 预发布 `p1.1.0-rc.1` 的标签指向版本分支 `codex/v1.1` 上的 `463d7229`，游戏构建源为 `e7917cd0`。Windows x64 与 macOS Universal 的两个发行附件均已完整下载，字节数与 SHA-256 逐包和本地原件相符。06:48 UTC 已生成发布收据。当前进入检查点 ④，由用户试玩候选包。[发行页](https://github.com/XDwudi/game2/releases/tag/p1.1.0-rc.1) · [发布收据](../evidence/v11/delivery/github-release-p1.1.0-rc.1.json)

### 11 月 23 日的修复与历史冻结记录

「白干」的未达标预告已按当时生效的减益显示。解除减益后恢复正常报价；达标右栏、结束按钮悬停与真实收据均分列铁饭碗和赏金猎人的收入。首轮 720p 专项发现 150% 字号的悬停末行截断，按实际字高重新布局后，含八组关卡和持卡状态的专项 **1/1 通过**。补修源随后进入整套验证。[专项通过](../evidence/v11/unity/nunit-20261124-010112.xml) · [截字原件](../evidence/v11/unity/nunit-20261124-005703.xml) · [上一候选 W25 返工报告](../evidence/v11/review/W25-a6c05f04-REWORK.md)

**候选版 `a6c05f04` 进入返工。** Windows 成品第 3 关首领「白干」在右上说明两项奖励取消，右下却仍显示过关 +5、每次剩余提交 +1。真实结算正确发放过关 +0、剩余提交 +0 和利息 +1。两平台 ZIP 均已构建，当前候选保留作反例。修复范围为玩家可见的收入预告及对应实机回归。[唐三彩同帧证据](../artifacts/cache/v11/w25/full-recheck-a6c05f04/B04-preview-conflict/sancai/same-frame.png)

第二轮冻结提交为 `a6c05f04`。EditMode 全量 **2,482/2,482**，1080p、720p 实机各 **366/366**，均零失败、零跳过。两窗 7,458 项输入及五个程序集与编辑器基线一致。正式门禁绑定 8,066 个输入和三份报告，PDB 核对 310 份源码。Windows 候选 ZIP 已生成，协调者接续 macOS 构建与 Windows 六主题回放。[编辑器报告](../evidence/v11/unity/nunit-20261123-213334.xml) · [1080p 独立核对](../artifacts/cache/v11/w25/dual-window-a6c05f04/1920x1080-20261123-225032.md) · [720p 独立核对](../artifacts/cache/v11/w25/dual-window-a6c05f04/1280x720-20261124-000347.md) · [两窗 912 张实机图](../artifacts/cache/v11/review-20261123/rollout-final/pages/final/a6c05f0429f1d645a12fd12ef85f3f841b696ff3/index.html)

首轮冻结版 `387897b3` 已通过全部 478 项 Python 回归，耗时 2,174 秒，运行前后源码一致。已将项目现有的全局输入动作表显式加入预加载。隔离构建在 Windows x64 和 macOS Universal 上各成功一次，构建前和返回后的设置文件四份逐字节一致。新冻结版由协调者串行复验编辑器、1080p 与 720p，再交付两端候选包。[Python 回归收据](../artifacts/cache/v11/w26-staging/python-full-20261123T205308Z/result.json) · [Windows 构建原日志](../artifacts/cache/v11/w26-staging/preload-smoke/unity.log) · [macOS 构建原日志](../artifacts/cache/v11/w26-staging/preload-smoke/unity-macos.log)

首轮冻结提交 `387897b3` 的编辑器全量 **2,482/2,482**，1080p、720p 实机全量各 **366/366**，均零跳过。五个程序集对应 310 份源码，零差异。两档窗口共 912 张结算、领取及菜单原图已交用户过目，文字附录每窗 270 行、447 项核对一致。[双窗实机](../artifacts/cache/v11/w25/full-recheck-387897b3/REVIEW-720.md) · [最终结算图册](../artifacts/cache/v11/review-20261123/rollout-final/pages/final/387897b3d2854f43588b91a5303efa44a16f72c0/index.html) · [两窗逐骰复算](../artifacts/cache/v11/w25/ax01-frozen-387897b3/REVIEW.md)

在 Windows 与 macOS 原生构建回调里，Unity Input System 1.20.1 为游戏既有的全局输入动作表临时添加预加载引用。用户设置在编辑器退出时逐字节恢复；冻结门禁在退出前检测到真实差异，两个目标均中止交付。原生报告、两套散包和旧门禁已按 SHA 封存，没有生成试玩 ZIP。修复采用显式预加载同一个动作表。构建流程保留严格前后校验，由协调者独占 Unity，修复后重新冻结与双窗验证。[根因与时序](../artifacts/cache/v11/w26-staging/build-settings-investigation/REVIEW.md) · [原件封存收据](../artifacts/cache/v11/w26-staging/platform-transition-review/failed-builds-387897b3/archived.json)

五套风格各一张菜单托盘、六张奖励插画已全部接入。35 件独立审图通过，瑞士精研手册采用修正骰点的 r02。81 个安装文件经重建比对一致，正式重装检查覆盖全部 36 张奖励，差异为零。独立审图在冻结版 720p 上检查了 24 组开关托盘的实图，盘外稳定变化均为零。36 个骰面样本缩到 64×64 px 后红蓝点均可辨，120 条菜单正文的最低实测对比度为 5.10∶1。[美术清单与审图](specs/v11/W23_REPORT.md) · [六套奖励对照](../artifacts/cache/v11/w17-staging/六套奖励-纸面.jpg) · [骰点与正文实测](../artifacts/cache/v11/w25/ax08-frozen-387897b3/REVIEW.md)

用户于 2026-11-23 分别选定“六套字体与断行定稿”“六套界面布局定稿”“默认托盘定稿，推广五套”“六件奖励定稿，制作其余三十张”。`979b5e68` 已把五套主题开放到普通玩家设置，720p 四项正式入口、重新启动与对局存档检查全部通过，7,388 份输入三次核对一致。此前 `3fc040bb` 的 1080p 开发全量在收到定稿后正常关闭，保留日志，无完整报告。五张托盘原图均已通过独立审查；唐三彩六件奖励已通过，瑞士六件有五件通过，精研的骰点已开返工。推广工作和当前工程核验见 [W23 记录](specs/v11/W23_REPORT.md)。[定稿资料](../artifacts/cache/v11/review-20261123/w17/默认托盘与六件奖励.html) · [正式入口实测](../evidence/v11/unity/nunit-20261123-171050.xml) · [旧窗口中断记录](../artifacts/cache/v11/review-20261123/independent-3fc040bb/README.md)

正式入口开放前，`3fc040bb` 编辑器全量 **2,482/2,482**，五个程序集与 310 份项目源码核对一致。普通、快速与达标盖章在 720p、1080p 均已连续录制，独立复核 2,260 个仍属提交区的骰子样本，11,905,906 个骰身像素零遮挡。上一轮 Python **472/473** 的唯一缺字已补入真实粗体，原有字形和四款标题字体保持相同字节或像素。该版本 1080p 全量中途关闭，完整双窗回归留给接入全部专属插画的版本。最新 R-03 已独立核对，30 万次计分零差异。[编辑器报告](../evidence/v11/unity/nunit-20261123-164923.xml) · [逐帧像素复核](../artifacts/cache/v11/w25/ax01-independent/REVIEW.md) · [粗体增补](../artifacts/cache/v11/w25/bold-62d2/REVIEW.md) · [平衡原件](../artifacts/cache/v11/w26-staging/r03-verified/20261123T160234Z/REVIEW.md)

`c6b6c468` 的 1080p 六主题菜单和商店按钮专项 **7/7 通过**，720p 按钮专项 **1/1 通过**。两档报告、程序集与 7,388 份输入均已核对。商店按钮 24 张原图通过独立读图。用户已签署六主题界面 720 张、字体 288 张及默认托盘和六件奖励的样例。[菜单与引导](../artifacts/cache/v11/review-20261123/sc16/SC16-双窗口审阅.html) · [字体与断行](../artifacts/cache/v11/review-20261123/font/FW18-双窗口审阅.html) · [商店悬停](../artifacts/cache/v11/w25/hover-proof/review-c6/F-HOV-01.md)

`dcb28483` 首次连续计分检查在 720p 为 **0/1**。普通速度 106 个实际计分帧内，五颗提交骰均无像素遮挡。第 338 帧显示下一手，骰子随后跨过公式栏回到骰池，旧断言继续按提交区判定，触发失败。原图、正反校准与独立重算均已保留。后续 `3fc040bb` 按实际手号、提交栏与骰池位置判别归属，并已通过双窗复验。[首次报告](../evidence/v11/unity/nunit-20261123-160121.xml) · [逐帧独立复核](../artifacts/cache/v11/w25/ax01-independent/FIRST-RUN.md)

`ebb3deca` 的 1280×720 全量回归 **354/354 通过，零跳过**。7,388 份输入在开始、结束与退出后复核一致。独立复核将 270 行内容附录对应到 447 处实际文字或依稿省略的说明。六套主题、两档字号的 12 张正常有档菜单均已确认旧故障通知消失。后续本地提交 `c6b6c468` 增加商店四个按钮的悬停前、中、后原图记录，协调者独占 Unity 进行窗口验证。[完整报告](../evidence/v11/unity/nunit-20261123-154019.xml) · [内容附录逐行收据](../artifacts/cache/v11/w25/tx06-matrix/joined/ebb3deca4cd3/REVIEW-720.md) · [菜单与结算原图](../artifacts/cache/v11/review-20261123/independent-154019/index.html)

`ebb3deca` 的首笔计分回放在 1080p 通过，13 张实机截图对应 635 处文字。同一帧内，按钮在画布提交前的深度为 −1、画面渲染后的深度为 144，实际点击「跳过演出」后命令序号和存档字节不变。得分明细逐行显示 22 × 3 × 3 = 198。EditMode **2482/2482**，7,388 份输入核对一致，五个程序集、310 份 C# 源码零差异。该版 720p 全量结果见上。[编辑器报告](../evidence/v11/unity/nunit-20261123-143104.xml) · [实机报告](../evidence/v11/unity/nunit-20261123-142731.xml) · [同一手的真实公式与倍率步骤](../artifacts/cache/v11/w26/replay-smoke/review-ebb3deca-142731/score-comparison.png)

已提交 `4e2c0445`。商店在满八颗永久骰、总骰数已满、附魔目标售出时分别给出实际原因，技术详情保留原错误。已调整有存档菜单的拍摄顺序，并将成品回放扩为每套 29 帧，含正常入口和同一手的得分公式、倍率步骤。EditMode 全量 **2482/2482**，7,388 份输入核对一致，PDB 核对五个程序集、310 份 C# 源码零差异，实际发现 354 个 PlayMode。打包工具测试 21/21，中文词表 2,421 个字符串、违规 0。1080p 九项实测为 8/9，六条商店拒绝、商店的 45 项字段及两档默认菜单均通过。唯一失败的计分帧在 ebb3deca 完成复验。[编辑器报告](../evidence/v11/unity/nunit-20261123-141226.xml) · [回放独立审查](../artifacts/cache/v11/w26-staging/replay-pages/REVIEW.md) · [源文件核对](../artifacts/cache/v11/w26-staging/pdb-development-4e2c0445.json)

`8ee5647f` 的 EditMode **2482/2482**，1920×1080 实机全量 **349/350**，两轮均零跳过，7,386 份输入三次一致。五个程序集对应 309 份 C# 源码，零差异。商店矩阵原用三件道具装进两格初始货架，在绘制前被存档校验拒绝。其余五组通过，合计 402/447 个真实字段或控件状态；4e2c0445 改用合法货架，余下 45 项实测通过。六主题两档的有存档菜单截图带着此前故障夹具的通知，已调整拍摄顺序，原图已留档。[1080p 全量](../evidence/v11/unity/nunit-20261123-140523.xml) · [逐行实机结果](../artifacts/cache/v11/w25/tx06-matrix/joined/8ee5647faee1/1920x1080-20261123-140523.md) · [编辑器 NUnit](../evidence/v11/unity/nunit-20261123-125247.xml) · [PDB 证据](../artifacts/cache/v11/w26-staging/pdb-development-8ee5647f.json)

继 720p 的 9/9 后，已整合长悬停的字号适配与指针穿透、购买收据真实金币差值、骰面与章卡的实际效果来源，以及按既定角色校验多级字体回落。核对 270 行内容附录和 310 行界面问题，已增加全量逐字段绘制与购物、计分回执的正常入口复验。[内容附录](../artifacts/cache/v11/w25/tx06-review/README.md) · [界面台账](../artifacts/cache/v11/w25/tx07-review/ledger.md)

以下按历史输入保留当时的验证记录。当前文件锁与运行状态见本节首段。

`0272352e` 已修正首领战利品字、主次按钮字体、实机字形检查，以及商店和道具的短文、细则、新骰购领与改造文案。EditMode 全量 2482/2482，7,384 份输入三次一致。已发现 341 个 PlayMode 用例，五个程序集与 308 份 C# 源零差异。720p 专项 9/9、零跳过，报告及 7,384 个源文件三次核对一致。漫画和瑞士全页面巡检、六主题画廊字形、真实缺字反例、两项改造演出与三项货架／领取正常入口均通过。[窗口报告](../evidence/v11/unity/nunit-20261123-123259.xml) · [编辑器报告](../evidence/v11/unity/nunit-20261123-122718.xml) · [内容附录 270 行](../artifacts/cache/v11/w25/tx06-review/逐行核对.md)

`101d0ed3` 的 720p 专项已退出，**17/25 通过，8 项失败，零跳过**。7,382 份输入、报告哈希和程序集核对一致。六主题的结算测试全部通过，720p 原图已收齐 264/264；六套两档的首领翻面、盖章、终局和零骰共 48 张已独立归档。瑞士倒计时 4.63∶1，选关箭头最低 5.283∶1，八处零漏点。剩余失败在六套前景角色巡检及两项字形验证，涉及首领纸战利品名称、购买与返回按钮角色、瑞士合成粗体回落和缺字反例。另发现商店实物提示与详情仍能显示旧规则文字，正在合并修正并准备新输入。[专项 NUnit](../evidence/v11/unity/nunit-20261123-121526.xml) · [48 张结算复核](../artifacts/cache/v11/w25/se17-independent-101d0ed3/REVIEW.md)

`101d0ed3` 已整合瑞士对比、终局夹具等待、首次提示余量、标题与正文字形核对、可重建的瑞士实机预览，以及 Python 回归修复。全量 **EditMode 2482/2482、零跳过**，7,382 个源输入与报告校验通过。5 个程序集对应 307 份项目源码，PDB 零差异。PlayMode 实际发现 338 项。完整 Python **469/469、零跳过**，耗时 2,040 秒。协调者已进入 720p 整合窗口复验。[Python 完整日志](../artifacts/cache/v11/w26-staging/python-current-20261123-1128.stderr.log) [NUnit](../evidence/v11/unity/nunit-20261123-113343.xml) · [逐项任务记录](tasks/P0-V11.md)

`687b7dd8` 的完整 **720p PlayMode 330/337**，零跳过。报告哈希、7,380 项输入及程序集运行始末一致，恢复动态字体后再次核对也一致。五套完整页面巡检通过。瑞士倒计时为 3.88∶1，箭头最低为 4.898∶1；另六项为同一终局测试点击受上次切页 0.3 秒保护。三项冷恢复检查及两档字号的全部选面都通过。七项失败已按实测原因处理，等待整合后的双窗复验。720p 菜单原图 360/360，结算原图 234/264；两档字号的 144 张字体原图均已归档。[NUnit](../evidence/v11/unity/nunit-20261123-112620.xml) · [菜单与结算](../artifacts/cache/v11/review-20261123/index.html) · [字体与断行](../artifacts/cache/v11/review-20261123/font/index.html)

`687b7dd8` 已启动完整 1280×720 PlayMode，本轮独占工程，包含新加的六主题首领、终局及骰子耗尽结算分支。窗口期间已在独立缓存合并试用四份补丁，覆盖真实字形来源、首领奖励行宽、首次提示的实际内框余量及 W16 源码色板扫描。瑞士风格选择格已用与默认格同局面的实机原帧生成 480×270 预览，待窗口退出后接入。完整 Python 已定位的九个失败项已定向复验修复，待新输入的全量成绩。现场核验与真人任务见[36 项验收记录](tasks/P0-V11.md)。

本地提交 `7171828a` 的全量 EditMode 为 **2479/2479，零跳过**，可发现 331 个 PlayMode 用例。报告哈希与 7,380 份输入的运行始末一致。随后新增的六主题结算截图用例改变了一份测试源码，须以整合后的新版本验证。菜单等 30 类场景已有 720/720 格，结算索引还缺 72 格。当前由协调者独占 Unity，新一轮窗口覆盖漫画按钮字界、箭头像素、冷恢复提交次数与三类结算纸。[编辑器报告](../evidence/v11/unity/nunit-20261123-101625.xml) · [两档窗口原图索引](../artifacts/cache/v11/review-20261123/index.html)

提交 `48b976ec` 已合入领奖到实际持有格、场景卸载、显示选中态、卡面字界与成品检查的修正。Unity 6000.6.7f1 全量 EditMode 为 **2479/2479，零跳过**；7,380 项输入的报告哈希、运行始末及退出后复核一致。重新发现 330 项 PlayMode，包括 10 项新增实机路径。[编辑器报告](../evidence/v11/unity/nunit-20261123-093132.xml) · [实机清单](../evidence/v11/unity/discovery-PlayMode.json)

720p 扩展复验 `nunit-20261123-100848` **37/42、零跳过**。7,380 项输入三次相符。首领动画中途卸载、V10 首领通关领奖及全部六套领奖点击区通过。六套画面巡检的 864 张原图均已写出；默认通过，漫画按钮文字贴框，四套选关箭头的实际芯像素与推算采样不同。另经独立读图发现冷恢复的剩余提交数与结算记录不一致，已补修并加自动结算回归。源文件由协调者整合后再开窗口。[实机报告](../evidence/v11/unity/nunit-20261123-100848.xml)

720p 专项 `nunit-20261123-094311` **28/32，零跳过**。报告哈希与 7,380 个输入一致。领取和折现动效、结算冷恢复、防连点、显示页、键盘切换、六主题高压括号及实骰阴影通过。剩余两项页面巡检停在退出确认，另外两项揭示首领奖励翻面与场景卸载顺序；继续复测。[实机报告](../evidence/v11/unity/nunit-20261123-094311.xml)

1080p 全量已退出。本地提交 `9974c97e` 共 320 项，301 项通过，19 项失败，零跳过；报告和 7,376 份输入在运行始末及退出后复核一致。六主题页面巡检、大字号领奖操作区、首领徽记与高压提示断行在该分辨率均通过。首领入场时卸载场景的异常已复现，并已增加恢复原关的回归。W15、W16、W24 与 W26 继续整合，用户已签署的桌面和标题字已推广。当前范围与待定样实机图见[11 月 23 日进度报告](specs/v11/PROGRESS_REPORT_20261123.md)。

### GPT 接力开发（2026-11-22，整合验证中）

当日范围、用户已定样的内容和两平台交付进度见[接力开发报告](specs/v11/PROGRESS_REPORT_20261122.md)。

- 领奖热区、六主题字框和选面修复已进入本地提交 `cd4dd8f0`。全量 EditMode 为 **2479/2479**，零跳过，7,376 项输入哈希始末与退出后均一致。5 个程序集的 PDB 对照 304 份 C# 源文件，差异为零。Unity 使用实际字体度量检查了 12,780 个断行版式，词表的 257 个词均有真实用例。720p 旧截图另发现选关高压提示的左括号落在行尾，已给切入首关和当前高压关两条路径加实机回归。下一步是全量实机验证。[编辑器报告](../evidence/v11/unity/nunit-20261122-185542.xml)

- 720p 整合巡检 `nunit-20261122-184818` 为 **42/52，零跳过**。7,374 份输入的三次比对与报告哈希均一致。六套弹窗、大字号卡面和四款标题字、整局结果、售后历史、提交图标及正式桌布清单均通过。六套各 56 个页面按两档字号巡检，含滚动共 816 张原图；默认与彩绘玻璃两档均通过，另外四套的手册页签、种子占位、标签贴框和单像素横画采样已定位。其余六项均为 L5 候选骰的大字号操作区。按实测整合修复，下一轮复验包括 39 个首领说明、12 类商品选面以及四处真实徽记。[六主题诊断](../artifacts/cache/v11/w24-screens/breadth-720/diagnosis.md) · [领奖操作区](../artifacts/cache/v11/w24-loot/hit720/REVIEW.md)

- 本地开发提交 `94bc4882` 已整合领奖修复、六主题文字清单及生成器的已交付贴图清单。全量 EditMode `nunit-20261122-182426` 为 2479/2479，零跳过；报告哈希、7,374 项输入的始末与退出后复核均一致。W26 打包/回放/发布工具的离线用例 14/14 通过。实际规则核心以种子 5000 重放 243 条命令，零拒绝，经过五次战利品，在第 18 关结束；完整回放给 Windows 六主题各列出 20 张需要实拍的画面。正式玩家包与六次 Windows 实拍仍待后续冻结。

- 1080p 整合复验 `nunit-20261122-181711` 通过 **24/31**，零跳过。2,479 项 EditMode 之后再次校验本轮 7,374 份输入，始末与复核时一致。漫画、唐三彩数字、整局结果、六主题弹窗、提交图标、三条历史点化回归，以及满栏、改造、写盘重试与缺图回落均通过。默认主题 56 个画面、100% 和 150% 两档字号的实机巡检也已通过。
- 此次 W20X 实际遍历六套各 56 个画面，共 9,281 个标签样本，直接画在桌布上的文字为零。此前列有 19 个旧画面的清单导致最后一步比对失败。现已按这次 1080p 实测清单更新，六主题离线检查均通过。六个额外失败均为 W15 领奖画面定向巡检，涉及正文字号、小序号的验收口径、页签实际底色、按钮副行和玻璃主题的单个长名。已集成修复，待双窗口复验。

- 1080p 巡检 `nunit-20261122-174511` 通过 23/34，零跳过。六套桌面的章节、计分、读档检查均通过，两档分辨率已有实测。领奖页防连点也通过。其余失败来自数字字界、150% 弹窗、默认画面和六主题巡检时限，已按原标准修正并排队复测。
- W25 发现已卖出或换位的「点化」目标在上一手明细里名称会变。实现已改取提交时的历史快照，新增读档与同名卡回归。W24 同步了配置原稿与生成文本。随后的全量 EditMode `nunit-20261122-175125` 通过 2477/2479，两项均指出本地开发 BuildIdentity 仍指向变更前的配置。已从本地提交 `a73d402d` 重新生成开发 BuildIdentity，配置 SHA-256 为 `4ffcc69a144402aae5c23e72939bf58226d65bf2c39bc1ff95f4a07476072dc0`。全量复验 `nunit-20261122-180029` 为 **2479/2479、零跳过**，报告哈希有效，7,374 份输入在始末与退出后复核一致。

- 输入为 `2fb2b08d` 及该提交中已批准的 W21、W16、W15。基线启动前已跟踪文件无改动，暂存区为空，未发现 Unity 编辑器进程。W21 首个观感检查点为唐三彩在两个分辨率、两档文字比例下的四个实际画面，验收按 [FONTS_WRAP §10](specs/v11/FONTS_WRAP.md)。
- 接手基线 EditMode 2439/2439，零跳过；`evidence/v11/unity/nunit-20261122-161126.xml`。报告哈希正确，7,243 项输入在开始、结束与接手核验时逐项一致。
- 2026-11-22 用户选定了[W18 默认与瑞士桌面样例](specs/v11/CHAPTER_TABLES.md)及[默认菜单浅托盘样例](specs/v11/MENU_KEY_ART.md)两稿的推荐做法，下一步按稿制作样例。
- W21 唐三彩样例已接入四个画面。静态图集覆盖 630 字，另 15 字由基础粗体补齐；基于输入字表复烘的指纹相同。六风格卡牌断行矩阵的 11,676 组结果见[断行复核](specs/v11/W21_WRAP_REVIEW.md)。W21 接入后 EditMode 2460/2460（`nunit-20261122-162322`）。1080p 卡面画廊和提示断行通过（`-162530`）。第二轮已取得四画面两档字号的八张截图（`-163152`）；S3 测试错误地要求遮罩下面的商店标题也在前景，已改为测 S3 的实际按钮与说明，商店标题在商店画面单测。
- W18 两套样例的首轮 1080p PlayMode 通过（`nunit-20261122-163152`）。默认与瑞士第 1、4、8 章的三档与两种字号共 36 张原图位于 `artifacts/cache/v11/w18/golden/1920x1080/`。该报告同时含上条 W21 的失败项，不能作为全绿报告。默认青毡和瑞士暖纸的实机首尾明度分别下降 7.19 和 9.09 L*。
- 两组样例最终实机复验均为 4/4、零跳过。720p 报告 `nunit-20261122-163620`，1080p 报告 `nunit-20261122-163857`；两份报告摘要均正确，7,282 份输入在各自运行与复核时一致。覆盖唐三彩四画面的字号、绘制与前景遮挡、六套图鉴断行、提示断行，以及默认与瑞士的章节桌面。两档分辨率共 16 张字体样例、72 张桌面样例。实机对照位于 `artifacts/cache/v11/review-20261122/`，已交用户判断观感。
- W16b 两条新增文字已获用户明确采用，见[对局弹窗文字表](specs/v11/IN_GAME_POPUP_TEXT.md)。菜单、新局、设置、选关、牌型手册和其他弹窗正分工实现。默认菜单底图已写生成任务，六件战利品已写主体和任务，默认四档印框与三枚资源图标已出样。
- 用户已在查看四场景与章节实机图后签署“采用唐三彩样例，推进其余三款”和“采用两套桌面样例，推进其余四套”。W21 FW-16 唐三彩观感与 W18 两套桌面观感定稿，推广中。`nunit-20261122-164313` 的 W16 首轮 1080p 定向检查通过 9/10，唯一失败项仍比较旧首领长文，已改查配置 shortText 并排队重测。
- 推广烘焙已完成。W16 文案加入后字表为 673 个标题字、1,068 个粗体字；唐三彩、漫画、黑金、彩绘玻璃各一张静态 2048² 图集，分别直接覆盖 658、659、658、673 字，其余由基础粗体补齐。七件结算用界面精灵和七张默认首领徽记已绑定进 Bootstrap；`ui_icon_submit` 是原有键，本轮七件使去重后的 UI 模板从 94 增至 100。
- W15 的普通关和首领结算、六类战利品、整局结果和首领入关已接入 Bootstrap，进入实机验证。W15 文案接入后重新烘焙，标题字表共 674 字，粗体字表共 1,069 字。W18 已接入其余四套章节参数和材质遮罩。首轮推广 1080p 定向报告 `nunit-20261122-170415` 通过 8/12，暴露了首领条文字对比不足、冷读档夹具沿用上一段状态、漫画目标数字两处越框；已改选色、夹具与数字墨迹定位，正用两档窗口复验。
- W17 默认六种战利品和浅托盘 r01、r02 的可追溯原稿已在本地提交 `8879d06c`。r01 侧视角过低，r02 为俯视。默认六图安装清单哈希差异为 0。菜单有无浅托盘的 1080p 与 720p 实机对照、六种战利品在首领结算及领奖页的 720p 对照均已交用户。720p 战利品共 24 张原帧，覆盖两页 × 六种 × 两档字号。独立目审记录在 `artifacts/cache/v11/w17-staging/art-review.md`。
- 本轮由协调者独占 Unity、场景和实际游戏文件的写入。1080p 全量窗口运行时，独立工作只读分析原图或在缓存镜像准备补丁，范围为 W15 领奖动效与冷启动、W16 设置页和键盘操作、W26 成品缺件与字体用量核验。其余五套托盘和奖励图等待默认样例的用户决定。
- 推广版 720p 定向检查 `nunit-20261122-172034` 通过 22/24。六套章节桌面与首领冷读档、全部四款标题字、选关、首领入关、六种真实奖励领取、默认菜单和战利品图均通过。两处失败分别为通关夹具的临时骰到期导致只剩 10 颗，以及页面首帧前提前射线点击。已补足通关后存活的十二颗骰，修正首个可点帧的检查。报告始末 7,362 份输入一致；窗口退出后四份主题字体序列化发生变化，正在用逐字段指纹比对。
- 整合后全量 EditMode `nunit-20261122-173011` **2479/2479、零跳过**，7,364 项输入经过报告哈希、运行始末、退出后工作树三重核对。上一轮 `-172612` 的八处失败均为备份恢复提示仍按旧文字断言，已逐字对照 W16 批准稿，保留数据恢复和磁盘检查。推广版实机图见 `artifacts/cache/v11/review-20261122/chapter-rollout-1280x720.jpg`、`chapter-tiers-1280x720.jpg`、`font-promotion-1280x720.jpg`。

用户 2026-11-16 指示进行 V1.1 更新（原文见方案 §0）：按文字与美术两份方案修改；控制器卡可以重复获得；修商店按钮悬停错位；首领战利品通关后直接选；版本更新后旧存档直接删除；现有风格为默认，另加 01、05、08、11、12 五套可在设置里切换；先做任务规划，可派子 agent 与 Codex；性能要求可以放宽。

- **交接（2026-11-22）**：用户原话“因为你额度不够了，写一份剩余内容的交接开发方案，我交个gpt进行完成。三份方案都批准。”
  - W21 [FONTS_WRAP](specs/v11/FONTS_WRAP.md)、W16 [SCREENS_LAYOUT](specs/v11/SCREENS_LAYOUT.md)、W15 [SETTLEMENT_LAYOUT](specs/v11/SETTLEMENT_LAYOUT.md) 已批准：按协调者提问“照推荐的答案批准”理解，各稿决定项全部按推荐一栏，新写文字照稿采用；W16 第 7 问选 B，另立 W16b（DEV_PLAN 已加一行）。
  - 剩余开发交给 GPT，入口是 [交接方案 HANDOFF_V11](specs/v11/HANDOFF_V11.md)：先读清单、交接时状态、用户已定的事、剩余工作与顺序（W21 → W16 → W16b → W15，美术件、W18 与主菜单主视觉先写方案，开放五套风格，W24–W26）、工具与命令、规则、经验、待用户决定的事。
  - 交接时把成批生成与复核的辅助脚本从协调者的临时目录放进仓库：`tools/art_v11/batch/`（`run_batch.ps1` 改为从脚本位置找仓库根、日志写到 `artifacts/cache/v11/batch-logs/`），以及 NUnit 绑定核对脚本 `tools/verify_nunit_bindings.py`。
  - 协调者（Claude）不再派新的工作；文件锁全部释放。
- 进度报告（2026-11-21，应用户要求）：[截至 `85af08cf` 已完成与还差的内容](specs/v11/PROGRESS_REPORT_20261121.md)。
- 产物：[V1.1 开发方案](specs/v11/DEV_PLAN.md)。目标 G1–G7、五个阶段与四个检查点、26 个工作包（负责者与可写路径）、验收条件、风险、工具申请。
- 本轮只写方案，没有改游戏源码、配置、资源或测试。代码调查确认了：
  - 重复获得：现在持有的卡只在能换不同附魔时才上货架，买下即替换并抵扣旧卡卖价；
  - 悬停错位：按钮动效在文字被移到图标旁之前记下了文字位置，悬停时把文字拉回原处；
  - 战利品：在首领关后的商店里生成；
  - 旧存档：配置版本一变，旧档就被判为不兼容并提示。
- 用户同日的决定（方案 §3）：D1 五套风格每套重画全部插画（需要 OpenAI API Key 或更高的 Codex 额度）；D2“控制器”改名“卡牌”；D3 保持“提交”；D4 稀有度用“常见 / 进阶 / 稀有”；D5 多张砍价高手时，本店买入的卡牌离店前卖价不超过实际支付价。其余待决项按方案 §4 的默认做法；实施中的协调者决定记在方案 §4.4（战利品领第一件即解锁商店）。
- 开发分支 `codex/v1.1`（从 `codex/v1.0` 的 `6304eade` 切出）。

### 阶段 1 进度（2026-11-16 当日）

| 工作包 | 状态 | 实施 / 证据 |
| --- | --- | --- |
| W02 商店按钮悬停错位 | 已合并 | 主 agent；PlayMode 新测试 |
| W08 风格系统骨架 | 已合并 | 主 agent；[THEME_SPEC](specs/v11/THEME_SPEC.md)、`tools/art_v11/theme_contract.py` |
| W03–W05 重复获得、战利品先领、旧存档删除，含 D5 与 Core 用语 | 已合并 | 规则子 agent；[RULES_DELTA](specs/v11/RULES_DELTA.md)；会话宿主 453/453 |
| W10 卡面短文与细则、p1.1.0 配置、用语检查 | 已合并 | Codex，协调者修订；[W10 报告](specs/v11/W10_REPORT.md)；存档结构升到 7 |
| W06 独立双持黄金样例 | 已合并 | Codex；459 条覆盖 122 张计分卡，与游戏计分 0 分歧；[W06 报告](specs/v11/W06_REPORT.md) |
| W07 模拟器 | 已合并 | Codex；对拍 30 万次 0 差异（含 21 万次重复构筑）；p1.1.0 对 p1.0.0 的 300 局测量 +3.7 个百分点，不显著，不调数值（[BALANCE_V11](specs/v11/BALANCE_V11.md)） |
| W09 文字 P0 | 已合并 | 文字子 agent；[变更表](specs/v11/TEXT_P0_CHANGES.md) |
| W12 瑞士现代主义界面件 | 已合并（预览风格，玩家不可见） | Codex 两轮；严格审计 49/49；概念参考归档在 `ArtSource/StyleKit/themes/` |
| 商店购买流程（W03 的界面部分） | 已合并 `3bc30f0`、`8f0433a` | 主 agent；持有的卡上货架时是普通购买，替换对话框删除；可用性文字按 UI_REWRITES 与 D2（卡牌已满 10 张 / 卡牌栏位已满 / 道具栏已满） |
| 代表性美术（D1 的第一批） | 已合并，检查点 ② 通过 | 瑞士风格套件 theme-swiss-0.1（锚点取自用户选定的概念页）与 7 张卡重画；默认风格首领徽记“印章”1 张（CP2-4：作为其余徽记的样板） |
| W12b 瑞士按新布局重画 | 已合并 `6ab2071` | Codex（`wt-v11-swiss`），协调者复核；桌面图托盘、算式行、提交栏内为纯色，四个新界面件（托盘、顶栏、算式筹码、本关牌）；不再引用的 4 个旧件移出套件；Python 222/222；[W12B 报告](specs/v11/W12B_REPORT.md) |
| W11 对局画面黄金样例 | 已合并 `c24cab6`–`0ddae0f`，检查点 ② 通过 | 子 agent；复查退回的七项在 W11b 修完（`5e26970`–`0ddae0f`）；[PLAY_LAYOUT §8](specs/v11/PLAY_LAYOUT.md) 第 1–36 条调整、[测试改动表](specs/v11/W11_TEST_CHANGES.md)；在 `23b8dd6` 上 EditMode 2421/2421、PlayMode 1080p 222/222、720p 222/222（`evidence/v11/unity/nunit-20261117-040533/043523/050557`，协调者核对过三次运行的文件绑定与当前文件一致）；截图 `artifacts/cache/v11/w11/` |

- 检查点 ②（2026-11-17）：用户看了默认与瑞士两版的 1080p、720p、150% 文字截图（`artifacts/cache/v11/checkpoint2/`），四项都通过：布局；瑞士方向（高压关改红色）；默认稀有度三色；“印章”徽记样板。见 [DEV_PLAN §3](specs/v11/DEV_PLAN.md)。
- 协调者对 W11b 的决定：画在色块上的字自动选色，三种色板色都达不到 4.95:1 时加深色块（瑞士红 E80E16 画成 D10D16，默认首领红 C8463F 画成 AB3D35），规则写入 [THEME_SPEC §2](specs/v11/THEME_SPEC.md)，`onFelt` 也已补入色板表。
- 已知遗留：`CoreRulesValidation` 旧宿主在基线上就失败（v0.5 参考数据过时），不在交付链；结算中间的结算纸、商店、整局结果仍是 v0.73 布局（W14、W15）；首领徽记在 W17 前是档位色块占位；默认风格空提交格的点对桌布约 1.4:1（装饰，格框清楚，保持原样）；算式筹码名的笔画细，按实际像素量只有 3.2–3.6:1（名义色对比 5.2–6.6:1）。
- 检查点 ③（2026-11-17）：用户看了七张卡在六套风格里的试画。结论见 [DEV_PLAN §3](specs/v11/DEV_PLAN.md) 的 CP3-1 至 CP3-3：各风格只换画法、不换内容（玩家要认得出是同一张卡、功能提示不变），四套方向通过；批准下载四款标题字体；成批重画用 Codex 额度。
- 已完成（2026-11-17）：
  - W11c 已合并（`11830a0`–`2269610`，子 agent）：瑞士高压改红色，高压目标数字在深色底上保持红色色相（ED3E45，4.63:1），默认风格不变；AX-02 按颜色家族找主按钮，两套风格都跑；换风格时清空对比度缓存。在 `b36ed97` 上 EditMode 2421/2421、PlayMode 1080p 223/223、720p 223/223（`evidence/v11/unity/nunit-20261117-080725/083643/094343`，协调者核对过文件绑定）。第一次 720p 全量 222/223 是已知的帧时间测试（单帧 356 ms），当时协调者的 artgen 批量在后台跑，空闲后重跑通过。
  - W17 首领徽记：按“印章”样板生成其余六张，全部有效，`9711ab2`。
  - W19：四套风格套件 theme-*-0.1（`8bdf7c8`）与 29 张试画（`20868f6`、`ce599ab`）；artgen 1.2 让审查单适用于风格套件。实测 35 张图使 Codex 周额度约增加 2 个百分点。
  - W21 标题字体：用户批准后下载四款（大小与清单一致），放在 `DicePrototype/Assets/Game/Fonts/Themes/<风格>/`，各附 OFL.txt 与 SOURCE.json（来源、大小、SHA-256）。TMP 字体资源在 W21 建。
  - W13a 紧凑图标：裁切表与 160 px 图标（默认 184、瑞士 7）已合并（`da22f5a`）；协调者在 32 px 下看过全部 184 张。C33、C34、C107、C110、C111 仍需 GPT 编辑出图标，另 7 张待实机判断。
  - 首领徽记五套风格重画 35 张，全部有效（`b551ecb`）；唐三彩、爆彩漫画、黑金的终局徽记把深色骰子画成了浅色，按“功能提示不变”重画。
  - W22a 主体表：184 张卡逐张对照默认成图写出主体句、主体物与功能提示（`ArtSource/Art11/subjects.json`，`35d6a8d`）；协调者对六个待决项作了决定（C95–C97 硬币画金色等，见 [W22A_SUBJECTS §7](specs/v11/W22A_SUBJECTS.md)）。
  - W13 卡面模板（子 agent，协调者复核通过）：三种尺寸、稀有度边框与宝石、价格即按钮、附魔角标按风格查找、紧凑图标与调试画廊（`1906e4e`–`18f837b`；[CARD_TEMPLATE §9](specs/v11/CARD_TEMPLATE.md) 14 条偏差已认可；[测试改动表](specs/v11/W13_TEST_CHANGES.md)）。在 `18f837b` 上 EditMode 2421/2421、PlayMode 1080p 227/227、720p 227/227（`evidence/v11/unity/nunit-20261117-145238/151900/154756`，协调者核对过 2988 个绑定文件与当前一致）；Python 242/242；截图 `artifacts/cache/v11/w13/`。
    - 协调者决定：两个快速档节拍测试原先把夹具搭建（调试局面约 140–588 ms、设置页点击）和提交放在同一帧，演出首帧被算成 352–372 ms；现在搭建在前面的帧完成，提交单独一帧（首帧 47–52 ms）。断言、时钟与时限都没改，提交本身超时仍会失败。
    - 新色板项 `valueBadge`（数值角标底色，默认沿用 gold）：瑞士的数值角标改黑色，与红色警示角标分开；新测试要求每套风格两者 CIEDE2000 ≥ 20、亮度对比 ≥ 1.5:1。
    - 测试通过后删除自己的临时文件夹。用户批准后删除了 15 日之前留下的 10,406 个测试文件夹（C 盘多出 40 GB）；近两天的约 6,400 个暂留。
  - 骰点颜色修正（2026-11-17）：首批瑞士重画与五套试画把默认图里的深色骰点画成了蓝点或红点（红蓝在本作表示红骰、蓝骰），C128 丢了玻璃骰。原因是参考图说明写了“完全忽略它的颜色”、五个风格包写了“红或蓝的骰点”。已改提示词（`8dc6741`、`dfbc6e4`）、风格包升到 theme-*-0.2（`16b8b22`，旧版在各自的 history/），并记为 [W22A_SUBJECTS §7](specs/v11/W22A_SUBJECTS.md) 第 7 条；用旧提示画的 35 张瑞士图与四套风格的 C08、C34、C46、C50、C139 重画。
  - W20 唐三彩（子 agent，`wt-v11-sancai`，协调者复核通过）：界面件 53 张与卡面模板四张件（稀有度边框、三种宝石）已合并（`dc85193`）；为避开琥珀卡边，稀有改为钴蓝、主按钮改为琥珀金。合并后 Python 271/271。Unity 的 .meta 由 W14 子 agent 提交（`edfa361`）。
  - 骰点重画已完成：55 张与 C11、C128 全部重画，结果都有效；协调者看过瑞士全部重画图，以及唐三彩、爆彩漫画、黑金、彩绘玻璃的 C08、C34、C46、C50、C139，深色骰点都保持深色。四套的这 20 张已提交（`6f2cda4`），瑞士的随整套提交。
    - 用旧提示画、经审查保留的图：瑞士 C01、C02、C09、C10、C104、C105、C111、C112、C114、C117、C12、C13、C131；各套的 C39、C56（这两张主体本身要求红点和蓝点）。
    - 这些图的记录指向旧版 job.json，提交各套时在提交说明里列出。
  - W14 商店（子 agent，协调者复核通过）：按 [SHOP_LAYOUT](specs/v11/SHOP_LAYOUT.md) 实施，`f4b41d7`、`21ef10a`、`1004505`、`d268ab2`、`3dfbac5`、`68370a3`，另提交了唐三彩的 Unity .meta（`edfa361`）。在 `6dd9102` 上 EditMode 2427/2427、PlayMode 1080p 235/235、720p 235/235（`evidence/v11/unity/nunit-20261117-213920/220614/223229`；协调者核对过 3113 个绑定文件与当前一致，三份报告 `quality_check.py nunit` 通过）；Python 271/271；截图与总览图在 `artifacts/cache/v11/w14/`；[测试改动表](specs/v11/W14_TEST_CHANGES.md)，没有删测试、没有降阈值。
    - 协调者看过 1080p、720p 与 150% 文字下的商店、选面三步和战利品待领截图：四个分区、顶栏、买不了的原因（卡牌已满 10 张、道具栏已满等）与选面面板都符合规格，没有溢出。
    - 对子 agent 六个问题的决定：
      1. 骰子重名的补充规则（再加红面点数和，如 `红 12`；仍同名时副标题按颜色列出点数）：确认；
      2. S1、S2 的提示语，以及 S3 不放六个面的按钮：确认；
      3. `9994a7d`、`edfa361` 单独编译不过，不改历史。`9994a7d` 是协调者的美术提交，用了共用的暂存区，把 W14 暂存的 `GameApp.Art07Wallet.cs` 删除一起提交了。二分查找时跳过这两个提交。此后所有人都只用 `git commit -F 说明 -- 路径` 提交；
      4. 商店不再用的 `ui_price_chip`、`ui_pedestal`、`ui_frame_enchant` 留在默认模板里。协调者在 W20Xb 之后重新生成了风格清单：94 张中有引用的 50 张，只有这三张转为没有引用。瑞士、唐三彩、爆彩漫画仍带着这三张，无害。三套的生成器（瑞士 `LEGACY_NAMES`，唐三彩与漫画 `KEPT_UNREFERENCED`）和测试都把它们列为保留件，所以产物逐字节不变，测试照旧检查它们。第一次只改了测试，没改生成器，三套的离线复核图找不到这三张，全量 Python 出了 3 个错误。改了生成器后重跑全量 Python：334/334（596 秒），三套的重建与交付件逐字节相同。黑金与彩绘玻璃按 50 张做；
      5. 默认风格已售商品的压暗面从 0.62 调到 0.639，以保证上面的字够对比度：按 W11b 规则接受；
      6. 窗口测试的结果不能取决于鼠标停在哪里。W14 最终全量时鼠标停在 Game 视图上，两条与悬停有关的测试失败；子 agent 把鼠标移到副屏后通过，事后移回原处。不让脚本移动用户的鼠标，改由 W20X 第 0 项让测试不受真实鼠标影响。
    - 复核时发现、不属于 W14 的问题：卡面短文换行会拆开词，或末行只剩一个字。例如瑞士“获得1金 / 币”“没有红 / 骰时”，默认“没锁 / 定”“永久-1 / 点。”，选面说明“复制到对 / 面”。这是卡面模板（W13）的换行；W14 只给提示语、骰子名和商品行做了按标点断行。换成各风格字体（W21）后行宽会变，所以在 W21 里把同样的断行办法用到卡面短文与选面说明，并在 W21 的截图里核对。
  - W20 爆彩漫画（子 agent，`wt-v11-comic`，三轮，协调者复核通过）：已合并进 `codex/v1.1`（`e23a620`），仍是预览风格，玩家看不到。
    - 首轮（`92aa6b0`、`088c5a2`）退回返工：画面干净，但不像已批准的概念页（几乎全是平涂蓝、墨线细、斜角小、网点太小）。协调者当时的决定：
      - 静区以外改为红色网点页，静区保持纯色蓝；
      - 不在代码里斜切按钮，改用满 40 px 角块画大斜角，主按钮靠不对称切角前倾；
      - 先并入 `codex/v1.1`，再补 W14 尺寸。
    - 第二轮（`a08e9ac`、`817fa9a` 唐三彩预览修正、`3bf59d6`）大幅接近概念页。还差三处：卡牌栏里的放射线（卡多时会被切碎）、被直线截断的射线，以及需要代码接口的黄色标题条、蓝色分区和非对局背景。代码接口由此列为 W20X。
    - 第三轮（`f38ab91` 合并、`c8594d5`）：
      - 卡牌栏不再有装饰：0、3、5、7、10 张卡的示意下，卡牌栏里没有黄色像素；
      - 只留一个整圈描边的星爆，位于行动行 x 1276–1492；100% 与 150% 文字下的 16 种状态里这块都空着；
      - 按钮与面板的外接矩形里没有装饰；
      - 新增纯网点的 `Table/page_scene.png`，`theme_contract.py` 只接受恰好 1920×1080 的这张图；
      - theme.json 写好 W20X 的取值：台阶 0A080A；分区 FFFFFF，即保持贴图本色 043A80；标题条 FBDC0F，条上的字自动选墨色（14.59:1）。红蓝骰点仍是 EC655D / 55B6D9。
    - 协调者复核：
      - 截图与示意符合概念页与 THEME_SPEC §3.1；
      - 复跑严格审计，漫画、瑞士、唐三彩都 AUDIT_OK，漫画含可选的 page_scene；
      - 自写脚本核对四个静区都是 0250C6，最大偏差 0；
      - 瑞士、唐三彩的文件与 `codex/v1.1` 相同，唐三彩只差已复核的 `817fa9a`；
      - 合并后在 `e23a620` 上复跑全量 Python：319/319 通过（578 秒，低优先级；期间没有 Unity 测试运行，守护脚本没有触发）。
    - 协调者对子 agent 问题的决定：W20X 生效前，漫画商店的分区按现有代码乘 `panel`，画成近黑的深蓝；字仍清楚（Muted 11.15:1）。漫画是预览风格，接受这个过渡状态。
    - 留给实机截图核对：
      - 150% 文字时，两行操作提示的第二行贴近提示框内框（离线估计只差 1–2 单位）；
      - 按钮前倾后字是否居中；
      - 迷你卡边框加粗后，哪些卡的短文被隐藏（与 W13 卡面画廊对比）。
    - 流程问题：子 agent 第一次生成前检查 Unity 后隔了 7 秒才开始，生成（136 秒，低优先级）与 W14 最终 720p 全量的开头重叠了。那次全量 235/235 通过；此后检查与生成放在同一条命令里。
    - Unity 的 .meta 由 W20X 在下次导入后提交。
- 进行中：
  - W22 成批重画：按瑞士、唐三彩、爆彩漫画、黑金、彩绘玻璃的顺序继续，已有有效结果的跳过。Unity 测试运行时自动暂停；Codex 周额度到 85% 自动停止，现在 26%，约 35 张涨 1 个百分点。
    - 17:54 进度：瑞士 140/184（新图 125 张，加经审查保留的 15 张旧提示图），另外四套各 7/184；额度 26%。
    - 每套完成后协调者逐张审查，第 4 节风险 id 与骰点颜色重点核对。
- W20X 风格接口补充（子 agent，2026-11-17 至 18 日，**协调者复核通过，2026-11-18**；接口 [THEME_SPEC](specs/v11/THEME_SPEC.md) §2、§3、§3.1，`8bb0e07`；[报告](specs/v11/W20X_REPORT.md)、[测试改动表](specs/v11/W20X_TEST_CHANGES.md)）：
  - 提交：
    - `a6c04b0`：漫画的 .meta（61 个，与瑞士逐行相同，page_scene 与 table_scene 相同）；
    - `b2539e1`：第 0 项；
    - `b6aa974`：逐像素截图测试（改代码前提交，用来拍基线）；
    - `33d6d92`：色板键与 page_scene；
    - `9d82b11`：桌面上的字的清单与检查器；
    - 文档提交：报告、测试改动表、THEME_SPEC、本段。
  - 第 0 项：UI 输入模块的 `Point` 动作带初始状态检查，每次加载场景都把停着的光标变成指针。
    - 测试夹具在加载前停用真实指针设备，位置归零，卸载后交还；不移动光标。
    - 回归测试在真实 Mouse 上排队状态事件。隔离开启 14/14；关闭时重现 W14 的两种失败。
  - 第 1、2 项：`buttonStep` / `buttonStepPrimary`、`section`、`caption` 与 `Table/page_scene.png` 已实现。
    - 对局与结算用 table_scene，其余画面用 page_scene；模态框跟随其下的画面。
    - 运行时注入的测试风格核对了：每个画面的桌面，“贴图 × 乘色”（差 ≤ 2 级），漫画的取值，四次商店↔对局切换没有闪烁。
    - 当时没有改 `V11ThemeImport`；后来发现的导入尺寸问题见下文“发现”，由 W20Xb 修正。
  - 第 3 项：16 个非对局画面上，直接画在桌面上的字有 19 处（`tools/art_v11/table_text.json`，检查器 `table_text_contrast.py`）。
    - 低于 4.5:1 的：默认 1 处、瑞士 14 处、唐三彩 0 处、漫画 14 处。
    - 建议统一垫底板，未实施。
  - 第 4 项：写死颜色 18 个文件 50 处。
    - 台阶已转为色板键，其余保持或列为提案。
    - 附魔提示、连锁边缘、计分爆点的固定色确实不随风格变；改为读色板会改变瑞士、唐三彩、漫画，待定。
  - 第 5 项：默认、瑞士、唐三彩在 1080p 与 720p 各比较 21 个画面的改动前后。非零差全在两次基线之间测到的 3D 骰子噪声区内，≤ 2 级。
  - 第 6 项（源码冻结在 `9d82b11`）：
    - EditMode 2432/2432（`nunit-20261118-002043`）；
    - PlayMode 1080p 240/240（`-005050`）、720p 240/240（`-012448`）；
    - Python 334/334（含协调者 `df94b0b` 改的两条风格清单测试）；
    - 三份报告 `quality_check.py nunit` 都是 CHECKS_PASSED，绑定的 3242 个文件与 HEAD 相同。
  - 发现（未改，提案）：`Table/*.png` 被导入成 2048×1024，毡面着色器按 2:1 摆图。
    - 结果：瑞士、唐三彩、漫画的桌面图被压到 960 行，上下各约 60 行暗带，§3.1 的安静区与界面错位。
    - 修导入会改变这三套风格的画面，需重拍基线。
  - 协调者复核：
    - 三份 NUnit 报告绑定的 3242 个文件与当前相同，`quality_check.py nunit` 通过；
    - 自己比较了四次截图运行：默认、瑞士、唐三彩在 1080p 下与基线的差异都很小（多为 1–2 级、几个到几十个像素，只有一次运行的商店里有 1 个像素差 6 级，是动画时刻），没有成片的改动；
    - 读过核心代码改动：色板键、台阶色、桌面图切换、测试用风格注册；
    - 在 `aab3203` 上复跑全量 Python：334/334 通过（625 秒，低优先级，期间没有 Unity 测试运行）；
    - 看了漫画的实机截图：商店的黄色标题条与蓝色分区和概念页一致；对局画面能看到导入尺寸的问题（底部暗带，星爆上移碰到提交栏）。
  - 协调者对待决项的决定：
    1. 修导入，由 W20Xb 完成；
    2. 桌面上的字放到面板或标题条上，不加字色键：W16 处理主菜单与选关，W15 处理整局结束，用 `table_text_contrast.py` 验收（THEME_SPEC §3.1）；
    3. 附魔提示、连锁边饰、计分爆点在绘制时读色板（W20Xb），默认风格的值相同；
    4. `caption` 也用于托盘上另两个标签（W20Xb），三个标签一致；
    5. 进度槽、遮罩、失败印章、手册行底色、副标题色暂不加色板项；按下状态的偏色倍数不改为中性，否则默认风格会变；
    6. 选关页“入关后，控制器顺序固定。”与界面里其余的“控制器”归 W16；
    7. THEME_SPEC §2 的措辞已改为骰子样式页；
    8. 1080p 全量前只隔了约 1 分钟（规则是 3–5 分钟），结果通过，接受，不重跑。
- W20Xb W20X 的补充（子 agent，W20X 续，2026-11-18，**协调者复核通过**；[报告 §10](specs/v11/W20X_REPORT.md)、[测试改动表 §4](specs/v11/W20X_TEST_CHANGES.md)）：
  - 提交：`6904b9c`（A：导入规则与 7 个 .meta）、`5dc0381`（B、C）、`f2c399f`（E 的截图测试）、文档提交。
  - A：`Table/*.png` 按原尺寸导入，桌面图与默认桌面一样不生成 mipmap。
    - 实机读出毡面（关掉界面与骰子）：瑞士、唐三彩、漫画的 table_scene 与漫画商店的 page_scene 都按 1920×1080 铺满，上下没有暗带；四个静区与静区颜色差 0（瑞士 1）。
    - 新 PlayMode 测试覆盖每个带 table_scene 的风格；在旧导入上它失败。
    - 发现（未改）：毡面采样点的子纹素精度让黑白相邻处个别像素差到 34 级；桌面图的压缩让漫画网点边上个别像素差到 72 级。
  - B：附魔提示、连锁边饰、计分爆点在绘制时读色板，不再有静态颜色字段；默认的 8 位颜色不变。
  - C：托盘三个标签都乘 `caption`；默认、瑞士、唐三彩仍是 Panel。
  - D：默认风格在 1080p 与 720p 都没有噪声参照以外的变化（剩下的 1 级差都是 3D 骰子的逐次噪声）。瑞士、唐三彩、漫画各 19 张按设计改变，对照图在 `artifacts/cache/v11/w20xb/contact-sheets/`。
  - E：两种分辨率各 98 张截图，在 `artifacts/cache/v11/w20xb/<分辨率>/review/review/`。三项检查：
    1. 漫画 150% 的两行提示在内框之内，第二行离内框底 1.6–1.8 单位（唐三彩 5.1–5.3）；
    2. 漫画按钮的字相对填色偏右 1–2.5、偏下 3–5.5 单位，相对整个外形基本居中；
    3. 默认里显示、漫画与唐三彩里不显示短文的紧凑卡：C21、C22、C78、C79，只在 100% 文字的两行迷你卡上。
  - F（源码冻结在 `f2c399f`）：
    - EditMode 2433/2433（`nunit-20261118-042149`）；
    - PlayMode 1080p 243/243（`-034120`）、720p 243/243（`-041540`）；
    - Python 334/334；
    - 四份报告 `quality_check.py nunit` 都是 CHECKS_PASSED，绑定的 3250 个文件与 HEAD 相同。
  - 协调者复核：
    - 三份 NUnit 报告绑定的 3250 个文件与当前相同，`quality_check.py nunit` 通过；
    - 看了漫画与唐三彩的审查总览图（对局各状态、选关、商店），以及漫画 150% 对局与唐三彩商店的原尺寸截图。桌面图与界面对齐，星爆在空位里，字都清楚；漫画选关页桌面上的字仍不清楚，这是已排给 W16 的问题。
  - 协调者对待决项的决定：
    1. 毡面不改为精确采样：只有黑白相邻处个别像素，正常观看看不出；
    2. 桌面图保持压缩：误差只在漫画网点边上个别像素，平均 0.47 级，与默认桌面同样压缩；以后审查中看得出时再改；
    3. 漫画提示框 150% 时底部只剩 1.6 单位，接受。漫画的余量最小，W16 改提示文字时要重查；
    4. 漫画按钮的字保持按整个外形对中，截图里看起来居中；
    5. C21、C22、C78、C79 在漫画与唐三彩的迷你卡上不显示短文（只在 100% 文字的两行迷你卡上），接受。悬停与详情里仍有全文，作为已知差异；
    6. `table_text_contrast.py` 里 drawn 映射的说明已由协调者改为“W20Xb 之前的导入”。
- 唐三彩与爆彩漫画的实机审查（排序第 3 步）已完成：在 W20Xb 的截图上通过，只剩上面列出的已知差异。
- 排序（协调者，依据“先把一个代表性交付做完整”）：
  1. W14 复核合并（已完成）；
  2. W20X 与 W20Xb（已完成）；
  3. 唐三彩与爆彩漫画的 Unity 实机截图与协调者审查（已完成）；
  4. 黑金与彩绘玻璃两套界面件（2026-11-18 开始，两个子 agent 各用一个工作树）：
     - 先交第一阶段：色板、桌面、约十张代表件、对局与商店示意。协调者审查（必要时给用户看）后，再做其余件、测试与说明；
     - 任务说明汇总了唐三彩与漫画的教训：卡框不厚于默认，以免迷你卡丢短文；150% 两行提示下方至少 5 单位；卡牌栏和行动行不放装饰；只做有引用的 50 张。
     - 彩绘玻璃第一阶段（`20d995d`，`codex/v1.1-glass`）：工程上都对。静区偏差 0；按钮与面板框里没有装饰；对比度都达标；卡框比默认薄；150% 两行提示下方 8.2 单位；桌面上的字 19/19 达到 4.5:1。
       - 协调者复核：**画面离概念页太远，退回做 1b**，与漫画第一轮同样的问题。概念页满屏是彩色玻璃窗、金框与金色四角星、带尖头金边的钴蓝玻璃按钮；第一阶段看起来是深石板色界面加细铜线，一眼看不出彩绘玻璃。
       - 协调者对四个问题的决定：主按钮用钴蓝玻璃；`caption` 用羊皮纸色（与对局页的标签一致，首领关不会红上加红）；边窗由下面的整页玻璃代替；`panelLight` 保持古铜色。
       - 1b 的方向：
         - 四个静区以外的桌面，以及整张 page_scene，改为整页铅条彩色玻璃纹理（不跟版面挂钩，像漫画的网点页）；静区仍是平的石板色，外面画金色双线；
         - 面板与卡框用“金线 + 沿边不变的钴蓝或宝石红玻璃条 + 铅线”，角块里放金色四角星；
         - 按钮做成概念页“重掷”的尖头金边形；
         - 桌面上的字由 W16 放到面板上，不为它牺牲画面。
       - 第一阶段的概念页与示意已发给用户。
     - 黑金第一阶段（`f11165e`，`codex/v1.1-deco`）：方向对，黑漆、抛光金双线、切角八边形、绯红楔角与牌子、扇形都与概念页一致，各项检查都过。协调者让它直接进入第二阶段，并作了这些决定：
       - 主按钮保持绯红（概念页）。首领色离主按钮只有 dE00 9.8，要拉开到至少 15，同时与高压色分开，并补首领关示意；
       - 二级按钮在黑桌面上几乎看不见（1.11:1）。为此新增可选色板键 `buttonSecondary`（W20Y）。黑金要取在桌面与象牙纸面上都看得清的中间色金或铜色牌子；这个值先写在说明里，合并时再写进 theme.json；
       - `caption` 绯红，同时用于商店标题条与托盘标签：接受；
       - 金色要更接近概念页那种厚而亮的抛光金双线，边距仍不超过默认。
     - 两套都会用到 `buttonSecondary`：彩绘玻璃的概念页也是羊皮纸色次要按钮，已通知它在 1b 里选值。
     - 黑金第二阶段（`0e4135e`，收尾 agent 核对后提交）：50 张件齐全，严格审计 AUDIT_OK；黑金 44 项测试、全量 378 项都通过；两次重建逐字节一致；静区偏差 0；桌面上的字 19/19 达标（最低 8.52:1）。
       - 首领色改为 EB2921：离主按钮 16.9 dE00，离高压色 16.7 dE00。
       - `buttonSecondary` 待定值 7A5C30：对桌面 3.04、对纸面 4.89。
       - 金色更亮更宽；150% 两行提示下方 7.0 单位。
     - 协调者复核时发现的问题，作为黑金 2b 处理（等 W20Y2 完成后派小 agent）：
       1. 计分行里首领倍率筹码（EE4841）与牌型红筹码（EC655D）只差 5.8 dE00（默认是 20），看起来同色。首领色要同时离主按钮、红色、高压色都至少 15 dE00，可考虑往酒红或洋红方向；
       2. `buttonSecondary` 在顶栏（332A20）上只有 2.28:1，在保证桌面与纸面 ≥ 3 的前提下尽量调到 ≥ 3；
       3. 禁用的二级按钮面色与启用时只差 1.09 dE00，字色也一样，看不出禁用。要让面色至少差 5 dE00，或让字色不同；
       4. 边距：11 张件的绘制框比默认厚，金色加宽的代价。面板、分区标题条、进度条、信息框、托盘前沿、frame_block 接受；按钮 `ui_button_bevel`（12 px，默认 7）与筹码 `ui_chip_formula`（10，默认 6）装字的地方紧，要回到不超过默认，金色效果放到角块与台阶上。
     - 黑金示意里另外看到：150% 时“重掷 · 还能掷 N [R]”换成两行，这是设计如此；商店的空道具格接近黑色方块（已知风险）。
     - 彩绘玻璃第二阶段（`e8864ba`，新派 agent）：**协调者通过**。
       - 50 张件，严格审计 AUDIT_OK；玻璃 47 项测试、全量 381 项都通过；两次重建逐字节一致；静区偏差 0。
       - 所有带字件的边距都不超过默认：面板改为细金框，宝石玻璃移到四角。
       - 首领色 A8231B：离主按钮 43、离红色 22.9、离高压色 25.2 dE00。
       - `buttonSecondary` AC8442：对桌面 4.24、对深色面板与顶栏 4.66、对纸面 2.62（黑色铅线外框 16:1）。`panelLight` 微调为 64502F，使禁用面色差 5.38 dE00。
       - 协调者对三个问题的决定：
         - 面板保持细金框。细框与 1b 的宝石条框并排对比，差别不大，彩绘玻璃的观感主要来自整页玻璃纹理与卡框，细框保住了文字空间；
         - 禁用的二级按钮先接受现状：LabelOn11 为了让 ink 达到 4.95 把禁用面调亮两档，实际与启用只差 3.33 dE00。这只出现在忙碌时的短暂状态，实机截图后再定要不要让禁用的字不调面色；
         - `danger` 与首领色只差 1.91：两者都是首领警示，接受。
       - 示意里另外看到：空道具格与“我的骰子”格接近黑色；商店分区标题条盖住分区上角的装饰；金币里的星在 26–36 单位时像“⊕”；首领环对石板 2.02:1，靠铅线外框分开。都等实机截图再看。
     - 黑金 2b（`43bfb83`）：**协调者通过**。
       - 首领色改为覆盆子红 D23084，画出 B42971：离主按钮 21.0、离红色筹码 26.5、离高压色 40.3 dE00。
       - 收尾 agent 发现第二阶段对 LabelOn11 的模拟按 8 位取整，与 C# 的浮点循环不同。按 C# 的算法，EB2921 实际画成 BF211B，离主按钮只有 7.8，所以第二阶段在实机里并没满足决定 1。现在生成器、示意与测试都按浮点计算。
       - `buttonSecondary` 改为古金 A47E41，配 ink 字：对桌面 5.04、顶栏 3.78、象牙纸 2.95。三项不能同时到 3:1，接受 2.95；
       - `panelLight` 改为 573A1A，使禁用面与启用面差 13.8 dE00，字从 ink 换成象牙色。代价是四处对比变弱：顶栏上的关卡签与未到的章节点 1.36、托盘边 1.57、空道具环 1.87、商店空格边 1.26。接受，实机截图时再看；
       - 按钮与筹码的边距回到默认（7 / 6 px），刻线只在角块里；
       - 46 项黑金测试、全量 380 项通过，两次重建一致，严格审计通过。
       - 覆盆子首领色比概念页的绯红与金更鲜艳，实机截图时判断。
     - **合并完成**（2026-11-18）：
       - 合并准备 agent 先把 `codex/v1.1`（`173b2be`）合并进两条分支，再让生成器把 `buttonSecondary` 写进 theme.json。黑金 `154ab2d`、`c167890`；彩绘玻璃 `66846f5`、`ff875af`。
       - 两套都只有 theme.json 这一个发布文件变化；严格审计、套件测试（46 / 47）、全量（380 / 381）都通过。
       - 协调者随后在 Unity 没有运行时合并：黑金 `6db37a8`，彩绘玻璃 `a940ad7`。合并后五套严格审计都是 AUDIT_OK。
       - 两套 README 里“需要的决定”一节仍写着待定，协调者的决定以本文件为准。
     - W20Z 复核（协调者，2026-11-18）：
       - .meta 116 个，与瑞士逐行一致（guid 除外）；四张桌面图按原尺寸导入；静区偏差 0（彩绘玻璃 1，与瑞士相同）；
       - 两套的审查截图各 206 张，在 `artifacts/cache/v11/w20z/`；
       - 四套已有风格在噪声以外有 14 个像素差 1 级，都在 3D 骰子上。补跑证明来自早晚两次 Unity 会话，不是合并造成，接受；
       - PlayMode 244/245：`PLAY_W20X_02` 第 166 行写死“只有漫画带 page_scene”，现在黑金、彩绘玻璃也带，属测试假设过时，由 W20Z2 改成按文件判断。
     - W20Z 的发现与协调者决定：
       - W20Xb 记下的“漫画与唐三彩迷你卡丢 C21、C22、C78、C79 短文”是探针的假象：同一个池化卡对象先当 150% 文字卡，自动缩字没关掉，后面的迷你卡都被缩了。用新对象测，五套都不丢，**撤销这条已知差异**。但同一机制在真实游戏里也会发生：迷你卡沿用了文字卡的自动缩字，由 W20Z2 修代码；
       - 首领关本关牌上“通关奖励”一行比上面的行靠左，压到卡框，六套都有，由 W20Z2 修代码；
       - 黑金商店“我的构筑”标题行与手册底部的字压在金框线上，由 W20Z2 判断是代码没按边距放字，还是黑金框太厚，再相应修改；
       - 彩绘玻璃禁用的二级按钮画出来只差 3.18 dE00，由 W20Z2 照黑金的办法调色板；
       - 黑金“开始挑战”字只有约 2.3:1、彩绘玻璃桌面上的字看不清，仍归 W16、W15。
     - W20Z2（子 agent，2026-11-19，Unity 串行）：**协调者复核通过（2026-11-19）**；报告 [W20Z_REPORT](specs/v11/W20Z_REPORT.md) 第 10 节。
       - 协调者核对：三份报告（`nunit-20261119-062913`、`-070803`、`-074521`）通过数 2437/2437、247/247、247/247，0 失败 0 跳过；各 3484 个绑定文件与现在的工作树一致；`quality_check.py nunit` 都是 CHECKS_PASSED。看过首领奖励行（六套，100% 与 150%）、彩绘玻璃禁用按钮、“我的构筑”标题行与底边的前后对照。
       - 对报告 10.11 四个问题的决定：① 奖励行与标题字对齐（26 单位）：接受，整行可用全宽；② 彩绘玻璃 `panelLight` 变弱的用处：照黑金接受，实机截图时再看；其中选中的平面页签 1.70:1 是状态提示，W16 做设置页时要核对选中态另有可辨的提示；③ 首领徽记与标题条贴内环（漫画、彩绘玻璃）交 W15（本关牌的徽记由 W15 接入，届时一并核对）；黑金、彩绘玻璃商店“我的构筑”的卡牌格子压在底框线上（前后相同），并入插画安装包，按 `FrameInsets11` 留出 2 单位，量法同 W20Z2 第 4 项；④ 黑金楔角剩 1 像素：接受。
       - 时间说明：NUnit 报告的文件名与 `start-time` 是 UTC；本文件与备注里的日期、时刻用本机时间（UTC−5）。
       - 提交 `bbc49fe8`（测试）、`aac415df`（UI 修复）、`c49cc74a`（彩绘玻璃 `panelLight`）、`b49eda3b`（W20Z2-01 的报告行）；源码冻结在 `b49eda3b`。
       - `PLAY_W20X_02` 按文件判断 page_scene，B、C 两部分覆盖漫画、黑金、彩绘玻璃，两种分辨率通过。
       - 迷你卡在量短文前关掉自动字号；新测试 `PLAY_W20Z2_01` 改前六套失败、改后通过。
       - 首领奖励行从标题字的缩进起排，按量出的牌框与首领环留 2 单位；黑金“我的构筑”行与手册说明走**代码路线**（按 `FrameInsets11` 与字形框，不足 2 单位才移）；新测试 `PLAY_W20Z2_02` 六套、两种文字、两种分辨率通过。随之唐三彩手册说明右移约 3 单位、漫画“我的构筑”行下移约 2.6 单位（原来也压线）；150% 的手册说明框六套都止于底框之上。
       - 彩绘玻璃 `panelLight` 64502F → 483A22：禁用二级按钮实机与可用面差 15.42 dE00、字换大理石白 5.09:1；变弱的用处见报告 10.7。
       - 逐像素（W20X-05）：默认、瑞士只有首领关奖励行变，唐三彩另有手册说明，漫画另有 8 张商店与选面的“我的构筑”行，其余在噪声内。
       - 全量：EditMode 2437/2437，PlayMode 1080p 与 720p 各 247/247，Python 427/427；绑定与 HEAD 相同，`quality_check` 都是 CHECKS_PASSED。
       - 报告 10.11 的四个问题已由协调者决定（见上）。
     - W20Z（子 agent，2026-11-18 开始，Unity 串行）：黑金与彩绘玻璃的 .meta；实机桌面图检查；两套的审查截图（1080p、720p，100% 与 150%，含禁用的二级按钮）及各项测量；四套已有风格逐像素不变；全量测试。
     - 两套的合并步骤（记录）：
       1. 先把 `codex/v1.1` 合并进各自的分支（带进 W20Y 的代码与 50 张清单）；
       2. 在生成器里把 `buttonSecondary` 从待定列表移入色板，重建后测试；不能手改 theme.json，否则“与重新生成一致”的测试会失败；
       3. 合并进 `codex/v1.1`；
       4. Unity 导入后提交 .meta，再拍实机截图（对局、商店、选关、卡牌，1080p 与 720p，100% 与 150%），跑全量测试。
     - 彩绘玻璃 1b（`67f1bfe`、`25d9e18`）：**协调者通过，进入第二阶段**。整页铅条玻璃（静区外与 page_scene）、金框加钴蓝玻璃条与角星、尖头按钮，在对局与商店示意里都读得出概念页的彩绘玻璃。协调者的决定：
       - 托盘边保持现状：石板静区与玻璃纹理的反差，加上金线（6.8:1），足以框出托盘；
       - 按钮用中性的尖头件加金色台阶，不为金边另开代码任务；
       - `buttonSecondary` 取琥珀玻璃 AC8442。它对纸面只有 2.62:1，没到 3:1 的目标，但按钮黑色铅线外框（约 16:1）把边界画得很清楚，所以接受；合并时写进 theme.json；
       - 桌面上的字有 9/19 低于 4.5:1，由 W15/W16 按已定的办法处理；150% 两行提示下方 6.7 单位（离线估计 5.0），合并后在实机截图里核对。
     - 彩绘玻璃发现的代码问题（归 W16）：选关页“开始挑战”的字固定用 ink，不按 LabelOn11 选色，在钴蓝主按钮上只有 2.58:1。W16 要让它和其他主按钮一样用 LabelOn11。
     - 1b 的对照图已发给用户。
- W20Y 色板键 `buttonSecondary`（子 agent，2026-11-18，**协调者复核通过**；[报告](specs/v11/W20Y_REPORT.md)）：`SolidButton11` 的面色可由风格指定，不填时与现在相同。
  - 提交：`05044756`（色板键、`UiKit.ButtonSecondary`、`SolidButton11` 一行、EditMode 4 条、PlayMode `PLAY_W20Y_04`、唐三彩与漫画清单测试的可选键）、文档提交。
  - 填了只换基色：禁用的 25% 混合从新基色算起，贴图与 `LabelOn11` 的字色规则不变；颜色在绘制时读。
  - `PLAY_W20Y_04`：运行时注入的测试风格（D8B26A，另有全白、全黑两份），1080p 与 720p 下 10 个按钮的面心“画出 = 贴图 × 乘色”（差 0–1 级），字色都是 `LabelOn11` 对画出颜色的选择；默认、瑞士、唐三彩、漫画仍是原插值。
  - 逐像素：四套风格两种分辨率各 84 张，改动前后各两次；噪声参照之外的变化像素 0，非零差都在 3D 骰子上（≤ 2 级）。
  - 全量（源码冻结在 `05044756`）：EditMode 2437/2437（`nunit-20261118-064728`）、PlayMode 1080p 244/244（`-072301`）、720p 244/244（`-075716`）、Python 334/334；三份报告 `quality_check.py nunit` 都是 CHECKS_PASSED，绑定的 3254 个文件与 HEAD 相同。
  - 待协调者定（未改）：禁用的普通二级按钮（忙碌时的查看骰子、上一手明细等）字色固定为 Muted，浅色面上只有 1.60:1，建议改用 `LabelOn11(face, Muted)`（四套发布风格不变）；计分行的说明、因子、总分筹码不是 `SolidButton11`，不随这个键变；THEME_SPEC 表后“由代码任务 W20Y 实现”一句未改。
  - 发现：深色界面颜色画出来比乘色暗几级（读数符合 8 位线性缓冲，改动前就是如此）；黑金、彩绘玻璃的清单测试合并时可能要把这个键列为可选。
  - 协调者复核：三份报告绑定的 3254 个文件与当前相同，`quality_check.py nunit` 通过。对待定项的决定：
    - 禁用的二级按钮的字由 W20Y2 改为 `LabelOn11(面色, Muted)`；
    - 计分行筹码不变，等黑金实机截图再看；
    - THEME_SPEC 那句已改为“已实现”；
    - 已通知两个风格 agent 在 schema 测试的可选键里加 `buttonSecondary`。
- W20Y2 禁用的二级按钮的字（子 agent，2026-11-18，**协调者复核通过**：绑定 3256 个文件与当前一致，`quality_check.py nunit` 通过，EditMode 2437、PlayMode 245 × 2、Python 334；四套已有风格在噪声以外没有变化。协调者决定：启用与禁用的字在浅色面上可能同色，禁用由面色的混合区分，这由各风格的取值负责，代码不另加禁用提示；黑金 2b 与彩绘玻璃第二阶段都要求禁用面色至少差 5 dE00；[W20Y 报告 §10](specs/v11/W20Y_REPORT.md)）：`SolidButton11` 禁用时的字色由固定的 Muted 改为 `LabelOn11(面色, Muted)`；面色、禁用的 25% 混合、贴图不变。
  - 提交：`1361b9e5`（那一行与注释；新 PlayMode 测试 `PLAY_W20Y2_01` + .meta，`PLAY_W20Y_04` 未改）、文档提交。
  - 实际变的字：忙碌时（与没有骰子时）的查看骰子、忙碌时的上一手明细、锁定演出中计分行的随机结果按钮。禁用价格按钮上的原因（“卡牌已满 10 张”“道具栏已满”）由 `PriceButton13` 按同一规则上色，W20Y2 之前就可读，这次不变。
  - `PLAY_W20Y2_01`：探针风格 D8B26A 下，忙碌时的查看骰子、上一手明细与满货商店两个禁用价格按钮的字都是 ink 5.67:1（muted 只有 1.60:1）；四套发布风格的禁用字都是 muted（6.81 / 8.67 / 5.92 / 6.88:1）。1080p、720p 通过，问题 0；那一行临时改回旧写法时这条测试失败（8 个问题）。
  - 逐像素：四套风格两种分辨率各 84 张，改动前两次（`c24929ef`）、改动后两次（`1361b9e5`）：噪声参照之外的变化像素 0；非零差都在 3D 骰子上（≤ 2 级）。
  - 全量（源码冻结在 `1361b9e5`）：EditMode 2437/2437（`nunit-20261118-100306`）、PlayMode 1080p 245/245（`-103857`）、720p 245/245（`-111320`）、Python 334/334；三份报告 `quality_check.py nunit` 都是 CHECKS_PASSED，绑定的 3256 个文件与 HEAD 相同。
  - 待协调者定（未改）：muted 在禁用面上达不到 4.5:1 时，禁用与启用的字同色（探针风格都是 ink），禁用只靠面色混合区分，与黑金 2b 第 3 条有关；W20Y 报告开头的状态一行没改。
- W20Z 黑金与彩绘玻璃接入 Unity（子 agent，2026-11-18，交协调者复核；[报告](specs/v11/W20Z_REPORT.md)）：
  - 提交：`db9a98f3`（两套 116 个 .meta，只有 .meta）、`23420ed0`（截图测试扩展到四套，加忙碌、首领算式、普通商店三个画面与测量）、`9b000535`（紧凑卡探针改为每轮新卡对象，加池中标签的检查）、文档提交。
  - .meta：界面件的每单位像素与九宫格边距等于默认件，除 guid 外与瑞士逐行相同；`Table/` 原尺寸、桌面图无 mipmap，与漫画相同。
  - 桌面图（`PLAY_W20XB_A`，全量里）：两套的 table_scene、page_scene 都按 1920×1080 导入；静区差黑金 0、彩绘玻璃 1 级；没有暗带；商店用 page_scene。
  - 审查截图：两种分辨率各 206 张（`artifacts/cache/v11/w20z/<分辨率>/review/review/`），总览图 `w20z/contact-sheets/`；设置“声音”分页由一次未提交的临时测试补拍。
  - 测量：150% 两行提示第二行离内框底，黑金 5.1–5.3、彩绘玻璃 13.1–13.3 单位；buttonSecondary 黑金可用 A47E40 / 禁用 7C5D2E（13.77 dE00，字漆墨 → 象牙），彩绘玻璃 AC8442 / A4844F（3.18 dE00，字都是铅黑）；首领筹码对红色牌型筹码，黑金 26.33、彩绘玻璃 22.89 dE00；桌面上的字，黑金 19/19 达标，彩绘玻璃 9/19 低于 4.5:1。
  - 紧凑卡：默认显示、两套不显示短文的卡没有。W20Xb 的“唐三彩与漫画丢 C21、C22、C78、C79”是探针沿用自动字号的假象：唐三彩与默认相同，漫画、黑金、彩绘玻璃显示得更多。同样的沿用也在卡面模板里（迷你卡分支不关文字卡打开的自动字号），代码未改。
  - 逐像素：默认、瑞士、唐三彩、漫画改动前后各两次，噪声参照外 3 + 11 个像素，都是 3D 骰子 1 级；把两套藏起来再拍得到的也是改动后的值，不是合并造成的。
  - 画面问题：黑金商店“我的构筑”标题行与手册说明压在面板金框上；彩绘玻璃（与漫画）首领奖励行压在首领双环上；彩绘玻璃禁用的二级按钮几乎看不出；没有缺件。
  - 全量（源码冻结在 `9b000535`）：EditMode 2437/2437（`nunit-20261119-001747`）；PlayMode 1080p 244/245（`-005528`）、720p 244/245（`-013121`），失败的都是 `PLAY_W20X_02`（第 166 行断言只有漫画带 page_scene，测试不在可写范围，未改）；Python 427/427；绑定的 3482 个文件与 HEAD 相同；`quality_check.py nunit` EditMode 通过，两份 PlayMode 因这条失败不通过。
  - 待协调者定：`PLAY_W20X_02` 那一行；彩绘玻璃禁用的二级按钮；黑金压框两处与彩绘玻璃奖励行；撤回 W20Xb 的紧凑卡“已知差异”；迷你卡自动字号的代码修正。
- W16 方案草稿 [SCREENS_LAYOUT](specs/v11/SCREENS_LAYOUT.md)（子 agent 起草 `f3ae3903`，协调者审阅，2026-11-18 交用户批准）：
  - 范围：主菜单、新局、选关、手册、设置（含六格预览的画面风格页）、暂停、弹窗、提示与引导；
  - 同时处理：桌面上的字放到面板上、其余“控制器”、主按钮字色按 LabelOn11；
  - 验收 SC-01 至 SC-16；
  - 等用户回答：8 个决定项（Q1–Q8，各有推荐）与 17 条新写文字（§14）；
  - 起草时的发现：黑金的“开始挑战”字也只有 2.33:1；商店的“设置”打开的是暂停；不再调用的旧界面代码里有 30 多条用语检查命中。
- W15 方案草稿 [SETTLEMENT_LAYOUT](specs/v11/SETTLEMENT_LAYOUT.md)（子 agent 起草 `5fbb9e2`，协调者审阅，2026-11-19 交用户批准）：
  - 范围：关卡结算（普通关、首领关、终局、骰子用完）、新的全屏首领战利品页（现在没有，战利品在商店的弹窗里领）、商店里的领取页、整局结果、首领通关与入关演出；
  - 美术需求（第 8 节）：战利品图每套 6 张（1:1 透明，显示 144–200 单位，画“这一类奖励”，不画红蓝骰、金面、玻璃骰与文字）；档位边框 4 张；资源图标 3 张；已画好的首领徽记 42 张接入；
  - 验收 SE-01 至 SE-17；测试约 14 个文件、40–55 条断言改期望，另加一组 PlayMode 与一组 EditMode 测试；
  - 等用户回答：8 个决定项（Q1–Q8，各有推荐）与 15 条新写文字（§12）；
  - 协调者在审阅时决定（第 13 节）：徽记由 W15 在本关牌、商店顶栏、结算与整局结果一并接入，导入由插画安装包做；防双击（0.3 秒）与回车键采纳；失败标签用 `Danger`；两份都获批时 W16 先实施；第 9 节两处文档笔误已改（PLAY_LAYOUT §8 第 26 条、SHOP_LAYOUT §9 末行）。
- W21 方案草稿 [FONTS_WRAP](specs/v11/FONTS_WRAP.md)（子 agent 起草 `ce86c624`，协调者审阅，2026-11-19 交用户批准）：
  - 标题字体：唐三彩马善政、漫画站酷快乐、黑金站酷小薇、彩绘玻璃思源宋体 Black，只用于“标题角色”（画面与弹窗标题、关卡号、奖励与目标的大数字、首领名与战利品名、主按钮；分区标题条与卡名按风格定），正文、卡面短文、算式仍用基础字体；默认与瑞士不换；四款覆盖游戏用到的全部汉字，只缺“·”与箭头等符号，回落到基础粗体；每款一张静态 SDF 图集，包体每款约 +1.2 MB；
  - 发现：粗体字表只有 844 字，87 个卡名与 35 个首领名真粗体与合成粗体混排（Q5 建议补齐）；p1.0.0 等已发布的包里没有任何字体许可证（OFL 要求随包），p1.1.0 起在包里加 `Licenses/`；
  - 卡面断行：按代码与字体度量复现 TMP 的断行（与 49 张卡的截图逐行一致），184 张卡里 183 张在某套风格某个尺寸下断在词里、数字与单位之间或末行只剩一个字；提案 `WrapLines21`（词表加规则）模拟后坏断行降到 0（两张卡在最窄的桌面尺寸里除外）；
  - 验收 FW-01 至 FW-18；等用户回答 8 个决定项与 3 条新写文字；
  - 协调者在审阅时决定（第 13 节）：TMP 的默认字体换成我们自己的资源，构建里不再带 LiberationSans SDF；三份都获批时按 W21 → W16 → W15 实施；黄金样例先做唐三彩并交用户看；已发布的预发布包要不要补许可证由用户决定。
- W22i 插画装进游戏（子 agent，2026-11-19，Unity 串行）：**协调者复核通过（2026-11-19）**；[报告](specs/v11/W22I_REPORT.md)。
  - 协调者核对：三份报告通过数 2439/2439、252/252、252/252，0 失败 0 跳过；各 7,243 个绑定文件与现在的工作树一致；`quality_check.py nunit` 都是 CHECKS_PASSED。看过六套并排的总览（对局 3 张与 10 张卡、卡牌详情、两种商店、选面、卡牌画廊）：每套都显示自己的插画；看过“我的构筑”底边的前后对照。
  - 对第 11 节五个问题的决定：① 默认徽记由 W15 另设字段绑定（已写进 SETTLEMENT_LAYOUT 第 13 节第 1 条）；② 彩绘玻璃角饰与黑金楔角被第一格盖住：交 W15 按框角留边（第 13 节第 6 条），在此之前接受；③ 49 张非正方形图不压缩、④ 紧凑图标六套常驻 143.7 MiB：原型阶段接受，记入最终版本确认后的优化清单（用户 2026-11-16 指示性能可以先放宽）；⑤ 12 张裁切覆写：接受。
  - 记入优化清单的还有构建体积：新插画、徽记与图标使每个平台的包估计多约 1.2 GB（BC7 压缩后几乎不再缩）。可选做法：按显示尺寸调低插画导入上限（如 768 或 512）、安装时把非正方形图的边补到缩放后是 4 的倍数（清单记两个哈希）、图标压缩或按风格懒加载。实际包大小在 W26 构建时量。
  - THEME_SPEC §3 表已补：插画按张加载与释放、`Art/emblem_<族>.png`、紧凑图标的路径与回落顺序。
  - 提交 `0337f33b`（装好的插画、徽记、紧凑图标与裁切表，Bootstrap 的图标绑定，安装工具与清单，测试）、`9cc078cf`（按张懒加载、紧凑图标回落顺序、“我的构筑”格子、PlayMode 测试）、文档提交；源码冻结在 `9cc078cf`。
  - 安装：`tools/art_v11/install_art.py` 对每个 id 与徽记族取记录有效的最新 rNN，核对 SHA-256 后逐字节复制：五套各 184 张插画 + 7 张徽记进 `Resources/Themes/<风格>/Art/`（瑞士 7 张试画被替换），默认 7 张徽记进 `Assets/Art/Art11/Emblems/`（没有绑定，问题 1）；清单在 `tools/art_v11/install_manifests/`。所选版本与本文件记的每次重画一致；962 个复制件与原图是同一个 blob，新增的 PNG blob 只有 919 张图标（37.5 MiB）。
  - 导入：962 个 .meta 与瑞士试画的设置相同。发现：49 张非正方形图缩到 1024 后边长不是 4 的倍数，Unity 不压缩（多约 100 MiB），没改上限（问题 3）。
  - 紧凑图标：五套各 184 张并绑定；32 px 审查发现 12 张自动裁切切掉或切开主体（唐三彩 C76、C81、C151、I04、I05、O05，黑金 C64、C151、I05、O05、O08，彩绘玻璃 O05），都用裁切覆写修正，没有改图（问题 5）；与默认相同的难读件（C33、C34、C107、C110、C111 等）只列出。回落顺序改为本风格图标 → 本风格插画 → 默认图标 → 默认插画。
  - 我的构筑格子按 `FrameInsets11` 留 2 单位：唐三彩、漫画、黑金的格子矮 3.5、9、5.5 单位，默认、瑞士、彩绘玻璃不动；彩绘玻璃左下角饰与黑金楔角仍被第一个格子盖住一角（问题 2）。
  - 加载：全部载入时首次切换最多 552 ms、每套 200.7–212.8 MiB 且一直留着，改为按张懒加载、换风格后释放：首次切换 97–222 ms，商店只载入画出的 4 张，换走的风格 0 张留下。紧凑图标六套随场景常驻 143.7 MiB（问题 4）。构建估计每个平台多约 1,146 MiB。
  - 验证：缺图每套 0；W20X-05 逐像素默认风格 21 个画面在噪声外 0 变化；EditMode 2439/2439、PlayMode 1080p 与 720p 各 252/252（`nunit-20261119-101858`、`-105913`、`-113804`），绑定的 7,243 个文件与 HEAD 相同，`quality_check.py nunit` 都是 CHECKS_PASSED；Python 436/436；审查截图与总览在 `artifacts/cache/v11/w22i/`。
  - 报告第 11 节的五个问题已由协调者决定（见上）。
- 2026-11-18 约 03:30 用量达到 5 小时上限，W20Y2、黑金第二阶段、彩绘玻璃第二阶段三个子 agent 同时中断。04:10 恢复后的处理：
  - W20Y2：上下文小，原 agent 接着做；它当时还没有提交或改动文件；
  - 黑金：第二阶段几乎做完但没提交（50 张件、测试、示意都在工作树里），原 agent 的上下文已超过 70 万 token。改派一个新 agent“收尾并核对”（重建一致性、README 数字、严格审计、全量测试、提交）；
  - 彩绘玻璃：第二阶段还没开始改文件。黑金收尾完成后，派新 agent 做第二阶段（2026-11-18 开始），任务说明加上黑金的教训：带字件的边距不超过默认；首领色与主按钮色、红色、高压色都至少差 15 dE00；`buttonSecondary` 在顶栏上的对比度；禁用的按钮要看得出禁用；
  - 教训：同时最多跑两个重的 agent。
- W22 进度（04:12）：瑞士 184/184 已提交；唐三彩画完（177 有效、6 旧提示图、1 张最后一次无效，待查）；漫画 12/184；额度 28%。唐三彩整套复核排在彩绘玻璃之后。
- 唐三彩整套复核（2026-11-18，只读子 agent，报告 `artifacts/cache/v11/w22/sancai-review/report.md`）：178 通过、2 标记、4 不通过。协调者看过标记图后的决定：
  - 重画 5 张：
    - C42：钴蓝釉炮管，像蓝色陶炮，不像玻璃；
    - C124：琥珀金色铅水，像镀金。唐三彩色板没有银色，所以用 `styleCues.sancai` 改为乳白釉的铅水；
    - C89：金骰画成普通米色骰，金色提示丢了；
    - C18：红蓝两颗只靠小骰点表示，卡面大小时看不清；
    - U03：唯一一次生成因 Codex 重连报错被判无效，没有有效图。
  - 保留 C119：墨水是铜绿色，不是近黑，但它不是红或蓝，不会被读成骰面颜色。
  - C18 与 C89 的通用提示加强（整颗骰子带红、蓝颜色，以及“金骰的骰身是金色”），五套的这两个 job.json 重写；瑞士这两张已复核通过，不重画；漫画的 C18 已按旧提示画完，漫画复核时再看。
  - 复核者的其他发现：红骰有两种画法（米色骰红点 C57、C69；红色骰身 C73、C146）；15 张不是正方形；C143 宽度占 98.6%。都不影响结论，实机里再看大小。
  - 批量改为第 4 段：先强制重画这 5 张唐三彩图，再接着跑全量。停第 3 段时漫画 C67 正在生成，被中断，之后会重跑。
  - **唐三彩 184 张已提交**（`7f352d9`，1671 个文件，约 424 MB）。C89、C18 第三次（r03，加唐三彩专用提示）通过：琥珀金釉骰子、通体红与通体蓝两颗。保留的旧提示图：C39、C56（试画）、C40（已满足新提示）、C119（协调者接受）。中断留下的 C73/r01 没有记录，不提交。
  - 漫画整套复核（2026-11-18，只读子 agent；子 agent 写不了 report.md，由协调者据它的最后报告写成摘要，逐条结论在同目录的 `verdicts.tsv`）：177 通过、5 标记、2 不通过。协调者看过标记图，7 张全部重画：
    - C21：拉出两个抽屉，像 +2（C22 的效果），改为“只拉出一个”；
    - C18：旧提示图，仍是米色骰子加红蓝点，而且碰到画布两边；
    - C125、U01：打磨的面涂成黄金色，像镀金面。通用提示改为“打磨的面保持骰子本色加白色高光，不画成黄色或金色”；
    - C53：一颗骰子是蓝点。提示写明除参考图里那颗红色一点以外都是深色点；
    - C27：袖口内衬藏青，像蓝色骰面，改为深色墨洞；
    - C66：残影周围有灰色雾气铺到画布四边，改为清晰的半透明轮廓、不要雾。
  - 这 6 条提示是通用的，五套的这 6 个 job.json 都重写（30 个）。黑金、彩绘玻璃的这几张已按旧提示画完，在各自复核时按新提示判断。漫画 7 张已开始重画。
  - 黑金整套复核（2026-11-18，只读子 agent，报告 `artifacts/cache/v11/w22/deco-review/report.txt`，因为写不了 .md）：172 通过、7 标记、5 不通过。协调者看过全部标记图，12 张都重画：
    - C18：象牙骰子加深红、深青点，不是通体红、通体蓝；
    - C146：骰子是象牙色，丢了“红骰”。通用提示改为“通体红色，不画成象牙色或米色骰子”；
    - C81：五颗顶面是 1、5、2、4、3，正好一条顺子，与卡意矛盾。通用提示加上“不能成顺子”；
    - C27、U01：旧提示图，袖口是青色珐琅、打磨面是金色；
    - U09、C121、U02：被加工的面画成金色或撒金砂，像镀金面；
    - C72：弹簧画成一叠金环，像钱币；
    - C133、C131、C132：主体周围有雾气铺到画布上边。
  - 黑金专用提示 `styleCues.deco`：
    - C18 的蓝骰用接近游戏蓝骰的天蓝，不用风格的深青；
    - 被加工的面保持象牙色，只有工具可以是金色；
    - 弹簧是深色钢丝；
    - 没有雾气，C132 的蒸汽是画出来的一团，止于画面内。
  - C146、C81 的通用提示改动使五套这两个 job.json 重写，瑞士、唐三彩、漫画已通过的不重画。12 张已开始重画。
  - 黑金 12 张重画（r02，全部有效）协调者逐张看过，全部通过：C18 红骰与天蓝骰；C146 通体红骰；C81 顶面 1、5、3、6、2（无对子、无顺子）；C27 黑色袖口；U01、U09、C121、U02 被加工的面保持象牙色，只有工具是金色，砂粒深色；C72 深色钢丝弹簧；C133、C131、C132 没有雾气，蒸汽是清楚的一团。
  - 协调者整套检查时另发现黑金 C39、C56（保留的试画）的蓝点画成深青（C39 中位色 #063341），160 px 下读作普通深色点，另外四套都是清楚的蓝点。加 `styleCues.deco`（天蓝点，同游戏的蓝骰），r02 通过（纸面与毡面上的 160 px 都看过）。
  - **黑金 184 张已提交**（`7da4d76`，1761 个文件）。保留的旧提示图 C21、C53、C66、C125 已按漫画复核后的新提示判断通过。
  - 已提交三套的旧提示图按现行提示复查（协调者，`a4866de`）：瑞士、唐三彩、漫画提交之后，漫画与黑金的复核又加强了几条通用提示，这三套里按旧提示画的图此前没有按新提示看过。结果：
    - 通过：C81 三套都没有对子或顺子（瑞士 1、4、5、6、3，唐三彩 1、5、3、6、4，漫画 1、5、3、6、2）；C146 瑞士、唐三彩；瑞士 C21、C27、C53、C66、C89、C125、U01；唐三彩 C18 r03、C21、C40、C53、C66、C125、U01。唐三彩 C119 的绿墨在唐三彩复核时已接受，维持；
    - 重画后通过（r02）：瑞士 C18（原为米色骰加红蓝点）；漫画 C146（原骰子两面红、一面米色）；唐三彩 C27（袖口原为琥珀釉，琥珀是这套的金色，可能读成金面；加 `styleCues.sancai`，改为深棕色的洞）。
  - 日期更正：协调者 2026-11-18 晚间写的几条记录误写成 2026-11-19（按 UTC 算了）。项目记录用本机时间（UTC−5），`subjects.json` 的 10 条备注（`7da4d76`）与本文件两处已改回 2026-11-18。
  - 2026-11-18 晚间再次达到用量上限，W20Z2 与彩绘玻璃插画复核中断（都还在早期，W20Z2 只改了两个测试文件、没有提交）；23:41 恢复后两者都由原 agent 接着做。
  - 战利品图还没画：默认风格 6 张（W17）与五套各 6 张（W22），等 W15 定下战利品页怎么用图再做。
  - 彩绘玻璃整套复核（2026-11-19，只读子 agent，报告 `artifacts/cache/v11/w22/glass-review/report.txt`）：173 通过、6 标记、5 不通过。复核者每张都看了 384 px 对照，并在毡面、棋盘格、160 与 64 px 下看过；184 张的哈希与记录一致。协调者看过 11 张证据图，都同意，全部加 `styleCues.glass` 重画（`16915f9`，只动玻璃的 job.json）：
    - C18 大理石骰加小红蓝点（卡面大小时看不出颜色）→ 红玻璃与天蓝玻璃的通体骰；C146 骰子是白色 → 通体红玻璃；
    - U01 打磨面是琥珀金，另有一层雾到画布上边；C45 半透明灰底占画布 57%，在毡面上是灰方块；
    - C49 下层骰子顶面画了四点，卡牌数的是五点；
    - C121、U02 被加工的面镀金、砂粒是金色；C72 弹簧是一摞金片，像钱币（与黑金相同的问题）；
    - C27 袖口是紫色玻璃；O05 延长块与架子一样高，卡面大小时看不出多加的一格；C83 中性骰子的侧面是藏青，像蓝骰。
  - 不改：C25、C57、C69、C73 的红骰画成白骰加红点。STYLE_GUIDE §4 与色板（红色用于“红骰点”）规定游戏里的 3D 红骰就是这种画法，骰子够大、红点在卡面大小时读得出，与黑金复核的结论一致。C18、C146 要求通体红是因为骰子太小（C18）或红色整个丢了（C146）。
  - 彩绘玻璃 11 张重画（r02，全部有效）协调者逐张看过：C18、C146、U01（alpha 干净，没有雾）、C49（顶面五点）、C45（没有底色，画布边缘 alpha ≤1）、C121、U02、C72、C27、C83 通过；O05 第五张卡站在另装的块上，但块与架子一样高，与唐三彩、漫画、黑金复核已通过的画法相同，按临界接受。
  - **彩绘玻璃 184 张已提交**（`dbc82e3`，1701 个文件）。保留的旧提示图 C21、C53、C66、C81（顶面 1、5、3、6、4）、C125 已按现行提示通过；C39、C56 是试画（蓝点）；C95 r01 是无效运行，连同记录一起保留，r02 有效。
  - **五套卡牌插画都已提交**（每套 184 张，逐张复核并经协调者确认）。还没做：装进游戏（`Resources/Themes/<风格>/Art/illustration_<id>.png`、各风格的紧凑图标与裁切表 `make_crops.py --theme`、实机商店与卡牌画廊复核），计划在 W20Z2 交还 Unity 后作为单独的工作包；战利品图等 W15。
  - **漫画 184 张已提交**（`d26a113`，1674 个文件，约 383 MB）。C18 第三次（r03）画成通体红、通体蓝两颗，通过。保留的旧提示图：C39、C56（试画，蓝点）。中断留下的 C67/r01、C72/r01 没有记录，不提交。
  - 漫画 7 张重画（r02，全部有效）协调者看过：C21、C125、U01、C53、C27、C66 通过。C18 仍画成米色骰子加红蓝点，和唐三彩一样，所以 C18 的通用提示第三次改写，直接写明“不要画成米色骰子加红点或蓝点”。五套的 C18 job.json 重写；瑞士与唐三彩已通过的 C18 不重画，漫画 C18 再画一次。
  - 2026-11-18 18:43 批量跑完全部五套（额度 31%）：漫画 181 有效、3 旧提示；黑金 176 有效、2 旧、6 最后一次无效；彩绘玻璃 181 有效、2 旧、1 无效。第 6 段再跑一遍全表，只补无效的。漫画、黑金、彩绘玻璃三套整套复核排在 W20Z 与 W16 方案之后（同时最多两个重 agent）。
  - 5 张重画（r02，全部有效）协调者逐张看过：C42 的炮管成了透明玻璃，C124 的铅水是乳白釉，U03 正常，这三张通过。C89 与 C18 仍画成普通米色骰，于是对唐三彩再加 `styleCues.sancai`（C89 的骰子通体琥珀金釉，即钱币的釉色；C18 一颗通体铁红釉、一颗通体钴蓝釉），改为第 5 段先重画这两张。停第 4 段时漫画 C72 被中断。
- W22 进度（2026-11-17 23:42）：瑞士 184/184（新图 169 张，加保留的 15 张）；唐三彩 90/184；额度 27%。瑞士整套由只读子 agent 逐张复核，协调者看过标记项后提交。
- 瑞士整套复核（2026-11-18，只读子 agent，报告 `artifacts/cache/v11/w22/swiss-review/report.md`）：171 通过、11 标记、2 不通过。复核者对每张都看了约 370 px 的默认 | 瑞士对照，风险 id 放大到 600–1100 px；184 张所选原图的 SHA-256 与记录一致；没有文字、水印、白边或不透明底。协调者逐张看了 13 张标记图，都同意重画：
  - 玻璃不像玻璃：C145（画成透明空洞，在浅色卡上像普通米色骰）、U05（整颗不透明的中蓝，像蓝骰）、C42（钴蓝炮管）、C90（钴蓝心，里面的骰子不透明）。五张玻璃卡原来画法各不相同，只有 C128 r03 读得出玻璃；现在这四张的功能提示都改为与 C128 相同的写法：淡蓝、透出远边与里面的东西、白色高光，不画成不透明米色，也不画成饱和蓝（蓝色表示蓝骰）；
  - C56（保留的旧提示图）：骰点是黑色，但主体与 CP3-1 要求蓝点；
  - C119：墨水画成钴蓝，染蓝的面像蓝骰面，改为近黑墨水；
  - C124：熔融金属画成金色，容易读成镀金面，改为亮银色的铅水，也不画成平涂红（像红漆）；
  - C40：折尺多了刻度，与 C87 只差骰子数，改为不画刻度；
  - O05：加出的一格只是一道缝，改为第五张卡站在右端另装的、明显错开的延长块上；
  - C91：没有画出被磨粗的面，改为明显的颗粒面，砂块带砂粒；
  - C85、C36、C152：用了瑞士色板里没有的墨绿、绿色。用新的 `styleCues.swiss` 只对瑞士加一句（叶子与草用象牙白加黑描边，鼎用黑或暖灰），其他风格看不到。`make_redraw_jobs.py` 增加了对 `styleCues` 的支持；没有这一项的条目写出的文字与原来完全相同。
  - 为此改了 `subjects.json` 的 9 条功能提示（各附日期与原因），五套风格的这 9 个 job.json 与瑞士的 3 个 job.json 重写（共 48 个）。
  - 批量改为第 3 段：先强制重画这 13 张瑞士图，再接着跑全量（有效的跳过）。停第 2 段时正在生成的唐三彩 C73 被中断，留下没有记录的 r01，之后会重跑。
  - 唐三彩的 C40、C42、C119、C124、C145 已按旧提示画完，改提示后成为“旧提示图”；唐三彩整套复核时重点看这五张。其余三套还没画到这些 id，会直接用新提示。
  - 瑞士整套在 13 张重画、协调者看过之后一次提交。
  - 13 张重画（2026-11-18 00:30–00:47，全部有效）协调者逐张看过，全部通过：四张玻璃卡淡蓝透明，C56 蓝点，C119 黑墨，C124 银色铅水，C40 无刻度，O05 第五张卡在另装的延长块上，C91 有磨粗的面，C85、C36、C152 用瑞士色板。
  - **瑞士 184 张已提交**（`086335a`，2043 个文件，约 333 MB，227 个版本文件夹）。保留的旧提示图 14 张列在提交说明里：C01、C02、C09、C10、C104、C105、C111、C112、C114、C117、C12、C13、C131、C39。
  - 还没做：把瑞士整套装进游戏（`Resources/Themes/swiss/Art/`，现在只有 7 张试画），以及在实机商店、详情、迷你卡上的复核。

  这样两套新件从一开始就按新接口和实机结果做，避免返工。
- 运行规则（W11c 教训）：Unity PlayMode 全量运行期间不跑 artgen 批量与其他吃 CPU 的任务；成批生成的脚本在检测到 PlayMode 测试进程时暂停。
- git 自动维护（2026-11-18 发现）：仓库已达到自动整理的门槛，普通 `git commit` 会接着运行 `git maintenance run --auto`，重新打包约 2 GB，占约 3 个核心好几分钟。协调者的一次提交触发了它，与 W20X 的 PlayMode 全量重叠约 1 分钟，随即停掉。停掉后留下约 2 GB 的临时包 `.git/objects/pack/.tmp-66284-pack-*`。在此之前，所有提交都加 `-c maintenance.auto=false -c gc.auto=0`。Unity 空闲时由协调者跑一次 `git gc`，并确认临时包已被清掉。
  - 2026-11-18 协调者在 Unity 空闲时跑了 `git gc --prune=never`（206 秒，不删除任何对象）。结果：零散对象 0，4 个包共 7.1 GB，2 GB 临时包已合并清掉，E 盘多出约 7 GB。
  - 还剩一个 672 MB 的半截临时文件 `.git/objects/pack/tmp_pack_nbT18p`，是被停掉的打包留下的，不属于任何包；两周后 git 会自动清理，或经用户同意后删除。
  - 提交时继续加这两个参数，避免在 Unity 测试期间触发自动整理。
- 文件锁：
  - W20Xb 子 agent：已释放（2026-11-18 交付）。没有运行中的 Unity 进程；`DiceChineseFallback.asset` 已还原；证据在 `evidence/v11/unity/`（未纳入版本库）与 `artifacts/cache/v11/w20xb/`。
  - W20 黑金收尾子 agent（新派，接替中断的那个）：工作树 `wt-v11-deco`（分支 `codex/v1.1-deco`，起点 `cd2fedb`）里的 `tools/art_v11/deco/`、`Resources/Themes/deco/`、`ArtSource/Art11/deco/`（`illustrations/` 除外）、`tests/test_art_v11_deco.py`。
  - W20 彩绘玻璃子 agent：工作树 `wt-v11-glass`（分支 `codex/v1.1-glass`）里对应的 glass 路径。
  - 瑞士插画复核子 agent：已交付（2026-11-18）。
  - W20Y 子 agent：已释放（2026-11-18 交付）。没有运行中的 Unity 进程；`DiceChineseFallback.asset` 已还原；证据在 `evidence/v11/unity/`（未纳入版本库）与 `artifacts/cache/v11/w20y/`。
  - 黑金、彩绘玻璃的各个子 agent：都已交付并释放；两条分支已合并，工作树 `wt-v11-deco`、`wt-v11-glass` 不再写入。
  - W20Z 子 agent：已释放（2026-11-18 交付）。没有运行中的 Unity 进程；`DiceChineseFallback.asset` 已还原；补拍用的临时测试文件已删除；证据在 `evidence/v11/unity/`（未纳入版本库）与 `artifacts/cache/v11/w20z/`。
  - W20Z2 子 agent：已释放（2026-11-19 交付）。没有运行中的 Unity 进程；`DiceChineseFallback.asset` 已还原；停掉的那次全量留下的场景备份已移到 `artifacts/cache/v11/w20z2/scene-backup-of-the-stopped-run/`（项目里没有 `_Recovery`）；证据在 `evidence/v11/unity/`（未纳入版本库）与 `artifacts/cache/v11/w20z2/`。
  - 黑金插画复核子 agent：已交付（2026-11-18）。
  - 彩绘玻璃插画复核子 agent：已交付（2026-11-19）。
  - W15 方案子 agent：已交付（2026-11-19，`5fbb9e2`）。
  - W21 方案子 agent：已交付（2026-11-19，`ce86c624`）。中途第三次达到用量上限时暂停过，W22i 交还后由原 agent 接着做完。
  - W22i 插画安装子 agent：已释放（2026-11-19 交付，VERIFYING）。没有运行中的 Unity 进程；`DiceChineseFallback.asset` 已还原；证据在 `evidence/v11/unity/`（未纳入版本库）与 `artifacts/cache/v11/w22i/`。
  - W20Y2 子 agent：已释放（2026-11-18 交付）。没有运行中的 Unity 进程；`DiceChineseFallback.asset` 已还原；证据在 `evidence/v11/unity/`（未纳入版本库）与 `artifacts/cache/v11/w20y2/`。
  - 主 agent：`ArtSource/Art11/` 的生成（经 artgen 串行进行），以及 `docs/STATE.md`、`THEME_SPEC.md`（W20X 可改状态行与 §5，须列出）、`DEV_PLAN.md`、`CARD_TEMPLATE.md`、`SHOP_LAYOUT.md`。

## 玩家文字与美术体验审查（提案，2026-11-16）

用户 2026-11-16 要求：之后的工作先设计改动方案，不立即实施；① 审查所有显示的文字，把不适合人类阅读的内容改成玩家能理解的写法；② 审查现有美术方案对玩家观看和体验的不足，提出修改方案和内容，做到生动、美观、一致。
本轮**只新增提案文档**，没有改动游戏源码、配置、资源或测试，也没有启动 Unity 或 Blender。

- 产物：
  - [玩家文字审查与改写方案](proposals/2026-11-16-text-readability.md)：用语规范 0.2、数字格式、最该先改的 14 处、已确认的文字错误、待决项、验收建议。附录：
    - [内容文字逐条改写](proposals/2026-11-16-text/CONTENT_REWRITES.md)：配置 499 个字段，每条有短文、细则和规则出处；
    - [界面文字逐条审查](proposals/2026-11-16-text/UI_REWRITES.md)：1,510 条带文件行号，另有格式与截断清单。
  - [美术体验审查与修改方案](proposals/2026-11-16-art-experience.md)：15 个问题，方案分三层（布局与层级、反馈与起伏、统一造型），新增美术内容清单与验收建议。配图在 `docs/proposals/img/2026-11-16-art/`：7 张 p1.0.0 实机截图标注，3 张与风格无关的灰盒布局图。
- 主要发现：
  - 文字：卡牌说明照搬规格原文（270 行里 194 行有问题）；界面有内部编号（ITEM_、D001、C01、K）、分数形式的倍率、会计用语，同一概念多个名字。
  - 已确认的文字错误：道具拒绝提示写错道具名；设置页对所有玩家显示“调试口令”；练习模式显示调试标签；手册的计分顺序漏两项。
  - 美术：骰子不是画面主角；计分的因果看不见；首领关与高压关没有存在感；卡面写“技能详情”而不写效果；几种造型语言并存。
- 独立复核（只读子任务）：
  - 内容附录：抽查 47 条全部正确，两个结论都通过。
  - 界面附录：15 条中 1 条有误（已改正）；结论为轻微缺陷，可用性通过。
  - 美术方案：27 条中 9 条有误；两个结论都是“有缺陷”，问题出在前提，核心判断成立。错误已全部改正，包括 W1 灰盒图整张换成同一手的真实数据。
  - 修正后没有再请复核者复查。
- 待用户决定：
  - 文字（方案 §6）：
    - “控制器”是否改名、“提交”是否改为“打出”、稀有度名称，这三项决定大量改写，建议先定；
    - 连锁与横幅档名、两步锁定、练习模式；
    - 29 条卡名意见、3 个规则确认点。
  - 美术（方案 §10）：
    - 是否先做对局画面的灰盒黄金样例（推荐）；
    - 方向选择，或保留现在的印刷风格并改掉阶梯切角；
    - 首领徽记按 6 族做；章节色调；操作方式的改动边界；稀有度配色。
- 文件锁：无。

## 实机场景美术构思（2026-11-16，讨论稿）

- 上轮 20 套方向各扩展为四张独立 1672×941 概念图，共 80 张。投掷、关间商店和选关使用 p1.0.0 Windows 回放截图约束布局，卡片样式使用 Unity 插画图册，并固定排头兵、点金手、蓝色浪潮和配重作对照。[画廊](../ArtSource/AIConcepts/2026-11-16-scene-exploration/index.html) · [生成记录](../ArtSource/AIConcepts/2026-11-16-scene-exploration/generation.json)。
- 原图、缩略图与两类参考哈希已核验，独立复核确认四类画面齐全、套内风格一致。部分草图的小字、角标和卡样页装饰控件有生成偏差。方向待人工筛选，本轮未接入工程或开展实机验收，无 Unity 或 Blender 文件锁。

## 美术方向构思（2026-11-15，讨论稿）

- 基于 p1.0.0 的「出头鸟」首领减益和「点金手」控制器，生成 20 套三联概念板。每套共享桌面、卡面和骰子材质三个样题。[画廊](../ArtSource/AIConcepts/2026-11-15-style-exploration/index.html) · [总览](../ArtSource/AIConcepts/2026-11-15-style-exploration/overview.png) · [生成记录](../ArtSource/AIConcepts/2026-11-15-style-exploration/generation.json)。
- 已核验 20 张原图及缩略图，独立复核确认三联完整。个别封印标记在缩略图下容易被看成装饰或降级，点阵与控件为概念示意。方向待人工筛选，实机验证未开展。本轮无 Unity 或 Blender 文件锁。

## p1.0.0 实测分析与全量内容文档（2026-11-16，REVIEW）

用户 2026-11-16 的指令：实测现有的难度体验（卡片强度、难度、平衡性、金币获取速度、减益难度）并对可玩性、好玩性做综合分析；编写一份截至目前已开发全部内容的方案，供用户和以后的接力开发阅读。
本轮**没有改游戏、配置或已发布的包**；只新增文档、证据和模拟器的测量功能。没有真人试玩。

- 产物：
  - [实测与可玩性分析](specs/v10/PLAYTEST_REPORT.md)：难度、节奏、金币、减益、卡牌、高压关、打包版回放观察、可玩性判断、建议（提案）。表格由 `tools/balance_sim/v10_report_tables.py fill … --check` 从证据生成（9 张表）。
  - [已开发内容总览](GAME_OVERVIEW.md)（玩法、系统、工程结构、工具链、版本沿革、现状与接力指引）与 [内容与数值手册](GAME_CONTENT_REFERENCE.md)（全部控制器、减益、道具、服务、关卡，由 `tools/handoff_doc.py` 从 `P0Config.json` 生成，`--check` 可复核）。
  - 模拟器新增 `run --lab`（减益对照实验）与 `run --prepared`（会为首领做准备的机器人），报告生成器新增 9 个表模式；说明在 `tools/balance_sim/README.md`。
  - 证据 `evidence/v10/playtest/`：600 局新种子的基础样本、300 局对照实验、300 局会准备的机器人、种子 5005 整局通关在 rc.1 Windows 包里的回放（437 条命令、387 张截图、日志 0 异常）。
- 主要结论（详见报告第 0 节）：
  - 机器人 900 局通关 **26.9%**（95% 区间 24.1–29.9；发布时的 29.3% 是其中 300 局）。走进每个四关段的局有 14%–20% 死在这一段，最后一段 33%。一关通常一到两手结束；机器人估算的“实力 ÷ 目标”从 2.7 倍涨到 6.1 倍，构筑成长快于目标。
  - 会为首领做准备的机器人在同一批 300 个种子上 **36.3%**（发布时的机器人 29.3%；成对差 +7.0 个百分点，95% 区间 +3.2 到 +10.8）。
  - 对照实验里缴械、凡人、万籁俱寂让同一批构筑的实力掉 79% / 80% / 99%（其他量得出的常规减益 9%–61%，其他终局减益 50%–94%）；缴械调序后降到 33%，万籁俱寂调序后仍是 96%。它们占发布时机器人失败局的 21%–22%，占会准备的机器人失败局的 9%。
  - 金币前期紧（每关约 6.5）；中期起存款停在吃满利息的水平，后期每关约 17、利息占 40%–47%，九成的店离店时有 25 金币以上，但收支基本持平（每店买近 3 件）。之前“后期金币偏多、缺出口”的说法没有证据支持，已在报告里更正。
  - 回放截图发现的文案缺陷：对局界面三处内部编号外露（`ITEM_…`、`C01`、`C53`）、倍率显示成分数、商店左栏的下一关目标没有计入首领减益、槽位满时货架标“已满”但可以替换购买。**没有修**，列在报告第 8 节。
- 实测中发现的工具缺陷（已修，记录在证据 README）：模拟器估算“下一个首领减益的损失”时没有计入被失效的控制器，发布时的机器人因此低估缴械、凡人、万籁俱寂。游戏规则与计分不受影响。发布时的机器人行为保持原样（对照实验的 300 局与 `run_p100_final` 逐局一致）；修正只进入 `--lab` 的测量和 `--prepared` 的机器人。
- 验证：`v10_report_tables.py fill docs/specs/v10/PLAYTEST_REPORT.md --check` 通过；`handoff_doc.py --check` 通过；修改后的模拟器与游戏计分对拍 30 万次 0 差异；用最终版模拟器重跑 90 个种子，与基础样本逐局一致。Unity 测试没有重跑（游戏源码未变）。
- 独立复核（只读子任务，`evidence/v10/playtest/REVIEW_R1.md`）：对初稿，实测报告的事实符合性**有缺陷**、制作质量**有缺陷**（6 条主要、19 条次要，无阻断）；总览的事实符合性**有缺陷**（仅现状一节的 3 条）、制作质量**通过**。主要问题是初稿的三个结论站不住（“后期金币无处可花”“险胜比例高、不滚雪球”“通关构筑依赖五张核心卡”），以及“三个减益造成 22% 失败”没有说明机器人的盲点。全部已按报告第 12 节改正；**修订后没有再请复核者复查**。
- 待用户决定（在 v1.0 一节第 1–3 条之上补充的具体方案，见报告第 10 节）：三个失效类减益怎么处理（先教调序，还是改数值）；目标分数是否要追上构筑成长；利息的地位；是否修文案缺陷并出 rc.2；是否组织真人试玩。
- 文件锁：无。

## v1.0 三关周期、首领减益与 50 张新控制器（p1.0.0，REVIEW，2026-11-15）

用户 2026-11-14 的 V1.0 指令（原文在 [规则规格](specs/v10/RULES_SPEC.md) 第 0 节）：再做 50 张卡（提交顺序、随机生成、骰面长期养成、其他机制与流派补全），做完后检查卡片与流派的强度、定价并做整体体验分析；先写开发方案再开发；图片生成可以调用 GPT；道具、骰面改造、商店服务可按需增加；关卡改为三关一周期（普通、高压、首领），首领关随机一个减益并在通关后给奖励，约 30 个常规减益加约 9 个终局减益，关卡选择页与商店都能看本周期三关；“不要求完成时间，要求完成质量”。
规则版本 **p1.0.0** / schema 6。权威输入：[规则规格](specs/v10/RULES_SPEC.md)；[开发方案](specs/v10/DEV_PLAN.md)；[强度、定价与体验分析](specs/v10/BALANCE_REPORT.md)；验收、测试改写、失败记录、独立复核见 [任务](tasks/P0-V10.md)。界面与美术沿用 v0.73，新增 62 张卡面插画。

- 产物：
  - 规则：24 关分 8 个“普通 → 高压 → 首领”周期；39 个首领减益（三档常规 30 个 + 终局 9 个），整局的减益与战利品种类在开局时确定；首领关后商店里的免费战利品组（六种，可折现 5 金币）与控制器赠礼组；50 张新控制器 C104–C153；道具 I08–I12、骰面改造 U08–U11、服务 O09–O11；骰面永久变更列表、骰面权重、封印骰、失效控制器。高压目标 ×1.5、金币 10。目标分重新校准，终点 2000 万。
  - `P0Config.json` 由 `tools/v10_config.py` 生成；`GoldenScoresV10.json`（446 条）由独立参考实现 `tools/v10_golden.py` 生成，它只读规格、不读 C#。
  - 界面：关卡选择页并排三张关卡牌（目标、减益、战利品）；商店的“查看关卡”与“首领战利品 / 商店赠礼”面板；对局里的减益名称、封印与失效标记、得分明细里的减益与道具系数；结算的赏金与战利品行；手册的周期与首领说明；调试页的减益、蓝色浪潮、灵光一闪。
  - 卡面：62 张（50 控制器 + 5 道具 + 4 改造 + 3 服务），经 `tools/art_gen/artgen.py` 按风格套件生成，三轮（49 张 r01、10 张 r02、3 张 r03），全部 1254×1254。记录见 `ArtSource/Art10/README.md`。
  - 模拟器 `tools/balance_sim` 升级到 p1.0.0（150 张卡、首领减益、战利品、赠礼、新道具 / 改造 / 服务），报告表格生成器 `v10_report_tables.py`。
- 验证：冻结源 `c7d93792189e5bad6a34435e2fa5a231cf7f3641`（分支 `codex/v1.0`，第四次冻结）。测试发现清单 EditMode 1920 项、PlayMode 201 项。EditMode 1920/1920（`nunit-20261115-194618`）；PlayMode 1920×1080 201/201（`nunit-20261115-201145`）；PlayMode 1280×720 201/201（`nunit-20261115-203647`）。
  新黄金样例 446 / 446 逐字段一致（独立参考实现列出的 17 条规格读法全部写回规格），旧 160 条与 v0.9 的 260 条在 p1.0.0 配置下不变；模拟器对拍 30 万次 0 差异；PDB 5 个程序集 / 226 个源文件 0 差异（`pdb-c7d9379.json`）；门禁绑定 2503 个文件（`build-gate.json`）。
  钉住旧数值的测试逐项改写（任务 §5），没有删除测试、没有降低阈值。失败与作废轮次全部保留（任务 §7）：第一次冻结 `89402f0` 的 PlayMode 有 2 项失败；第二次冻结 `d3628ea` 与第三次冻结 `077d47c` 的测试、构建都全部通过，但实施者看打包版的回放截图时先后发现对局中的首领减益说明框被按钮盖住、减益名称一行没有画出来（当时的测试都没有覆盖），各修复并补测后重新冻结；第三次冻结的 PlayMode 另有两轮因为运行期间机器上有鼠标输入而失败（一条要求 20 秒无输入的资源诊断用例），没有改测试，重跑通过。
- 独立复核（只读子任务）：
  - 规则实现：规格符合性**有缺陷**、制作质量**有缺陷**。10 条发现：1 条 BLOCKER（砍价高手 + 回收大王套利）与 1 条 MAJOR（失效的成长卡在会话一侧仍成长）已修并补测；6 条 MINOR 已修，2 条部分处理；规格补了 10 项原先没写明的决定。修复后没有再请复核者复查（任务 §8.1）。
  - 插画：两轮。第一轮 7 张必须重做，全部重做或编辑；第二轮结论 PASS 44、MINOR 18、REWORK 0，两个结论仍是“有缺陷”（MINOR 级偏差与流程缺口）。风格样板仍是“待用户确认”。
- 平衡（机器人 300 局，`evidence/v10/balance/`，详见分析报告）：实测后调整了 15 张新卡与 1 个终局减益；目标定稿后通关率 **29.3%**（p0.9.0 为 26%；不调目标时 33%–38%）；死亡分布每四关一段 20 / 19 / 15 / 14 / 14 / 18 %；普通 / 高压 / 首领关通过率 97.7% / 96.7% / 91.8%，最后一关 79%；高压接受率 57%。
- 构建与包：Windows `build-windows-20261115-203823`，macOS Universal `build-macos-20261115-203918`。
  `DicePrototype-p1.0.0-win-x64.zip` 362,557,580 B / 306 成员 / SHA-256 `69e783f8895243a14f10412b7a47d236f9a283489f670f334311af5b77cb6471`；
  `DicePrototype-p1.0.0-macos-universal.zip` 402,910,309 B / 301 成员 / SHA-256 `413878c3dc8267941e3a61dec87bfc56a2e7a4d6016a49f66e54132f171af6af`。
  Windows 包新目录解压后回放 180 步（种子 5004，三个首领关、三家战利品商店）、173 张截图、Player 日志 0 异常（另有 4 条渲染管线告警：`GaussianDepthOfField`、`BokehDepthOfField`、`PaniniProjection` 着色器被裁剪，对应的后处理不执行；游戏不使用它们，没有进一步调查）；节选截图在 `evidence/v10/screens/tour-5004/`。macOS 包没有在任何 Mac 上启动过。
- 交付（依据用户 2026-11-14“以后开发完成后都直接提交”的长期指示）：源码分支 [codex/v1.0](https://github.com/XDwudi/game2/tree/codex/v1.0)；预发布 [p1.0.0-rc.1](https://github.com/XDwudi/game2/releases/tag/p1.0.0-rc.1)（release 446359171，标签指向 `fe37f88`，构建源 `c7d9379`），两个附件上传后经带凭据完整回读，SHA-256 与本地一致，收据 `evidence/v10/delivery/github-release-p1.0.0-rc.1.json`。main 与更早的发行未动。
- 未做 / 遗留：真人试玩；macOS 实机；Windows 帧时间与独占全屏专项；首领减益、战利品、骰面养成的专属演出与音效；64 px 以下插画图标的锯齿；后期金币偏多；机器人不覆盖的打法（定向养成、单骰、顺子、为首领调序）；复核列出的部分规则仍无仓库内测试。详见任务 §9。
- 待用户决定：
  1. 整体难度（机器人 29%）与目标曲线；高压挑战的回报（×1.5 目标换 +5 金币）是否有吸引力。
  2. 三个离群减益（缴械、凡人、万籁俱寂）与终局减益是否过重。
  3. 昙花一现是否涨到 4 金；错乱乘积（旧卡，通关构筑出现率 50%）是否收紧；后期金币是否需要新出口。
  4. 插画：是否认可这 62 张；复核报告列的美术方向问题（植物用不用绿色、红蓝骰的标准画法、镜子与“成对”母题的归属、C118 与 C92 相近、C142 画出了一个准确的顺子等，`evidence/v10/art/ART_REVIEW_R1.md` 第 8 节与 R2）；风格样板与锚点的确认；64 px 以下图标是否开 mipmap。
  5. 是否追认本批插画的流程偏差（代表件没有先经实机与用户过目就成批生成）。
  6. 是否为首领减益、战利品、骰面变化加演出与音效；无尽模式等已推迟的事项何时做。
  7. v0.9 遗留的事项（偏强的成长加分卡、祭坛二次确认、商店里的百变模仿）。
- 文件锁：无。当前没有本任务启动的 Unity 进程；`DiceChineseFallback.asset` 为冻结字节。

## v0.9 五十张新控制器与新机制（p0.9.0，REVIEW，2026-11-14）

用户 2026-11-14 对 v0.9 方案的答复：“2、熟客换一张。3、无尽模式之后版本开发。4、50张一次性做完，你需要什么图像生成工具可以和我提出，现在电脑里也有gpt可以供你直接调用它的image2模型。5、商店采用完全随机。6、高压关卡先保持纯金币奖励，后续再改动。7、其他按照你推荐的进行V0.9的开发。”同一条指示里还要求先推送并发行 v0.8（已完成，见下一节），并说明“以后开发完成后都直接提交”。
规则版本 **p0.9.0** / schema 5。权威输入：[规则规格](specs/v09/RULES_SPEC.md)；验收、测试改写、失败记录、独立复核见 [任务](tasks/P0-V09.md)。界面与美术沿用 v0.73，新增 51 张卡面插画。

- 产物：
  - 规则：50 张新控制器 C54–C103（成长型、再计一次、留池骰、投掷阶段、牌型专精、骰面协同、经济、牺牲与取舍）；成长值、再计一次、留池骰、牌型倍率加值等机制；普通栏位 5 起步、服务 O08 扩到 7；货架 4；每店 2 项服务；高分演出只按占目标比例触发；后段目标上调到终点 1500 万。C62 由“熟客”换为“熟能生巧”（实施者提出，可再改）。
  - `P0Config.json` 由 `tools/v09_config.py` 生成；`GoldenScoresV09.json`（260 条）由独立参考实现 `tools/v09_golden.py` 生成，它只读规格、不读 C#。
  - 界面：卡面显示成长值与当前倍率；骰池旁的留池汇总；手册第三页；结算的铁饭碗 / 利滚利行；两项服务并排小卡；祭坛目标红框与关卡预览警告；得分明细注明再计与加值来源。
  - 卡面：51 张（50 张控制器 + O08），本机 Codex 的图像生成，沿用 v0.71 的提示段与两张参考图。记录见 `ArtSource/Art09/README.md`。
  - 模拟器 `tools/balance_sim` 升级到 100 张卡，机器人会给成长卡与经济卡估值、会买扩充栏位。
- 验证：冻结源 `7f56dc2cfaa964457274cd31659d0f6e7d7eb509`（分支 `codex/v0.9`）。EditMode 1411/1411（`nunit-20261114-235246`）；PlayMode 1920×1080 196/196（`nunit-20261115-001844`）；PlayMode 1280×720 196/196（`nunit-20261115-004506`）。
  新卡黄金样例 260/260 逐字段一致，旧 160 条不变；模拟器对拍 30 万次 0 差异；PDB 5 程序集 / 221 源 0 差异；门禁 2333 文件。
  钉住旧数值的测试逐项改写（任务 §5），没有删除测试、没有降低阈值。失败与作废轮次全部保留（任务 §7）：其中一整轮全通过的报告（源 `b3fcc2f`）因门禁拒绝重名用例而作废并重跑。
- 独立复核（只读子任务，仅规则实现）：规格符合性**通过**；制作质量**有缺陷**，10 条发现里 7 条已修、1 条部分修复、2 条未改，8 条测试缺口全部补测；修复后未再复查（任务 §8）。卡面没有独立复核。
- 平衡（机器人 300 局，`evidence/v09/balance/`）：通关率 26%（p0.8.0 为 40%）；死亡分布每四关一段 19 / 24 / 10 / 13 / 19 / 15 %；第 13–24 关逐关通过率 89–97%；最后一关实力 ÷ 目标 3.1；通关局平均 9.8 件控制器、6.8 个普通栏位；通关构筑出现率最高的卡 45%。只验证了一个候选目标（校准子任务因用量上限中断）。
- 构建与包：Windows `build-windows-20261115-005128`，macOS Universal `build-macos-20261115-005228`。
  `DicePrototype-p0.9.0-win-x64.zip` 277,711,291 B / 306 成员 / SHA-256 `13b0db21d74aa504dbc3d71f6f1c941f13df06b30ad4c0cb46284903780f0142`；
  `DicePrototype-p0.9.0-macos-universal.zip` 318,070,755 B / 301 成员 / SHA-256 `e5cfc24c3d0f0b3a9807241300778f1e2ed707b99ac89ec640fec2d8692844f6`。
  Windows 包新目录解压后回放 150 步、146 张截图、Player 日志 0 异常；截图在 `evidence/v09/screens/`。
- 交付（依据用户 2026-11-14 的指示：先把源码提交 git 并上传发行附件，以后开发完成后都直接提交；实施者把它理解为也包含上传预发布附件）：源码分支 [codex/v0.9](https://github.com/XDwudi/game2/tree/codex/v0.9)；预发布 [p0.9.0-rc.1](https://github.com/XDwudi/game2/releases/tag/p0.9.0-rc.1)（release 445721792，标签指向 `91dfa6e`，构建源 `7f56dc2`），两个附件经带凭据完整回读 SHA 一致，收据 `evidence/v09/delivery/github-release-p0.9.0-rc.1.json`。main 与更早的发行未动。
- 与美术标准流程（下一节，ART-PIPELINE-2）的关系：该流程在本批插画生成期间建立，并指出本批有运行没有把参考图传给模型。本任务用它的核对规则回放了全部 51 次运行：45 张通过，C59、C67、C71、C78、C80、C90 六张未收到参考图，已重做并复核为 51/51（`evidence/v09/art/run-audit.json`）。
  本批仍然不同于标准流程之处（参考图用的是 v0.71 的那一对而不是风格套件的锚点、没有逐张审查单、没有独立美术复核）列在 `ArtSource/Art09/README.md`，是否按标准流程整批重做由用户决定。下一节里关于 v0.9 批次的描述是当时的只读观察，已被本条取代。
- 未做 / 遗留：真人试玩；macOS 实机；Windows 帧时间与独占全屏专项；卡面的美术复核；新机制的专属演出与音效；机器人不覆盖的成型流派强度；商店里拖动百变模仿的取舍（复核 F3）。详见任务 §9。
- 待用户决定：① 试玩后的数值与卡牌调整（偏强的成长加分卡、用不起来的专精卡）；② 卡面是否保留或按标准流程重做；③ 祭坛是否需要开始挑战时的二次确认；④ 商店里的百变模仿是否收紧；⑤ 无尽模式、高压关奖励等已推迟的事项何时做。
- 文件锁：无。当前没有本任务启动的 Unity 进程；`DiceChineseFallback.asset` 为冻结字节。
## 美术资源标准化流程与 GPT 图像接通（ART-PIPELINE-2，REVIEW，2026-11-14）

用户 2026-11-14 要求：了解项目，做一个美术资源开发的标准化流程，确保风格统一；需要什么图片生成工具可以提出，有 GPT 可供调用。
本任务只涉及流程、工具和概念试验，**未改动游戏工程**：`DicePrototype/` 源码、资源、配置与测试均未触碰；插画运行件只作为锚点被读取。

- 产物：
  - [风格总纲](art/STYLE_GUIDE.md)：现行各层风格的唯一入口，含状态表、色板、插画规范、主体写法、8 张锚点、已知不统一项。
  - [标准化流程](art/AI_ART_PIPELINE.md)：S0–S8、路线表、七条一致性规则、调用方法、A/B/C/D 审查清单、签署权与工具建议，取代 2026-11-08 版。
  - 机器可读风格基准 `ArtSource/StyleKit/style_kit.json`（style-kit-1.1，锚点与样板图未变，复核后修正了提示文字，漂移范围改用 71 张已交付插画）与样板图 `plates/illustration_plate_style-kit-1.png`。
  - 工具 `tools/art_gen/artgen.py` 与 `tests/test_artgen.py`；同步更新了模板 `AI_ART_JOB.md`、技能 SKILL.md 与 imagegen.md、AGENTS.md 第 5 条、README 入口。
- GPT 接通（实测）：Codex CLI 0.167.0-alpha.3.2，ChatGPT 登录，`image_generation` 开启；无 `OPENAI_API_KEY`。
  - 用 `codex exec` 在临时目录、只读沙箱中运行，单张约 80 秒，1254² RGBA 真透明。
  - 本机 Codex 配置中有一个未启动的本地 MCP 服务（127.0.0.1:8000），会打印连接错误，不影响生成。
- 关键发现：只用 `-i` 附参考图时，Codex 代理调用图像工具**没有传参考图**，参考被静默丢弃。
  - artgen 因此在请求中写明参考路径，事后读会话日志中图像工具自己的生成记录，核对模型实际收到的参考图（SHA-256）、逐字提示词和透明请求；不符记 INVALID_RUN。
  - 同一主体的对比见 `ArtSource/AIConcepts/artkit-probe-20261114/`：标准流程那张核对通过，输入 token 从约 14.7 万降到约 5.8 万。
  - 指标上只有深色占比改善（0.28 → 0.38），金色两张都偏高，因为主体都写了“brass”，已写入主体写法规则。“画法更像锚点”只是实施者对一张图的自评，未经证实。
- 额度：本任务两次生成后，Codex 周额度显示 78%（第二次生成前后为 77% → 78%）。v0.9 任务正在同一额度上批量生成卡面，13:13 时仍显示 78%。
- 与 v0.9 的交叉发现（只读核对，未改动 v0.9 的任何文件）：
  - v0.9 任务正用 Codex 生成 51 张卡面（`ArtSource/Art09/Illustrations/`，13:13 时已有 19 张）。
  - 用户对 v0.9 卡面的决定见 RULES_SPEC D7：用本机 Codex 生成，先样张后批量。我在上一轮回复中误称“先用占位卡面”，已更正。
  - 会话日志显示，C59 与 C67 的图像调用没有传参考图，生成记录中 `inputImages` 为空，即模型没收到参考；但它们的 record 写的是“两张参考图已附上”。用 artgen-1.1 的核对规则回放 C55、C60（通过）与 C59、C67（判为无效），结果与此一致。
  - 详见总纲 §8.4。是否通知 v0.9 会话由用户决定。
- 验证：`python -m unittest discover -s tests` 全部通过（artgen 27 例，含假 Codex 模拟的漏传参考、改写提示词、两次调用、超时、非零退出、找不到 Codex、CRLF 哈希、归档被改动等情况）；`artgen verify-kit` 输出 KIT_VERIFIED；真实 r01 用 `recheck` 复核通过。
- 独立只读复核（子 agent）结论：规格符合性“有缺陷”，制作质量“有缺陷”。12 条发现已逐条处理：
  - 工具：提示词核对改为逐字比较，并核对模型实际收到的图片 SHA；图像调用只计真实调用；按文件字节记录哈希；失败路径也写 record；审查单标明 0.03 容差；文档中的 `--codex-arg=` 写法已更正。
  - 文档：更正 D7 来源、两条不实的锚点理由（C48、C42）、无出处的用户归因、骰点规则的出处、宽度口径与动作线颜色；LOOK 原因统一写在批次记录；夸大的 A/B 结论已收回。
  - 同一复核者复查修订：12 条全部判为已修复；规格符合性“通过”，制作质量“有缺陷”（4 条低级问题）。
  - 4 条低级问题已处理，处理后未再请复核者复查：
    - `recheck` 按记录和 kit 判断是否要求透明，并重新核对归档文件的哈希；
    - style-kit-1 原字节已重建并逐字节核对，存入 `ArtSource/StyleKit/history/`；
    - 几何类指标只用 60 张正方形插画计算；
    - 一处夸大的文档措辞已改正。
- 待用户决定：
  1. 确认或调整 8 张锚点（总纲 §7）。锚点是今后所有插画的风格基准。
  2. 是否开通 OpenAI API Key 用于大批量（流程 §9）。
  3. 是否安装 Krita AI Diffusion 做局部修图（可选，本机 RTX 3080 10GB 满足）。
  4. v0.73 阶梯切角界面的风格判定仍未给出（总纲 §8.1）。
- 未做：没有生成任何游戏内容插画；没有接入 Unity；锚点未获用户认可；漂移指标只用于定位，未作为门槛校准。
- 文件锁：无。没有启动 Unity 或 Blender。

## v0.8 平衡性更新（p0.8.0，REVIEW，2026-11-14）与 v0.9 新卡方案（提案，待用户审查）

用户 2026-11-14 答复 v0.8 方案：“除了免槽的概率外，其他改动全部采纳，进行 V0.8 正式更新，免槽概率先不改动，等其他改动更新完毕后，再进行一波测试。”
同时要求：未来卡片约 150 张，希望玩家能拿到更多卡片、后期有更强的组合和倍率；v0.8 完成并测试后准备 v0.9（50 张新卡与对应机制，可参考小丑牌等），先由用户审查，不开发。
规则版本 **p0.8.0** / schema4。权威输入：[RULES_DELTA](specs/v08/RULES_DELTA.md)（相对 p0.6.0 的全部改动）；验收、测试改写、失败记录见 [任务](tasks/P0-V08-BALANCE.md)。界面与美术沿用 v0.73。

- 我对“免槽概率不改”的落实：六种附魔的出现权重全部保持 p0.6.0（50/18/10/4/9/9，非计分类控制器 100/50/25/25）；附魔**加价**按方案执行（免槽 3→5 等）。如果你的意思是加价也不动，改回只需一处配置。
- 产物：`P0Config.json` 由 `tools/v08_config.py` 生成（目标曲线 300 → 150 万、利息每 5 金币 1 上限 5、升级涨价与每店 2 次自选研习、28 张控制器的数值 / 价格 / 稀有度 / 说明、玻璃骰 ×3 与 8%、稀有度权重 6/4/2）。
  代码六处：控制器半价回收、控制欲按每件 0.5 倍、人员流动每店只成长一次、错乱乘积结果表读配置（0.5–5 倍）、利息上限读配置、自选研习次数读配置（含一处界面缺陷：按钮原先把“每店一次”写死）。
  `GoldenScores.json` 由独立的 Python 参考实现 `tools/v08_golden.py` 重新生成（先在 p0.6.0 上 160 条逐字段复现，再生成新值；51 条变化）。新增 `V08BalanceTests`（28 例）与演出夹具 Burst08。
- 验证：冻结源 `17e79b6a4eb49d3964f4508437b3549c9e556814`（分支 `codex/v0.8`）。EditMode 1063/1063（`nunit-20261114-095309`）；PlayMode 1920×1080 192/192（`nunit-20261114-101712`）；PlayMode 1280×720 192/192（`nunit-20261114-104226`）。
  PDB 5 程序集 / 216 源 0 差异；门禁 2203 文件；模拟器与游戏计分 30 万次对拍 0 差异。钉住旧数值的测试按任务 §4 逐项改写，没有删除测试、没有降低阈值。失败报告全部保留（任务 §6）。
- 构建与包：Windows `build-windows-20261114-104448`，macOS Universal `build-macos-20261114-104546`。
  `Releases/p0.8.0/DicePrototype-p0.8.0-win-x64.zip` 198,317,774 B / 306 成员 / SHA-256 `ab0099499793ae32dbfbfba6256b257a9b23ea60d29c34e79481e73fb48e1ef8`；
  `Releases/p0.8.0/DicePrototype-p0.8.0-macos-universal.zip` 238,677,072 B / 301 成员 / SHA-256 `42098298847a8a88ba66cb0830d0da059d24f90241cc78eedf0edfc5a86422e9`。
  Windows 包新目录解压后回放 70 步、72 张截图、Player 日志 0 异常；截图在 `evidence/v08/screens/`。
- 交付（用户 2026-11-14 指示“先将 V0.8 源码提交 git，并把 zip 包上传发行附件。以后开发完成后都直接提交”）：源码分支 [codex/v0.8](https://github.com/XDwudi/game2/tree/codex/v0.8)；预发布 [p0.8.0-rc.1](https://github.com/XDwudi/game2/releases/tag/p0.8.0-rc.1)（release 445477124，标签指向 `98ad4ae`，构建源 `17e79b6`），两个附件经带凭据完整回读 SHA 一致，收据 `evidence/v08/delivery/github-release-p0.8.0-rc.1.json`。main 与更早的发行未动。
- 实施后的平衡测试（同一机器人、同 300 个种子，`evidence/v08/balance/`）：通关率 40%（p0.6.0 为 35%）；死亡分布每四关一段 25 / 24 / 19 / 15 / 7 / 9 %；第 9 关起钱包稳定在 21–30；
  通关构筑出现率最高的卡 44%（p0.6.0 为 66%）。**“越往后越难”没有达成**：第 13–24 关逐关通过率 94–99%，原因是免槽保留在 18%，通关局平均持有 8.7 件控制器，而目标曲线是按 6.4 件校准的。
  备选（未应用）：免槽不动、第 12–24 关目标上调到终点 400 万，模拟通关率 24%，死亡分布 20 / 19 / 17 / 18 / 14 / 12 %，通关局 9.0 件控制器。数值与结果见任务 §5。
- v0.9：[新卡与机制方案](specs/v09/CARD_PLAN.md)（提案）。50 张新控制器 C54–C103、8 个机制家族、栏位 4 → 5 与“扩充栏位”服务、货架 3 → 4、后段目标与无尽模式的配套建议、待决定项 D1–D8。**没有开发任何 v0.9 内容**，方案里的强度数字是估算，没有经过模拟。
- 未做 / 遗留：真人试玩；macOS 实机启动；Windows 帧时间与独占全屏专项（v0.7 起未通过，未重测）；独立复核；`PlayerVerification` 的回放录制于 p0.6.0，未重录；
  高分演出三档门槛未随倍率压缩调整（G147 从最高档降为第二档）；机器人不经营养成型控制器，这部分数值没有证据。详见任务 §7。
- 用户 2026-11-14 的答复：推送并发行 v0.8（已完成）；v0.9 方案里“熟客”换一张，无尽模式放到之后的版本，50 张一次做完，商店完全随机，高压关保持纯金币奖励，其余按建议开发。v0.9 的实施见其任务记录。
- 文件锁：无。当前没有本任务启动的 Unity 进程；`DiceChineseFallback.asset` 已恢复为冻结字节。
- 后续：v0.9 已按用户 2026-11-14 的答复实施，见最上面的 v0.9 条目。

## v0.8 平衡性更新方案（已采纳，免槽出现率除外；原提案记录，2026-11-12）

用户 2026-11-12 要求分析现行版本的卡牌强度、难度曲线与金币曲线，对照业界案例提出 v0.8 平衡性方案；以数值调整为主，先出分析与策划，确认后再开发。
本条只有分析与提案，**没有改动游戏工程**：`DicePrototype/` 下的源码、`P0Config.json`、`GoldenScores.json`、测试与美术均未触碰。

- 产物：[v0.8 平衡性方案](specs/v08/BALANCE_PLAN.md)（状态 DRAFT / 待确认）；离线模拟器 `tools/balance_sim/`（说明见其 README）；
  模拟证据 `evidence/v08-balance/`；候选数值 `tools/balance_sim/candidates/v08_candidate.json`（模拟输入，不被游戏加载）。
- 方法：模拟器直接编译 `Core/Rules` 与 `Core/Session`，机器人用合法命令通过真实 `GameSession` 打完整局。
  快速计分模型与 `ScoreCalculator.Evaluate` 对拍 30 万次随机提交零差异。没有操作游戏画面，没有真人试玩，没有运行 Unity。
- 现行（p0.6.0）结论，机器人 300 局、通关 35%：66% 的死亡在第 5–12 关，第 18 关以后逐关通过率 97–100%；
  前 6 关利息不超过 1 金币，后期花不花钱都能过关；玻璃大炮 ×10、大数开路实测 ×5.6、错乱乘积期望 ×4 等少数倍率卡决定胜负；首当其冲、小数出奇单独使用为负收益。
- 方案要点：目标分改为接近匀速增长（终点 150 万）；利息改每 5 金币 1、上限 5；升级涨价并每店可自选研习 2 次；倍率卡压缩并按强度定价；
  免槽附魔降频；玻璃骰改为有回报的冒险。候选数值同一机器人 300 局通关 24%，死亡在六个四关区间里为 13–21%，第 9 关起钱包稳定在 20–27。
- 未达成与局限（方案第 5、7 节）：模拟通关率比现行低 11 个百分点（控制欲、错乱乘积的新系数与半价回收需要改代码，模拟未计入）；
  百变模仿在通关构筑中占 52%；机器人不经营养成型控制器，也不使用部分道具与服务；绝对难度需要真人试玩校准。
- 待用户决定：方案第 6 节 D1–D6（整体难度系数、倍率压缩力度、是否接受六处小的代码改动、免槽频率、利息规则、前两关目标）。
- 文件锁：无。本任务只新增 `docs/specs/v08/`、`tools/balance_sim/`、`evidence/v08-balance/` 并修改本文件与 README 的一行入口；未提交、未推送。
  工作区里已有的 v0.73 未跟踪内容（`DicePrototype/Assets/Art/Art073/` 等）未触碰。
- 后续：用户 2026-11-14 采纳（免槽出现率除外），实施见上一节。本节其余内容是提案时的记录。

## v0.73 商店、骰子样式、高分动画与查看骰子 rc.1（REVIEW，2026-11-12）

用户 2026-11-12 给出四张参考图并要求：商店页面、骰子样式、高分动画按图制作，先写版本策划方案与美术资源方案再开发；关卡阶段加入“查看骰子”，其他展示骰面的地方不要平铺、直接展示可拖动的骰子；完成后上传源码与发行附件，macOS 由用户自己在笔记本上测试。
依据见 [版本策划方案](specs/v073/VERSION_PLAN.md)、[美术资源方案](specs/v073/ART_PLAN.md)，验收、逐条测试改写、失败记录与环境处理见 [任务](tasks/P0-V073.md)。玩法仍为 p0.6.0 / schema4，Core、Config、Golden 未改。

- 需要用户知道的决定：参考图带阶梯切角（像素感造型），而用户 2026-11-11 否决过像素风（理由是“糊”）。本版按“形状可以有台阶，画面必须按原生分辨率锐利绘制，文字仍用高清字体”实施（方案 D73-1），最终由用户看实机判定。高分动画的三档阈值是实施者提出的表现规则（方案 §6），可调。
- 产物：`tools/art_v073/build_art.py` 生成 41 个 PNG（28 个九宫格表面件、10 个图标与挂签、3 个高分特效；可逐字节复现），`V073Setup` 按名称重绑；背景、字标、卡背、71 张插画与音频沿用。
  单页商店（控制器卡牌 / 骰子柜台 / 消耗品 / 研究强化 / 骰面改造 / 商店服务 / 当前持有 / 下一关）；界面内立体骰子图层（第二台相机 → 透明贴图 → 全屏图像）；
  逐面材质（光滑釉面、粗糙颗粒、受光金边）与通透蓝玻璃；锁定骰的铜锁与托盘前沿；附魔色卡框；高分牌三档；骰库的“面 1–6”转面、点面选中与“骰子样式说明”；关卡界面“查看骰子”按钮。
  旧的标签页商店、骰面展开图、商店骰面格与开孔预览代码已删除。
- 验证：冻结源 `57b5c0aef35be62f655b3c3cab2615c0e3f2b508`。EditMode 1035/1035（`nunit-20261112-230451`）；PlayMode 1920×1080 192/192（`nunit-20261112-233109`）；PlayMode 1280×720 192/192（`nunit-20261112-235625`）。
  PDB 5 程序集 / 215 源 0 差异；门禁 2189 文件。新增 7 项 PlayMode 测试与 17 例 EditMode；按新版式改写了约 30 处既有断言（任务 §3），没有删除测试、没有降低阈值；另把画质偏好纳入每个测试的捕获与复位。
  失败报告全部保留：首轮 178/192；191/192（反射入口）；两次冻结后的整轮 186/192、185/192（机器阶段性降速触发一项对实时敏感的旧测试，其后因“低画质”偏好残留连锁失败）；两次 191/192（我新写的测试受指针悬停影响）。
- 构建与包：Windows `build-windows-20261112-235800`，macOS Universal `build-macos-20261112-235903`。
  `DicePrototype-p0.7.3-win-x64.zip` 198,319,645 B / 306 成员 / SHA-256 `14fc7f09d5ace661ad37fc5f893f557a1c0a2235a355de6044ff1ff538173a3c`；
  `DicePrototype-p0.7.3-macos-universal.zip` 238,675,095 B / 301 成员 / SHA-256 `1f5e25da4c3f0705315f199655c3104d917e1cfbb0d3a5da5acf9798c1539254`。
  Windows 包新目录解压后自动巡检 60 步、64 张截图、Player 日志 0 异常；G147 场景触发爆分档。截图在 `evidence/v073/screens/rc1/`。
- 交付：源码分支 [codex/v0.73](https://github.com/XDwudi/game2/tree/codex/v0.73)；预发布 [p0.7.3-rc.1](https://github.com/XDwudi/game2/releases/tag/p0.7.3-rc.1)（release 443655816，标签指向 `0cb3546`，构建源 `57b5c0a`），Windows 与 macOS 两个附件经带凭据完整回读 SHA 一致、匿名 HEAD 可达且长度一致，收据 `evidence/v073/delivery/github-release-p0.7.3-rc.1.json`。v0.72 的两个发行、main 与更早的发行未动。
- 未做 / 遗留：macOS 实机启动与运行（用户自测；包在 Windows 上构建与压缩，无签名、无公证）；Windows 帧时间与独占全屏专项（v0.7 起未通过，本版未重测）；独立复核；风格与体验待用户判定。
  已知不足列在任务 §6：骰池临时骰无纸签、托盘不印编号、插画未重画、无专属音效、玻璃通透感与光滑高光仍可改进、Development Build 角标、AudioMixer 总线。Blender 与图像生成工具本版未使用。
- 环境记录：本机长时间连续跑 PlayMode 会阶段性降速，对实时敏感的旧测试 `PLAY_ART07_FX_FastSourceMarks…` 余量只有约 1.6 倍；两轮全量之间留出几分钟空闲后三轮均通过。
  清理过编辑器试玩偏好里的历史测试残留（已备份，未入库；玩家偏好未动）；结束过一次自己启动的编辑器并丢弃其场景备份。当前无本任务启动的 Unity 进程与文件锁，`DiceChineseFallback.asset` 已恢复为冻结字节。
- 下一步：用户试玩 rc.1（Windows 与自己的 Mac），评定阶梯切角风格、商店版式、骰子材质、高分动画档位与“查看骰子”的手感；按反馈处理任务 §6 的遗留项。
## v0.72 高清简约美术试玩版 rc.2（已发行测试候选 / REVIEW，2026-11-11）

用户 2026-11-11 要求优化整体美术、骰子、卡片、动画与 UI，先出方案与原型再开发，完成后推送源码并发行试玩包。
最初按“像素、简约”实施，用户看过像素原型后否决（“完全是糊了”），同日改为高清、锐利、简约方向；像素素材与渲染代码已全部删除。
rc.1 发行后用户再次反馈：分数栏仍然粗劣、边缘过渡不自然，要求先做风格评定并反思动画与界面细节，同时补 720p 与 macOS 包。rc.2 即针对这一反馈。
规格见 [v0.72 方案](specs/v072/ART_SPEC.md)（rc.2 自评与修订在 5A 节），验收、失败记录与断言变更见 [任务](tasks/P0-V072-ART.md)。玩法仍为 p0.6.0 / schema4，Core、Config、Golden 未改。

- 产物：`tools/art_v072/build_art.py` 以矢量形状生成 22 个九宫格表面件、字标、卡背、圆点、桌面与毛毡（共 27 个 PNG，可逐字节复现），
  由 `V072Setup` 按名称重绑到 Bootstrap / ArtStyleLab 与 26 个预制体副本。71 张插画、33 个符号、8 张特效、骰子模型与材质沿用 v0.71。
- rc.2 修订：桌沿收窄到 17 单位且沿下软阴影；计分板与分数栏改为有厚度的深色板；读数凹槽、色键、加粗读数、本关进度条；
  分数读数窗与因子色片；提交槽 / 托盘 / 待锁 / 关卡刻度改圆角环；次要按钮改圆角描边；底部提示改为底沿标签；
  新动画 M5–M7（读数弹跳、进度条缓动、待锁环呼吸），均受“减少动态”控制。
- 验证：冻结源 `cf9f790017c45790ab0563bca27426a3ffff8458`。完整 EditMode 1018/1018（`nunit-20261112-023145`）；
  PlayMode 1920×1080 185/185（`nunit-20261112-025451`）；PlayMode 1280×720 185/185（`nunit-20261112-031719`）。
  PDB 5 程序集 / 205 源 0 差异；门禁 1963 文件（绑定 EditMode 与 1080p PlayMode）。rc.2 未改任何测试文件。
  过程中的失败报告全部保留：1080p 183/185（粗体造成的溢出与材质抖动）、720p 180/185（两处 52 单位热区在 720p 下不足 40 像素，v0.71 遗留）、
  1080p 184/185（我多改了选中标记横坐标）。处理方式均为改实现，未改阈值；其中热区加高到 60 单位是对“热区不变”的一处有意例外。
- 构建与包：Windows `build-windows-20261112-031908`（GUID `f385dd26486a4a4ea34f4f8fb4962c26`），macOS Universal `build-macos-20261112-032018`。
  `DicePrototype-p0.7.2-win-x64.zip` 198,186,265 B / 306 成员 / SHA-256 `34c34499e081e32ce37b8fff860d96aaf0ce647cb67797b6e885e3b76ba5f2db`；
  `DicePrototype-p0.7.2-macos-universal.zip` 238,545,236 B / 301 成员 / SHA-256 `af371e9a3b4ee63a35134ac94d5976f799ef5df0581a7d6f2ee0308a69487ce4`，6 个原生组件均为 x86_64 + arm64。
  Windows 包新目录解压后自动巡览 60 步完成，Player 日志 0 异常；减少动态两帧最大像素差 2。截图在 `evidence/v072/screens/rc2/`。
- 交付：源码分支 [codex/v0.72](https://github.com/XDwudi/game2/tree/codex/v0.72)；预发布 [p0.7.2-rc.2](https://github.com/XDwudi/game2/releases/tag/p0.7.2-rc.2)（release 442460984，标签指向 `6337dbe`），Windows 与 macOS 两个附件经带凭据完整回读 SHA 一致，收据 `evidence/v072/delivery/github-release-p0.7.2-rc.2.json`。rc.1（release 442002548，标签 `c16e3d2`）、main 与旧发行未动；rc.1 的收据、门禁与包证明以 rc1 命名保留。
- 未做 / 遗留：macOS 实机启动与运行（包在 Windows 上构建与压缩，无开发者签名、无公证）；Windows 帧时间与独占全屏专项（v0.7 起未通过，本版未重测）；
  独立复核；风格与体验待用户判定；AudioMixer 总线；构建仍带 Development Build 角标。规格 5A 末尾列出了自评后仍未处理的界面与动画不足。
  本版没有调用 Blender（骰子模型未改），也没有图像生成工具可用。
- 环境记录：无界面批处理下 PlayMode 的 `WaitForEndOfFrame` 不触发，完整 PlayMode 必须用带窗口的编辑器；本机会话为管理员，编辑器启动提示由界面自动化点 Ignore Warning 通过，未改系统设置。
  每次带窗口运行后编辑器会改写 `DiceChineseFallback.asset` 字体缓存，已用 git 恢复为冻结字节。当前无本任务启动的 Unity 进程与文件锁。
- 下一步：用户试玩 rc.2 评定风格与手感；有 Mac 时按随包说明试启动并反馈；视反馈处理规格 5A 的遗留项与历史性能 / 独占全屏问题。
## v0.71 rc.2 最新界面试玩包（已发行测试候选 / REVIEW，2026-11-10）

用户要求按现有约定打包并提供可试玩版本，延续GitHub附件发行授权。以已上传 `b005e0088b227b26e2f8fc44f1c59f68df0c0a35` 为实际构建源，包含最新Image2主菜单与木沿毛毡桌面；已独立发行 `p0.7.1-rc.2`，保留rc.1、main与历史失败。任务见 [RC2打包](tasks/P0-V071-RC2-PACKAGE.md)。

完整EditMode1018/1018、PlayMode185/185通过，源码/首尾程序集/PDB独立匹配；实际Windows与Mac严格构建成功，Windows GUID `75e7f6b0f1c34075a6527abbc6829e8b`、Mac GUID `b523ca601806410ca9fbb7ff3d943c8c`。Editor PDB五程序集/198源文件、各Player两程序集/105源文件一致，Mac六原生组件均双架构。发布工具61项回归与独立复核通过。

新Windows Player正常145/调试175条回放、19 UI/50动画检查通过；自动原生显示检查及独立进程恢复通过，物理焦点/显示器变更未验。180.0108082秒/P95 16.847ms超过16.7ms，仍为性能FAILED诊断候选；GPU有效覆盖97.2184%。实际原件在 `evidence/v071/player-b005e00-rc2/`；runner普通存档守卫仅保存前后相等布尔，未归档前置哈希明细，不能重建其历史字节。构建305文件运行前后逐SHA一致。

三个新ZIP已于 2026-11-10T11:22:20Z 发布至 [GitHub p0.7.1-rc.2](https://github.com/XDwudi/game2/releases/tag/p0.7.1-rc.2)；Windows200441327B、Mac240794669B、Kit241475500B，实际完整远端下载SHA/CRC与311/306/17成员均匹配。发行ID440245825，新标签绑定已上传游戏源b005e00；main与rc.1保持。下载版新目录01真实执行18资源阶段到after-idle，但20秒闲置inputRows=1致diagnostic_incomplete；02在SettingsTab0等待Stable条件时触发原180秒内部截止，具体失焦/输入/动效分支未知，未改阈值或重标通过。两轮普通存档/游戏偏好/构建守卫均真，01的Unity Screenmanager变化单列。未生成新PNG，CUA仅列出游戏窗口、应用访问审批超时，未成功截图或输入。可证明下载文件完整及实际启动，辅助诊断未通过，不能声称整版验收。证据见 `evidence/v071-rc2/delivery/`。测试退出时自动序列化的字体缓存已保留差异并恢复精确已测原件，构建期预加载设置已自动恢复，Assets/Packages/ProjectSettings当前干净；无Unity编辑器写锁。最终人工体验、Mac实机及AudioMixer回退限制保留。

## v0.71 Image2 主界面与桌面背景（REVIEW，2026-11-10）

用户本轮明确要求 Image2 主界面图→实际主界面、桌上游玩的游戏背景、完成后上传 v0.71 源码；此授权覆盖源码上传，取代此前仅成品附件阶段的限制。源码已普通推送到 `codex/v0.71`，游戏变更提交为 `bd57633b24eedbf41f3c4df63504d38d9c8eafb8`，Git远端及GitHub API已精确回读；收据见 `evidence/v071-menu-table/source-upload.json`。main仍7de9857，旧 `p0.7.1-rc.1` 标签仍b11694f/三附件仍为历史原件。本段及最终暂存复核是其后的纯交付文档提交，不改变已测Assets。

- 实际调用内置 image_gen.imagegen 两次，保留1672×941主界面概念和无UI桌面原图、完整提示词、参考图SHA与工具来源于 `ArtSource/Art071/MenuTable/`。主菜单实现标题纸、四张卡牌、三颗真实陶瓷骰和右侧纸菜单；真实存档/版本与五入口保留。世界Plane接入木沿、金缝线、深青毛毡背景，按比例Contain，保留真实骰子和接触阴影；HUD两处文字加入被动深青底色。PNG不是分层PSD。
- Unity6000.6.7f1 / CLI beta.15 / D3D11：最终受影响矩阵1080p 8/8、720p 3/3、1920×1200 3/3；之后只将MenuRules上移20像素，三个画幅各补1/1视图回归。两阶段分别绑定，不声称最后一行修改后重跑全部14次。覆盖100/150%字形、真实pointer入口/取消/继续与存档守卫、五骰/最大锁槽/详情开孔、GPU背景方向/比例/Grain/Reduced及接触阴影。Python55项通过。Config/Golden与41aface原字节一致。
- 初轮Subtitle/Version/SavedSeed字号溢出、提示穿骰、桌沿缝线穿HUD文字、流程文字贴卡顶边均保留缺陷证据并修复；独立代码、实际截图与源绑定复核归档 `evidence/v071-menu-table/`。最后菜单图片在其 `spacing/images/`。只有专项技术范围通过；人工风格/体验仍待用户。本轮未新建Player包，未把旧完整1200项/旧Player结果当作新源码验收。
- Unity启动提示由computer use键盘处理，现有宿主仍显示Administrator；未修改系统安全设置。两次测试后均恢复原Free Aspect并移除两个任务临时分辨率，Editor已退出，无Unity/场景/资源写锁。历史性能、独占全屏、AudioMixer与Mac实机限制继续保留；Low档本轮无独立实机切换，按代码影响复核记录。

当前产物、输入与验收对应 [主界面/桌面任务](tasks/P0-V071-MENU-TABLE.md)，查看 [最新源码分支](https://github.com/XDwudi/game2/tree/codex/v0.71)。下面main/v0.7和41aface发行记录保留原时间及范围。

## main 已纳入 v0.7 开发基线（2026-11-09）

用户明确决定：“main 表示‘当前开发基线’，可以合并入 v0.7，同时保留问题。”已在隔离工作树将 main 从 `1fbc3cce` 快进纳入 v0.7 的 14 个提交至 `b11694f8`，另提交 README / STATE 的基线说明，最终提交为 `7de9857fe4072852b54f90118e991ff690c3fa98`。无 force 推送成功，远端 HEAD / main 已回读为该提交；[仓库首页](https://github.com/XDwudi/game2)现在显示 v0.7。游戏源仍为 `dca7a26`，整版 REWORK / 待人工、已知问题、失败证据与原验收标准均保留。

独立复核通过本次集成范围：相对 v0.7 只改 README 与 STATE，Assets / Packages / ProjectSettings 与已测源相同，没有重新运行或冒称通过游戏测试。v0.71 未混入 main；当前开发工作树 HEAD 仍为 `41aface`，既有 11 份修改文件在本状态追加前 SHA 全部未变，原 index 也未变。此次仅 Git / 文档工作，没有 Unity / Blender 制作锁。隔离 main 工作树位于 `artifacts/cache/v07-main-integration-20261109`，审核记录位于 `artifacts/cache/v07-main-merge-audit-20261109/review.json`。

下一步仍为已知性能 / 原生显示等问题修复及 Mac / 人工验证；后续 v0.71 源码同步与是否纳入 main 另行处理。以下 v0.71 制作与发行记录保留原版本范围，不代表它已合入 main。

## v0.71 全量美术与GitHub测试发行（REVIEW，2026-11-09 UTC）

用户已授权全部美术按附件修改并通过GitHub发行附件下载测试；[任务](tasks/P0-V071-FULL-ART.md)覆盖旧仅首批4项范围。实际成品源冻结为 `41aface80bba6c1e008bd3d35344210a28003553`；玩法p0.6.0/schema4、Config与Golden保持。全量美术、完整回归、双平台构建和Windows实跑均已完成；**三个成品附件已于05:40:34 UTC发布至 [GitHub p0.7.1-rc.1](https://github.com/XDwudi/game2/releases/tag/p0.7.1-rc.1)**，完整远端下载和Windows下载版新目录启动已验证，用户可下载测试。整版未ACCEPTED。

- 71活跃内容（50控制器、7道具、7服务、7强化）全部接入；127清单=71插画+43公共+12表面+1桌布。C03/C48/I07复用，C29新稿、C45/revision-01、O05/revision-02；失败稿与来源保留。公共SVG/脚本/Blender源保留，PNG不冒称分层手绘源。132实际PNG导入包括5复用纸面；Bootstrap旧Art07 PNG依赖为0。
- 临时钟与轻影、实际新手附魔预算/HUD锚点、免槽跟随、倍率短弧、库存纸卡、强化货架主题、详情纸面以及高档Combo环/短弧已修复。全部71项有Unity图册和5种尺寸/底色实例、跨作者视觉复核；720/1080及150%字号专项已完成。13.0013326秒/140真实帧操作录像逐像素核对，位于cache/v071-full/visual-41aface；不作性能证据。人工风格/体验仍待用户评定。
- 完整Edit `nunit-20261109-042306.xml` **1018/1018**，Play `nunit-20261109-044536.xml` **182/182**，均0失败/跳过；Editor PDB5程序集196源码零差异，gate1782文件。完整Play现场173隔离目录（17空）、3121文件、979PNG，逐源前/目标/源后SHA归档cache/v071-full/full-replay-044536。独立复核见evidence/v071-full/review/FULL_REGRESSION_41AFACE_REVIEW.md。
- Windows045307构建GUID **e36a7047e1f44fe9b16387cbf61ab639**，0错3警；Mac045424构建GUID **a8eee2a94a304703b6fb1e54b3877b87**，0错79警。各Player105源码/2程序集PDB零差异，Mac6个实际Mach-O均arm64+x86_64。Editor退出自动保存动态字体新增“图”字/图集缓存曾使首两次Windows门禁失败；差异保留，已恢复与41aface/完整测试相同字节SHA ad4bd727…，第三次构建成功，未改gate。最终双构建后门禁重验通过。
- Windows真实运行evidence/v071/player-41aface-0455：普通145步、Debug24关/175步、18项UI、50项动画、0Unity错误；独立双进程显示恢复通过。strict及native-only仍在独占全屏确认失败；deferred窗口完成180.0162698秒/10102帧间隔，P95 **16.8078ms >16.7ms**、GPU有效覆盖**91.91% <95%**，性能明确FAILED。普通存档12文件与构建305文件前后未变；前后存档SHA另持久保存。构建/运行独立复核见BUILD_PLAYER_41AFACE_REVIEW.md，不能合成strict通过。
- 当前三包在Releases/p0.7.1/full-art-candidate；Windows197187916B/SHA cba88bd8…，Mac237545640B/83c4fc9e…，MacVerificationKit237649059B/cb182df2…。所有成员CRC/SHA、实际构建与Mac架构已独立复核。Kit仅修正CSV位置说明后重封，旧Kit与manifest在superseded-kit-csv-doc保留；两游戏ZIP未改。最终manifestSHA **e880f6bbd42b5caf120a3f183683834f7eca6c17f6ce86c062e83c483d383d26**。
- 两次源码push在执行前被自动审批拒绝：附件授权不含源码、read_thread历史记录未被接受为本轮可信授权；没有绕路推送。采用仅三个成品附件方案，实际包源仍41aface，发行标签借用既有远端 **b11694f8a2f7d767d2113e9b467713807efa403a**。GitHub自动Source code不是本版源码；Mac工具包包含验证脚本与Windows对照数据。发布器55项测试和独立审查已完成。
- GitHub发行 **438762609 / p0.7.1-rc.1** 已公开，draft=false/prerelease=true。三个asset ID为Win726309465、Mac726340871、Kit726344440，大小/SHA与封包精确相同。三个包从GitHub完整下载分别311/306/16成员，SHA/CRC通过；最终匿名GET及三个canonical下载HEAD均HTTP200且长度匹配。发布及public-link-check凭据在evidence/v071-full/delivery/github-release/review-candidate，未推送源或Git对象。公开身份、精确正文及同一三附件由project_audit独立匹配，绑定见cache/v071-full/public-delivery-review/final-review.bindings.json。
- 下载版Windows在artifacts/cache/v071-full-remote-41aface-01新目录执行资源诊断，进程exit0/未超时，18阶段、9快照、3931资源行、20.0031986秒1200空闲行。311解压成员/305原构建/14输入SHA一致；LocalLow17文件（12游戏数据+5辅助）与46游戏偏好前后一致。Unity自己的Screenmanager值有变化，原始证据保留。1199行零GC、1行132B；native纹理585825814B、art484783772B，不冒称GPU驻留或性能通过。独立REMOTE_DELIVERY_41AFACE_REVIEW签该技术范围无剩余阻断，原正式性能/native失败不变。
- 发行过程失败记录保留：Kit说明修正后草稿tag_name被GitHub改alias；显式恢复tag/target后下载URL alias变化触发旧全对象比较失败，实际附件内容未变；原/新收据均存。发布器只补显式tag/target，55测试与模拟API正/反例通过独立复核。Mac首次上传网络FileNotFoundError后GET确认无新附件，同包重试成功。历史工具错误没有作为通过证据，见transport-and-draft-history.json。
- Unity互动Editor及双构建进程已退出；此前Administrator启动经桌面操作恢复，未改系统安全设置。GameView原index0已还原；新增720项未显式写磁盘，移除调用后缓存仍有条目，未声称验证删除。本轮自有Player/构建已退出；所有制作文件锁释放，源码冻结，文档与真实证据已更新。并行AI-ART-PIPELINE成果、旧失败/旧包与用户修改保留。

下一步：用户下载评定美术与体验，在Mac执行随包验证；历史性能/原生独占继续REWORK，Mac/Metal/签名公证、AudioMixer、人工美术/听审/体验及移动端未验，不以全量素材完成替代。首批249d980包不用于本次全量交付。

## 历史：v0.71 首批样板249d980（已由上方全量版本取代）

**首批表现层候选进入REVIEW，三个本地诊断测试包已生成；整版未ACCEPTED。** 源提交 `249d980f2ae3615d573df089403f298a6713ae96`（本地，未推送），p0.7.1/art0.7.1，规则p0.6.0/schema4。具体路径、SHA与运行方法见 [DELIVERY_V071](DELIVERY_V071.md)。下面各时间点继续作为历史记录，不能覆盖本节最终结果。

- 完整Edit `nunit-20261109-004145.xml` **1013/1013**、Play `nunit-20261109-010402.xml` **163/163**，均0失败/跳过；gate1432文件，Editor PDB5程序集183源码、两Player各99源码零差异。完整回归与双构建独立复核通过各自技术范围。最终全现场161目录/3027文件/941PNG逐SHA保留。
- Windows构建 `build-windows-20261109-010717.json`，GUID `2af8d019326049369f05314a26d58bcc`，0错3警；Mac `build-macos-20261109-010906.json`，GUID `6b7f1b4093024970b2b044cb2e8e26f8`，0错79警，6个Mach-O原生组件均arm64+x86_64。Mac警告包括3类CS0618、1类UAC0007、75条shader警告，实际Mac图形/启动未验。
- Windows实际运行 `evidence/v071/player-249d980-0112/`：strict-full及native-only均在独占全屏确认失败；独立deferred进程完成普通145步、Debug24关/175步、18项UI检查及压力场景，0Unity错误。180.0039074秒/10096帧，P95 **16.9258ms > 16.7ms**，GPU有效覆盖 **91.37% < 95%**，明确FAILED。独立双进程恢复通过，runner记录普通存档及build文件前后未变；不能合成strict通过。
- 三包在 `Releases/p0.7.1/review-candidate/`：Windows **93,949,463B**（SHA `9b72cb68f18ad05cf0fa394b608373e2efadcbe174e4a583686ad818f1c03145`）；Mac **134,324,560B**（`e2644cf5818927ede765b672786c81f655234fc4161f3ca3386a3e8dbcb61783`）；含Mac原包的工具包 **134,427,883B**（`6ff75e485cd3931f34639a36afeefd3b46d0475c90c4322400b58932bf6147b2`）。CRC及逐文件SHA记录在 `evidence/v071/packages/`；全部带真实失败范围声明。未上传、未发布，未声称Mac实跑/签名/公证。
- 最终[Player独立复核](../evidence/v071/review/PLAYER_249D980_REVIEW.md)已全量核对145+175回放命令、复算10097行CSV并保留性能/显示失败；[封包独立复核](../evidence/v071/review/PACKAGE_249D980_REVIEW.md)已核三包CRC、633条目SHA及全新解压一致，无封包返工项。真实普通存档前hash清单未持久化，故该保护结论来自runner实际前后比较记录；不夸大为审查者重建双快照。工具包含Windows报告/回放/检查点，本次deferred分支未内置原始性能CSV，原件在项目证据中。
- 最终样板为 `evidence/v071/visual-249d980/`：120原始帧、13.0041726秒，实际时间戳及像素校验；便于播放的H.264预览为30fps有损派生，不能当游戏性能证据。大字号槽标题在1080/720各6场景通过并独立限域关闭；root另实际复看最终150%Guide/Shop两图，未发现对应遮挡。部分Player达标图捕获桌面缓动中间态，不用于证明稳定落位。
- 已接入4张插画C48/C29/C03/I07、公共表面/组件和陶瓷骰子，余67项保留旧图标。人工风格/体验尚待判断；性能、原生独占继续REWORK，Mac/Mixer/旧公共资源原生补证/最高档特效与UI延迟/人工听审等未验项保持。移动端未验。
- 本轮Unity Editor、Player与构建进程均已退出，Unity Hub自有后台服务保留；所有制作文件锁已释放。源码冻结，文档/证据按实际结果更新；并行AI-ART-PIPELINE成果保留。下一步：查看本地样板决定后续插画扩展；处理已复现性能/原生显示问题；在Mac执行随包验证并回传原始结果。不得把本次候选当正式发布批准。

## AI 美术技能与工具接入（2026-11-08）

本次任务 `AI-ART-PIPELINE` 已由独立审查者 `/root/art_pipeline_review` 接受（ACCEPTED，仅研究、项目级技能、只读检查器及隔离概念调用）；[独立结论](../evidence/ai-art-pipeline/review/REVIEW.md)不改变下列 v0.71 制作/验收状态。BASE `246646b0e4fb87595727b0fbf48559f1947230ba`，完整文件与验证见 [任务](tasks/AI-ART-PIPELINE.md) 和 `evidence/ai-art-pipeline/`。

- 已加入 [.agents/skills/game-art-production](../.agents/skills/game-art-production/SKILL.md)，AGENTS/README/TOOLCHAIN 已有入口；[生产流程](art/AI_ART_PIPELINE.md) 复用 v071 母版、三个对照点和 V71-A～E，不另建风格评分或逐图审批。技能UTF-8结构验证通过，独立agent实际发现并读取；普通重复制作继续按已有授权执行。
- [项目审计](research/AI_ART_PROJECT_AUDIT.md) 实看9张代表图；[工具研究](research/AI_ART_TOOLS_RESEARCH.md) 已核第一方资料。当前首选内置 imagegen + 既有可编辑源/Blender脚本 + Unity共享组件；Krita AI Diffusion/ComfyUI/ControlNet/LoRA/图生3D是条件候选，本轮未安装或宣称接通。
- `tools/art_asset_audit.py` 已实际验证现有四张插画及运行副本，4/4完整性通过；全套确定性 unittest33/33通过（13新增、20原有），独立复核重跑。它只检查文件/哈希/尺寸/alpha/副本，不能代签艺术、实际导入或运行。旧64px像素检查不直接施加到v071高清插画。
- 已实际调用内置 imagegen 一次，I07隔离概念原图、提示词、参考/输出SHA在 `ArtSource/AIConcepts/imagegen-probe-20261108/`；1254² RGBA、1/1完整性通过。官方文档标内置模型为gpt-image-2；工具未暴露实际模型快照。未调用独立API、未新增密钥或账户。低alpha外围残留保留为候选检查项，浅/深底与引擎缩放未验，未替换现有I07或批准新风格。
- 独立review已运行检查器、测试、技能结构校验与C01任务准备演练；正式结论/哈希绑定见 `evidence/ai-art-pipeline/review/`。初次技能校验GBK读取失败已记录，改用 `python -X utf8`后通过，未修改上游校验器。
- 本任务没有Unity/Blender/场景/Prefab写入；生产资产/配置/源码未改，旧源、失败报告、未跟踪发行包保留。本任务文档/工具文件写锁已释放，未解除其他任务历史锁。
- 下一步：后续美术开发直接使用该技能，先由用户判定现有样板风格，再按授权扩展同类插画。67项旧图标、完整回归/双构建/Windows运行、Mac/性能/独占/Mixer/Krita/人工等原有缺口继续保留；它们不因本次能力接入而关闭。

## v0.71 制作与实机验证（2026-11-08）

2026-11-09 01:05UTC：249d980最终完整Edit004145 **1013/1013**、Play010402 **163/163** 均0失败/跳过（Play1290.934秒）。真实SaveAssets后空场景不dirty，五项偏好逐byte恢复，GameView恢复index0，Editor27300正常退出。新gate绑定1432文件，后退出只读验证通过；全现场161目录/3027文件/941PNG逐SHA归档regression-249d980。独立最终回归复核进行中；Windows严格同源批处理PID24952已启动，随后串行Mac和实际Windows。新120帧13.0041726秒录制与兼容MP4在visual-249d980，独立标题缺陷已限域关闭。最终Player/包与Mac运行尚无通过结论。

2026-11-09 00:41UTC验证：标题最终仅上移7/13/19参考px，1080专项003445与720专项003557均1/1通过、各6实际场景，最低间距3.952393px；独立报告HEADER_CLEARANCE_003445_003557_REVIEW已关闭V071-VISUAL-SLOTS-150-01（限域），三轮原失败保留。新源码冻结于本地 `249d980f2ae3615d573df089403f298a6713ae96`，Runtime `a50a81a2-a6bd-4d1e-8bd2-0177d0dcd176`，未推送。完整发现1013 Edit/163 Play，新Edit执行中；PDB5程序集183源码零不匹配，10DLL/PDB已冻结。新1080样板实际录制13.0041726秒/120帧，前后五项偏好逐byte一致，编码/实图复核进行中。状态VERIFYING，root独占Editor27300，生产源冻结，代理只写外部证据。双平台最终构建/Player/三包尚未执行，b4fc旧Windows继续保留为历史。

2026-11-09 00:30UTC恢复：用户回复已点击启动按钮，Editor27300/7800现ready，启动阻塞解除。标题修复已实际编译；1080首轮002731检查出100%标题距盘边仅2.16687px，原失败/截图已归档header-repair-002731。现仅追加4参考px标题上移，100/125/150为4/14/24px，槽/骰/命中不改；Runtime `c3b8205d-7fbc-4df6-bcfe-bbcc3458af22`正在重跑两分辨率专项。状态VERIFYING；尚未生成新完整gate或最终构建，旧通过范围不扩张。

22:05UTC当前状态：**BLOCKED（Unity启动提示等待人工点击），标题修复待实测，未完成最终交付。** b4fc0a8的1013 Edit/162 Play完整自动回归通过，Windows215316构建成功（GUID `3a4c113557db4f6ea92435d555bc748e`，0错3警）；独立实看发现1080/150%/8槽的槽盘上缘穿过SlotsTitle/LockRule，记V071-VISUAL-SLOTS-150-01为REWORK。root已仅把两标题按字号上移0/10/20参考像素，槽/骰/命中位置不变；新测试MaximumLockedHeaders覆盖3字体×10池骰/8锁骰、实际字形到边框≥3px与重叠/状态检查。两处源修改尚未提交/编译/运行，不能将旧1013/162通过套到新修复。静审见cache/v071/header-fix-static-review.md。重开Unity后Administrator Privileges Detected提示阻塞，UI可读Restart as Standard User，但点击报coordinate input geometry is unavailable，截图FrameArrived超时；已向用户请求手动点击普通权限重启，未点击Ignore Warning/未改安全设置。当前没有运行中的测试/构建；Unity启动窗口仍开，root保留Unity唯一写入所有权，其余代理文件锁已释放。原Windows306文件已逐SHA保留到Builds/v071/superseded-b4fc0a8/Windows，原gate保留regression-b4fc0a8；未生成Mac/Player/三ZIP。下一步：用户点击后接回同一工程→720/1080新标题专项各6场景→新冻结/完整发现与回归→双构建/实际Windows→三包及最终记录。

21:52UTC：b4fc0a8完整Play `nunit-20261108-214916.xml` **162/162通过**（1295.091秒，0失败/跳过），完整Edit212429为1013/1013通过；真实SaveAssets后空场景不dirty，五项偏好与录制前相同，GameView已恢复原index0，Editor20948正常退出。最终gate绑定1432文件，独立审查已核核心绑定，实图抽查进行中；全现场160目录/3009文件/935PNG逐SHA归档regression-b4fc0a8。当前完整回归实图为1080，720引用此前受影响专项，不冒称当前全量720。CLI拒绝profile+execute-method组合，按同一Profile/StrictMode/ValidateGate改用官方Editor批处理；Windows新构建PID12504正在执行，Mac/Player/三包尚未完成。

21:28UTC验证：字体材质修复已冻结于本地 `b4fc0a8d3804fe65f6b9354bcb6befbc7ac09bf7`（未推送），Runtime `5a07af60-f8a6-42aa-b032-e43c38466a26`。200次演出身份稳定、真实场景卸载释放、粗体省略号及池复用专项 `nunit-20261108-211352.xml` 为4/4通过；完整Edit `nunit-20261108-212429.xml` 1013/1013通过，完整Play162正在执行。独立PDB工具实查5程序集/183源码零不匹配，10个DLL/PDB已冻结保存。新1080p真实录制13.0439612秒，前后五项偏好逐字节相同，编码/独立复核进行中。当前状态VERIFYING，尚无新完整gate/双构建/Windows Player结论；root唯一Unity写者，所有生产源冻结。

21:10UTC返工：30584eb完整Play `nunit-20261108-205921.xml` 为160/161通过。唯一失败为200次重复演出中TMP粗体fallback材质身份被替换；原报告比较EntityId，不是内存字节，初步“512字节增长”解释已纠正。诊断210717明确旧/新材质同名、同Bold图集，但每次刷新归零释放后重建。原161场景的159目录/3009文件/935PNG已逐SHA归档 `evidence/v071/regression-30584eb/play-temporary-output`。root正在给GameApp增加一份有界字体材质引用并在场景销毁时释放，原200次身份检查不改阈值；新增真实刷新/场景卸载释放检查。210607诊断自身访问无_MainTex材质造成日志失败，原报告保留，诊断已加HasProperty。当前生产源较30584eb有修复，尚无通过的新全量/gate/构建；root独占Unity，其余代理只读/外部证据。

20:39UTC：修复已冻结到本地 `30584eb87f14ebf37ea72c48e1eefb020d1dbafb`（未推送），Runtime `c1760466-c459-4d41-9615-897a893c4978`。原14类失败已逐类修复并复验；最后720p点击高度两项203533为2/2通过，Combo/Guide/Qualified在203240专项已通过，所有中间失败与现场保留。完整发现1013 Edit/161 Play；新Edit `nunit-20261108-203902.xml` 1013/1013通过，完整161 Play正在执行，尚无新gate/双构建/Player结论。新增真实Bold Static字型覆盖844字符，Regular仅weight7引用改变，源/许可及独立静审已齐；新增实际省略号与池复用测试通过。修后1080p录制 `cache/v071/recording-30584eb` 为13.0323012秒/124帧，真实交互，前后五项偏好逐字节一致；编码与独立实看进行中。root唯一Unity写者；所有生产源冻结，代理只做外部cache证据/复核。玩法Core、配置与GoldenScores未变。

完整回归返工：本地检查点 `246646b0e4fb87595727b0fbf48559f1947230ba` 的 Edit `nunit-20261108-193459.xml` 为1013/1013通过；Play `nunit-20261108-200208.xml` 为146/160通过、14失败。失败现场158目录/2857文件已逐SHA归档至 `evidence/v071/regression-246646b/play-temporary-output`，原失败保留。修复范围为 Combo/最终分数/达标章/引导/商店提示遮挡、正式粗体省略号配置，以及纸卡/插画/点窝的新结构测试适配；玩法与阈值不变。尚无通过的新整版gate或v071双构建。root独占Editor20948；project_audit仅Guide两源、art_assets仅QualifiedStamp源、dice_sample仅新字体源/Editor生成工具，其余生产冻结。AI-ART-PIPELINE任务的并行文档/技能/检查器改动保留，不纳入本次生产修复提交。

19:30UTC 冻结前检查点：当前Runtime `81b0db46-9ef8-437f-8df1-0063f51c09d7`，Editor20948唯一写者，已退出Play、空场景不dirty、无reload锁。最终整版测试/构建尚待执行。当前新专项累计包含190845五骰1/1通过；此前失败原件保留，不能将专项替代完整gate。

- `cache/v071/screens-final-1080` 与 `screens-720-150` 各48张实际图，报告均记录截图状态/存档未变、偏好恢复及隔离普通checkpoint一致。720的强化卡直角缺陷已用 `final-special/shop-upgrade-720-150.png` 修后图替代其对应外观结论；其他历史图保留。
- `cache/v071/recording-final` 13.088857秒/122帧真实操作，Runtime a7436318；RGBA无损MOV保留母片，MP4为明确丢弃720个非不透明alpha像素的RGB预览。其后仅改Modals选骰浅字两行，不影响该片对局表现；修后720/150未选与选中两图、完整前后JSON逐字节一致，Runtime81b0db46，见 `final-special`。
- 独立复核 `cache/v071/review-final-root.md`、`review-final-pages.md` 已关闭本次P2/P3；素材导入复核见 `review-final-assets.md`。商店预览真实2→0弹窗→2关闭→0切页；正常两卡内容与viewport均416，无滚动区，不声称滚动实跑。三商品与六商品布局均有真实图。
- 版本交付工具已适配，21项工具/20项仓库检查通过，旧链不改。源码准备冻结后生成真实identity，依原gate完成完整发现/两套测试/PDB，再串行双构建与Windows Player。
- 文件锁更新：root独占Unity；其余代理生产冻结/只读，art_assets仅编码工具与录像。截图已从Assets/Temp原字节迁入 `cache/v071/editor-captures`，避免临时素材进入构建源。以下早先制作检查点作为历史保留，不视为当前仍未修复。

- 用户要求按附件继续开发；输入、范围与V71-A～E见 `docs/tasks/P0-V071-IMPLEMENTATION.md`。BASE `b11694f8a2f7d767d2113e9b467713807efa403a`，玩法仍p0.6.0/schema4，Core/配置/黄金样例未改。`修改内容.txt`按真实DOCX提取，原输入SHA见 `docs/specs/v071/INPUTS.json`。基金售价例外保留。
- 首批C48/C29/C03/I07四张真实透明插画、新九宫格公共表面、Blender5.2.3骰子母版/FBX（300tri/152顶点）、新陶瓷/动态点窝均已接入Bootstrap与独立ArtStyleLab。素材源与真实形式差异见 `docs/specs/v071/ASSET_MAP.md`；其余67项仍是旧图标，未冒充全量新插画。
- 已迁移对局、商店、手册、主菜单/新局、章节契约、结算与结果页，共用UiKit。普通五骰放大；十骰/调试分页保留紧凑逻辑。真实样板已修复底板遮挡锁骰、累计分裁切、悬停根漂移、牌型结构信息丢失、纸框状态边色、放大骰点击范围等；受影响检查正在重跑，尚非最终通过。
- 原生1920×1080实际13.0489秒/122帧操作录制在 `cache/v071/recording-01`，已无损VFR编码/逐帧RGB一致。其源后续有修复，保留为制作中证据，需更新相关最终展示。独立复核 `cache/v071/review-production.md` 发现的P2/P3已有针对性修复但还待最终复验。
- 2026-11-08 18:43UTC专项实际9项：7通过、2失败，原报告 `evidence/v071/unity/nunit-20261108-184323.xml` 保留。失败显示普通放大误用于10/32骰，生产已限定范围；新增五骰玻璃/临时属性与可见骰面命中回归待运行。卡面三字号完整glyph、卡片底边hover/click、牌型结构信息等首轮通过，不提升为整版通过。
- `cache/v071/screens-1080` 已实际采48张页面，报告captured_pending_visual_review，状态/存档检查与偏好恢复由报告记录。菜单下缘重叠和随机种子空白按钮正在修复；720p/150%、新完整测试、最终源提交、双构建/Player尚未完成。
- 新交付工具仅适配v071路径和p0.7.1/art0.7.1身份，原门禁/schema/阈值保持；17项新工具、133项旧工具、20项仓库检查通过。BuildIdentity仍待真实最终源冻结后生成；没有创建新版发行或上传。
- 文件锁：root唯一Unity写者（Editor20948），负责公共UI/场景/集成/验证；project_audit仅修Menu071/NewRun，之后冻结；dice_sample测试已冻结；art_assets只读跨页面复核。未留下预览reload锁；ArtStyleLab本次临时禁用自动样例已通过重开场景恢复，未写生产场景。
- 下一步：收束具体视觉缺陷，完成720p/150%和受影响专项；最终冻结后沿现有门禁完整测试、Windows+Mac本地构建、Windows实际启动并独立复核。美术标杆/转入剩余插画量产由用户决定，尚未请求或取得该阶段认可。下列v0.7性能、独占、Mixer、Krita、Mac/人工待验保留。

## 最新交付：v0.7诊断预发布已公开（2026-11-02 03:51 UTC）

- 用户已明确允许同步完整开发分支及内部证据。eea8720已无force推送并远端回读一致；GitHub分支为codex/v07-art-and-ui。冻结游戏源仍dca7a2610f39d65088b9541549d3465c388fd3e7，源码/规则未变，元数据提交不重新冒充构建。
- 发布页面：https://github.com/XDwudi/game2/releases/tag/p0.7.0-rc.1；releaseId431044653，draft=false、prerelease=true，标签解析由发布器核对为dca7a26。三个附件全部服务器SHA/大小匹配、完整HTTPS下载200、CRC/SHA/成员路径校验通过：Windows87218149B/309项、Mac127598578B/304项、M5 kit127707336B/16项。原manifest保持封包时快照，后续真实远端通过证据以evidence/v07/delivery及REMOTE_DELIVERY_DCA7A26_REVIEW为准。
- 真实Windows远端包已新解压并运行：cache/v07-remote-fresh-extract-0342，PID4436，03:42:09.963987至03:43:20.163219UTC自然exit0，无超时/强杀；18阶段、隔离资源路线完成。309解压成员、普通文件/游戏偏好/引擎显示偏好前后逐项一致。14原始文件逐SHA归档，adapter e0bbcab9同字节保留；草稿untagged真实URL用实际上传/服务器/下载三记录绑定，不伪造canonical地址。
- 新解压验证只证明对应启动/页面/资源路线，不是正常存档续玩、正式180秒P95、原生显示或M5实跑。独立交付复核仅签配送范围；Mac仍只交叉构建/静态结构/完整下载，未取得M5或Intel运行结果。
- 同源完整1013 Edit/158 Play通过。正式180秒P95仍16.7929ms>16.7，GPU覆盖95.6401%；原生独占未稳定达到可确认状态，跨进程恢复另行通过。结算稳定212/峰值214 Draw Calls未优化。性能后续简报及drawcall-analysis只读归纳已有实验，未改阈值/生产或宣称收益。
- 整版仍REWORK/待人工：Windows性能、原生独占、结算绘制目标、最高完整特效/UI延迟、AudioMixer、公共Krita62项原生补证、M5和人工风格/听审/试玩未完成。用户此前决定桌面提示稍后处理；无新的Unity/Blender写锁，所有本任务Editor/Player已退出。
- 下一步：用户用M5工具包按执行说明测试并回传结果；工程侧沿真实CPU事务/重复快照及结算材质批次继续最小试验，再按受影响范围重验；桌面可用后补AudioMixer与原生美术工具验收。不可用本次发布或局部检查替代整版ACCEPTED。

### 发布前检查点（历史）

#### 发布前工作记录（保留历史）

以下保留当时检查点；授权和发布状态以本页最上方最新交付为准。

- 冻结游戏源仍为dca7a2610f39d65088b9541549d3465c388fd3e7；1013 Edit/158 Play全通过、174源PDB零差异、1378文件gate，完整回归及新尾影实图独立复核通过其范围。所有本任务Editor/Player已退出，当前无Unity/Blender写锁；生产Assets保持冻结。
- 双构建实际成功：Windows023220 GUID388c2eee37244ba48bb656114b6320bf（0错3警），Mac023332 GUIDb37777db216941e2b54f110d241df237（0错77警）。Mac仅交叉构建，M5/Intel未实跑。
- Windows新实际串行evidence/v07/player-dca7a26-0234已结束。strict和native-only均未稳定达到可确认独占状态并回退；独立deferred普通145/Debug175回放完成，180.005549秒10115有效帧P95 16.7929ms >16.7，性能仍FAILED；GPU覆盖95.6401%达95%要求，不能合并为严格通过。跨进程恢复通过。305构建文件SHA独立核对；普通文件未变只有已审runner内存比较声明，未保留正式时段逐项前后清单，不能用后续资源守卫补造该历史证据。独立实看9/204张Player图，原尾影字块未复发。
- 新成品资源/四拒绝证据已归档evidence/v07/resources（40原始文件全SHA核对）并独立复核。20.0021907秒1200帧：1199零GC、1帧132B；10Body1880tri；94纹理native对象总127.367395MiB，font/art/RT/unknown分账。结算Draw Calls峰值214，223采样行>180起始目标，idle均96；最高演出、全分辨率峰值及UI延迟仍未验。正例全部外部守卫一致；负例仅首例四项Screenmanager尺寸元数据改变，普通游戏偏好/存档/构建一致，不称全部偏好未变。
- 三包在Releases/p0.7.0/review-candidate：Windows87218149B SHA c823056517851a786cfe8a185c43ad6829e3bdf2f5d8686eb9b17ff6a39169b1；Mac127598578B SHA437985740644806f220da8217aaf187a19c816421a20dd917e5578f2190641b6；M5 kit127707336B SHAe3807850f72fa0de3c41f1bed1364254b530356e0086ae78f926d70c8e9e23c6。CRC/SHA与同源manifest已生成；PACKAGE_DCA7A26_REVIEW独立复核本地封包完整性及规格符合性通过，范围不含运行/远端/整版放行。未创建远端发行、未上传、未完成远端下载/新目录运行。原4efd被替代包继续保留。
- 9项交付工具和6项资源工具已经集成，29资源工具、133交付工具、20仓库检查实际通过；manifest远端恢复文案改为明确pending，仅影响描述，3ZIP字节保持。包内两说明已按新结果冻结，外部DELIVERY记录本地三包与待发布状态。
- 本地metadata已保存为eea8720633b6e65faf853f9035bde801e8c31155（421项，265871946字节）；冻结游戏源仍dca7a26。逐项工作树/index字节一致；源码范围未变、metadata之后gate只读验证通过。默认diff空白检查会把Windows CRLF视为空白；CR-aware复查仅五份原始Player.log仍有原生尾随空白，保留原始SHA，docs/tools检查通过。
- 原源码/内部证据push自动审批拒绝保持未执行；发行3附件授权有效。本地对缓存origin/main统计为13提交、2656个独立blob、809804192未压缩字节，不等于实际网络量，尚未fetch。用户随后明确回复“允许同步该分支的源码与开发证据”，授权上述完整范围。已先核远端仅main、目标分支不存在，正在无force推送精确eea8720；此前自动拒绝仍保留为历史，不视为当前未授权。
- 整版仍REWORK/待人工：Windows性能、原生独占、结算绘制目标、最高完整演出/UI延迟、AudioMixer接入、公共Krita62项原生补证、M5与人工美术/听审/体验未完成。用户此前要求桌面提示稍后处理，继续其余开发；不重复要求该桌面操作。全新目录隔离启动缓存适配器f8ba6536已完成限域独立复核，local计划通过、缺远端回执拒绝，尚未实际解压。取得同步授权后直接验证真实远端下载包，避免先跑重复本地路线。结算绘制只读分析见evidence/v07/review/drawcall-analysis，稳定212、峰值214；材质克隆是候选因，未证明具体批次归属/修复。下一步完成源码推送、上传三附件、完整远端下载及新解压实跑，再发布预发布。

### 本轮此前检查点（历史）

- 完整Edit020742实际1013/1013（18.0938405秒）、Play022904实际158/158（1266.2926493秒），均零失败/跳过。156目录2994文件932PNG逐SHA归档cache/v07-full-play-dca7a26-022904；独立审查已实看其中12张尾影图，全部图像未逐张复看。02:30:44实际SaveAssets后空场景不dirty，12公共偏好恢复；PDB最终5程序集174源零差异，10个DLL/PDB已保存，新gate绑定1378文件。
- root已正常退出唯一Editor30916，正在串行同源Windows/macOS构建。新Player、参数负例/资源采集、三包与独立完整回归结论尚待；不复用4efd通过给新源放行。其余代理生产只读或cache，无Unity写入者并发。

- 本地源冻结dca7a2610f39d65088b9541549d3465c388fd3e7，9文件包含TMP退出尾影修复、独立资源诊断及互斥guard/真实集成测试；未网络推送。02:07:12实际导入identity，规则/黄金集哈希不变，Runtime MVID55356d69-1356-441b-8293-a913352d0d25。完整Edit已于02:07:22启动，完整Play/双构建/Player/三包尚待。
- 资源专项020427实际1/1通过67.339秒，1目录7文件原样SHA归档；实际20.0004271秒1200行仅Editor集成证据，非Player资源预算通过。02:05:33 idle SaveAssets后空场景不dirty、12公共偏好恢复，5程序集174源PDB零差异。root唯一Editor30916/生产写入者，其他代理仅cache或独立证据报告。

- 资源诊断17d80bf9与两旧bootstrap互斥guard已通过独立静审并由root集成；01:58实际Unity载入Runtime MVID55356d69-1356-441b-8293-a913352d0d25，编译无错误，新资源代码有两条obsolete警告。真实路线/20秒idle专项尚未执行，不能当资源通过。root仍独占Editor30916和Assets；perf只在cache补单项真实集成测试，review只读，recovery只在cache准备外部启动器与负例。
- 独立外部启动器16项合成测试通过后，审查新增负例发现preflight后输入变化未重验；候选正在修正，尚未实际启动。完整回归、新双平台构建、Player及三包以最终新冻结源为准；现有4efd结果仅历史范围。

- 规则仍为 p0.6.0/schema4，美术 art0.7.0；生产源冻结。仅优化完整存档字节比较，并修正 probe21 的恢复配置哈希和确认后窗口校验。专项30/30、完整Edit1013/1013、Play155/155通过，独立回归绑定复核通过；916张新回归图已归档但本次未逐图复看。
- 同源Windows010055 GUID3e9ef773caed4efe96fc819ed40c3e5a（0错1警）、Mac010155 GUID2b0ca31707ce4739b2f66aa5c16081d7（0错75警）构建成功。Mac仅构建，M5仍待实机。
- 当前正式Player runner evidence/v07/player-4efd2b7-0103 已结束：strict与native-only在独占mode0被原生接口拒绝并回退时失败（focused=true，非超时）；没有证据归因具体驱动。独立native-deferred普通145/Debug175步通过，180.0142251秒10101帧、P95 16.8835ms >16.7，性能仍失败；GPU覆盖0.960499 >=0.95，本次采样完整性缺口已关闭。不能将独立流程拼成strict通过。
- 跨进程显示恢复outer runner与reader已实际通过，probe21配置哈希修复关闭；普通10文件和305构建文件守卫未变。当前候选可用于玩法/界面诊断，不是整版ACCEPTED。独立Player复核已完成并报告上述尾影缺陷；三包尚未完成。
- 交付工具9文件与标题2文件已集成，经独立复核和root实际133/133工具、20/20仓库测试；不改性能、原生显示或平台标准。
- 01:12–01:17另采同一EXE的Profiler诊断4.62GB，普通存档/构建守卫不变；只用于资源计数，不作为正式性能引用。root唯一Editor30916已完成提取且恢复Profiler历史；所有代理只读或仅cache候选，无生产写锁共享。
- 新实图缺陷P07-MODAL-TMP-01已最小修复：PanelMotion使用TMP primary/fallback各自atlas，独立复用尾影材质并释放。实际013059新2项红（0/2），013206新2+原modal/详情4/4绿，013247原Guide3/3通过；独立实看14图、重算74字形44868像素零差异，专项质量通过。12偏好恢复，5程序集172源PDB零差异。源当前只有PanelMotion+新GPU测试/meta3文件未冻结，完整回归和新Player仍待。
- 4efd已生成Windows/Mac两ZIP及原proof完整保存至superseded-4efd2b7-panel-tail，SHA保留，未创建kit/发布/推送；两构建606文件513836828字节已SHA归档。旧通过仅限原范围，不放行新源。
- 为§31剩余资源分项，perf只在cache准备独立opt-in Player对象清单/idle诊断候选，root尚未集成；不修改正式180秒负载或验收阈值。root独占Editor30916/生产；其余代理只读或cache。完成候选复核再统一冻结，避免新旧身份混用。
- Profiler公开事件试验已实际读出0–15913共15914帧、0holes/回调错误；4个counter各15913帧（首帧缺项保留），原history恢复。代理正在核时间/场景与资源分类，不能拿这次附加Profiler的帧耗时替代正式性能。
- AudioMixer、公共Krita62项原生补证、完整最高演出/闲置/资源场景补证及M5/人工美术体验未完成。源码/内部证据push此前被自动审批拒绝且未执行；发行附件授权不撤销，具体三包完成后再处理源码同步确认。


## 2026-10-31 v0.7 美术与表现实施中

00:28UTC：4f020f3实际Windows串行检查已结束：strict普通145步与Debug24 175步全部完成，180.00395秒9429帧P95 18.0941ms超过16.7，GPU有效覆盖0.8424未达0.95；deferred独立对照同样budget_exceeded（P95 33.5488，采样无焦点），不能合并为通过。native-only显示专项通过其限定范围。独立恢复reader原生1280×720窗口恢复成功，但report.configSha256为空，被正确拒绝；正在最小修复。10普通存档前后SHA及305构建守卫未改；两平台606文件513826952字节已归档cache/v07-builds-4f020f3-player-failure。root串行Editor/Assets拥有者；3代理仅cache分析/候选/独立复核。正在定位托管分配尖峰，无性能阈值/工作量/规则变更；尚未封包或发布，Mixer/M5/人工与源码push拒绝仍待。

13:08UTC：4f020f3双构建成功：Windows build-windows-20261101-130604 GUID34d73d227f814c54bc6cd74e111f19f8（0错1警、190919043字节），Mac130720 GUIDb39abef90e0e41479b4978f71d2faa96（0错75警、322907909字节）。构建后source scopes clean、所有本任务Editor/worker已退出。Windows实际runner在跑 evidence/v07/player-4f020f3-1308，raw cache/v07/player-4f020f3-1308，终局恢复/完整UI/显示/性能/独立恢复尚待真实最终报告；开始前10普通存档文件已保存SHA守卫。root唯一集成者，无Editor写锁；独立全量复核收尾，三包尚未生成，所有旧失败/取消及Mixer/M5/人工/push拒绝保持。


13:05UTC：4f020f3完整Edit124323为999/999，Play130400为155/155零失败跳过1209.835151秒，153目录2953文件916PNG逐SHA归档cache/v07-full-play-4f020f3-130400。实际idleSave后12公共偏好恢复/空场景不dirty，5程序集169源PDB零差异，gate绑定1368文件；10 DLL/PDB保留供独立复核。Editor32560正常退出，root开始同源Windows/Mac串行构建。Krita62公共源原生补证无新增通过，旧成功C02阳性对照也75秒超时，源/导出/用户配置未改、进程退出，独立补记KRITA_COMMON_NATIVE_CHECK_BLOCKED；私有profile留cache不发布。新Player/三包仍待，AudioMixer/M5/人工/push授权缺口保持。


12:44UTC：独立RESULT_CLOCK_FIX_REVIEW完成，RC02首绘时长与RR01提交统计均在代码/红绿/3实图范围关闭，无新阻断。新本地检查点4f020f3b040493c0936eeb5026042c2452db396e（未推送），实际12:43:01 identity Runtime MVID e2f02f1c-e73f-4b56-8fdb-5696bc606495。完整Edit124323为999/999零失败跳过19.0337055秒；完整155 Play已于12:43:45.4889132启动，源码冻结，root唯一Editor32560。新完整回归/双构建/Player/三包仍待真实执行；不复用旧69gate放行新源。原始失败、取消4f1记录与音频Mixer/人工/M5/push拒绝保持。


12:40UTC：时长修复提取SyncRunClock07并在终局绘制前读取本Run已有key，原Tick逻辑复用；不reset/增时/给旧无key档造时间。123635实际首帧时长断言红0/1，123717同用例+原四类终局绿2/2、5.192秒，2目录22文件7PNG完整归档cache/v07-result-clock-green-123717。独立已实际看新return/cold/no-clock三图：前二01:01:01，旧档准确未记录，三图14/6/×3及控件清晰；helper与测试限域审查无阻断，正式报告收尾。实际idleSave后12公共偏好恢复，5程序集169源PDB零差异。准备新冻结/完整999+155，不把取消4f1全量当通过。root唯一Editor32560，其他源/标准保持，Mixer/M5/人工与push拒绝未解除。


12:34UTC：4f1新增专项实图独立检查发现新普通终局在调试返回/冷Continue首绘误显“旧存档未记录”；真实runSeconds键已写，问题是绘制早于Tick的clock ID同步。12:33:27以官方CancelTestRun正常取消正在运行155套件，未产最终NUnit，不记通过；初始binding及时间窗部分输出归档cache/v07-full-4f1a25c-cancelled。12:33:57实际idle SaveAssets、空场景不dirty、12偏好全恢复。art只在cache准备同步helper与已有单项回归时长/未知旧key断言，root独占Editor32560；先完成本处视觉/功能检查再新冻结。其余外传/Mixer/M5/人工缺口保持。


12:31UTC：新本地检查点4f1a25cbd7ed885bd863c24411f1075d7888a18f（未推送），实际12:29:41导入identity，Runtime MVID ee32969a-b944-411a-940b-c039b8a15ecf。完整Edit123003为999/999、零失败跳过19.8489467秒；新增用例完整发现155 Play，已于12:30:34.6273227实际启动，源码冻结。root独占Editor32560，无刷新/重载锁。新Player/双构建/三包仍待，旧69失败、显示专项和全量结论保持各自范围；没有用旧gate放行新源，Mixer/人工/M5与源码push审批缺口不变。


12:29UTC：终局重载产品修复仅ResultStatisticRows07按CommandKind.Submit统计；非提交127空占位不再解析，严格分数/规则校验保持。新增真实普通终局→AtomicSave→调试返回→冷Bootstrap回归，122700实际同栈红1/1，修复后122742含既有四类终局2/2通过4.569秒；新测试额外校验损坏真实Submit仍被拒。两源最终diff59增1删（旧行换行原字节保留），0编译错警，实际SaveAssets空场景不dirty，5程序集169源PDB零差异。准备新冻结检查点，完整回归/新Player尚未通过；root独占Editor32560，独立patch审查中，其余阻塞保持。


12:21UTC：69新双构建Windows121617 GUIDcb6bf4330c9d4fccb72d4339f8cb3ca7（0错1警）、Mac121712 GUIDa15c65b026ff426ead3aaa18d5a93d8a（0错75警）成功，完整回归独立复核通过。实际Player1218 normal145/145通过，48完整/16跳过/1减少动态计数证明旧probe修复；后在V07ControllerDrag返回普通终局存档时ResultStatisticRows07解析非提交回执空score崩溃，正在返工，不封包。独立native-only再次display_passed，不拼接为主流程通过；10普通存档SHA及构建字节不变，606文件513826869字节完整归档cache/v07-builds-69d2f4d-player-failure。新单一Editor32560启动，root拥有生产写入；art只在cache准备终局重载修复/测试，spec只读相邻审查，shop复核实际失败图片。原失败及Mixer/人工/M5/push拒绝保持。


12:16UTC：69d2f4d完整Edit115359为999/999，Play121426为154/154零失败跳过，1197.4548182秒；152目录2944文件913PNG逐SHA归档cache/v07-full-play-69d2f4d-121426。实际12:14:52 SaveAssets后空场景不dirty，12公共偏好与前identity一致，5程序集169源PDB零差异，gate1368文件。独立全量复核已派发并留10 DLL/PDB，Editor48748正常退出；root串行构建新Windows/Mac，尚无新Player或包结论。AudioMixer、人工/M5与源码push自动审批拒绝保持。


11:54UTC：新本地检查点69d2f4dc3afa6387d443e827eb0b96892e9f2cfb（仅probe一源计数修复、未推送）。11:53:37实际导入identity，Runtime MVID40bf476e-46fc-401d-99ac-cf636e7371cf；完整Edit115359为999/999、18.3784747秒，完整154 Play刚启动，源码冻结。root唯一Editor48748，无重载/刷新锁；静审后续同步/Busy/Skip语义无新确认阻断。当前Builds/v07仍为404失败/独立显示通过候选，已完整归档；新双构建/Player/性能/恢复/三包仍待真实执行。不复用旧gate放行新源，不把旧显示专项提升为本版主流程通过；Mixer/人工/M5与源码push审批缺口保持。

11:52UTC：revision20仅一处probe源码变更已独立审查通过（PLAYER_REDUCED_ROLL_COVERAGE_REVIEW）；114938现有DiceINTERACT完整/快速/减少动态/跳过/失焦与Busy保护两项2/2，7.3355843秒，2目录/22文件/7PNG归档cache/v07-reduced-roll-dependency-114938。实际11:51:41 SaveAssets空场景不dirty，五程序集169源PDB零差异，生产差异仅PlayerVerification.cs。准备新检查点，尚未新全量/Player/包。root独占Editor48748；全部既有失败、显示专项通过范围和外传/AudioMixer阻塞保持。

11:50UTC：404新双构建Windows113937（GUIDbece24301d3647638e538bd931e59699，0错1警）/Mac114045（GUID2e00e497e25848a0bc18d3dbaf332912，0错75警）成功。actual Player1141已跨过旧商店断言，145/145 normal命令与保存/ViewState一致，终局stage8 RunFailed；随后原动画覆盖断言失败：49次Roll里1次完整+48次reduced，rollAnimations=1/skips=0/reducedChecks=0。probe错误用Busy动画计数选择第二Roll，reduced同步Busy=false使分支一直重复。现仅主PlayerVerification.cs加accepted-roll local计数、原Reduced立即断言移出Busy且仍在WaitReady前，revision20，原95 Require完整保留，独立静审通过；新实际专项在跑，尚无新全量/Player通过。原404双构建606文件513826309字节已完整SHA归档，10普通存档前后相同。独立display-only114229本次display_passed：3模式、6窗口精确、2尺寸not_supported、15.033秒超时、两Esc，报告PLAYER_4041766_DISPLAY_ONLY_REVIEW限域通过；不是strict/恢复/性能通过，不推断此前host失败原因。基于新显示结果重查Sky Hub截图两次仍window capture timed out，未输入或触碰用户Blender/安全设置，Mixer阻塞不变。root唯一新Editor48748（Windows Profile），生产其余保持，未封包/发布或推送源码。

11:38UTC：4041766完整Edit111708为999/999，Play113731为154/154零失败/跳过，1195.5413346秒。152目录2944文件913PNG归档cache/v07-full-play-4041766-113731；实际SaveAssets后空场景不dirty、12公共偏好与前一致、5程序集169源PDB零差异，新gate绑定1368文件；源scopes clean。独立全量复核已派发，Editor36756已请求正常退出，准备同源双构建和新的实际Player。0f04媒体/821 ART14沿精确delta报告有限复用；ART_RESOURCE_TRACEABILITY已补齐真实源与许可/导入导出索引。新Player与三包尚未通过/制作，AudioMixer/人工/Mac和源码push拒绝仍保留。

11:17UTC：probe商店前置修复已形成本地检查点404176661240a5d9834895416ed3719d6493e253（未推送）。实际11:16:48导入identity，Runtime MVID b37c1374-4c4e-44b5-9ff1-85e239f457fc；完整Edit111708为999/999，17.5225219秒；完整154 Play已启动，源码冻结，root唯一Editor36756写者。源与美术内容未改，仅两个probe文件。既有双构建均为821ec59旧失败候选，新构建/Player/包尚未执行；旧gate-821ec59保留，不放行新源。所有外传、AudioMixer、Mac/人工边界保持。

11:15UTC：821ec59新双构建成功：Windows110535 GUID8d1595598e4748c98619ebf42f0a37b7，0错1警；Mac110657 GUIDd700895ac2884dbb9605d53084de9717，0错75警。实际Windows1107严格流程在第9步商店页签位置断言失败，独立显示仍未能确认mode0；未进入性能/完整恢复，不封包。10个普通存档文件前后SHA一致，两构建606文件/513825700字节已逐SHA归档cache/v07-builds-821ec59-player-failure。根因是probe在非Busy入场动画中抓位置，Tab刷新合法归终态；实际report无positions，未捏造偏移。现仅probe加6行等待活跃Screen的Art07ShopEntrance自然结束、3秒失败超时及revision19，原全部断言/游戏行为不变，独立审查通过；111438现有商店两项2/2。新完整源回归/Player待跑。ART14补充真实43PNG/567实例完成、1361源/15偏好前后不变、5程序集169PDB一致；000–015及016–042分别独立限域通过，深青柔光色阶Q-ART14-FX01作为观察保留，不签整体光效。60文件4374448字节及manifest已持久化evidence/v07/media/art14-821ec59-1103。root唯一Editor36756，源准备冻结；AudioMixer、Mac/人工及源码push审批缺口保持。

10:57UTC：821ec59完整Edit103514为999/999、Play105539为154/154，零失败/跳过，Play1192.6815642秒。152隔离目录/2944文件/913PNG已归档cache/v07-full-play-821ec59-105539；实际idle SaveAssets后空场景不dirty，公共12偏好与前身份快照一致；新五程序集169源PDB零差异，gate实际绑定1368文件，生产scopes clean。完整回归独立审查中。ART14对账发现既有felt/paper/dark只覆盖C07/C42，不能代替白/深青/红全透明切片检查；正准备不改源的临时GPU补证，root唯一Editor36408写者。旧0f04媒体通过精确delta有限复用，禁止重标新身份。新双构建/Player/封包仍待真实执行，AudioMixer与Mac/人工未验；源码/证据push拒绝仍未解除。

10:37UTC：新821ec59完整Edit103514为999/999，18.0964396秒；完整154 Play已于10:35:41实际启动，源冻结。向GitHub现有开发分支推送821ec59的动作被自动审批拒绝，未执行；理由为用户已授权发行附件，但未明确授权完整源码和内部测试/媒体证据外传。拒绝原文与命令保存cache/v07-git-push-auto-review-rejection.json；不换通道/工具绕过。先完成所有不依赖该授权的本地验证、可审三包，再就具体源码/证据推送请求用户确认。当前没有远端v07发布、没有新Player通过结论；root唯一Editor36408写者。

10:35UTC：手册探针与既有测试最小修复已独立通过（PLAYER_HANDBOOK_PRECONDITION_REVIEW），95原Require/20轮/规则与存档/native/180s/16.7标准保留；后续UI全入口静审无第二个确认阻断（player-navigation-1020）。新检查点821ec5992c34b59eddfe2a0ae984fbaca48f41f8，10:34:52已实际导入读取identity，Runtime MVID dea6b318-5db4-4f86-9b94-c1dad2e85dca；Editor18244及helper正常退出，新Windows Profile Editor36408唯一写者，正在完整999 Edit，154 Play随后，尚未新全量通过。0f04九段媒体已独立闭环（FINAL_0F04E51_CLIPS_REVIEW），POST作者边界由art独立增量复核补齐；只改探针/测试的媒体复用须明确原源身份，代理正做精确delta核对。原双构建606文件513825686字节已逐SHA归档，无覆盖失败证据。 本轮用Computer Use sky重新列窗成功，但Unity Hub截图两次仍报window capture timed out: timed out waiting on channel，未操作安全警报/用户未保存Blender；AudioMixer仍依赖可操作GUI，沿用户稍后处理决定继续其余验证。未创建v07发行或假称Player通过；最终新完整回归、双构建/Player/性能/交付、Mac与人工仍待。

10:25UTC：0f04e51最终媒体batch v07-final-0f04e51-1002完成6×48=288屏、9段1353连续帧，Finish源前后1361文件/5程序集169PDB一致并完整解码；96代表PNG、9MP4与索引共254文件/279188177字节已复制evidence/v07/media。新增22张grip/shop/debug及9张menu/newrun/settlement独立增量复核限域通过，POST/整体clips独立收尾中。真实Windows构建101720成功0错1警，GUID072a4e58805b432ab1dfda6e95259135；macOS101846成功0错75警，GUID5f68f212637f4801ae83b839b00a5443，警告含同一弃用API及74条Unity Metal shader警告，Mac仍未实机验。CLI activeBuildProfile参数在启动前被拒，已保留记录并采用官方Editor批处理原Profile/StrictMode。 实际Windows Player1019主流程在NormalReplay step2因Handbook scatter row missing失败；查明Menu探针打开Colors后Close保留页签，旧手册探针未显式切Hands。独立native-display-only也未能达到mode0确认，性能/完整回放/恢复均未完成，ordinarySaveFilesUnchanged和buildFilesUnchanged为true；未封包/发布。root仅修改PlayerVerification首次真实切Hands及ProbeRevision18、原20reads测试前置，102406手册两项2/2；其余Player旧入口由独立代理审查。旧gate另存build-gate-0f04e51，旧双构建正逐字节归档cache/v07-builds-0f04e51-player-failure，当前修改须新绑定，不用旧gate放行。媒体UI未受探针变化影响，后续明确delta复用，不追认新源已采集。root独占新Editor18244/Assets，代理仅cache/review。AudioMixer仍缺、发布说明与玩家说明已明示音量fallback，118工具回归通过；最终新源验证/Player/发行与Mac/人工仍未完成。

10:01UTC：源码检查点0f04e51a2add69ca69f44c2d0c7b8425367e7a89完整Edit093935为999/999，Play095947为154/154，零失败/跳过，Play1189.9099368秒。152隔离目录/2944文件/913PNG已完整归档cache/v07-full-play-0f04e51-095947。SaveAssets后源scopes clean，五程序集/169源PDB零差异，实际gate绑定1368文件；09:39前与10:00后公共12偏好一致。独立总复核已派发；025抓手独立报告LOCKED_GRIP_MODAL_REWORK_REVIEW已限域关闭，旧失败和007误判撤回保留。Editor50212与其helper正常退出后，准备新Editor同源最终媒体，root独占Unity/Assets，代理仅cache/review；不改HEAD。AudioMixer、最终媒体/双构建/Player/性能/发行及Mac/人工仍待验，整版未ACCEPTED。

09:38UTC：025调试/设置关闭后抓手缺失的r02已集成，仅同步现有骰子热区装饰，不重绘骰体或改Session/存档/时钟。真实1080 `093026` 与720 `093122` 各3/3（原affordance及两新增debug/settings三关闭路线），共36PNG已归档；两旧基线失败保留。候选整文件CRLF扩散已恢复原行结束格式，归一化正文完全相同，编译过的原字节/PDB单独保存 `cache/v07-grip-compiled-source-0931`；恢复后重新编译0错警，最终完整回归仍须新源绑定。实际发现999 Edit/154 Play，原e043门禁不放行当前修改。独立实图/绑定复核进行中。Editor41676在闲置、空路径场景不dirty后已请求正常退出，准备新源检查点及全回归；root仍唯一Assets/Editor写者，代理仅cache/review。真实AudioMixer、最终媒体、双构建/Player/性能/发行及Mac/人工验收仍未完成。

09:26UTC：025抓手返工已用新增真实回归在未改生产上复现：`092559` 1项0过1败，RunDebugScene返回后预期8抓手实际0；实际失败EOF图及两隔离存档归档 `cache/v07-grip-baseline-092559`（5文件/1PNG）。仅测试文件新增用例并编译0错警，生产修复仍cache；发现普通设置字号/色盲切换在modal内Refresh也有同根因，正将恢复限定到抓手装饰，避免关闭暂停时重绘动画。旧具名debug-only候选不够覆盖此路径，未集成。**007普通抓手疑点撤回**：原六屏、精确Recorder复现及普通新局三张同ROI均有完整54个Paper像素（6×3×3），第一次全图缩放观察误判，未因此改产品。0900六屏录制前后1359源与5程序集完全一致，after单独保存 `screens-source-after.json`/`screens-pdb-after.json`；这是288屏证据，不是尚未执行的Clips/Finish。e043完整旧gate已另存 `build-gate-e0439ae.json`；当前新增测试使旧gate不适用于当前工作树，后续须新绑定。root唯一Editor41676/Assets写者，代理仅cache/review；所有失败与旧图保留。

09:16UTC：完整回归独立审查已完成（`FULL_REGRESSION_E0439AE_REVIEW.md`），仅关闭Editor回归一致性。旧Editor41100/worker正常退出，新Editor41676独占媒体；1358 tracked源与HEAD原字节、1359含identity媒体快照/5程序集168PDB均通过Prepare。`cache/v07-checkpoint-e0439ae-0900-screens`六预设各48，共288屏已完整录制并恢复，尚未执行九Clips或Finish。独立实图发现部分锁骰抓手缺失，正在区分正常录制路径与debug模态关闭后未刷新路径，原图保持；一轮普通五骰新局诊断真实抓手可见，不能泛称正常路径失败。当前短录制诊断用原ScreenRecorder前9屏逐帧只读观测；无生产修改。工具首次进入Play时CLI短暂断联，实际进程仍活、空场景，已恢复继续并保存失败脚本/记录，不是Editor崩溃。源码e043仍冻结，代理仅cache/review。AudioMixer、Player/双构建/性能/发布与Mac/人工仍未验。

08:58UTC：检查点 `e0439ae` 完整 Play `085726` 152/152、零失败/跳过，1181.457388秒；与 Edit `083707` 999/999组成同源完整回归。实际 SaveAssets 后生产 scopes clean，新的五程序集/168文档 PDB零差异，`build-gate.json`实际绑定1366文件通过。Play全部150隔离目录/2920文件/901PNG已归档 `cache/v07-full-play-e0439ae-085726`，独立总复核进行中。实际读取公共夹具6整数、5按键、音量均与08:35:30快照一致（字号100、guideSeen1），未推称所有应用偏好。准备正常退出Editor41100/其worker后重新开启同源媒体采集，root仍唯一Unity/Assets写者、无刷新/重载锁。08:47左右桌面Hub截图仍超时，AudioMixer缺口保留；最终媒体/双构建/Player/性能/发行及Mac与人工验收未完成。

08:38UTC：当前源码检查点 `e0439ae0b6efdcd12ef2f756e8bf5a91b71d0b1b`，identity实际Resources读取见 `checkpoint-resource-identity-0837.json`（实际08:36:44，Runtime MVID70c58cbc…）。完整Edit `083707` 999/999/0跳，17.94784秒；完整152 Play于08:37:44开始，仍运行中，未写通过。五程序集/168文档新PDB审计0差异，生产SCOPES clean。root唯一Editor41100/Assets写者，HW042884约11.75GB，当前源冻结，无重载/刷新锁；本批完成后正常退出释放helper内存再进行媒体。媒体工具revision03已独立静审，四阶段均须显式ExpectedCommit，尚未执行最终采集。取消偏好审查确认TF1.8.0不会保证UnityTearDown完成，已知font100恢复与其它原值未知的边界保留，不声称取消批次完整通过。

08:36UTC：Player明细导航修复的真实UI依赖 `083357` 两项2/2，含C53/历史完整明细与池化重复入口，6PNG/30文件归档 `cache/v07-player-detail-dependency-083357`；这不是实际Player验收。取消后的真实偏好读取发现字号150，已按取消前r02/preferences-before.json明确记录恢复100，并保存下一批公共测试夹具所用6个整数、5个按键绑定及音量的偏好快照；其余旧偏好缺少取消前完整快照，不推称已全恢复。准备最后同源完整回归，生产仅Player验证器4行变更；仍保留AudioMixer与所有未运行平台/性能边界。

08:33UTC：UO01两尺寸/两r02视频已独立实图关闭，报告 `UO01_UPGRADE_LABEL_REWORK_REVIEW.md`；旧r01失败保留。检查点 `0befca2` 完整Edit `082614` 999/999且独立绑定通过；随后Play尚未完成，08:31:01因静态核实Player验证器仍把S07抽屉当旧完整明细，使用Unity公开CancelTestRun取消具体GUID，确认Editor闲置；未产生RunFinished NUnit，不把它写成通过。开始快照与该批7个隔离目录/1254文件复制留存 `cache/v07-full-regression-0befca-review/cancelled-run-preserved`，取消请求/真实返回亦保留。已集成独立审过的4行Player验证导航：经真实FullScoreDetails按钮，再执行原三尺寸和中/底滚动；95处原Require及native/180s/P95门槛全部保留，Unity0错误0警告。当前只验真实UI依赖，不冒充Player运行；此修复后须新检查点完整重跑。

08:25UTC：UO01最小两行生产排版修复已集成，保持原字号、字段、骰预览与动画；同名两UPGRADE用例扩100/150字形完整性/金框边界/跨标签不重叠检查。真实1080 `082218` 与720 `082307` 各2/2，每批34PNG和40文件已归档 `cache/v07-upgrade-label-*`。新r02两段实际交易录制仍72/68帧、保存/偏好/时钟恢复检查通过，`cache/v07-upgrade-owner-smoke-r02`，待独立实图收尾；旧r01缺陷录像原样保留。下一检查点完整回归/最终媒体与构建尚未通过，AudioMixer/Windows Player/性能/Mac/人工仍待。

08:19UTC：新可审检查点 `8bc97f58c83bbf79e9de7c8fd9e3d404043536b8` 已建立，独立确认7项源修改范围及meta/GUID、旧ZIP完整保留；identity实际导入/读取，完整Edit `081525` 999/999。尚未开始该源完整Play：两段强化smoke独立实图发现150%字号U05购买前权重越金框、购买后权重与当前投出相叠；原72/68帧保留为REWORK证据，owner定位修复与新布局缺陷分开判断。art仅cache准备保留字号和全部字段的四行布局及150%字形断言，root未集成前不发完整媒体/构建门禁。此处真实缺陷关闭后再冻结同源完整回归。

08:14UTC：七项返工后真实1080p `081107` 为7/7、零跳过，13张强化GPU图及隔离存档归档 `cache/v07-seven-fixes-081107`。五处测试仅更新S06插入落点、三次键盘锁后等待、S07完整明细入口、32件紧凑文案及精准交易时钟；原数值/保存/状态/像素阈值保留。交易录制器同类宽泛组件查找改为Canvas直属唯一交易根，并与owner四字段核对；独立静态审查通过。实际两段既有Normal GlassDie/RandomFace录制为72/68帧，普通存档及偏好/时间恢复检查通过，实际静态背景时钟与交易时钟共存，待独立全解码与实图复核。AssetDatabase.SaveAssets后源差异仍为五测试、一录制器、四字形fallback缓存；下一同源完整回归尚未执行。

2026-11-01 08:08UTC：已创建可审查源码检查点 `86d740cdcc3045605e41417dc0353d4cb4d76c60`，并真实加载同源 BuildIdentity；不是发行冻结。全量 EditMode `073920` 为999/999、PlayMode `075917` 为152项145过7败、零跳过，发现名称完整一致；独立复核1358文件起止、5程序集和168个PDB文档相符。完整Play的150个隔离目录/2887文件/868PNG已归档 `cache/v07-full-play-075917`。新Editor未改代码独立复现 `080637` 为7项0过7败，排除长跑偶发；正在修正旧测试对插入重排、锁定动画忙碌、三列明细入口与交易时钟的定位，不降低原断言。七项未修复通过前禁止构建门禁放行。

两次原生崩溃独立诊断已保存 `evidence/v07/review/NATIVE_CRASH_0332_0715_REVIEW.md`：系统提交内存接近上限，AssetImportWorkerHW在反复shader重载中增长，精确泄漏原因仍未关闭。测试完成、场景空且不dirty后正常退出Editor10504，所属worker39516也已退出；新Editor41100用于串行返工。退出保存了动态fallback新增四字形，来源差异保留，下一检查点须重新绑定，不以旧源证据自动放行。08:07桌面Hub截图仍超时，真实AudioMixer尚缺。root独占Editor/Assets，三代理仅cache/review；媒体revision02源一致性检查工具已独立通过，但实际最终媒体、同源双平台构建/Player/性能、GitHub交付、Mac与人工验收均待，整版未ACCEPTED。

07:34UTC：QF01章槽/连续交接候选已集成；072646（720）8/8、072807（1080）9项8/1，旧STATUS准确发现150%字号C01行下移8px碰Debug按钮，原失败保留。仅将该行恢复原y660，073039（1080）与073202（720）各五项5/5，含196个逐帧真实渲染位置/字形样本及37PNG/批；独立新图复核中。新加载截图现等待已有淡入自然结束，真实偏好150%与fontScale元数据，两尺寸加载三项均过；此前首帧空桌布图仍保留为局部状态证据。独立NR01报告限域关闭菜单叠字；S09/Dice两尺寸限域复核已完成。67项对账见V07_REMAINING_0728，已修项不重复实现。

当前完整Unity发现为999项EditMode、152项PlayMode，尚未完整运行；准备源码检查点与全量验证，不是正式发行冻结。0715崩溃遗留的具体InitTestScene及meta已在确认Editor闲置/空场景不dirty后移入crash证据目录，未删失败数据。07:34Hub截图仍报“window capture timed out: timed out waiting on channel”；AudioMixer依旧硬缺口，未绕过工具限制或移除要求。root独占Editor10504/Assets，代理仅cache/review，无刷新/重载锁。完整测试、同源构建/Player/媒体/发行与Mac/人工仍待。

2026-11-01 07:23UTC：用户明确继续未完成工作。Editor23240于07:15:55在进入Play前的SpriteAtlas打包/原生分配栈崩溃，加载测试尚未进入Awake，无该批完整结果；dump与pending源码绑定保存于cache/v07-native-crash-071555，313MB原始日志保留。正常恢复Editor10504，未改Library、图集或玩法。启动异步读档已集成，保留原SaveLocation路径拼写合同；真实1080p加载三项072142为3/3，720p加载/冷恢复/状态/旧存档九项072245为9/9，完整存档与8/25张实图分别归档cache/v07-loading-*。一次恢复通过不代表原生崩溃根因已关闭。

锁骰标签跟随移动骰、结算页去除过期手预算已在1080p071343两项2/2；新版720p锁骰单项正在补验，其余冷恢复已过。S01大字号标题四配置新36图已由独立代理实看指定24图，无叠字，限域报告待归档。Qualified150%章尾布局QF01仍仅cache返工，尚未集成。root唯一Editor/Assets写者，代理仅cache/review；测试时源冻结。07:23桌面仍无可视Unity编辑器，真实AudioMixer未制作。完整最终回归、构建/Player/发行、Mac与人工验收仍未完成，未签整版通过。

07:02UTC：065335 的 1080p 十一项实际10过1败，失败精确在新冷恢复测试漏重新输入调试口令，已补测试前置，未改生产解锁条件。独立实图发现快速 Skip→EndStage 抓取未归位骰；生产 Skip 在收据结束重绘后完成布局，结算捕获前也固定当前布局，并增加同帧未迁移断言。ConfirmLocks真实文件锁失败/被拒命令/重试/放弃的旧C53预览保留补丁已集成。065952 真实1080p九项9/9，63图与全部隔离存档/日志归档 cache/v07-settle-dice-1080-065952；独立实图复核中，720p十四项串行运行，源冻结。

S02线程实际读active/backup/legacy试验已过，spec仅cache实施启动异步提示；Continue已有预载不伪造读取延迟。S03两项/S10两项在065335通过，独立图未见新增遮挡。Qualified150%印章实图压累计标题及布局切换风险待修；Normal锁序列截图冻结表钟未完整推进的证据问题待更正重录。S01 NR01标题避让已实现，新的四配置捕获待做。root唯一Editor23240/Assets写者，无刷新/重载锁，代理只cache/review。06:59前后桌面再次列窗成功、Hub截图仍“window capture timed out: timed out waiting on channel”，真实AudioMixer未制作；不操作安全警报或未保存Blender。最终全回归、双平台构建/Player/发行、Mac及人工仍未完成。

06:35UTC：新局 S02 五骰纸面板已在八配置实际捕获共72PNG（cache/v07-newrun-golden-0623 与 v07-newrun-matrix-0630）；各配置前后源快照一致、原普通存档/偏好恢复，root实看1080与720/150及超宽代表图，独立整批复核待做。S07新720两项062253为2/2、24图已独立逐图限域通过，1080补验运行中；此前061140一败为新检查的浮点精确相等，改为0.001设计像素容差且保留全部旧阈值，8次实际日志最大误差0.000275。S09新720061859为2/2、25图，独立发现结算未保留原桌面，spec仅cache补只读背景；S22旧存档元信息061610 Edit3/3、061936 Play1/1通过。

AN01–06动画短审定位明确遗漏后继续实现：root补局内道具悬停、胜利金章后六项依序出现，真实1080/720的063327/063404各2/2，各20PNG已归档且存档不变；手动表现钟截图不是实时性能证据。shop S03入场160ms/退出220ms已集成0错误，真实063252为2项1过1败，保存失败/Retry已过，另一新测试未先刷新射线布局而空hits索引异常待修；失败保留。art仅cache负责首掷点阵、待锁120/80ms和25ms错开锁入；shop仅cache补S10入店；root唯一Editor23240与Assets写者，测试期间源冻结，无重载/刷新锁。最终全回归、AudioMixer、构建/Player/发行、Mac及人工仍未完成，未签整版通过。

06:12UTC：额度中断后用户明确要求继续，三代理恢复缓存任务。正文S01–S22补查发现的具体遗漏正在修复，未降原67项标准。root已集成S03完成/当前/风险标志、S04/06骰杯/票据及非法道具锁、S05超额K文案与斜纹角标、S08左栏常驻基础/余次/利息/C01收入、S15悬停80ms淡入、S17居中720×360显示确认，以及S02冷加载上一手金色结果和180ms继续过渡；计分/存档/RNG不因此重做。最新普通冷加载恢复、超额不部分锁、三字号奖励导航避让：1080p的060814和720p的060914均实际3/3，各7PNG及完整隔离目录已归档cache/v07-status-*；root实看720的150%三屏，独立复核进行中。060627实际1过2败为新测试辅助初始化遗漏，原报告/binding保留，修后重验。DST回拨期间报告按UTC文件名排序，不按本地LastWriteTime判新旧。

S07三列抽屉最小补丁SHA核验后已集成，Unity0错误0警告，正在720p新两项精确来源/逐字滚动/GPU/历史/C53只读检查；原大面板全文作为第二层保留，旧测试仅新增真实入口点击，原阈值保留。shop仅cache处理1040×640新局纸单/五3D骰；art仅cache处理S09结算演出和S22旧版本元信息/保留备份入口；spec独立复核root新增UI。root仍唯一Editor23240与Assets写者，当前测试中生产冻结，无刷新/重载锁。S01新图只限单1080，旧288屏与434帧不能代表新源码；最终全回归、真实AudioMixer、双平台构建/性能/发行、Mac及人工验收均未完成。

05:42UTC：六配置各48屏共288已完成，source-bound-capture-summary验证前后1289物理源文件全同/全部PNG SHA及尺寸/偏好和普通checkpoint恢复；art独立实看102关键屏未新增碰撞，但明确发现SIX01新局缺5骰视觉预览，不能据此签整版。4补录Instant46、NormalPost150、FastPost88、ReducedPost150帧共434，独立完整MP4解码/73连续POST ROI/12整屏确认此前点阵、章、覆盖和Instant首帧问题限域关闭。其源与六屏仅录制器三行FastPost支持差异；所有原失败保留。

G05补录四cases×6图已全部采集并还原，cache/v07-g05-final-0534，待shop独立实图；每case绑定实际辅助脚本副本，候选在前两case之间发生FindFirst→FindAny等无规则API调整，两个版本均保留，不伪称同一辅助脚本。当前生产已继续改S01：四背卡、三静置骰布局、菜单进入/返回动效、受限桌布呼吸、右下版本；Unity编译0错，实际新菜单尚待检查。shop仅cache准备S02五3D骰及专用纸面板，art只读正文S01–22缺项补查。旧六屏和4clips不自动代表这些最新菜单改动。尚未冻结/全套最终回归/构建/发布，AudioMixer及Mac人工仍待；root独占Editor23240，无刷新/重载锁。

05:21UTC：POST覆盖返工推进：051213为0项短名过滤，无通过意义；051310实际17/16/1，失败为新测试直接EOF被batchrunner拒绝，原件保留。修正后051548在1080、051642在720各POST10/10，051712的720 FINAL7/7。独立实图又发现改面红框穿字，root将其限制在骰左栏并增加所有frame Graphic与真实字形不交叠检查；051900(720)、051958(1080)各两POSTREWORK2/2，每尺寸39屏+8固定GPU已归档，待独立最终限域结论。永久章按Normal220–360ms/Reduced80ms淡出，同位置Paper前缀接管保留语义，非永久章一直停留。

当前root独占Editor23240，已证明Bootstrap已保存/不dirty后准备未改动空scratch，正在六配置×48屏串行录制（cache/v07-screens-final-layout-0521，尚未完成）。录制前全物理非~项目快照1289文件、五程序集133源PDB零不匹配、实际loaded MVID已保存cache/v07-render-*-0520*；身份仍旧版，不能作构建或最终验收。Assets无InitTest残留后才开始录制。源/资产录制期间冻结，代理仅review。AudioMixer/完整最终回归/构建/Player/发布与Mac人工依然未完；七旧发行ZIP逐SHA原样保留。

05:08UTC：045449在1080p的13项13/13、045554在720p的10项POST10/10；完整隔离目录已复制到cache对应批次，原Temp仍保留。钱包两分辨率各9图由独立复核关闭NUI01；长Toast720/1080实看54图及146PNG/144GPU记录绑定后关闭本次自动模态问题，Debug32覆盖只读预估分仅为root工程fallback，非用户豁免。源字形预热/美术集成已真实完成并保存Bootstrap。

独立POST_REWORK_REVIEW仍发现4项制作缺陷：永久caption压主标签/越槽、150%分数被详情按钮压住、收入纸签盖预算、720详情热区<40px。点阵3→空→4与金边纹理限域通过，不外推整体。root已改receipt/稳定分数为MidlineRight与紧凑中心34、详情按钮60ref、收入纸签移到计分首行空白；这些最新三文件尚待重编译实测。spec代理仅cache准备短“永久”章及补充overlay断言，art/shop只读review均已交接。当前Editor23240 idle、Bootstrap已保存，无刷新/重载锁；暂不录最终六屏或冻结源，先处理上述真实覆盖问题。AudioMixer仍未创建，Hub可恢复AX读取但实际截图仍超时，用户已指示稍后处理并继续独立开发。尚无v07构建/发行。

04:47UTC 后续：043158实际1080p十项10/10（引导、骰抓手/空心勾、Toast、Instant与Upgrade）；独立GUIDE_INSTANT_REWORK_REVIEW实看21张图，Guide与抓手限域通过，Instant0435第15/16帧像素相同、46帧MP4完整解码通过，但该补录缺完整录制时源码清单，待最终冻结后补录绑定。826项美术源/PNG一致性检查再次全过，不等于人工美术验收。

钱包/长Toast返工已集成，当前正在720p三项GPU回归。043900钱包失败与044120三项1过2败均保留：钱包真实根因是Core把颜色与牌型商品统一列hand_upgrade，UI误以category判颜色；现按Config.colorDefinitions内容ID读取，完整Run等级First契约保留，Core不改。此前‘未买升级缺项即0’是已纠正的诊断，不作为项目事实。另一失败为Toast详情按钮正常选中渐变期间取字形反事实，现等待原fadeDuration结束再采样，像素噪声阈值1及全部断言保持。POST互斥点阵/分行标签仍缓存候选，未实机。AudioMixer集成路径已与原manifest统一为mixer_art07.mixer，资产仍未创建。

2026-11-01 04:31UTC 更新：root仍独占Editor23240与Assets集成，无刷新/重载锁。13段计分连续录像1857帧、8段商店重录512帧完成；只作为固定步长离线视觉证据。独立TX_RECORDINGS_REWORK02复核关闭本批1080p中文字快照、扣款遮挡、扩栏边框、U05材质、U07正向单问号翻转问题；未扩展到Player或整体美术。计分复核发现Instant一帧骰位置晚于HUD，现已同帧完成布局；POST永久点阵过渡仍有假中间5点及长标签碰撞，正在返工，原录像保留。

实际042240八项6过2败，Toast两项及三字体骰标签等已过；空心勾缺CanvasRenderer与旧拖拽测试落点随后修复，042447两项2/2。固定400×144引导纸签已集成，042949在720p六项6/6（原三Guide、四模式Instant终态、两Upgrade），正在1080p十项复验。新增随机种子、覆盖摘要、精确公式复制已有720实际48屏记录；最后整套六配置待录。独立Toast实图发现125/150%高金币挤压利息、长普通错误自动模态不符合提示边界，分别返工。真实AudioMixer仍待桌面可操作；用户已明确稍后处理并继续开发。尚未最终冻结、全回归、构建或发布v07；Mac、性能与人工美术未验。代理仅cache/review写入，普通存档不动。

2026-11-01 04:06UTC 更新：root仍独占Editor23240、Assets集成与场景；代理仅cache/review，无刷新/重载锁。1080p035307四项完整明细实际4/4，397图；720p034631三字体明细3/3，369图。方片改为真实方形sprite后035410在1080p五项5/5，040053在720p同五项与两项TMP快照GPU均通过（该批10项7过3败）。快三项失败均U05/U07的MaterialPropertyBlock在MonoBehaviour字段构造，已移Awake；040144三项2过1败，剩余是截图辅助读取不可读导入mesh，改用bounds八角后040317实际1/1，11张升级图待独立美术复核。所有旧失败保留。

已合并U05陶瓷到玻璃420ms三面预览、U07旧点阵→问号→新点阵单次360ms翻片、快照独立复用材质、扣款纸签避让与扩栏边框定位；普通规则数据未改。正文补查发现Toast尺寸/待选空心勾/可拖抓手/S19纸签仍在缓存返工，主源已补随机种子与覆盖进度摘要、精确公式复制和C09/C46活字倍率徽章，待真实画面验证。当前尚未冻结源码，最终完整回归、连续动画重录、五配置全屏、真实AudioMixer、双平台Player/发布及Mac/人工未验；不得把专项通过推定整版通过。

03:40UTC 更新：旧Editor40096于03:32分配内存时原生崩溃，未完成批次不算通过；dump/有限栈已保留，原因仍待后续完整批次与Player观察。已恢复Editor23240，重建真实GameView后1080p033545及720p033650三项各3/3，每批21图，修复FinalScore原字号下标点触及倍率按钮的问题。第一次恢复033436缺GameView导致0/3，保留。八段真实商店交易共512连续PNG完成、普通存档不变；实际复核发现旧卡过渡中文字呈方块，修复与重录待完成。明细列表两处固定行高已按TMP实际高度修复，正在720p逐字滚动验证。root唯一Editor写者，无刷新/重载锁；代理仅cache/review。当前正在运行测试，源暂冻结。尚无v07构建/发行或整版通过。

03:31UTC 更新：当前分支 codex/v07-art-and-ui，root唯一Editor40096写者，无刷新/重载锁。720p新倍率/混合字体专项032743实际3/3，21张图与逐字GPU差分归档v07-score-720-032743；完整公式保留精确数值，极大HUD倍率明确≈科学简写。1080p032835为2/3，150%最终分数字形触及倍率按钮，正在修；实看720p精确明细又发现来源列表行距重叠，另行修复，不将自动通过等同制作质量通过。交易连续录制工具已集成0错误0警告，正在隔离存档串行八条真实UI路线；所有源改动暂冻结，子代理仅cache或只读review。最终全回归、AudioMixer、双平台构建/发行、Mac/人工仍待完成，历史失败保留。

03:08UTC 更新：骰子标签/分页及32遥控目标1080p025623实际6/6；720p025755为5/6，三项骰标签和两个原有Debug32/Remote回归均过，新增Remote等待弹窗冻结布局的辅助逻辑失败，修为先同步一帧并严格验证240ms内暂停位置不变后，030328真实1/1通过。各分辨率27张骰图，独立实看14张确认双排遮挡和150%骰标签空行修复。025155的23项17/6中滑杆和默认快捷键已过；FFG场景及池生命周期修正后030128为11项9/2，八项POST含真实GPU像素/生命周期、FINALCombo均过。剩余FX回放观察时点修复后030805实际1/1通过。原始失败均保留。

normal04已完成157连续实帧、111计分ticks、1840ms，存档与偏好恢复；独立实看21帧确认最终分数保留、边环不遮数字，但碎屑/焰带实际过小，制作返工中。主字体已通过V07Setup实际预热；发现UiKit.Text复用误停用TMP fallback子网格，现已最小修复，独立ASCII主字库/中文fallback实际像素专项正在720p运行。Debug32全部控制器入口改第10格专用按钮，正常10卡不变。三份旧InitTestScene连meta已SHA备份至stale-test-scenes-0307，再经AssetDatabase删除。root仍唯一Editor40096写者，未加重载锁；代理仅缓存或review。AudioMixer、完整最终回归、双平台构建/发行、Mac/人工仍待完成。

2026-11-01 02:51UTC 最新状态：完整PlayMode023325为92项74过18败，失败原件保留。旧入口迁移、实际白色点阵计数和悬停时序检查修正后，定向024458为18项15过3败，包含真实C01购买/C41复制重排/出售与结算利息通过。720p023926及1080p024113卡片均实际覆盖100/125/150%字体，合计30张新图和真实字形记录；独立查看12张代表图确认先前空行修复，但骰池标签与骰身遮挡仍在返工。三败分别为滑杆池重绘同值不刷新、旧快捷键测试仍用Space/E，以及32遥控目标列表滚动可见性。前两项已修并进入新的23项实际专项；最后一项正在独立诊断。完整EditMode022445的996/996仍是改动前证据，非最终源绑定。

root独占Editor40096和Assets集成，当前无重载/刷新锁，正在PlayMode专项，生产源暂冻结。FFG05–08十文件已逐SHA核验集成：永久面只读过渡、Fast共享随机淡入、达标章非阻塞收尾与额外破碎轮廓；真实Shader/GPU/生命周期验证正在进行。v07_art仅缓存修双排骰标签及分页，v07_shop_ui仅缓存诊断遥控滚动，v07_spec_audit生产只读复核。AudioMixer仍待可操作桌面；用户已明确稍后处理、继续开发。v07双平台构建/发布及Mac/人工验收尚未完成。

02:31UTC 后续：完整EditMode022445实际996/996通过。新720p/150%整套界面回放45图完成且存档/偏好恢复，但真实图片发现新稀有度布局造成Name/State整行不渲染，已保留v07-screens-720-150-02失败图片并按Noto真实1.448行高返工，尚待六配置实测。C01商店说明已按真实ResolveSources含C41来源计算，并放两行避免按钮遮挡。S13改造预览前置；新增范围/风险全文多页实际字形可见性检查，022648在720/150实际1/1、16图。独立审查又发现双排骰第一排状态标签遮第二排骰点，待修。当前完整PlayMode套件在运行，生产文件冻结；没有把这些发现或旧截图计作艺术通过。

2026-11-01 02:24UTC 最新补记（优先于下方历史状态）：root 独占 Editor40096，未持有重载/刷新锁；正在隔离存档 Play 回放，生产源暂冻结。交易专项020116为6/6；新增实际商店/升级/遥控/保存恢复补录021213为5/5，共34图；C36合法永久3→4终局021306为1/1、4图；引导布局021533在1920×1080、021950在1280×720各3/3（每项包含100/150%字体），各12图。新结算结果保留、四种模式、零分、失焦及减少动态收尾022053为6/6。以上是对应专项证据，不代表完整回归或艺术验收。

已合并卡片顶部稀有度/名称/附魔分区、去除刷新重复音源、最终结果静态保留和中央留空的计分边环；最新编译0错误0警告。实际帧复核、六配置卡片和新全屏录制继续。v07_presentation 仅缓存修永久面过渡、Fast随机盘、达标章非阻塞收尾及额外破碎轮廓；v07_shop_ui 仅缓存修C01商店利息说明并准备卡片实测；v07_spec_audit 生产只读复核新增图。AudioMixer仍待可操作桌面；双平台v07尚未构建发布，Mac/人工未验。

2026-11-01 后续工作状态（优先于下方历史写锁）：root 唯一持有 Editor40096 和工程集成权限；没有 LockReloadAssemblies/DisallowAutoRefresh 锁。新增拖拽合法投放区、关卡风险本地预览、提交前后只读快照、商店刷新/购买/扩容/骰面强化动效、终局与调试入口已经实现，仍在实际验证。最近有效新增测试为 NUnit183152 的37项（33通过、4失败），四项修正后重跑曾在 TestRunner 内部中断，不能算通过；日志确认测试启动同时还有脚本编译/域重载。现已先完成编译，并恢复正常 Enter Play Mode 域重载后重跑 PLAY_ART07。原失败和中断证据保留。

02:10UTC 附记：恢复后的真实批次020016为48项43过5败，旧四项已过；五败同因CanvasGroup的Unity fake-null，修复后六项交易专项020116全部通过。终局020333实际1/1，四类终局新图由独立代理查看：最终六骰、纸白失败标题与低饱和红小签、新调试时长已改；该用例C36原为封顶/满栏未真实触发，现已补合法3→4场景待重跑。普通G147录像normal-03共157帧/1840ms，Fast01共79帧/540ms，Reduced01共157帧，Continuous01共393帧三次回放，均普通存档不变且偏好/时钟恢复；这些是固定步长离线连续帧，不是实际60FPS性能证据。实看后正在修最终结果过早消失、金环与数字对比和失焦/减少动态交易收尾。S11/S13/S22五组补录已集成并实际运行中，尚无本轮完成结论。

当前源写入冻结等待测试结束。v07_spec_audit 只写独立复核；v07_art 仅在缓存准备首局引导遮挡/箭头修复；v07_shop_ui 仅在缓存准备 S11/S13/S22 实际补充截图测试。独立检查7张真实边界截图发现引导纸签遮骰点、关闭按钮遮正文及箭头不指向目标，需返工；S18失败小签/标题样式也待补齐。此前截图不是最终美术通过。AudioMixer 仍依赖可操作 Unity 桌面；用户已明确“稍后处理，先继续开发”。双平台 v07 构建/发行尚未进行，Mac与人工验收未完成。

2026-10-31 18:25UTC 当前进度补记：新增真实PLAY_ART07 18/18通过（NUnit175033，含200次完整renderer回放），后续面板4项3过1失败；TMP退出尾影修复后重试被TestRunner退出流程打断，未算通过。1080p及720p/150%各43屏真实回放完成，状态/存档只读检查保持；独立实图发现价格遮掉、选中文字对比、滚动提示、32候选旧草稿及紧凑倍率按钮32px等缺陷，正在返工，截图不是最终通过。G147普通演出已有157帧真实固定步长录像，暴露数字裁切/缺字/层级问题，修复后待重录；固定60fps离线捕获不等于实时性能。

当前写锁以本段为准：root独占Editor40688/场景/运行入口/UiKit/Modals/终局/构建；v07_presentation写Art07Effects、Art07Presentation、PrefabView与FX测试；v07_shop_ui写Art07、Art07Shop、V05与相关测试；v07_spec_audit生产只读。Unity正在隔离存档Play录制，持有一次LockReloadAssemblies和一次DisallowAutoRefresh，统一完成后各释放一次。源代码尚未冻结，v07构建/发布未进行，AudioMixer仍需可操作Unity桌面。交付工具离线114项及仓库20项通过只证明工具，不代替实际Player/Mac/人工验证。

P0-004 / IMPLEMENTING，输入 art0.7.0；规则 p0.6.0/schema4 保持。用户三附件已原样归档 docs/specs/v07，独立确认 Word/MD正文53523字符一致、附录JSON完全一致、71项内容对既有配置一致。契约/PREFLIGHT见 docs/tasks/P0-V07-*；67项封版标准登记 evidence/v07/input/acceptance-register.json，当前运行验收尚未完成。

root独占Unity6000.6.7f1（CLI最新版1.0.0-beta.15，实际已启动PID28916），负责UI/场景/集成/构建；v07_art独占ArtSource/Art07与Assets/Art/Art07非Audio和Blender5.2.3，v07_presentation负责新Presentation、Audio、诊断fixtures和测试，v07_shop_ui负责Shop/V05/Art07Shop/Art07Settings/Debug；v07_spec_audit只读审查。现有未跟踪发行ZIP保留。Krita官方便携工具由美术代理校验安装，真实生成分层KRA；原概念图不作为生产资产。

A1切片推进：新主题/界面、71图标、188tri母骰及公共纹理已导入。71图标＋62公共二维资源有真实KRA，Krita71逐个重开和Blender41项源检查完成；不是实机美术通过。真实Unity EditMode表现199/199；首轮新增PlayMode6项5过1失败（音频并发12超过8，保留失败，正在返工）。200次完整renderer回放检查通过；完整回归与最终源绑定尚未完成。独立托管200项及A1审查见evidence/v07/review/A1_REVIEW.md。最大容量10骰/8栏/10控制器/5道具已实际运行，1080p及720p150%截图暴露文字容器裁切，正在修复。原图暂存DicePrototype/Assets/Temp/v07，构建前归档移出源。

2026-10-31 17:26UTC：可视Unity启动“Administrator Privileges Detected”提示；电脑控制可读文本，但截图超时、点击geometry unavailable、键盘未改变焦点。未忽略警告或修改安全设置。用户答“稍后处理，先继续开发”；仅关闭本任务尚未加载工程的启动进程47664，恢复批处理Editor40688。Mixer创建需桌面恢复后通过Unity界面完成；其余制作验证继续。root独占Unity/场景，v07_art现写Art07AssetLibrary新生成器与对应PrefabView/LocalFx，v07_shop_ui持有Modals及商店设置调试和指定旧UI测试，v07_presentation完成骰/音频修复并制作显式录制工具。全部仍IMPLEMENTING/REWORK，未构建或发布v0.7。

v0.6原生显示/性能失败以及Mac/人工未验保持；新版本不会复用旧证据冒充通过。下一步：修首样、普通/G147实机对照、独立审查、按样板扩资源与22屏、完整回归和双平台候选。用户人工M5执行方式仍有效。

2026-10-31 17:50UTC：最大布局720p/150%左栏值、紧凑卡状态和8锁栏标签已修并真实截图检查（maximum-720-150-05）；非最终冻结证据。新骰180ms移动、普通/快速最后120ms朝向、真实GPU玻璃/点面测试已通过。音频4次失败保留，诊断确认测试场景缺AudioListener导致预热空clip也被Unity报告playing；补齐真实唯一监听器后两项回归2/2通过（cache v07-audio-test-fifth-pass），8路限制及200次断言未改。资源库Unity已实际生成26prefab/7材质/10动画/3图集，V07Setup绑定全部71图标、26库引用、数字字体和新骰材质/动画；运行发现UiElementPool没有同名脚本导致prefab丢脚本，已移同名文件并重建，正跑PLAY_ART07全部新增测试。222/223必需资源只是库存完整度，Mixer仍待桌面；完整视觉/性能/发布未完成。

当前文件锁：root独占Editor40688/场景/新GameApp.Art07Effects及Art07Presentation/RuntimeGameApp/UiKit/构建；v07_art写Modals、Guide和新PanelMotion/对应测试；v07_presentation写Art07VisualRecorder及文档（音频已冻结）；v07_shop_ui写新v07交付工具/M5工具包适配与测试（Player探针已冻结）。真实引擎测试运行期间通知各方暂停Assets写入。新收据FX池已接入部分来源/目标/复制/永久改造/金币/随机揭示/Combo/破碎，仍需实际画面和逐条规格复核，不算全内容完成。


## 2026-10-31 v0.6 三附件诊断测试版已交付

用户已授权的 [GitHub p0.6.0-rc.1](https://github.com/XDwudi/game2/releases/tag/p0.6.0-rc.1) 已发布为预发布（release430037166，3/3附件uploaded），交付入口 [DELIVERY_V06](DELIVERY_V06.md)。游戏冻结源码08ef933，Windows/Mac同源；完整Unity797+30通过，normal145/debug175/15UI通过。**Windows独占P22及性能仍失败（180秒P95=23.0348ms，0焦点帧，1个无效GPU样本）；Mac实机/人工体验未完成，整版未ACCEPTED。** 原始失败未修改，工具默认正式门槛与Mac验收均保持严格。

三包实际完整远程下载SHA/大小/CRC均相符；下载所得Windows在全新解压目录启动，继续旧进程检查点提交132分、完整状态与重复命令一致、原存档不变，主菜单实际渲染已独立查看。限定检查后只终止自己的进程，不称第二次全流程/压力通过。独立Windows显示异常退出恢复子场景另已通过。源码从新网络clone以core.autocrlf=false核对607文件原始字节/fsck通过。明确区分诊断分发通过与整版验收失败，独立总审为 `evidence/v06/review/REVIEW_CONCLUSION.md`。

包与manifest在 `Releases/p0.6.0/review-candidate/`，远端证据在 `evidence/v06/delivery/github-release/review-candidate/`。旧v0.5包、旧kit首屏说明候选及所有失败保留；ZIP通过Release渠道，不作为LFS指针提交。当前自建Unity/Player均已结束，生产/工具/复核写锁全部释放；root仅完成文档证据归档。下一步：用户在M5运行同包工具并回传结果及人工反馈；前台Windows显示条件恢复后重验P22/PERF，随后处理剩余REWORK，不代签或自动升为ACCEPTED。

## 2026-10-31 v0.6 实施中

当前任务 P0-003，IMPLEMENTING/VERIFYING。用户提供并授权完整 v0.6 MD/Word，已归档 `docs/specs/P0_v0.6.*`；契约与准备度见 `docs/tasks/P0-V06-IMPLEMENTATION.md` / `P0-V06-PREFLIGHT.md`。BASE 2db287a，已有 v0.5 ZIP 与阅读记录保留。用户明确要求 Windows/macOS/M5验收工具包一起作为 GitHub 发行附件，完成后给链接；M5实际运行由用户人工测试，本机不能代签。

两附件463表行/220正文零差异；独立参考160例全预期自洽。规则已导入50控制器/71内容/13牌型+2颜色/24关/schema4，160黄金精确字段；独立托管规则/概率/附魔/会话额外复核持续记录 `evidence/v06/review`。正式通过以最后冻结源与真实引擎报告为准，当前不是交付完成。

实际工具：Unity CLI1.0.0-beta.15，Editor6000.6.7f1已通过CLI打开并真实执行；Blender5.2.3 LTS已重查。root独占Unity/场景/全局设置；子agent v06_rules负责Rules+资产，现延伸Player验证器；v06_session负责Session+旧PlayMode/Persistence测试迁移；v06_spec_review生产只读。当前禁止其他agent启动同工程Unity。资产场景已更新71图标/5附魔；完整来源/导出映射与重复生成证据已存。

真实EditMode最终776/776、PlayMode28/28通过，0失败/跳过；NUnit124513/124550与实际加载5程序集MVID及601源文件起止快照一致，独立PDB60个C#零不匹配。先前null对象/空字符串持久路径及输入焦点失败均已修复，原失败NUnit和JSON全部保留。规则与UI已完成引擎验证，正在冻结首轮构建；Player、双平台包和发布尚未完成。正常145步轨迹第8关明确失败与debug24/23商店轨迹已由托管会话生成，不能替代真实Player或平衡判断。下一步：修复并跑完整Unity、实机UI/180秒压力、独立复核、双平台构建与GitHub三附件下载核验。Mac/Intel/人工体验仍待用户执行。

2026-10-31 实机返工：冻结源 `6f9e285` 的最新真实776/28为NUnit125401/125432，起止MVID/源与退出后字体均一致；Windows02构建成功（build-windows-20261031-125811，0错误），Mac尚未构建。Player01初始无边框退出与尺寸同帧设置失败；Player02/03窗口化启动完成正常145步至第8关明确失败，新增Esc拖拽取消验收仍失败。桌面CUA置前操作应用授权超时，不能声称已置前/物理键盘通过。现针对probe独立测试Keyboard与有界模式切换返工；生产键盘路径暂未证实有缺陷。独立实机截图还发现Debug32分页遮骰面/栏号、遥控和商店后段目标不可达（UI06-13/14），root/session分别修复并补回归。新源已改变，旧776/28不能直接覆盖新UI；没有发布v0.6包。原失败均保留。旧CLI三截图文件完整移至 `artifacts/cache/v06/preserved-Editor-screenshots`，避免派生截图混入构建源，未删除。

2026-10-31 最新冻结源 `19306035caa57ac7c6e14b531965b140a46ae28a`：完整 EditMode08 776/776（NUnit140708）、PlayMode08 30/30（NUnit140639），实际加载程序集和603源文件起止/退出后一致，独立 PDB05 61个C#零不匹配，构建门禁611文件。Windows04（build-windows-20261031-140806）成功，0警告/错误；Player05实际运行中。Debug32分页及遥控/商店末尾目标已修复并在Player04局部通过；该轮失败为探针键盘布局使用了InputSystem不识别的字段，现按安装包实际解析合同修正为 `runInBackground: enabled`，没有改变生产输入或全局焦点设置。最终Player/压力、独立进程显示恢复、Mac构建及三附件交付仍待实际完成。

2026-10-31 显示诊断继续：普通回放145步、Debug32目标选择/控制器Esc等UI已在Player05通过，Windows独占请求在原生层失败，不能宣称全Player通过。隔离三臂实测（精确枚举刷新、默认刷新、最低枚举刷新）在生产显示偏好完全不活动时仍退无边框，DXGI记录0x887a0022；D3D12对照在模式切换崩溃0x887a0001，未因此改生产图形API。历史2026-10-29两份独占实验已有同类失败。用户确认本地普通桌面、没有其他全屏游戏，随后说明不在电脑旁并授权直接操作。CUA可枚举游戏/系统窗口及发送AltEnter，但截图超时、坐标geometry不可用，系统ProbeCompile错误框读取的应用授权超时；未伪称物理UI验证完成。没有修改驱动、安全设置或盲目接受系统警报。正在准备独立最小Builtin场景对照。

最新源 `f8b84d6b0627cc81848d26278986fd6f7694fd16` 增加实际商店刷新按钮回归（3/5/7及服务0/5）与显式受限验证模式，以继续采集规则/UI/完整流程/180秒压力。受限完成状态为 `partial_passed_native_display_pending`，正式交付验证器仍拒绝它，不视为原生显示或整版通过。两个P19检查已列入交付必需集合；工具68/68及框架20/20通过，probe辅助55/55，真实新Unity/Player待执行。当前尚未上传v0.6发行附件；原失败证据保留。

2026-10-31 商店刷新实机返工已修复：Player07发现Unity读档把ShopOffer异类空字段物化为默认对象，真实扣款/报价/回执正确但StateHash不稳定。新源 `f2de61a05f7ff13dc85a47d22609c0618904e235` 仅规范完整默认占位，有内容的异常异类字段仍校验拒绝；保留失败及实际存档重放证据。新增18会话/2真实存储回归；完整Unity EditMode12 **796/796**、PlayMode12 **30/30**（NUnit153532/153611）通过，PDB09五程序集/63源码匹配，构建门禁615文件。Editor已正常退出，Windows08构建中；修复后实际Player/180秒压力尚待完成，不能以测试数量替代实机结果。

独占全屏已通过独立Builtin最小项目Development/非Development对照复现，均为原生DXGI模式请求失败；根因尚未确定，P22仍未通过。继续按用户明确授权准备Windows/macOS/M5工具包三个GitHub测试预发布附件，候选明确标注Windows原生显示未通过、Mac实机未验、整版未ACCEPTED；正式门禁不降级，也不把受限证据改成完整通过。当前生产冻结，root独占构建与实际Player，session仅维护交付工具，review生产只读。

2026-10-31 最新冻结源 `08ef933f2fbc3198a5e357ecebaa2758fbee8643`：修复probe在EndOfFrame建UI后尚未真实渲染即点击的时序，保留首位射线/可见/2秒超时断言；另拒绝畸形inactive die.faces=null，真实Unity默认[]正常。真实NUnit13 **797/797 + 30/30**、PDB10/607源快照通过；Windows09 GUID `c137ca83c7ec4fbab3243ff0aa663bfb` 和Mac01 GUID `9c16cd34b32c400eb879daef7dcfc29d` 均实际构建成功、同源程序集匹配。Mac71条shader警告/6Universal原生组件，实机未验。

Player09 `player-20261031-154556-f25586f0` 完成normal145、debug175/24关/23商店、15UI（含刷新3/5/7及服务0/5、读档一致）通过；180.004603秒/9103帧的P95 **23.0348ms失败**，全程0前台焦点且1个无效GPU计时值，报告维持 `budget_exceeded`。不能将其冒充受限性能通过。后续CUA激活Player10时分辨率回读失败；直接CUA打开普通游戏有UIA焦点但截图timeout，已正常关闭自己的临时游戏。未操作系统安全弹窗、未改驱动/安全或帧门槛；暂停无新证据的前台重试。

依用户现有授权继续准备明确标注显示/性能失败的三附件诊断测试候选，供人工试玩；默认正式门禁和完整Mac验收保持原标准，原始失败不改写。源码已push至GitHub并用core.autocrlf=false全新clone逐字节核对607源、Git fsck通过；默认CRLF克隆差异也保留记录。候选尚未打包/上传；root继续负责构建、恢复与发行，session只维护显式失败参考工具，review生产只读。当前验收状态仍有REWORK项，非ACCEPTED。

以下均为历史 v0.5/v0.4 状态，不表示当前v0.6通过。

更新：2026-10-30（America/New_York）。**P0-002 / v0.5 处于 REVIEW：Windows技术限域通过，Mac与人工体验未完成；三个发行附件已上传并通过远程下载校验。** 交付入口 `docs/DELIVERY_V05.md`；契约与准备度见 `docs/tasks/P0-V05-IMPLEMENTATION.md`、`P0-V05-PREFLIGHT.md`。用户最新规则和原样输入 `docs/specs/P0_v0.5.*` 为依据。旧版验收仅为历史，不是本轮通过。

实现包含24关、40控制器/58内容、附魔、20个新控制器、独立提交容量、13行手册、达标后选择结束，以及schema3。Word/MD正文经独立核对；100黄金×26预期、98效果ID均覆盖。规则与会话由独立子agent分工，root集成；审查只读生产。源版本 `967f309a6be402612514714f46f3743421267799`，p0.5.0配置SHA `6732ab356049166c58a0d6ededf6bb2be8484690ac79eb9b96e303fd03588cfc`。Unity6000.6.7f1、CLI1.0.0-beta.15、Blender5.2.3LTS，实际安装匹配mac-mono模块。

本轮真实证据：EditMode03 **554/554**、PlayMode04 **24/24**，0失败/跳过；独立托管538/538、1024组计分、512组概率、128组商店轨迹通过。最终Editor及双Player PDB与源码逐文件匹配。独立结论 `evidence/v05/review/FINAL_TECHNICAL_REVIEW.md`。保留修复前失败记录；未删除测试或降低门槛。

Windows最终Player02：`evidence/v05/player/player-20261030-054053-169bea91`，从完整ZIP新目录解压实际运行。正常seed20261037的161命令逐条吻合，第9关RunFailed；另设单一Debug初态以178真实命令走完24关/23商店，不能冒充正常通关或难度通过。三分辨率、13行手册20次纯读、存档/公式/附魔通过；底部入口已避开开发水印。

Windows最大场景10骰/8栏/10控制器/5道具连续 **180.006992秒**、10746完整帧，冻结LateUpdate间隔P95 **16.6913ms≤16.7ms**，最大24.872ms；GPU覆盖98.03%、UI覆盖100%，Unity错误0。设备为Ryzen9 5900X/RTX3080/约64GB。首轮16.77ms失败完整保留。修复仅避免重复解析逐字节相同的已验证旧存档；新候选完整校验、外部改变全量恢复，未删历史、未改采样/负载/门槛。

两平台最终候选构建实际成功：Windows0警告，Mac71条shader警告（含实际使用URP/Lit、SSAO，实机影响未验）。6个Mac原生组件均包含arm64+x86_64。双包与完整M5验收工具包在 `Releases/p0.5.0/`，manifest记录精确SHA、字节数与未验项；首次GitHub LFS上传因仓库额度耗尽被拒绝（历史记录0/3）；此渠道阻碍已按本轮用户批准改用发行附件解决。原本地候选提交940b8fa保留，三个ZIP仍完整，不将缺对象指针推送为完整交付。源码967f309已正常推送并从新目录网络克隆，Git对象检查通过。用户确认Mac设备为macOS26.6.1/Apple Silicon M5；尚无远程连接或已执行结果。

Windows新进程检查点续玩通过：PID29584，从本地ZIP全新解压，恢复旧进程检查点并提交324分，完整状态/幂等一致、真实渲染，正常关闭退出0；限定检查不是第二次全压力通过。另一次延长回放step121发生文件替换I/O故障，active/backup/tmp保留；独立复现backup锁定得到同样报错，释放锁RetrySave后与原候选完整状态/RNG一致，重复命令不重抽。独立回归539/539。原占用者未知，失败未删除。

当前待验：Mac原生arm64/Metal/输入/压力/ditto封装、两向跨平台存档、真人体验。M5工具包已含当前Mac包、真实Windows检查点和对照轨迹，可直接执行；未代签Mac结果。整个双平台版本未ACCEPTED。生产代码冻结，本轮启动的构建Editor和验证Player已退出；全部本轮生产与review文件锁已释放。用户已在2026-10-30明确批准发行附件替代，上传与完整下载校验已完成。M5可直接使用本地工具包执行并回传报告，实际Mac结果回来后完成余项。

源码与独立审查/交付记录已推送main（文档证据提交61eb79a），并在先前全新网络clone内实际拉取、Git完整性检查和空源码差异核验通过；证据 `evidence/v05/delivery/remote-documentation-restore.json`。这不包含远程ZIP恢复。三个完整ZIP目前是工作区明确保留的未跟踪交付件，原含LFS指针的本地候选940b8fa保存在 `codex/v05-lfs-candidate`，作为历史本地备份；当前正式下载渠道已改为GitHub预发布附件。独立阶段复核见 `evidence/v05/review/DELIVERY_REVIEW.md`。

**2026-10-30后续交付已完成：** 按用户明确授权将LFS替换为GitHub Release附件，三个完整ZIP已共同发布于 [p0.5.0-rc.1](https://github.com/XDwudi/game2/releases/tag/p0.5.0-rc.1)。3/3附件state=uploaded，GitHub digest与冻结SHA一致；实际从远程全量下载到新目录，大小/SHA/CRC均通过。下载所得Windows包从全新解压路径启动（PID34012），恢复旧进程检查点、提交324分、完整状态/幂等与渲染检查通过，正常退出0。未重复执行完整180秒压力，原Player02证据仍绑定同一二进制。新任务契约 `docs/tasks/P0-V05-RELEASE-ASSETS.md`；证据 `evidence/v05/delivery/github-release/`。本次附件交付完成，不代签Mac原生或整个游戏ACCEPTED。

## 2026-10-30 接手阅读记录

本轮用户要求先读取并了解项目，稍后再开发。已读取引用对话 `6ae0da64-8bb0-83ea-ba2c-d437fd0f439d` 及其两份 v0.5 变更附件、完整规格正文与规则/事务/随机数合同、实施契约、质量流程、源码入口、资产说明和独立技术/发行复核。当前工作树 HEAD 为 `2db287a`；游戏源码、项目设置、包依赖和美术相对冻结源 `967f309` 无差异。三个发行 ZIP 仍为原有未跟踪交付件，本轮保留原状。

本轮只读静态核对：生产配置与规格附录A逐项相等，黄金集与附录B逐项相等，两者SHA与发行manifest一致；实际配置为24关、40控制器、7道具、4服务、7骰强、12可升级牌型、schema3。读取现存NUnit XML确认最终554/554与24/24记录，并查看既有Windows正常/最大容量截图；这些是既有证据的读取，未重新运行Unity测试、Player、Mac验证或远程下载，不产生新的运行验收结论。

文档口径差异已识别：`AGENTS.md`、`QUALITY_GATES.md`、`TOOLCHAIN.md` 开头仍描述v0.4/首轮Windows；`tasks/P0-PLAYTEST.md` 仍写10–20分钟，v0.5规格目标为40–75分钟；准备度、Mac转交及较早复核中的LFS待办属于渠道变更前记录。后续分别以v0.5规格/实施契约、最新STATE和 `tasks/P0-V05-RELEASE-ASSETS.md` 的已授权发行附件渠道为准。本轮不改原样规格或历史证据，下一次涉及这些文档的任务需同步适用说明。

验收状态保持REVIEW：Windows技术限域通过；Mac原生/Metal/最终封装、双向跨平台存档和真人体验仍未完成，Mac shader警告与已记录I/O故障的证据边界保留。本轮未启动Unity/Blender、未取得或新增生产写锁，仅更新本状态记录。下一步等待用户给出开发目标，在现有v0.5工程增量实施，开工时重新检查相关工具与验证条件；不把本次阅读当作新版本开发或整版本ACCEPTED。

以下为 **v0.4 历史交付**：P0-001 已完成技术返工，处于 REVIEW（人工体验待验）。其独立结论见 `evidence/review/FINAL_REVIEW.md`；不能把技术通过写成真人体验、美术风格或商业发布批准。

## 运行与权威输入

- 本机启动：`Builds/Windows/DiceCraft.exe`；便携包：`Builds/DiceCraft-P0-Windows.zip`。完整解压并保留Data目录和DLL。
- 交付入口：`docs/DELIVERY.md`；操作/存档/构建：`DicePrototype/README.md`；原始证据：`evidence/README.md`。
- 原始MD/Word原样保存在 `docs/specs/`，SHA见source_manifest；MD配置 p0.4.0 / save schema 2 为权威。原聊天只作背景，没有覆盖v0.4。
- 本轮Windows x64，Unity 6000.6.7f1 URP/uGUI/TMP/Input System，Blender 5.2.3 LTS。六关、38内容和所有冻结规则按策划实现。长期PC/iOS/Android意图保留，移动端未验收。

## 最终技术证据

- 代码：`f060098533d26e99e7eba7d0360ecfea78cbe517`；build10，0错误/0警告，buildGuid `ee0c4c6ab89e41008cade950261da73a`，Runtime MVID `25bd34a0-8ad3-40f3-acb3-097ef4cd6fab`。
- EditMode08 **341/341**，NUnit `nunit-20261029-024239.xml`；PlayMode12 **20/20**，NUnit `nunit-20261029-025518.xml`。最后修改只涉及GameApp UI布局；341项覆盖源未变，经独立PDB核对合理复用，UI20项实际重跑。
- 规则含原52黄金×18字段、概率/配置、114事务、11真实存档与16帧调度边界；独立计分解释3072组合、附录C全部70ID及38项内容/源资产映射通过。完整源码/测试/构建绑定见独立评审。
- Player07：`evidence/runs/player/player-20261029-025732-31091505`。非Debug种子20261032、97合法命令六关完成，得分208/424/528/884/1250/1908；逐步规则/显示/磁盘一致，31次真实动画落地通过。种子经过搜索，不是玩家胜率证据。
- 720p/1080p/1440p实际截图覆盖普通流程、10骰/7栏/10控制器/5道具、永久/当前/有效分层、详情、商店与逐步公式。可编辑Blender/FBX、两动作、38SVG/PNG、12点阵、10音效已交接并实测集成。风格和听感仍由用户/真人判断。
- 1080p最大场景连续 **180.0146秒**，10,750完整帧。原LateUpdate帧间隔P95 **16.6807ms** 满足冻结≤16.7ms；平均16.7440ms（约59.72FPS），最大24.5388ms。MainThread P95 16.9783ms；FTM开始/Present/完成P95 16.9825/16.9369/16.9452ms，不能当成物理scanout。
- GPU P95 0.23552ms、覆盖98.52%；UI覆盖100%、P95 0.0066ms；GC P95 56,280B、最大3,519,296B。Unity错误、拒收黑图、采样计时警告、帧记录扩容均0。没有删掉慢帧或把缺失GPU值补零。
- 真实生命周期检查覆盖重复安装/停止、同帧重装、宿主实际销毁和原生帧率恢复。focus/pause为实际组件回调注入，OS切窗未实测。失焦不忙等空转。

## 保留的限制和失败来历

原Player04/05分别P95 23.5467/18.3322ms失败。Player06原探针虽exit0，但Present/Complete约18.75ms，协调者没有放行。最终在每次Refresh完成已排队Canvas/TMP布局，原pacer、采样点、阈值、压力日程均不变；独立比较确认899组旧刷新长短摆动消失。全部旧报告、失败日志与截图保留。

长历史事务仍有少量慢帧和约3.5MB分配峰值，没有声称全部帧≤16.7ms；测试机器为Ryzen 9 5900X/RTX 3080/约64GB内存。其他硬件、物理显示延迟、长期功耗/温升尚未测。后续扩内容或平台须重新验收。

真人5–8名未参与设计者、每人至少2局 **未执行**；已准备 `docs/tasks/P0-PLAYTEST.md`。10–20分钟局长、难度节奏、误锁理解、购买价值与乐趣需实际玩家反馈。AI不代签体验，不自动进入量产或发布。

## Git与交接

origin为用户指定 `https://github.com/XDwudi/game2.git`，作者XDwudi / lxd199541@126.com。源码、最终文档和脱敏证据已推送main；包清单与独立交接复核随最终交接提交。代码最后变化为f060098，后续文档/证据提交不改变构建。`evidence/delivery/verification-binding.json`绑定规格、配置、NUnit、实际EXE/DLL和运行CSV。

便携包84,571,347字节，含313个运行文件、说明和字体许可，ZIP CRC通过。SHA-256：`d0bf25b18326a9a02f28326be1151895768bce22d5ad1c9ffa9e9eddbaa0cbde`。包清单 `evidence/delivery/windows-build-manifest.json` 绑定干净源快照821e863；该提交只在已验收代码之后增加文档/证据。最终交接独立核对见 `evidence/review/DELIVERY_REVIEW.md`。

源工程、可编辑美术、配置和测试证据入Git；Unity缓存、完整构建、个人存档、原始含账户参数Editor日志不入Git。发布日志仅做必要脱敏，原/发布SHA保留。构建包包含字体许可。

## 文件锁与下一步

生产文件已冻结，无活动Unity/Blender写入者。本任务启动的Editor和验证Player均已退出；没有停止其他项目的进程。各子agent生产写入锁释放，独立评审只保留证据输出。

下一步由真人使用当前构建完成试玩工作表，再按真实问题决定修复或设计变更。已确认的玩法输入无需重复补填；普通缺陷可沿现有测试、构建和独立复核流程继续。
