# DeepSeek 鲸鱼娘 · 用量桌宠 v2

一只常驻桌面的 DeepSeek 鲸鱼娘，实时读 cc-switch 的用量账本，把今天花了多少、缓存命中多少、响应多快、余额还剩多少摆在面板上；想看细节就右键打开「用量详情」，看峰谷收益账、今日会话榜和近 14 天，并导出 CSV。双击 `WhaleGirlPet.exe` 即用，不需要 Python、Node 或 .NET SDK。

v2 是在原版（`..\`）基础上做的工程与产品优化，原版目录不动，两版各有独立的单实例锁和自启键，可以同时运行对比。

## v2 改了什么

| 改动 | 原版 | v2 |
| --- | --- | --- |
| 读库频率 | 固定每 3 秒开一次 SQLite，一天约 28,800 次 | 先比对文件大小 / mtime / WAL，没变化就不开库；空闲时退到 30 秒，日期翻篇自动重读 |
| 余额刷新 | 每 60 秒打一次 `/user/balance`，一天约 1,440 次 | 每 5 分钟一次，或检测到新账单时触发 |
| 缓存口径 | 只显示“缓存读取 X token” | 显示命中率（本机实测 98–99%）和“未命中”token，能看出钱到底花在哪 |
| 响应指标 | 不显示 | 今日平均耗时、首字延迟（库里本来就有 `latency_ms` / `first_token_ms`） |
| 数据来源 | 不显示，读者会以为“没花钱 = 没数据” | 页脚标注来源（代理 / Codex 会话），0 支出时直接写“今日无新记录 · 数据截至 M-d HH:mm” |
| 预算 | 超了才提醒 | 主标题直接给“今日 · N 次请求 · 预算 42%” |
| 峰谷计价 | 只有一个小徽标，仅按周末判断 | 徽标给“高峰计价 · N 分钟后进入空闲（半价）”；节假日读 `holidays.txt`（2026 年官方安排 + 调休补班），全天按空闲计 |
| 峰谷收益 | 无 | 「用量详情」里拆今日高峰 / 空闲花费与次数，并算出“全挪到空闲可省多少” |
| 会话榜 | 无（`session_id` 一直闲置） | 「用量详情」列出今日花费最高的 5 个会话：花费、次数、平均延迟 |
| 导出 | 无 | 一键导出近 14 天逐条明细 CSV（UTF-8 BOM，Excel 直接打开）；F5 刷新 |
| 单击 / 双击 | 双击会先触发一次单击（切面板 + 说台词） | 单击延后 280 ms 等双击窗口，双击只摸头 |
| 配置写回 | 退出时按固定列表重写 `config.ini`，会把 `chat_api_key`、`balance_api_key` 和注释一起抹掉 | 只改自己拥有的键，其余行、注释、未知键原样保留；先写临时文件再 `File.Replace` 原子替换 |
| 日志 | 单文件无上限（本机曾写到 772 KB / 696 条同一条渲染异常） | 超过 512 KB 轮转到 `crash.log.1`；同一条异常 10 分钟内只记一次，其余折叠成“上一条重复 N 次” |
| 设置面板 | 固定 632 px 高，125% 缩放或小屏会被裁掉 | 高度按工作区收敛，内容放进 `ScrollViewer`；新增「峰谷切换提醒」「账单台词」两个开关 |
| 打开 cc-switch | 硬编码 `D:\CC Switch\cc-switch.exe` | `cc_switch_exe` 可配，否则按 LocalAppData / Program Files 常见目录探测 |
| 汇率 | 硬编码 7.2 | `usd_to_cny` 可配，改成 1 即只看美元 |
| DPI | 无清单，混合 DPI 下会被系统位图拉伸 | `app.manifest` 声明 PerMonitorV2 + longPathAware |
| 并存 | 与旧版抢同一个互斥体 / 自启键 | 互斥体与注册表键带 `_v2` 后缀，新旧可同时跑 |
| QA | 离屏渲染时 `Refresh()` 还是异步的，截出来是空壳；位图尺寸写死 | 注入确定性样例快照，`details.png` 把详情窗口也渲出来；位图按内容尺寸出图 |

## 面板与详情

面板（248 × 310，放得下宠物头顶）：

| 显示 | 数据来源 |
| --- | --- |
| 今日 · N 次请求 · 预算 % | 当天请求条数；今日花费 / `daily_budget` |
| 大字金额 | 当天 `total_cost_usd` 合计，按 `usd_to_cny` 换算 |
| 输入 / 输出 / 缓存命中 | 当天 token 合计；命中率 = `cache_read_tokens / input_tokens` |
| 本月 / 累计 / 余额 | 当月、历史合计；`/user/balance` 实时余额 |
| 近 7 天柱状图 | 每天花费，最高那天满格，今天橙色；点柱子切到那一天 |
| 页脚 | 模型 · 最后一条记录距今多久；0 支出时给出数据截至时间 |
| 底行 | 今日平均响应 / 首字延迟；有失败时改为失败条数 |

详情（右键「用量详情」，F5 刷新，Esc 关闭）：

- **峰谷收益**：今日高峰花费 / 次数、空闲花费 / 次数、全部挪到空闲可省多少（官方价差：空闲 = 高峰半价）。
- **今日会话 Top 5**：会话号前 8 位、花费、次数、平均延迟。
- **近 14 天**：逐日金额、请求数、迷你条。
- **导出近 14 天 CSV** / 打开导出目录。

## 她读什么数据

```
%USERPROFILE%\.cc-switch\cc-switch.db   →   proxy_request_logs / providers
```

只读打开（`SQLITE_OPEN_READONLY`），不写、不改。cc-switch 有两种记账来源：本地路由的请求日志，以及不开路由时对 Codex / Claude 等会话文件的同步导入；面板按 `data_source` 展示当前主要来源（本机绝大多数行来自 `codex_session`）。cc-switch 会修剪很早的记录，所以“累计”不是只增不减——要留存就导出 CSV。

## 互动

单击展开 / 收起面板并说一句；双击摸头（亲密度 +1）；拖动换位置并记住；贴边吸附镜像；按住压扁松手回弹；悬停放大、视线跟随；滚轮切指标（今日 → token → 本月 → 累计）；点柱状图切到某一天；右键菜单（刷新 / 聊天 / 用量详情 / 互动选项 / 打开 cc-switch / 自启 / 退出）。

15 个开关在「互动选项」里，改完立刻生效并写回 `config.ini`。默认保持安静：只开预算提醒与峰谷切换提醒（高峰转空闲时一句，一天最多 4 次），新账单 / 失败台词默认关闭。

## 配置

```ini
db_path=            ; 留空用默认位置
cc_switch_exe=      ; 留空自动探测
usd_to_cny=7.2      ; 改成 1 就只看美元
panel_visible=1
window_x= window_y=
balance_low=5       ; 余额预警阈值
daily_budget=1      ; 今日预算（美元）
opt_*=0/1           ; 各条互动开关（含 opt_peak_notice / opt_event_speech）
```

写回时只更新上面这些键，其余内容（`chat_api_key`、`balance_api_key`、注释）保持原样。

## 节假日文件

`holidays.txt` 一行一个日期，来自国务院办公厅《关于 2026 年部分节假日安排的通知》：节假日全天按空闲计价，`work` 开头的行是调休上班日（周末但按工作日计峰谷）。2027 年安排公布后按同样格式追加即可；文件缺失时退回“只按周末判断”。

## 重新编译

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

只需要 Windows 自带的 .NET Framework 4.8 编译器（`csc.exe`）。同时产出：

- `tools\DbCheck.exe` —— 打印一次用量读数（含命中率、延迟、峰谷拆分、会话榜）；`DbCheck.exe "" 2026-11-11` 可回放历史某天，`DbCheck.exe "" 2026-11-11 export` 顺带导出 CSV。
- `tools\RenderHarness.exe` —— 离屏把面板与详情窗口渲染成 PNG（输出到 `qa\`），无桌面环境也能查排版。
- `tools\SelfTest.exe` —— 15 项自检（节假日 / 峰谷、账本聚合、CSV 行数），`build.ps1 -Test` 会顺带跑一遍。
- `tools\ChatProbe.exe` —— 单独验证聊天 / 余额接口。

## 目录

```
v2/
├── WhaleGirlPet.exe      # 主程序（约 130 KB，无外部依赖）
├── app.manifest          # PerMonitorV2 / longPathAware
├── config.ini            # 配置（写回保值）
├── holidays.txt          # 2026 节假日 + 调休补班
├── build.ps1             # 重新编译
├── src/
│   ├── PetApp.cs         # 窗口、动画状态机、面板、托盘、自适应轮询、事件台词
│   ├── DetailsWindow.cs  # 用量详情：峰谷收益 / 会话榜 / 14 天 / 导出
│   ├── UsageSource.cs    # winsqlite3 只读读库 + 用量 / 延迟 / 峰谷 / 会话聚合
│   ├── UsageExport.cs    # 逐条明细 CSV
│   ├── HolidayCalendar.cs# holidays.txt 解析
│   ├── PeakClock.cs      # 峰谷时段与倒计时
│   ├── AppPaths.cs       # 资源 / 配置 / 导出路径（数据层不再依赖 UI）
│   ├── SettingsWindow.cs # 互动选项（可滚动）
│   ├── RenderHarness.cs  # 离屏渲染 QA（注入样例快照）
│   ├── SelfTest.cs       # 15 项命令行自检
│   └── ...
├── assets/               # 58 张切好的动画帧 + 图标
├── exports/              # CSV 导出目录
├── qa/                   # 渲染出的面板 / 详情截图
└── tools/                # 编译产物
```

## 已知限制

- 峰谷按官方时段 + `holidays.txt` 判断，不含“公司自定义作息”；换工作时段要改 `PeakClock` 的小时表。
- 空闲时仍占约 18% 单核 CPU：透明窗口 9 fps 逐帧重绘 + 面板投影。给面板加了 `BitmapCache` 后从约 25% 降下来（视觉不变）；再往下要缓存宠物帧或降帧率，属于渲染层改造。内存约 25–50 MB。
- 面板宽度固定 268 × 584，多屏混合 DPI 下位置按主屏工作区收敛。
- 会话榜只到“今日 Top 5”，没有项目级归因和跨会话趋势；`PetApp.cs` 仍是单文件（约 2,300 行），数据层已抽出 `UsageSource` / `UsageExport` / `AppPaths`，视图层还没拆。
- 只有 Windows + cc-switch；macOS/Linux 需要换壳，数据层可复用。

## 说明

- 形象来自社区二创项目 [richray666/deepseek-whale-girl-codex-pet](https://github.com/richray666/deepseek-whale-girl-codex-pet)（Codex v2 精灵图，非官方同人作品），下载时已核对仓库公示的 SHA-256。
- 用量口径沿用 cc-switch 自己记录的数字，只做展示，不做二次换算；数据库里没有的请求不会被统计到。
- 动作与漫游交互参考 [KebeliSamet0/clawd](https://github.com/KebeliSamet0/clawd) 与 [masknull/dsh-pet-standalone](https://github.com/masknull/dsh-pet-standalone)。

DeepSeek、Codex 及相关名称归各自权利人所有，本项目是非官方个人作品。
