# V1.1.4 冻结版本独立只读复核报告

**规格符合性：通过本次预发行独立复核。** 已核对 §14 全部 49 项。由复核者负责的 41 项通过。其余 8 项由用户判定，其中 5 项已有 CP1 签署，D09、S08 尚有推广后的体验判断，R06 留待预发行后试玩。附录 A 点名的 14 张卡均已逐张核读。

**制作质量：通过。** 上轮黑金按钮缺字和商店纸边残字均已在本次冻结实图及 Windows 成品中复验关闭。后续出现的完整容量行和“道具”被误隐问题也已关闭。本轮发现一项可复现的取证夹具缺陷，影响 140 张悬停图的背景，对卡文首句的验收无影响。当前冻结提交满足 §13.4 进入 `p1.1.4-rc.1` 预发行的独立复核条件。[冻结与发布契约](E:/agent_workspace/gpt/game2/docs/specs/v114/DELIVERY.md)

| 项目 | 记录 |
|---|---|
| 日期 | 2026-12-04，美国东部时间 |
| 冻结版本 | `codex/v1.1.4`，`529cc34b198bb70c1293716e8f128985e4f64547` |
| 复核者 | V1.1.4 冻结版本独立只读复核（Codex 会话 01a23696-8f1a-79c0-9244-968e11b42424） |
| 实施方 | Codex 主开发会话 `01a232a3-5a81-7461-9fe0-07ea353d2963` 及其 `/root/dice`、`/root/scaling`、`/root/text` 协作会话 |
| 独立性 | 本会话及只读核查助手均未参与实施。主审亲自打开原始 PNG、核读卡文、对照成品画面并作出两项结论。全程未修改项目、证据、提交或审批记录。 |
| 版本绑定 | Unity `6000.6.7f1`。配置 SHA-256 为 `a8808ca509b9b60da8ce9ce4e2b21f1506f5117d9e66afe885dbb367587ccad8`。总索引与门禁的 SHA-256 分别复算为 `f7b96d47e68b60d3417718bd88112a0a0d5c43a10ec1b091fc1b1a2fc35a8cc6`、`a6f6f2df0023048443d447a9ee7b62ee9cfadf26d9776a5d69ffa329179831fb`。[总索引](E:/agent_workspace/gpt/game2/artifacts/cache/v114/production/freeze-529cc34b-issues/independent-review-inputs.json) · [构建门禁](E:/agent_workspace/gpt/game2/evidence/v114/unity/build-gate.json) |

## 原图复验与本轮发现

**F1 · 黑金高亮操作键，关闭。** 亲自打开黑金 720p、1080p 的 `actions/05-locked` 和 `06-unlock`。提交键可读出“回车”，免费撤回键可读出“撤回”，“回”的内外笔画可分。在 Windows 解压成品第 09 张锁骰图中，“提交 3 颗 [回车]”也完整。字体变更仅将黑金标题字的 U+56DE 转到已有实体粗体回退。[成品锁骰原图](E:/agent_workspace/gpt/game2/evidence/v114/replays/final/deco/09-play-locked.png) · [720p 冻结证据](E:/agent_workspace/gpt/game2/artifacts/cache/v114/production/freeze-529cc34b-issues/player-review/f1-1280x720.json) · [1080p 冻结证据](E:/agent_workspace/gpt/game2/artifacts/cache/v114/production/freeze-529cc34b-issues/player-review/f1-1920x1080.json)

**F2 · 商店选择纸边缘残词及完整词误隐，关闭。** 逐套对照六份 Windows 成品回放的第 14、15、16 张原图。普通货架上“一直生效”四字完整，打开指定升级或自选改造时整句收起，纸边无残笔。“升级与服务”和下方容量行保持完整。另查双窗正式测试的同种子关窗原图，两个选择器各自关闭后货架文字恢复。[成品普通货架](E:/agent_workspace/gpt/game2/evidence/v114/replays/final/swiss/14-Shop-normal.png) · [指定升级](E:/agent_workspace/gpt/game2/evidence/v114/replays/final/swiss/15-study114.png) · [自选改造](E:/agent_workspace/gpt/game2/evidence/v114/replays/final/swiss/16-custom-upgrade114.png) · [开关纸四态原件索引](E:/agent_workspace/gpt/game2/artifacts/cache/v114/production/freeze-529cc34b-issues/development-readers/f2-formal/summary.json)

