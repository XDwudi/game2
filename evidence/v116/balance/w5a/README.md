# W5A 证据摘要（模拟器跟随 p1.1.6）

说明见 `docs/specs/v116/W5A_NOTES.md`。这里是摘要、日志与脚本；原始输出（每份整局结果 3–40 MB）在 `artifacts/cache/v116/w5a/out/`，不入库。
全部运行用提交 `24f58383` 的构建（`artifacts/cache/v116/w5a/binA`），配置 `P0Config.json` SHA-256 `d1fd4fc5…4459377`；对照用的“改动前的模拟器”是提交 `2a721d9fa` 的构建（`bin_base`）。

| 文件 | 内容 |
| --- | --- |
| `verify_p116_400k.log` / `.json` | W5A-1：`verify --n 400000`，不一致 0，覆盖缺口 0（含 150 条 `v116` 计数） |
| `mutations.py`、`mutations_report.txt` | 在 `Fast.cs` 里故意写错六处，各 `verify --n 20000`，全部报出不一致（脚本改完即还原） |
| `regcmp.py`、`regcmp_D3.txt`、`regcmp_D1.txt` | W5A-2：不出现钻石的对照（`diamondRules.mergeCopies` = 99 的候选配置 + `--no-diamond-pick`），改动前后逐局比较，0 局不同 |
| `smoke16_D3.log` | W5A-3：三档 16 局 |
| `run300_D3.log`、`runsum_run300_D3.txt` | W5A-4：三档 300 局（种子 5000–5299）的屏幕日志与摘要 |
| `runsum.py`、`runsum_smoke_and_regression.txt` | 从整局结果里取报告用的数（不打印大文件） |
| `diamond_smoke16.jsonl` / `.log` | `diamond --states` 在冒烟的 10 个通关局状态上的输出 |
| `trace_D3_5000.log`、`scen_D3.log`、`cards_D3.log` | `trace --full`（351 步重放全部接受）、`scen`、`cards` 各跑一次的日志 |
| `pytests.txt` | W5A-5：与模拟器有关的 Python 测试 |
| `runq.ps1`、`chainB.ps1`、`qA.jobs.txt`、`qB.jobs.txt`、`qA.status.txt`、`qB.status.txt` | 分离进程加状态文件的排队脚本、任务清单与起止记录（至多 12 线程，两个队列先后运行） |

对照配置怎么得到：把 `DicePrototype/Assets/Game/Data/P0Config.json` 里 `"mergeCopies": 3` 改成 `"mergeCopies": 99`，别的不动（SHA-256 `acbd8648…07cdedd7`）。
