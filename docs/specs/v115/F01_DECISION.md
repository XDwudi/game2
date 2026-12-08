# V1.1.5 复核发现 F01 的决定

2026-12-08。独立复核第一轮（[报告](../../../evidence/v115/review/round1-d8f2debd.md)，冻结 `d8f2debd`）的 F01：V115-D04 写着旧结构的存档“清除并提示”，冻结版本静默清除，双窗 PlayMode 也断言没有提示。

协调者问：“升级时旧的进行中存档是否照 V1.1 的规则继续静默删除？”选项“Keep silent”（维持静默，改正方案文字）与“Add a notice”（主菜单加一次性提示）。用户答复 **“Keep silent”**。

## 决定

- 升级后，配置版本或存档结构不同的进行中对局照 V1.1 G6 处理：删除，不提醒，主菜单显示“暂无存档”。正式记录（历史最高单手、`highestDifficultyCleared`）保留。
- 代码与测试不改。现有守护用例 `PLAY_V11_OLDSAVE_IncompatibleSaveIsRemovedWithoutReminderAndMenuShowsNoSave` 与 V1.1 改名的两条存档 EditMode 用例（[V1.1 RULES_DELTA](../v11/RULES_DELTA.md) 第 278、282 行）继续生效。

## 依据

- 用户 2026-11-16 的 V1.1 指令第 5 条，读法与目标 G6、做法 §4.5 见 [V1.1 DEV_PLAN](../v11/DEV_PLAN.md)：“版本更新后，不兼容的旧档自动删除，不再提醒”。
- V1.1.1 起各版方案沿用“清理并提示”的写法。V1.1.1 的 A23（[RULES_DELTA](../v111/RULES_DELTA.md) 第 502 行）已裁定“并提示”不准确、以现行行为为准，后续版本的方案仍照抄了旧写法。V1.1.5 方案是协调者起草的，同样抄错。

## 勘误

以下四处改为“清除、不提示（V1.1 G6）”，每处标注“勘误 2026-12-08”并链接本文：

| 文件 | 位置 |
| --- | --- |
| [UPDATE_PLAN.md](UPDATE_PLAN.md) | §1.3 版本身份；§5.4 存档；验收表 V115-D04 |
| [RULES_DELTA.md](RULES_DELTA.md) | §8.3 会话与存档 |

[UPDATE_PROPOSAL.md](UPDATE_PROPOSAL.md) 是已被方案取代的提案稿，不改。以往版本已发布的说明不改。V1.1.5 的发行说明草稿写的是“读档时会清理旧版本的进行中对局；正式记录保留”，与决定一致。

## 影响

- V115-D04 按勘误后的文字重新复核（独立复核第二轮）。
- 规则、数值、存档结构、测试都不变。
- 黄金文件 `GoldenScoresV115.json` 与 `evidence/v115/rules/golden-provenance.json` 记着两份方案文件的 SHA-256，勘误后用 `tools/v115_golden.py write` 重生成。差异只有这两个输入散列和派生的黄金散列，2,582 个用例逐字节不变；`check`、`tests.test_v115_golden`、`tests.test_v115_config` 通过。
