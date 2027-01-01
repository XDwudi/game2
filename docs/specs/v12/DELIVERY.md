# V1.2 从定稿到发布

步骤、命令和“怎样算过”沿用 [V1.1.7 的交付说明](../v117/DELIVERY.md)，名字的换法沿用 [V1.1.8](../v118/DELIVERY.md) 和 [V1.1.9](../v119/DELIVERY.md)，本文只写再不一样的地方。提交散列、测试数量、包的校验值以当时生成的证据为准，不预先写在这里。

## 身份

| 对象 | 值 |
| --- | --- |
| 发布、美术、Finder | `p1.2.0`、`art1.2.0`、`1.2.0` |
| 配置、存档 | `p1.2.0`、14 |
| 黄金样例 | `GoldenScoresV12.json`、`GoldenFunctionsV12.json`，另有旧样例的重算值 `GoldenRescoredV12.json`。旧的样例文件仍在用，一个字节都没改 |
| 目录 | `evidence/v12/unity/`、`Builds/v12/`、`Releases/p1.2.0/` |
| 分支与标签 | `codex/v1.2`、`p1.2.0-rc.1`（预发行） |

## 工具

`v12_config.py`、`v12_golden.py`、`v12_player_texts.py`、`v12_record_traces.py`、`v12_delivery.py`、`v12_release_evidence.py`、`package_v12.py`、`replay_v12.py`、`publish_v12_release.py`。后六个由 `tools/release_again.py` 把 V1.1.9 的工具另起一份运行，只换名字和版本，检查不会变松。

## 不一样的地方

1. **第 0 步要做，而且比 V1.1.7 改得多。** 校准改了 9 张卡的数字、五套骰组的栏位和两套名单，见 [CALIBRATION.md](CALIBRATION.md)。来源是 `tools/v12_rules.py`；另抄了一份期望值的测试见 [TEST_CHANGES.md](TEST_CHANGES.md) 的 T-234 到 T-236。
2. **栏位变了，黄金样例也要重写。** V1.2 的随机样例读骰组的栏位。写完要重跑 36,000 手对拍。
3. **第 1 步的顺序**：`v12_config.py --activate` → `v12_golden.py write` → `v21_linebreak_words.py` → `v11_glossary_check.py` → `v21_title_chars.py` → `v12_player_texts.py write` → `v12_record_traces.py record --threads N`。
4. **回放记录从头录。** 规则变了，旧记录只能比到第一次持有改动卡牌为止（T-204）。新记录的文件名以 `p120_` 开头，在 `evidence/v12/balance/`。
5. **授权一栏。** 填 `requested`，引用 `docs/STATE.md` 里“V1.2.0 授权”那一行。它只说明用户要求做这一版，不代表用户试玩过或认可了数值和效果。
6. **两行散列注释** 写成 `<!-- V12 independent review SHA-256: … -->` 和 `<!-- V12 approvals SHA-256: … -->`。