# W9 无尽首领结算时的手册

2026-12-19，基线 `daa6837d6`。按[规则 A31](RULES_DELTA.md)及 [M3 的 T-03、T-06、T-11](M3_NOTES.md)修复 E06，复查 E04。测试场景和分工沿用[通过 CP1 后的制作与交付](POST_CP1.md)。

## 问题与修复

无尽第 3 关达标后，若最后一颗永久骰在提交时破碎，对局记为通过 3 关、止步第 4 关。结算后继为 `EndlessEnded`，只保留第一组计划。在结算页打开手册的进阶规则会调用 `CycleView()`。旧代码提前读取第二组，在取首领减益时触发空引用。无尽第 1 关发生同类止步时，同组内的焦点也会提前一关。

[GameSession.cs](../../../DicePrototype/Assets/Game/Core/Session/GameSession.cs) 现在只在无尽结算后继为 `Shop` 时前推。终止结算保留刚通过的关卡和已有的首领计划，和点继续后的显示一致。主线显示、通关后的无尽入口商店、关卡生成、得分、随机流及存档格式均沿用原逻辑。

同时核对了 `ValidateEndless`、`PreviewStageSettlement`、`Continue`、`LeaveShop`、商店贿赂、结果页与手册的调用路径。结算预览读本关，止步结果读取 `endlessStoppedAt`。终止后继不进入商店，也不会执行下一关预览。

## 定向复现与验证

[V116EndlessSessionTests.cs](../../../DicePrototype/Assets/Game/Tests/EditMode/Session/V116EndlessSessionTests.cs) 增加一对 `V116_E06_BossSettlementShowsOnlyThePlannedGroup` 用例。沿用 M3 夹具设置达标分数，设置只剩一颗玻璃骰和一次提交机会。实际执行投掷、锁定、提交、结算存档回读与继续。检查提交前、结算中、回读后、继续后的组和焦点，核对首领减益、奖励及读取前后的状态散列。

| 种子 | 玻璃判定 | 结算与继续后的预期 | 修复前 | 修复后 |
| --- | --- | --- | --- | --- |
| 54 | 票 14，碎裂 | 无尽第 1 组全部通过，焦点第 3 关，无关卡抽取 | 空引用 | 通过 |
| 53 | 票 15，保留 | 无尽第 2 组已生成，焦点第 4 关，进入商店 | 通过 | 通过 |

Windows 本机 .NET SDK 10.0.403，使用项目会话测试宿主的 `Program.cs`、Unity 自带 NUnit 与 p1.1.6 配置，隔离目录 `artifacts/cache/v116/postcp1/endlessfix/`。加入测试后的原实现 E06 为 2/4（`before.json`），修复后 4/4（`after.json`）。另定向运行 E01 通关、E02 无尽入口、E04 首领结算进商店、E08 存读档各 1 项，4/4 通过。宿主使用 System.Text.Json。Unity 的 AtomicSaveStore 分支及最终签署以协调者的冻结版报告为准。
