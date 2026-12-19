# V1.1.6 解压包回放与 E07 配置差异

依据 [开发方案 §9.6、§10](DEV_PLAN.md)、[规则 13.1 A30](RULES_DELTA.md) 和 [CP1 决定](CP1_DECISION.md)。从 `c74948d1d` 继续。这里记录轨迹准备与核对方法。最终 Q03 需要冻结构建的真实 Windows 回放索引和日志。

## E07 的发布配置

基线是 V1.1.5 发行源码 `ad76e25c7f65a6156e31ab942a97bfde000feb8d` 的 `P0Config.json`，SHA-256 为 `3f9df7c1842c2140c9869ee7290f5ed03fca8772122b2e67d9ac3ce48bbe3650`。本轮 p1.1.6 录制输入的 SHA-256 为 `c964283a0d4e4fa79f1396bf35549d92f6c3affc796a756d5c2109d2f5971f76`。

[完整差异](../../../evidence/v116/balance/w9_config_diff.json) 以 JSON Pointer 记录 255 个位置。缺少 `before` 表示新增。等长数组逐项展开，长度变化时保存完整的新旧数组。测试从冻结旧配置开始，逐条验证原值并应用变更，重建结果须与整份新配置相等。

| 位置 | 数量 | 变化 |
| --- | ---: | --- |
| configVersion、saveSchemaVersion | 2 | p1.1.5 → p1.1.6，11 → 12 |
| controllers | 162 | 153 张新增钻石参数。留白的一星加成和乘数从 1.25 改成 1.5，连同显示文字共 6 处。回旋镖加 20 次上限，连同说明共 3 处 |
| difficulties | 85 | 五档各调整第 8–24 关共 17 个目标 |
| shop.uniqueControllerIds | 1 | 增加 C74、C82、C86、C149 |
| lootKinds、diamondLoot、diamondRules | 3 | L7 进入战利品表，增加出现与保底条件、合成与售价系数 |
| startingSets、endless | 2 | 六组的开局参数，逐组 ×4 的无尽、附魔及保底规则 |

对照配置继续由原有 `V116E07ControlReplayTests` 覆盖。发布侧重新录制种子 5000 的两档主线。W7 用于 PlayMode 的原始一档文件保持原样。对比其 322 条命令，只有新局把默认骰组从未指定改为显式的 `std`，其余原有命令字段相同。

## Q03 轨迹

数据在 [evidence/v116/balance](../../../evidence/v116/balance/)。每条从真实 `NewRun` 开始，命令数含新局。新骰组开局的终点是击败首领、处理战利品、离开商店并进入第 4 关预览。

| 文件名中间部分 | 命令数 | 终点 | Windows 回放安排 |
| --- | ---: | --- | --- |
| D1_std_5000_main | 322 | 24 关通关 | 六套风格各一次 |
| D3_std_5000_main | 435 | 24 关通关 | 默认风格 |
| D1_std_5347_endless | 519 | 通关，进入无尽，止步无尽第 3 关 | 默认风格 |
| D1_red_5000_through-three | 34 | 第 4 关预览 | 默认风格 |
| D1_blue_5000_through-three | 39 | 第 4 关预览 | 默认风格 |
| D1_ladder_5000_through-three | 31 | 第 4 关预览 | 默认风格 |
| D1_elite_5000_through-three | 56 | 第 4 关预览 | 默认风格 |
| D1_crowd_5000_through-three | 33 | 第 4 关预览 | 默认风格 |

5347 取自 W6 机器人通关样本，专用于覆盖相交条件。以新局为第 0 步，第 140 步在第 10 关后的商店购买 `OFFER_00145`，第 198 步领取第 15 关的钻石升级 `OFFER_00251`，第 373 步点击进入无尽。结果证据同时要求下列条件。