- **瑞士 1366×768 的“2233”**在普通货架四字均有墨，打开两种纸面时整词收起。瑞士 1080p 的同词有空间完整显示，在两种纸面下均保留。默认 1080p 的“卡牌栏位 0/5 · 共 0/10 张”也完整可读。[瑞士 1366 指定升级原图](E:/agent_workspace/gpt/game2/artifacts/cache/v114/resolution/after/freeze-529cc34b-swiss/1366x768/11-study.png) · [默认 1080p 自选改造原图](E:/agent_workspace/gpt/game2/artifacts/cache/v114/resolution/after/freeze-529cc34b-default/1920x1080/12-custom.png)
- **瑞士 1600×900 货架轻摆时的“道具”**在原出错姿态的修复证据中两字均有墨，本冻结正式矩阵也完整保留。另核 2560×1440 纸边的“道具 0/2”。逐项对照旧冻结，56 处原误隐文字全部恢复。新冻结双窗四态共 48 个场景、1,477 组词，贴边字形的严格像素比对差异为零。原轻摆故障角度的开发专项保留独立来源。[故障姿态与修复原件](E:/agent_workspace/gpt/game2/evidence/v114/review/rework-876534eb.json) · [本冻结六主题十一档对照](E:/agent_workspace/gpt/game2/artifacts/cache/v114/production/freeze-529cc34b-issues/development-readers/matrix-review/verification.md)

**F3 · 附录 A 指定卡文的逐卡取证，关闭。** 亲自核读 C05、C07、C36、C37、C40、C73、C84、C85、C97、C110、C111、C116、C138、C146 在六种浮窗主题、两档尺寸下的 **168 张实际悬停原图**。包括 C07 的首次提交条件、C40 的例子、C85 的牌型条件在内，签署首句中的限定词、数字和末字均可读。336 张隐藏／还原对照帧覆盖 3,612 个字形、306 行，实墨高度在 720p 为 14–16 px，在 1080p 为 16–20 px。C116 保留用户指定的签署文案。普通首领可发骰，第 24 关最终首领直接结算，两条对应 EditMode 用例均通过。[附录 A §3](E:/agent_workspace/gpt/game2/docs/specs/v114/CARD_FACE_TEXT.md:190) · [十四卡原图入口](E:/agent_workspace/gpt/game2/artifacts/cache/v114/production/freeze-529cc34b-issues/fourteen/index.html) · [C116 用户决定](E:/agent_workspace/gpt/game2/docs/tasks/P0-V114.md:19)

**本轮发现 Q1 · 十四卡夹具中，五种非默认主题的商店背景沿用默认配色。** 影响 140 张原图。复现时打开黑金 C116，提示纸是黑金主题，货架表头仍为蓝绿，“下一关”仍为默认黄 `RGB(243,186,88)`。同窗正式黑金商店的按钮为酒红 `RGB(158,28,34)`。夹具先画出默认商店，再以 `ApplyTheme11(theme,false)` 切换主题，已有货架未重绘。玩家设置入口会刷新整页，六主题正式 W4 悬停图与成品货架也呈现各自的配色。故这 140 张图可证明相应主题浮窗自身的字形、边界和首句，不能单独证明它与完整同主题货架的组合观感。该缺陷定位在取证夹具，未在玩家入口复现。[黑金 C116 夹具原图](E:/agent_workspace/gpt/game2/artifacts/cache/v114/h14/529cc34b/deco/1280x720/20261204T150153175Z/C116-on.png) · [同窗正式黑金商店](E:/agent_workspace/gpt/game2/artifacts/cache/v114/resolution/after/freeze-529cc34b-deco/1280x720/10-shop.png) · [夹具调用](E:/agent_workspace/gpt/game2/DicePrototype/Assets/Game/Tests/PlayMode/V114Cp1PairPlayModeTests.cs:315) · [玩家入口](E:/agent_workspace/gpt/game2/DicePrototype/Assets/Game/UI/GameApp.Screens16.cs:61)

## §14 全部 49 项

