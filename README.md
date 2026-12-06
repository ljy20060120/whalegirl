# DeepSeek 鲸鱼娘 · 用量桌宠

一只常驻桌面的 DeepSeek 鲸鱼娘，实时盯着 **cc-switch 的用量账本**，把今天花了多少、用了多少 token 直接摆在脸上。

双击 `WhaleGirlPet.exe` 就能用，不需要装 Python、Node 或 .NET SDK。

## 她读什么数据

cc-switch 开着本地代理时，每一次模型请求都会写进它的 SQLite 数据库：

```
%USERPROFILE%\.cc-switch\cc-switch.db   →   proxy_request_logs
```

这个桌宠**只读**地打开该库（`SQLITE_OPEN_READONLY`），每 3 秒查一次，不会写入、不会修改 cc-switch 的任何数据。

| 面板显示 | 数据来源 |
| --- | --- |
| 今日 · N 次请求 | 当天（本地时区）的请求条数 |
| 大字金额 | 当天 `total_cost_usd` 合计 |
| 输入 / 输出 / 缓存读取 | 当天各类 token 合计 |
| 本月 / 累计 | 当月、历史全部的花费与请求数 |
| 近 7 天柱状图 | 每天花费，最高的那天为满格，今天用橙色标出 |
| 底行 | 当前供应商的模型名 + 最后一次请求距今多久 |

## 互动

| 操作 | 效果 |
| --- | --- |
| 单击她 | 收起 / 展开用量面板，并说一句话 |
| 双击她 | 摸头：蹦一下 + 飘 ♥，亲密度 +1（面板「亲密度」一行） |
| 按住拖动 | 换位置，跑动姿势跟着拖动方向切换，松手后自动记住 |
| 拖到屏幕左/右边缘 | 自动吸附，并整体镜像翻转朝回屏幕内侧 |
| 按住不放 | 整体压扁，松手弹性回弹 |
| 鼠标悬停 | 微微放大、视线跟着光标转，右上角浮出聊天气泡按钮 |
| 收起面板后闲置 | 偶尔会自己走到屏幕另一边，点击或悬停即可打断 |
| 滚轮 | 切换主指标：今日花费 → 今日 token → 本月 → 累计 |
| 点柱状图某一根 | 大字切换成那天的花费，再点一次取消 |
| 右键 | 立即刷新、和她聊天、互动选项、打开 cc-switch 目录、开机自启、退出 |
| 托盘图标 | 悬停看余额与今日花费，双击切换面板 |

她还会自己反应：

- **说话**：点一下就抛一句台词；余额低或超预算时优先说这件事。
- **待机小动作**：闲着时会随机挥手、蹦跳、张望、原地跑两步或进入等待。
- **桌面漫游**：收起用量面板后，她会偶尔沿着屏幕边缘走到另一边，遇到鼠标或点击会立刻停下。
- **奔跑**：检测到新的记账（又跑了一次请求），旁边飘出 `+$0.00068` 这样的扣费数字，并响一声。
- **跳跃**：单次新增花费超过 $0.005 时蹦一下。
- **失败**：最近一次请求 HTTP 状态码 ≥ 400，读不到数据库，余额过低，或当天花费超预算。
- **余额到账**：余额上升时绿色反馈 + 上扬提示音。
- **等待**：连续 10 分钟没有任何新请求。
- **挥手**：每次启动跟你打个招呼。

音效是程序内实时合成的分层提示音：柔和的水滴按压音、双音扣费、低频提醒、上行到账和弦，以及摸头时的轻快“boop”。全部在内存中生成，不需要任何音频文件。

## 互动选项

右键她（或托盘图标）→ **互动选项**，13 个开关加今日预算，改完立刻生效并自动存进 `config.ini`：

点击说话 · 待机小动作 · 桌面漫游 · 音效 · 悬停放大 · 视线跟随 · 拖动奔跑 · 贴边吸附 · 按压回弹 · 双击摸头 · 滚轮切指标 · 余额预警 · 预算提醒

对应配置项是 `opt_*` 开头的一组键，`opt_auto_roam` 控制桌面漫游，`daily_budget` 是今日预算（美元）。关掉某一项后，那条行为就完全不再触发。

## 稳定性

- 全局异常兜底：任何一帧动画或定时任务出错，都只写日志、不影响程序继续运行。
- 出问题时会在程序目录留下 `crash.log`（正常情况下不会产生）。
- 只允许一个实例：重复双击快捷方式不会启动第二份，而是把已经开着的那只提到最前面。

## 配置

同目录下的 `config.ini`：

```ini
db_path=          ; 留空用默认位置，也可以用绝对路径指向别的 cc-switch 数据库
panel_visible=1   ; 启动时是否展开面板
window_x=         ; 窗口位置，拖动后自动写入
window_y=
```

## 从源码重新编译

只需要 Windows 自带的 .NET Framework 4.8 编译器：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

同时会在 `tools\` 下产出两个小工具：

- `DbCheck.exe` —— 命令行打印一次用量读数，用来核对面板数字。
- `RenderHarness.exe` —— 离屏把界面渲染成 PNG（输出到 `qa\`），无桌面环境下也能检查排版。

## 目录结构

```
whale-girl-pet/
├── WhaleGirlPet.exe          # 主程序
├── config.ini                # 配置
├── build.ps1                 # 重新编译
├── src/
│   ├── PetApp.cs             # 窗口、动画状态机、面板、托盘
│   ├── UsageSource.cs        # winsqlite3 只读读库 + 用量聚合
│   ├── DbCheck.cs            # 读数核对工具
│   └── RenderHarness.cs      # 离屏渲染 QA
├── assets/
│   ├── app.ico
│   ├── frames.json
│   └── frames/               # 58 张切好的动画帧
├── codex-pet/                # 可选的 Codex 桌面端原生宠物包
└── tools/                    # 编译产物
```

## 说明

- 鲸鱼娘形象来自社区二创项目 [richray666/deepseek-whale-girl-codex-pet](https://github.com/richray666/deepseek-whale-girl-codex-pet)（Codex v2 精灵图，8×11、192×208/帧，非官方同人作品）。下载时已核对仓库公示的 SHA-256。
- 用量口径完全沿用 cc-switch 自己记录的数字；这里只做展示，不做二次换算。数据库里没有记录、或 cc-switch 当时没走本地代理的请求，不会被统计到。
- 本机若已经有 `~/.codex/pets/`，可以运行 `codex-pet\install.ps1`，把同一只鲸鱼娘装成 Codex 桌面端的原生宠物。
- 动作与漫游交互参考了 [KebeliSamet0/clawd](https://github.com/KebeliSamet0/clawd) 与 [masknull/dsh-pet-standalone](https://github.com/masknull/dsh-pet-standalone) 的桌面宠物思路，本项目按现有精灵帧和窗口结构重新实现。
- 参考的同类项目：[farion1231/cc-switch](https://github.com/farion1231/cc-switch)（用量账本来源）、[kikomaotu/ccs-balance](https://github.com/kikomaotu/ccs-balance)、[MeteorNOX/DeepSeek-Balance-Whale-Widget](https://github.com/MeteorNOX/DeepSeek-Balance-Whale-Widget)。

DeepSeek、Codex 及相关名称归各自权利人所有，本项目是非官方个人作品。
