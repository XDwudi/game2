# V1.1.7 测试改动表

规矩沿用 [v116/TEST_CHANGES.md](../v116/TEST_CHANGES.md)：不删失败的测试、不放宽阈值；既有断言要改，写清文件、旧值、新值和依据。每个工作包只写自己的一节。

## S1 商店重排与改名

依据：[DEV_PLAN.md](DEV_PLAN.md) §3，[briefs/S1_SHOP_LAYOUT.md](briefs/S1_SHOP_LAYOUT.md)（下面写作“S1 改名”“S1 布局”“S1 做法 n”）。

### S1.1 改名与生成器

| 文件 | 旧值 | 新值 | 依据 |
| --- | --- | --- | --- |
| `tests/test_v116_config.py` `test_active_files_are_the_generator_output` | p1.1.6 生成器的输出 = 正在用的两份配置 | 改名 `test_generator_still_reproduces_the_shipped_p116_files`：p1.1.6 生成器的输出 = p1.1.6 发行配置的 SHA-256（`c964283a…`、`53034832…`）。正在用的两份改由 `tests/test_v117_config.py` 核对 | S1 改名第 1 条（新生成器 `v117_config.py`） |
| `tests/test_v116_diamond_text.py` `test_every_card_has_diamond_text_written_by_the_generator` | 正在用的配置 = `v116_config` 的输出 | 正在用的配置 = `v117_config` 的输出；钻石文字目录那一半不变 | 同上 |
| `Tests/PlayMode/V24ContentTextPlayModeTests.cs` `SlotShort24` | “道具栏位+1（最多5个）。” | “道具栏多 1 格（最多 5 格）。” | S1 改名 O01 |
| 同上，O01 的名字 | “道具增加” | “扩充道具栏” | S1 改名 O01 |
| 同上，购买后的摘要 | “已购买 道具增加（−2 金币）” | “已购买 扩充道具栏（−2 金币）” | S1 改名 O01 |
