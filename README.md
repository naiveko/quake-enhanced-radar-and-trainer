# Quake Enhanced 雷达 Mod 与修改器

本仓库包含 Quake Enhanced（Kex 原生引擎，2026-09-05 Vulkan 版，含 `id1` 主线与 `mg3` Dawn of the Machine）的两个单机工具：

- **外部雷达 Mod**：透明置顶覆盖层，实时指引距离玩家最近的敌人、按固定队列逐个发现的秘密地点，以及按关卡阶段推进的钥匙 / 钥匙门。只读取游戏进程内存，不注入 DLL、不修改游戏文件或存档。
- **Cheat Engine 修改器**：Cheat Engine 7.6 `.CT` 表，基于跨重启稳定的模块静态基址，支持生命、护甲、四类弹药、全部武器解锁（含 Dawn of the Machine 的超级斧与激光炮）。
- **附带 Skill**：面向二次开发的 `cheat-engine-trainer` Quake Enhanced 专用副本，记录静态地址、玩家字段、`items` 位掩码、Dawn 新武器与 CE Lua 验证模板。

> 仅用于单人离线游戏与学习交流，请自备正版游戏。本仓库不包含游戏本体、`progs.dat`、反编译源码或任何游戏资源文件。本项目与 id Software、Bethesda、ZeniMax、MachineGames 无关联。

## 仓库内容

| 路径 | 内容 |
| --- | --- |
| `radar-mod/` | 外部雷达 Mod：C# 源码、编译脚本、可执行文件、启动脚本、配置与详细说明 |
| `radar-mod/bin/QuakeRadar.exe` | 雷达 Mod 可执行文件（.NET Framework 4.x / WinForms，无需额外运行库） |
| `radar-mod/README.md` | 内存依据、实体判定规则、颜色状态机、配置项、验证记录与已知限制 |
| `cheat-table/Quake Enhanced 修改器.CT` | Cheat Engine 7.6 修改表，含 `id1` 与 `mg3` 支持（30 条记录） |
| `cheat-table/使用说明.md` | 修改器功能、静态基址链、偏移、武器解锁位掩码与验证记录 |
| `skill/cheat-engine-trainer/` | 附带 skill（仅保留 Quake Enhanced 相关内容）：静态地址、`items` 位掩码、Dawn 更新、CE Lua 自动化模板 |
| `LICENSE` | GNU GPL-3.0 |

## 雷达 Mod

### 功能

- **红色标记 = 最近敌人**：每次扫描重新选择距离玩家最近的存活敌人；Boss 显示 `BOSS`。
- **黄色标记 = 下一个秘密**：进入关卡时按到出生点距离建立固定队列，发现当前秘密后才推进下一个，不会因靠近其他秘密而切换。
- **青绿色标记 = 下一个钥匙 / 钥匙门**：按关卡钥匙阶段锁定目标；拿到当前颜色钥匙后指向同色未打开的门，门打开或触发器失效后才进入下一颜色。
- 目标在画面内：目标位置画菱形 + 标签；在画面外或背后：屏幕边缘画同色方向箭头 + 标签。
- 左上角摘要条显示三类目标与距离；标签自动避让。
- 按 **F8** 开关全部指引（默认开启，写回 `QuakeRadar.ini`）；托盘图标双击切换，右键退出。
- 游戏不在前台、最小化、玩家死亡时自动隐藏覆盖层；游戏进程退出后自动等待并在新进程启动后重新附着。
- 适配 Windows 高 DPI（已按 150% 缩放的 1024×768 客户区实机验证）。

### 使用

1. 先启动 Quake Enhanced（`rerelease\quake_x64_steam.exe`）并进入关卡。
2. 直接运行 `radar-mod\bin\QuakeRadar.exe`，或双击 `radar-mod\启动雷达.bat`。
   - 如果游戏以管理员身份运行，双击 `radar-mod\以管理员身份启动雷达.bat`。
3. 雷达默认自动附着并显示；按 **F8** 开关。

雷达不需要放在游戏目录，可放在任意可写目录；配置文件 `QuakeRadar.ini` 与 exe 放在同一目录。

### 截图

`mg3` `map1`（摘要：敌人 35m / 秘密 23m / 银钥匙 57m）：

![mg3 map1](radar-mod/screenshots/mg3_map1.png)

`id1` `e1m3` 初始状态（摘要：敌人 13m / 秘密 29m / 金钥匙 34m）：

![id1 e1m3](radar-mod/screenshots/id1_e1m3.png)

`id1` `e1m3` 持有金钥匙后，目标切换为金钥匙门：

![id1 e1m3 金钥匙门](radar-mod/screenshots/id1_e1m3_keydoor.png)

### 实现与限制