以下编号均带 `V114-` 前缀。机器完整覆盖包括六主题双窗 **1,044 组相册配对**，以及六主题 × 11 档 × 15 页的 **990 张分辨率原图和对应测量**。主审另在两个原生尺寸打开骰池、锁骰、八态图例、封面有／无存档、四种卡面、商店选择器、操作栏和拖动原图。瑞士 C45 在 720p 按紧凑版式省略短句、1080p 两行均在框内。默认战利品的三条特制骰说明可读。六主题两档的 12 张 `drag/02-moving` 均能辨认被拖卡、让出的空格，以及“提交栏 3→4格”“百变模仿→深蓝”两行反馈。其余矩阵页以原件绑定、测量复算和针对性抽查验收。[验收原文](E:/agent_workspace/gpt/game2/docs/specs/v114/UPDATE_PLAN.md) · [逐项测试入口](E:/agent_workspace/gpt/game2/docs/tasks/P0-V114-verification.md) · [冻结相册](E:/agent_workspace/gpt/game2/artifacts/cache/v114/production/freeze-529cc34b-pipeline/gallery/index.html) · [十二份拖动原件](E:/agent_workspace/gpt/game2/artifacts/cache/v114/production/freeze-529cc34b-issues/player-review/drag12.json)

| 编号 | 结论 | 冻结结果 |
|---|---|---|
| D01、D02、D03 | 通过 | 双窗每档 30 组骰子投影，最低顶点、遮挡、提交栏 ≥6 单位间隙合格。静止骰接触阴影贴底。 |
| D04、D05、D06 | 通过 | 黄金面连相邻半倒角的金色覆盖达 80% 门槛。五种底材的完整骰点都有可辨红蓝，按含外圈的实绘骰点量，最低对比约 3.028∶1。单取珐琅中心有 19/60 低于 3∶1。世界层与界面层玻璃中心的背景贡献均达 25%。 |
| D07、D08 | 通过 | 十轮换主题后缓存与重绘结果相符。减少动态时黄金高光静止，固定截图相位的两次画面像素相同。 |
| D09 | 用户项，部分已签 | CP1 已签默认骰子画法。六主题八态原图已齐，各套识别度仍由用户判断。 |
| D10 | 通过 | 七份 CSV 共 2,520 个前台采样帧。默认 1080p、DX11 编辑器中，冻结全窗相对历史基线的 P50 差为 −0.0042 ms，P95 从 1.7381 降至 1.7062 ms。同机旧／新／旧交替采样的最大 P50 退化为 +0.0636 ms，低于 +0.5 ms 门槛。[原始帧、配置与复算器](E:/agent_workspace/gpt/game2/evidence/v114/performance/529cc34b/README.md) |
| M01、M02 | 通过 | 三骰在盘底四边形内，两张正面牌互不相交，卡与骰互不相交。六主题、双窗、有／无存档共 24 组封面测量，2,436 个字形，最低实墨对比约 4.574∶1。 |
| M03 | CP1 已签 | 用户已接受默认托盘构图。推广原图保持盘、牌与三骰的层次。 |
| C01、C02 | 通过 | 四尺寸卡面、三档稀有度、有／无附魔、单／双角标的边界和交叠检查通过。150 个 ID、`faceValue`、`faceText` 对应配置，短句最长 16 个 Unicode 码点。 |
| C03、C04、C05 | 通过 | 16 个成长计数在对局、构筑图块、悬停、结果中一致，另有实际提交后的变化。四入口共用卡文和实例值，细则最多三条，无空行。详情左卡与货架同款，价格只出现一次。 |
| C06、C10 | CP1 已签 | 用户已接受默认卡面可读性、悬停文字与拖放反馈。 |
| C07、C08、C09 | 通过 | 折线 30 帧的抓点偏差 ≤2 单位，随指针移动的是完整卡面。2／7／10 张卡的让位、落点、排外／Esc／右键取消和命令顺序通过。容量与模仿目标提示和 `Session` 报价一致。 |
| P01、P02、P03、P04 | 通过 | 指定升级先选后扣款，自选十项一屏、禁购原因与两颗前后骰可见。每窗最多一个强调按钮。四个选面入口、单／双面交易及取消通过。纸边文字见 F2。 |
| P05 | CP1 已签 | 用户已接受两个选择器的默认布局。 |
| A01、A02、A03、A04 | 通过 | 六态三个主按钮位置固定，最多一处强调。掷骰位十连击未触发锁定或提交。可用态、快捷键与会话一致。720p 四处点击区均 ≥40 px，标签单行。黑金高亮字形见 F1。 |
| T01、T02 | 通过 | 术语检查覆盖 139 个文件、3,599 条字符串，违规和失效例外均为零。严格文字复核涵盖 54 个生产来源、64 行变更登记、4,039 个配置字段及 818 个目录字段，未决为零。[术语结果](E:/agent_workspace/gpt/game2/artifacts/cache/v114/production/freeze-529cc34b-text/glossary.json) · [文字差异复核](E:/agent_workspace/gpt/game2/artifacts/cache/v114/production/freeze-529cc34b-text/t02/review.md) |
| T03 | CP1 已签 | 已核三表，即 150 张卡面表、逐卡细则表、界面文案改动表。签署日期为 2026-12-02。[三表签署](E:/agent_workspace/gpt/game2/docs/specs/v114/CP1_DECISION.md) · [细则及界面文案表](E:/agent_workspace/gpt/game2/docs/specs/v114/TEXT_CHANGES.md) |
| S01、S02 | 通过 | 旧字号偏好在启动时清除，设置项移除，冻结代码无 `UiKit.FontScale` 或 `Large11`。抽对冷启动和抽屉用例，字号断言迁移已登记，原有输入、存档和布局检查保留。 |
| S03、S04、S05 | 通过 | 66 窗设计面居中、遮罩覆盖。47,932 条可见文字、50,004 行实墨最低 13 px。跨尺寸骰子相对大小在 1% 容差内，骰子、边角按钮和卡牌共 264 个命中检查通过。 |
| S06、S07 | 通过 | 74,976 条贴图观测中，缩小超过两倍而缺 mip 的为零；342 条放大观测均有处置。默认 720p、768p、900p、1440p 的面板、按钮、卡框墨线过渡均 ≤2 px。 |
| S08 | 用户项，部分已签 | CP1 已签默认方案。720p、1080p、1440p 的实际观感留给 CP2。黑金 3440×1440 商店两侧铺的是近黑主题底色，肉眼桌纹很弱。4K 与超宽均为编辑器离屏观测。 |
| R01 | 通过 | 三份 NUnit 与冻结发现名单逐名匹配。EditMode 7,642/7,642，1080p、720p PlayMode 各 555/555，零失败、零跳过。规则／会话／表现宿主分别通过 4,294／643／2,573 项，Python 718 项。9,801 个门禁文件和五组程序集的 363 个 PDB 源文档散列相符。[冻结门禁及原始报告](E:/agent_workspace/gpt/game2/evidence/v114/unity/build-gate.json) |
| R02、R03 | 通过 | 相对 `cd0dd745` 的规则字段差分为空，存档结构仍为 10。黄金含 2,311 个计分样例、8 个货架项、13 个解锁项；两个文件各 11,038,282 字节，唯一差异是零起偏移 49 的版本数字 `3→4`。`Core/Session` 无差异。运行时 `Core/Rules` 涉及两个文字 DTO 字段、契约注释、版本与文字校验，原短文 28 码点上限保留。离线规则宿主另改报告路径及输出目录创建。[配置与黄金复核](E:/agent_workspace/gpt/game2/artifacts/cache/v114/production/freeze-529cc34b-text/rules.json) |
| R04 | 通过 | Windows 成品新目录解压后，六主题按种子 5000 逐套回放。每套 238 条轨迹命令含新局，播放器执行其余 237 条，各 31 幅原图、日志错误零。六套终局均为轨迹规定的第 12 关 `RunFailed`。[成品回放索引](E:/agent_workspace/gpt/game2/evidence/v114/replays/final/index.json) |
| R05 | 五项通过 | 分项结果见下表。 |
| R06 | 待用户 CP2 | 预发行后由用户实际试玩并记录平台、窗口和体验结论。 |

