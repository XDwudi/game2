# 人工主导的 AI 游戏开发框架

**骰子构筑 V1.2 试玩候选版已发布。** 这一版让卡和卡更能配合：19 张卡有了搭档，红色和顺子各有了能翻倍的核心；阶梯骰组换了骰子，提交栏多 1 格；除标准外的六套骰组，打完首领关后商店有 1 格只卖用得上的卡，卡牌栏位相应收紧。**规则变了，旧版本没打完的对局不能接着打**，请先在旧版打完；通关和无尽记录会保留。

[Windows x64 · 406.67 MiB](https://github.com/XDwudi/game2/releases/download/p1.2.0-rc.1/DicePrototype-p1.2.0-win-x64.zip) · [macOS Universal · 413.94 MiB](https://github.com/XDwudi/game2/releases/download/p1.2.0-rc.1/DicePrototype-p1.2.0-macos-universal.zip) · [预发行页](https://github.com/XDwudi/game2/releases/tag/p1.2.0-rc.1) · [安装、存档和校验值](docs/specs/v12/RELEASE_NOTES.md)

这套框架由人决定游戏创意与体验，AI 在明确的任务、专业工具和验收要求下制作。当前原型使用 Unity 6000.6.7f1，配置版本为 `p1.2.0`，存档结构为 14。玩家可从主菜单或暂停菜单切换六套主题。桌面目标为 Windows x64 和 macOS Universal，移动端待验证。[当前状态](docs/STATE.md) · [版本开发方案](docs/specs/v12/DEV_PLAN.md)

核心约定：按阶段验证风险，先做可玩的原型，再做达到目标品质的代表性片段，最后扩大生产。AI 交付必须有可检查的成果与证据；质量不由工作时长、token 数或 agent 数量决定。

当前采用质量优先的小批次流程：一次可以只交付很少内容，先把规格、系统交界、专业工具和样例验证清楚，减少可避免返工。参考 CCGS、BMad Game Dev Studio 与 Superpowers 的源码研究及具体取舍已保存；未照搬它们的全部默认规则。

## 当前原型

当前候选标签为 `p1.2.0-rc.1`，源码冻结在 `fbf637a0b`。自动化测试、六套主题各 11 档窗口、Windows 解压包 14 局回放及独立复核均通过。Mac 包含 Intel 和 Apple 芯片两种架构，使用临时签名，尚未在真机验证启动、Gatekeeper 和 Metal 画面。两包在公开前已完整回下载校验。等待用户试玩。[下载验证](evidence/v12/delivery/verified-p1.2.0-rc.1.json) · [独立报告](evidence/v12/review/final.md) · [冻结、构建与发布步骤](docs/specs/v12/DELIVERY.md) · [V1.1.9](https://github.com/XDwudi/game2/releases/tag/p1.1.9-rc.1) · [V1.1.8](https://github.com/XDwudi/game2/releases/tag/p1.1.8-rc.1) · [V1.1.7](https://github.com/XDwudi/game2/releases/tag/p1.1.7-rc.1) · [V1.1.6](https://github.com/XDwudi/game2/releases/tag/p1.1.6-rc.1) · [V1.1.5](https://github.com/XDwudi/game2/releases/tag/p1.1.5-rc.1) · [V1.1.4](https://github.com/XDwudi/game2/releases/tag/p1.1.4-rc.1)

### V1.1 历史候选版

V1.1 试玩候选版提供 Windows x64（886.5 MiB）和 macOS Universal（925.0 MiB）。macOS 修复包 r2 已补齐签名中的七份字体许可与说明文件。如果先前下载的版本提示「已损坏」，请重新下载。两种 Mac 架构的代码和应用签名已逐项核对，Finder 首次启动待验证。Windows 包已在全新解压目录逐套运行六种风格，共 174 张实机图。[下载 macOS 修复包](https://github.com/XDwudi/game2/releases/download/p1.1.0-rc.1/DicePrototype-p1.1.0-macos-universal.zip?revision=2) · [p1.1.0-rc.1 发行页](https://github.com/XDwudi/game2/releases/tag/p1.1.0-rc.1)

V1.1 候选冻结提交为 `e7917cd0`。六套风格各有一张菜单托盘和六张首领奖励图。编辑器全量通过 2,482/2,482 项，1080p 和 720p 实机各通过 367/367 项，均零跳过。「白干」首领的关内提示与实际结算均取消过关奖励和剩余提交奖励，利息和卡牌收入各自列明。[36 项验收记录](docs/tasks/P0-V11.md) · [美术推广记录](docs/specs/v11/W23_REPORT.md) · [试玩说明](docs/RELEASE_NOTES_V11_RC1.md)

> 接力开发先读：[已开发内容总览](docs/GAME_OVERVIEW.md)（玩法、系统、工程、流程、现状一文看完）与 [内容与数值手册](docs/GAME_CONTENT_REFERENCE.md)（150 张控制器、39 个减益、道具、服务、关卡的全量表，由 `tools/handoff_doc.py` 从配置生成）。p1.0.0 的实测与可玩性分析见 [PLAYTEST_REPORT](docs/specs/v10/PLAYTEST_REPORT.md)（机器人 900 局通关 27%；没有真人试玩）。

- **v1.0 三关周期、首领减益与 50 张新控制器（p1.0.0，REVIEW）**：24 关改为 8 个“普通 → 高压 → 首领”周期；39 个首领减益，通关首领后商店里有免费战利品；关卡选择页与商店都能看本周期三关的目标、减益与战利品；控制器从 100 张增加到 150 张（提交顺序、随机生成、骰面长期养成、首领与高压、道具、金币、流派、构筑），另加 5 个道具、4 项骰面改造、3 项服务；目标分重新校准，终点 2000 万；62 张新卡面插画。规则见 [RULES_SPEC](docs/specs/v10/RULES_SPEC.md)，方案见 [DEV_PLAN](docs/specs/v10/DEV_PLAN.md)，强度、定价与体验分析见 [BALANCE_REPORT](docs/specs/v10/BALANCE_REPORT.md)，验收与独立复核见 [任务](docs/tasks/P0-V10.md)。EditMode 1920/1920，PlayMode 在 1080p 与 720p 下均 201/201；新卡计分与独立参考实现的 446 条样例逐字段一致；机器人 300 局通关率 29%；独立复核（规则、卡面）的发现与处理见任务文档。Windows 与 macOS 试玩包见 [GitHub p1.0.0-rc.1](https://github.com/XDwudi/game2/releases/tag/p1.0.0-rc.1)，源码分支 [codex/v1.0](https://github.com/XDwudi/game2/tree/codex/v1.0)。未做真人试玩与 macOS 实机验证。
- **v0.9 五十张新控制器与新机制（p0.9.0，REVIEW）**：控制器从 50 张增加到 100 张，新增成长值、再计一次、留池骰、投掷阶段、牌型倍率加值等机制；普通栏位 5 起步可扩到 7，货架 4 件；后段目标上调到终点 1500 万；51 张新卡面插画。规则见 [RULES_SPEC](docs/specs/v09/RULES_SPEC.md)，验收与独立复核见 [任务](docs/tasks/P0-V09.md)。EditMode 1411/1411，PlayMode 在 1080p 与 720p 下均 196/196；新卡计分与独立参考实现的 260 条样例逐字段一致；机器人 300 局通关率 26%。Windows 与 macOS 试玩包见 [GitHub p0.9.0-rc.1](https://github.com/XDwudi/game2/releases/tag/p0.9.0-rc.1)，源码分支 [codex/v0.9](https://github.com/XDwudi/game2/tree/codex/v0.9)。真人试玩、macOS 实机、性能专项、卡面美术复核未做。
- **v0.8 平衡性更新（p0.8.0，REVIEW）**：按用户 2026-11-14 的决定实施了 [平衡性方案](docs/specs/v08/BALANCE_PLAN.md) 里除免槽出现率以外的全部改动：目标曲线、利息、升级价格、28 张控制器的数值与价格、玻璃骰、半价回收等，完整清单见 [RULES_DELTA](docs/specs/v08/RULES_DELTA.md)。EditMode 1063/1063，PlayMode 在 1080p 与 720p 下均 192/192；机器人 300 局通关率 40%，后 12 关偏易（保留免槽的结果，备选数值见 [任务](docs/tasks/P0-V08-BALANCE.md) §5）。Windows 与 macOS 试玩包见 [GitHub p0.8.0-rc.1](https://github.com/XDwudi/game2/releases/tag/p0.8.0-rc.1)，源码分支 [codex/v0.8](https://github.com/XDwudi/game2/tree/codex/v0.8)；真人试玩、macOS 实机、性能专项、独立复核未做。模拟工具见 [balance_sim](tools/balance_sim/README.md)。
- v0.9 的原始提案（已被规格取代）：[CARD_PLAN](docs/specs/v09/CARD_PLAN.md)。
- **v0.73 商店、骰子样式、高分动画与查看骰子（rc.1）**：按 2026-11-12 的四张参考图，商店改为单页分区；骰子区分光滑 / 粗糙 / 黄金 / 玻璃等材质，锁定骰挂锁坐托盘；高分提交弹出三档分数牌；关卡内新增“查看骰子”，所有展示骰面的地方改为可拖动的立体骰子；界面统一为阶梯切角。玩法仍为 p0.6.0/schema4。Windows 与 macOS 试玩包见 [GitHub p0.7.3-rc.1](https://github.com/XDwudi/game2/releases/tag/p0.7.3-rc.1)，源码分支 [codex/v0.73](https://github.com/XDwudi/game2/tree/codex/v0.73)。EditMode 1035/1035，PlayMode 在 1080p 与 720p 下均 192/192；macOS 实机、性能专项、独立复核未做，风格待用户判定。详见 [STATE](docs/STATE.md)、[策划方案](docs/specs/v073/VERSION_PLAN.md)、[美术方案](docs/specs/v073/ART_PLAN.md) 与 [任务](docs/tasks/P0-V073.md)。
- **v0.72 高清简约美术试玩版（rc.2）**：界面件、桌面、字标与卡背重做为边缘干净的高清矢量质感，卡牌有呼吸与倾斜等常驻动画；rc.2 按试玩反馈重做了分数栏与计分板、收窄桌沿、统一圆角并加入读数反馈动画；玩法仍为 p0.6.0/schema4。Windows 与 macOS 试玩包见 [GitHub p0.7.2-rc.2](https://github.com/XDwudi/game2/releases/tag/p0.7.2-rc.2)，源码分支 [codex/v0.72](https://github.com/XDwudi/game2/tree/codex/v0.72)。EditMode 1018/1018，PlayMode 在 1080p 与 720p 下均 185/185；macOS 实机、性能专项、独立复核未做，风格待用户判定。详见 [STATE](docs/STATE.md)、[方案](docs/specs/v072/ART_SPEC.md) 与 [任务](docs/tasks/P0-V072-ART.md)。
- **v0.71 主界面与桌面背景更新**：按 Image2 主界面图重排纸质菜单、卡牌与真实骰子，并接入木沿/深青毛毡桌面。源码交付分支为 [codex/v0.71](https://github.com/XDwudi/game2/tree/codex/v0.71)，生成原图与提示词见 [MenuTable](ArtSource/Art071/MenuTable/record.json)，受影响验证见 [更新任务](docs/tasks/P0-V071-MENU-TABLE.md)。下方旧发行附件仍为41aface构建，不含这次界面更新。
- **v0.71 全量美术测试版已通过 [GitHub发行附件](https://github.com/XDwudi/game2/releases/tag/p0.7.1-rc.1)提供下载。** 冻结源41aface，71项内容插画与公共资源已统一；Edit1018/1018、Play182/182通过，Windows实跑完成，三个附件已完整远端下载校验，下载版新目录启动诊断通过。Windows性能/独占全屏仍有失败，Mac与人工待验；首批249d980三包仅为历史。参见 [STATE](docs/STATE.md)、[素材路径](docs/specs/v071/ASSET_MAP.md) 与 [交付说明](docs/DELIVERY_V071.md)。
- **历史 v0.7 诊断测试候选已发布，整版仍未验收通过。** [GitHub p0.7.0-rc.1](https://github.com/XDwudi/game2/releases/tag/p0.7.0-rc.1)提供Windows、Mac Universal与M5工具包；三附件已完整下载核验，Windows已做新目录隔离启动。1013项Edit、158项Play通过；Windows性能/原生显示、AudioMixer、Mac与人工待验。详见[交付说明](docs/DELIVERY_V07.md)和[STATE](docs/STATE.md)。输入见[美术开发规格](docs/specs/v07/ART_SPEC.md)，以下为历史版本。
- v0.6 诊断测试版已在 [GitHub p0.6.0-rc.1](https://github.com/XDwudi/game2/releases/tag/p0.6.0-rc.1) 提供Windows、Mac和M5验收工具包三个附件；已全量远程下载和新目录启动/存档恢复核验。797项EditMode、30项PlayMode及玩法/UI回放通过；Windows独占全屏、性能未通过，Mac/人工待验，整版未ACCEPTED。详见 [v0.6交付说明](docs/DELIVERY_V06.md)。
- v0.5 请看 [交付说明](docs/DELIVERY_V05.md) 与 [STATE](docs/STATE.md)；Windows、macOS与M5验收工具包已共同上传至 [GitHub预发布附件](https://github.com/XDwudi/game2/releases/tag/p0.5.0-rc.1)，三个完整下载均已核对SHA与ZIP完整性。用户已授权此渠道替代LFS。Windows 技术检查通过，Mac 实机待验。旧版 [交付说明](docs/DELIVERY.md) 和 `Builds/Windows/DiceCraft.exe` 仅为 v0.4 历史产物。
- [运行、开发与复现说明](DicePrototype/README.md)
- [权威 P0 v0.6 规格](docs/specs/P0_v0.6.md)与[实施验收契约](docs/tasks/P0-V06-IMPLEMENTATION.md)；当前表现层按 [v0.71 契约](docs/tasks/P0-V071-IMPLEMENTATION.md) 开发，本次全量范围见 [全量美术任务](docs/tasks/P0-V071-FULL-ART.md)，实际进度以 STATE 最新记录为准。
- [当前状态和剩余工作](docs/STATE.md)
- 本版最终测试与构建证据使用 `evidence/v071/`，全量美术与发行复核使用 `evidence/v071-full/`；开发图片/录制位于 `cache/v071/`、`cache/v071-full/`；历史 evidence/unity、evidence/runs、evidence/review 及分版本目录继续保留。失败记录保留，不能把历史失败或旧版本通过当作当前结论。

## 后续项目与阶段的通用流程

当前P0以已归档的v0.6规格和实施契约为准，不需要重复填写已确认输入。下面是新项目或新增阶段的框架入口。

1. 人工填写 [项目准备表](docs/PROJECT_BRIEF.md) 的首轮必填部分。未知内容保留 TBD。
2. AI 按 [前置质量流程](docs/QUALITY_FIRST_WORKFLOW.md) 整理当前系统规格、美术参照和交界场景；人工确认关键体验与方向。
3. 按 [工具与多端方案](docs/TOOLCHAIN.md) 选择路线，先验证最高风险假设和小规模工具接通，形成实际样例。
4. 用 [任务模板](templates/TASK.md) 定义交付与验收，完成 [开工准备度检查](templates/PREFLIGHT.md) 后制作。探索任务先冻结试验问题，无需提前知道结果。
5. 每轮按 [质量验收规则](docs/QUALITY_GATES.md) 验证、返工和记录，更新 [当前状态](docs/STATE.md)。

## 文件导航

美术制作入口：[美术风格总纲](docs/art/STYLE_GUIDE.md)（现行各层风格、色板、锚点集与待决项）、[标准化生产流程](docs/art/AI_ART_PIPELINE.md)（S0–S8、路线、审查清单、签署）与项目技能 [game-art-production](.agents/skills/game-art-production/SKILL.md)。插画经 [artgen](tools/art_gen/README.md) 调用本机 Codex 的 GPT 图像生成，自动核对参考图确实传入并生成一致性审查单；不代替人工风格验收。

| 文件 | 用途 | 主要维护者 |
| --- | --- | --- |
| [AGENTS.md](AGENTS.md) | AI 每次工作需要遵循的项目规则 | AI 维护，受用户意图约束 |
| [开发框架](docs/FRAMEWORK.md) | 阶段、分工、美术流程、多 agent 和返工机制 | 主协调者 |
| [前置质量流程](docs/QUALITY_FIRST_WORKFLOW.md) | 在正式制作前解决歧义、风险与质量参照 | 主协调者与人工 |
| [Agent 执行与交接](docs/AGENT_WORKFLOW.md) | 派工输入输出、依赖、双维度复核与变更追溯 | 主协调者 |
| [项目准备表](docs/PROJECT_BRIEF.md) | 人工填写愿景、体验、范围、平台与品质参照 | 人工主导 |
| [质量验收规则](docs/QUALITY_GATES.md) | 什么叫合格、如何举证、谁能验收 | QA 与人工 |
| [工具与多端方案](docs/TOOLCHAIN.md) | 工具候选、接通试验、跨平台边界 | 技术负责人 |
| [当前状态](docs/STATE.md) | 已知事实、未决定项、下一步与工作锁 | 主协调者 |
| [任务模板](templates/TASK.md) | 一项 AI 工作的执行契约 | 主协调者 |
| [资产模板](templates/ASSET_SPEC.md) | 美术资源规格与交付清单 | 美术负责人 |
| [验收模板](templates/REVIEW.md) | 证据、缺陷、独立复核与结论 | 验收者 |
| [试玩模板](templates/PLAYTEST.md) | 真人游玩问题、观察与设计反馈 | 人工主导 |
| [决策模板](templates/DECISION.md) | 策划确认、重要技术选择和变更记录 | 决策负责人 |

按需要使用的补充模板：[系统规格](templates/SYSTEM_SPEC.md)、[美术方向](templates/ART_DIRECTION.md)、[技术试验](templates/TECHNICAL_SPIKE.md)、[黄金样例](templates/GOLDEN_SAMPLE.md)、[追溯表](templates/TRACEABILITY.md)、[交接包](templates/HANDOFF.md)。这些模板不要求一次全部填写。

研究与实际检查：[开源源码研究](docs/research/OPEN_SOURCE_REVIEW.md)、[固定来源及许可](references/README.md)、[本地检查工具](tools/QUALITY_CHECK.md)、[框架验证记录](docs/FRAMEWORK_VALIDATION.md)。

## 当前可用程度

目前可以使用项目规则、任务模板，原有三个本地检查命令（来源副本、输入与产物快照、NUnit 报告），以及新增的 [PNG 美术完整性检查器](tools/ART_ASSET_AUDIT.md)。检查器有实际运行的负例测试；检查通过只代表覆盖范围内的结构与一致性满足，不代表游戏品质通过。

已下载三个参考仓库，选择性保留 35 份固定提交原文件及许可证。未启用上游插件或 hooks，游戏工程在 DicePrototype/，本项目已建立 Git 并接入用户指定 origin。真实运行证据和未验项以 docs/STATE.md 为准；尚未配置 CI 或执行三端验收，真人试玩需人工完成。

后续代码、资产和测试证据应放进版本控制。AGENTS.md 提供持久项目指导，但不能单独强制工具行为或替代独立验收。[官方说明](https://learn.chatgpt.com/docs/agent-configuration/agents-md)

## 可以直接使用的开工指令

> 阅读 AGENTS.md、docs/STATE.md、已确认的项目准备表及当前任务。先核对任务输入、依赖、验收条件和工具实际可用性。在已授权范围内自主实施，给独立工作分配子 agent，避免共享文件并发写入。依据验收条件提供真实构建、测试、视觉或试玩证据。失败时修复并重验；不能通过降低标准、删除需求或隐藏占位内容交付。涉及体验或风格取舍时，带可检查的方案交给我决定。最后报告通过项、失败项、未验证项和下一步，并更新项目状态。