- 普通栏已满。把待购买的那张加入后，若不合成必然超栏。该卡来自普通货架，回执含同卡合成，实际总张数减 1，同名钻石数增 1。
- 钻石升级选择真实的一星目标。回执与实例一致，升到二星。选择折现不能满足此条件。
- 主线通关后由“进入无尽”按钮打开末关商店与待领战利品，止步时重新读盘核对对应骰组、难度的通关层级和无尽最远记录。

## 复现

在仓库根目录用 PowerShell 执行。模拟器使用 `.NET 10`。首次构建若无现成还原缓存，去掉 `--no-restore`。

```powershell
dotnet build tools/balance_sim/BalanceSim.csproj -c Release --no-restore -o tools/balance_sim/bin/w9b
$sim = "tools/balance_sim/bin/w9b/BalanceSim.dll"
$data = "evidence/v116/balance"
foreach ($d in "D1","D3") {
    dotnet $sim trace --full --w9 --difficulty $d --start-set std --seed 5000 --out "$data/w9_${d}_std_5000_main.json"
}
dotnet $sim trace --full --w9 --difficulty D1 --start-set std --seed 5347 --endless --out "$data/w9_D1_std_5347_endless.json"
foreach ($s in "red","blue","ladder","elite","crowd") {
    dotnet $sim trace --full --w9 --difficulty D1 --start-set $s --seed 5000 --through-three --out "$data/w9_D1_${s}_5000_through-three.json"
}
python tools/replay_v116.py --config-diff
python -m unittest discover -s tests -p test_replay_v116.py -v
```

在 Windows ZIP、打包收据、门禁、构建报告均可核实后执行下列命令。

```powershell
python tools/replay_v116.py --release --out evidence/v116/replays/final
```

每个进程隔离存档，启动后通过新局界面选择骰组和档位。三档预置旧格式的标准组已通关二档记录，五个新骰组预置标准组已通关一档记录。启动新局后还原原有的骰组和难度偏好。回放保持正常动画速度，等待实际演出结束及渲染帧，首访画面和界面操作保留原有停留时间。首次出现的满栏合成、钻石升级和无尽入口另有画面。正常排程为 13 个进程、3,079 条命令、409 张图。以实际 `index.json` 为准。

工具将解压件和进度留在 `artifacts/cache/v116/`，每次运行使用独立的证据目录。若因外部中断需恢复，原命令增加 `--resume evidence/v116/replays/final.attempt-<先前输出的后缀>`。仅复用退出码为 0 且已经通过核对的完整单局。工具复查同一 ZIP、每个解压文件、工具和轨迹、原始日志、报告、截图与构建身份。失败的局从头重放，保留先前的诊断目录。更改源码或工具后应使用新的证据目录，重新验证。

## 检查与证据

| 编号 | 已执行的检查 | 验收边界 |
| --- | --- | --- |
| W9-T01 | 新增 `V116ReleaseTraceTests` 8 条。2026-12-19 协调者运行 Unity EditMode，核对 `evidence/v116/unity/nunit-20261219-172038.xml` 中 8 条均通过，1,469 条命令逐步一致 | 仅正式配置、Unity JsonUtility 与会话层。无窗口或实机结论 |
| W9-T02 | 新增 `test_replay_v116.py`，10/10。既有 `test_v116_balance_sim.py` 19/19 | 配置还原、路线和抓图完整性、逐步结果、旧格式解锁、显示文本、恢复时拒绝被改动的证据和解压件 |
| W9-T03 | 原 `PLAY_V26` 九步导航断言保留。720p 诊断 `nunit-20261219-171742.xml` 通过，之后提取了共用命令构造方法 | 随冻结版全量重验。完整 Windows 回放、发布与独立复核由协调者另行记录 |

模拟器录制时为每条命令保存阶段、关卡和状态散列，录完再创建新的会话重放，使用该会话回执中未经变换的散列逐条比较。真实 Player 每局的命令标识为随机 GUID。检查器只在会话返回的副本上把新局标识及其派生的提交、结算、商店批次和抽取来源还原为录制用前缀，再调用原有 `GameSession.StateHash`。此方法按原有约定排除回执链。正式命令、规则状态和存档都不因对拍改变。