### R05 五项分核

| §12.4 项 | 本冻结结果 |
|---|---|
| 1 · N1 特制骰说明 | 双窗真实选关、结算、领取及候选骰生成通过，含并列、数量不足、满员替换与鎏金例外。默认战利品三条实际画面可读。 |
| 2 · N2 表现宿主 | 工程引用实际存在的 `V113GoldenTests.cs`，本次表现宿主有 2,573 条通过结果。 |
| 3 · N6 临时场景 | 325 对场景与 `.meta` 有归档，325 个旧 GUID 在冻结跟踪文件复查中零命中。两个原生 BuildReport 均有 Bootstrap，未检出 `InitTestScene`。 |
| 4 · 悬停计时 | 已改用 `Time.unscaledTimeAsDouble`。原等待下限 0.2999 秒保留，真实指针干扰用例双窗均通过。 |
| 5 · N3 满池替换与缴械 | 双窗均实际确认买骰替换，核对实例、永久骰数与交易结果。缴械后按画布上的真实提交格数验收。 |

[R05 用例与原件导航](E:/agent_workspace/gpt/game2/docs/tasks/P0-V114-verification.md) · [1080p 原始 NUnit](E:/agent_workspace/gpt/game2/evidence/v114/unity/nunit-20261204-143729.xml) · [720p 原始 NUnit](E:/agent_workspace/gpt/game2/evidence/v114/unity/nunit-20261204-153958.xml)

