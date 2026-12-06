# W9B 交付脚本

依据 [W9B 任务书](W9B_DELIVERY_SCRIPTS.md) 和 [V1.1.5 方案](../UPDATE_PLAN.md) §10、V115-Z01…Z03。工作分支 `codex/v1.1.5`，基于 `e1b56ee5`。验证环境为 Windows、Python 3.11.4、Pillow 9.4.0、Git 2.56.0.windows.4。

## 文件变更

- `tools/v115_release_evidence.py` 源自 `v114_release_evidence.py`。校验 p1.1.5、153 张控制器卡和存档结构 11。调用 `v115_config.py --check` 和 `v115_golden.py check`，核对配置、目录、黄金用例与来源记录。CP1 收据识别 V1.1.5 版本及 `v115-cp1-review-1`，补验路径使用 `artifacts/cache/v115/`。六主题巡检仍使用共享 `v114_resolution` 的矩阵格式和核验逻辑。
- `tools/v115_delivery.py` 源自 `v114_delivery.py`。身份绑定发布与规则 p1.1.5、美术 art1.1.5、存档结构 11 和 `GoldenScoresV115.json`。Unity 发现清单与门禁结果使用 `evidence/v115/unity/`，门禁 schema 为 `v115-build-gate-1`。继续核验冻结程序集、PDB、四组宿主和两档全量 PlayMode。
- `tools/package_v115.py` 源自 `package_v114.py`。使用 `Builds/v115/`、`v115-player-build-1`、V1.1.5 门禁和玩家说明，成品与收据分别写入 `Releases/p1.1.5/` 和 `evidence/v115/packages/`。包收据 schema 为 `v115-player-package-1`。尺寸继续以 `p1.0.0-rc.1` 为基线。
- `tools/replay_v115.py` 源自 `replay_v114.py`。按 `--trace` 提供的顺序把每条轨迹写成独立的 `trace-NN` 组，索引 schema 为 `v115-replay-index-1`。首条 D1 跑六套风格，其余轨迹跑默认风格。每次启动使用独立的 `saves/`。D1 从空目录开始，D2 至 D5 写入前一档的正式记录。逐次核对实际难度、通关前后档位、规则、美术、包身份、日志和图像。当前模拟器可省略两张商店选择器的标签，检查器按玩家端的固定拍摄顺序补入期望序列，实际截图及标题检查仍要求两张都存在。
- `tools/publish_v115_release.py` 源自 `publish_v114_release.py`。使用预发行标签 `p1.1.5-rc.1`、V1.1.5 工具和收据，读取协调者的 `docs/specs/v115/RELEASE_NOTES.md`，文件缺失时在读取门禁前报错。发布计划验证分组索引中的 D1 与 D3 胜局，以及用户批准和独立复核的证据绑定。
- `tests/test_v115_delivery.py` 逐项移植 `test_v114_delivery.py` 的 12 个测试，增加配置与黄金生成器的实际只读核对。版本测试对照当前 Unity 源码的版本、产出路径、门禁、构建证明、黄金文件和存档结构。
- `tests/test_v115_delivery_packages.py` 逐项移植 `test_package_v113.py` 的 24 个测试，适配 V1.1.5 的发现清单、宿主日志、门禁、审批、包收据和分组回放。另加难度缺省与非法输入、重复 `--trace` 的参数顺序与超时传递、难度与记录篡改及缺少 D3 胜局时拒绝发布计划。回放重试测试同时检查每次启动的存档目录、正式记录的精确字节和主题分配。原测试文件保留。

## 验证

- `python -m unittest tests.test_v115_delivery` 首次运行暴露了测试对历史基线标签少写 `-rc.1` 的问题。修正测试后 13 项通过。并行更新 Unity 产出端后补齐源码标识断言，再次运行 13 项通过。
- `python -m unittest tests.test_v115_delivery_packages` 在补充最后两项用例前运行，25 项通过。补充后重跑，27 项通过。
- `python -m unittest tests.test_v114_delivery` 在旧测试发生并行编辑前运行 12 项，11 项通过，1 项失败。`test_tools_share_one_version_and_immutable_rc_target` 要求 Unity 源码声明 `ReleaseVersion="p1.1.4"`，当时分支已声明 p1.1.5。
- `python -m unittest discover -s tests -v` 运行 782 项，退出码 1，用时 5206.426 秒，汇总为 13 项失败、1 项错误。保留的输出显示旧美术安装检查缺 C159–C161 的来源图，数量断言仍要求 184，旧 V1.1.4 构建版本断言与当时源码不同，标题字表与当前文本不同。终端保留末尾 125 行，未保留错误的堆栈。W9B 两个模块的独立运行共 40 项通过。
- `python -m unittest discover -s tests -p 'test_v21*.py' -v` 运行 9 项，7 项通过。重现了标题字表差异（1 项失败）和断行词表已无对应正文的“四对子”（1 项错误）。
- 只读调用 `v115_release_evidence.check_content`，当前配置及黄金文件与生成器一致。只读解析仓库现有 `artifacts/cache/v115/w5/trace_p115_D2_5000.json`，读取到 D2、第 24 关 `RunWon`，期望 31 张图，分配默认风格。该检查只读取已有模拟器产物。

## 后续联调

- 本任务的验证限于 Python 与夹具。Unity、BalanceSim、实际打包、真实玩家回放、实际发布以及联网均未运行。正式 V115-Z01…Z03 的构建与复核由协调者完成。
- 捕获脚本 `Art073CaptureTour.Release11.cs` 当前把任务书称作 `report.json` 的回放回报写成 `tour.json`，Python 按当前实现读取。
- 开工时 `PrototypeBuild.cs` 已使用 p1.1.5 与 `evidence/v115/unity/`，部分构建标识和项目包版本仍是旧值。交接前工作树中的并行改动已将 `Builds/` 路径、门禁及构建证明 schema、存档结构、黄金文件和 `bundleVersion` 改为 V1.1.5 对应值。工作树也有旧 V1.1.4 测试与测试变更记录的并行改动。这些文件均由 W9B 写入范围之外的工作修改。真实构建与打包联调仍未运行。
- `docs/PLAYER_README_V115.txt` 与 `docs/specs/v115/RELEASE_NOTES.md` 由协调者提供。W9B 的交接记录在本文件，沿用任务书的写入范围。