- 通过模块相对 RVA 读取玩家实体池（`PlayerOriginRva=0x16BC1E0`）与当前地图路径（`MapNameRva=0x168C500`），从游戏 `*.pak` 读取 `progs.dat` 校验实体步长；不写入游戏内存。
- 不依赖固定绝对地址；引擎基址变化或重启游戏后重新计算模块基址。
- `mg3` 实际上只有银、金两种钥匙（`item_key1` / `item_key2`），不存在第三色钥匙或全局固定颜色顺序。多色关卡中同一套钥匙可能供多处机关选择消耗（`map4`）、两色同时计数开门（`map6`）或同色分多阶段使用（`map5`、`map7`）；当前按出生点距离推断的单一颜色链只覆盖简单单阶段流程。
- 未覆盖 `rune` 门等其他推进机关；只针对 2026-09-05 版 `quake_x64_steam.exe` 验证，游戏更新后 RVA 可能变化。

更多细节见 [`radar-mod/README.md`](radar-mod/README.md)。

## Cheat Engine 修改器

对应文件：`cheat-table/Quake Enhanced 修改器.CT`，适用于 Cheat Engine 7.6、Quake Enhanced `quake_x64_steam.exe`（2026-09-05 Vulkan 版，支持 `id1` 与 `mg3` Dawn of the Machine）。

### 功能

- **一键应用并锁定**：生命 200、护甲 200、护甲吸收率 0.8（红甲）、四类弹药满值（霰弹 100 / 钉弹 200 / 火箭弹 100 / 电池弹 300），写入 `items |= 0x80FFFF`（含全部武器、超级斧、激光炮与护甲位），并持续冻结 7 个状态 / 弹药项。
- **状态**：生命、护甲、护甲吸收率单独修改与冻结。
- **四类弹药**：霰弹、钉弹、火箭弹、电池弹单独修改与冻结。
- **武器解锁**：9 种标准武器 + 超级斧 `0x0080` + 激光炮 `0x800000`；勾选后每 250 ms 补写对应 `items` 位，切换关卡或重生后仍保持。
- **进阶**：当前武器 HUD 弹药、当前武器 ID、`items` 位掩码、最大生命可直接改值。
- **静态基址链**：`["quake_x64_steam.exe"+0x16BC1E0]` 指向玩家 `origin`，所有字段按固定偏移读取。

> 仅修改弹药数不会授予武器；需要配合「武器解锁」写入 `items` 位，最新武器也依赖对应弹药数才能切换。超级斧与激光炮均使用电池弹，没有新增弹药类型。

### 使用

1. 启动游戏并进入一个关卡。
2. 以管理员身份运行 Cheat Engine 7.6 → 打开 `cheat-table/Quake Enhanced 修改器.CT` → 附加 `quake_x64_steam.exe`。
3. 按需勾选一键项、武器解锁项或单项状态 / 弹药冻结。

完整功能说明、偏移表与验证记录见 [`cheat-table/使用说明.md`](cheat-table/使用说明.md)。

## 附带 Skill（二次开发用）

`skill/cheat-engine-trainer/` 是面向二次开发的 agent skill；只用于使用修改器时不需要安装它。GitHub 仓库里的副本已整理为**仅保留 Quake Enhanced 相关内容**，并补充了 Dawn of the Machine 更新后的实测结论：

- `SKILL.md`：Quake Enhanced x64（`id1` + `mg3`）的基本事实、静态基址槽 `+0x16BC1E0`、玩家字段偏移、`items` 位掩码、Dawn 新武器（Super Axe / Mjolnir `0x0080`、Laser Cannon `0x800000`）、修改与验证流程、已知坑。
- `references/worked_example_quake.md`：完整的实测案例、`id1` / `mg3` 双模式回归结果、CE 7.6 验证记录，以及 `mg3` 钥匙/门实体补充（仅银/金两色钥匙、无全局固定颜色顺序；`map4` 共用钥匙卡、`map6` 双钥匙计数门、`map5`/`map7` 同色多阶段）。
- `references/ce_lua_automation.md`：CE 7.6 下 autorun 构建 `.CT`、一键 AA+Lua 脚本、武器解锁 250ms 补写脚本、加载与验证模板；示例静态槽已统一更新为 `0x16BC1E0`，`items` 掩码按 Float 写入并已更新至 `0x80FFFF` / `0x8010FF`。

## 验证状态

- **CE 修改器**：已在 Cheat Engine 7.6 内重新加载并验证 30 条记录；`id1 start` 与 `mg3 start` 均确认 `quake_x64_steam.exe+0x16BC1E0` 解析到玩家实体，主一键项、武器解锁持续补写、取消后停止补写及数值恢复均已实测。
- **雷达 Mod**：在独立测试镜像中验证 `mg3 map1`、`id1 e1m3`、`hipnotic hip1m2` 的敌人/秘密/钥匙计划与截图，验证 F8 开关写回配置、失焦与死亡隐藏、进程重启重附着；未改动真实游戏目录。

## 许可协议

本项目原创的雷达 Mod 源码与二进制、Cheat Engine 表、附带 skill 与文档均采用 **GNU General Public License v3.0（GPL-3.0-only）**，完整条款见 [`LICENSE`](LICENSE)。

## 免责声明

- 本项目仅供单人离线游戏与学习交流使用，请勿用于联机、绕过 DRM 或侵犯他人权益的场景。
- 使用修改器或外部覆盖层可能影响游戏成就、存档或体验，请自行承担风险。
- 游戏名称与相关商标、版权归其各自权利人所有；本项目与官方无关。