## 成品身份、告警与验证边界

| 成品 | 原生构建 GUID | ZIP 字节数 | ZIP SHA-256 |
|---|---|---:|---|
| Windows x64 | `1ffa13d9ee484a248594d3bc5829a393` | 461,674,011 | `7a68a52b0f7cd53068c3db968c359b31b3d9d035f16bbc04144fabcac47df47f` |
| macOS Universal | `840995973d0d479ba2f230326c432497` | 502,059,300 | `046284341b756b468044ede4d338eda78863bb6d7563523c2e604fdc99629436` |

两个 ZIP 的 313／315 个成员逐项在内存解压并与收据核对。Mac 包内六个可执行文件均含 x86_64、arm64，12 个切片的签名页及资源封签匹配。两个平台分别将新旧原生 BuildReport 的 1,140 项插画按路径和 GUID 对照，每平台归属这些插画的打包字节从 2,271,835,136 降至 633,187,876，降幅 72.13%。[Windows 收据](E:/agent_workspace/gpt/game2/evidence/v114/packages/DicePrototype-p1.1.4-win-x64.zip.json) · [macOS 收据](E:/agent_workspace/gpt/game2/evidence/v114/packages/DicePrototype-p1.1.4-macos-universal.zip.json) · [双平台插画清单](E:/agent_workspace/gpt/game2/evidence/v114/packages/illustrations-529cc34b)

- **构建与运行告警。** Windows、macOS 构建均为零错误，各有 9、89 条告警。Mac 有四条来自实装骰体着色器，涉及面、UV 和高光输出可能未初始化；所查源码返回路径有赋值，Metal 最终表现仍欠真机证据。六份 Windows 播放器日志各有四条来自已停用的景深或 Panini 后处理通道，主相机关闭后处理，所查成品原图未见对应异常。[编译器原文及日志定位](E:/agent_workspace/gpt/game2/artifacts/cache/v114/production/freeze-529cc34b-issues/player-review/compiler-warnings.json)
- **首次失败与缺图。** 黑金 3440×1440 首次在 Unity 编辑器加载程序集时以 `0xC0000005` 退出，未取得游戏帧。相同冻结源和配置的单窗重试为 1/1，15 页原件齐全。初次崩溃的根因未确定。历史临时诊断另缺 1080p 25 处、720p 23 处，涉及 18 个不同用例；冻结 NUnit 和替代原图可定位，部分历史动画或字形复用的精确瞬间仍无法逐图重看。[崩溃与重试记录](E:/agent_workspace/gpt/game2/artifacts/cache/v114/production/freeze-529cc34b-issues/matrix-startup-crash/deco-3440x1440/recovery.json) · [缺图及替代证据逐项表](E:/agent_workspace/gpt/game2/artifacts/cache/v114/production/freeze-529cc34b-issues/MISSING-SLOT-CROSSWALK.md)
- **实际运行范围。** Windows 六主题成品运行由绑定到上述 ZIP 的播放器日志、轨迹和原图证明。主审在只读条件下复看这些原件，未另行启动播放器或代替用户试玩。macOS 已交叉构建并核验包内容，真机启动、Gatekeeper、Metal 画面未验证。移动端未验证。CP2 仍由用户在预发行后完成。[成品运行记录](E:/agent_workspace/gpt/game2/evidence/v114/replays/final/index.json) · [用户签署与试玩顺序](E:/agent_workspace/gpt/game2/docs/specs/v114/CP1_DECISION.md)