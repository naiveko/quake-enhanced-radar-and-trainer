---
name: cheat-engine-trainer
description: Quake Enhanced（x64 重制版，含 Dawn of the Machine / mg3）的 Cheat Engine 7.6 修改器制作与维护知识：静态基址槽、玩家字段偏移、items 位掩码、Dawn 新武器解锁、CE Lua 自动构建与验证、已知坑。修改、扩展、排查 .CT 表或重找地址时使用；本副本只覆盖 Quake Enhanced。
---

# Quake Enhanced Cheat Engine 修改器

本 skill 是 `quake-enhanced-radar-and-trainer` 仓库的附带文档，面向**二次开发 / 加新功能**（重找地址、改表、CE 内验证）。只覆盖 Quake Enhanced 的 `quake_x64_steam.exe`（2026-09-05 Vulkan 版，支持 `id1` 与 `mg3` Dawn of the Machine）。

仓库成品：`cheat-table/Quake Enhanced 修改器.CT`（CE 7.6，表版本 46，30 条记录）+ `cheat-table/使用说明.md`。

## 0. 基本事实

| 项目 | 值 |
| --- | --- |
| 进程 | `quake_x64_steam.exe`（PE x64，ASLR，必须用模块相对 RVA） |
| 已验证版本 | 窗口标题 `Quake- Version Date: Sep 5 2026 (Vulkan)` |
| 支持内容 | `id1` 主线 + `mg3` Dawn of the Machine |
| CE | Cheat Engine 7.6，`CheatEngineTableVersion=46` |
| 启动到关卡 | `quake_x64_steam.exe +set developer 1 +map start`（或 `+map e1m1`），约 20 秒 |
| progs | `progs.dat` version 6；`id1` entityfields=201 → stride `0x400`；`mg3` entityfields=249 → stride `0x4C0` |
| 玩家实体 | 实体池槽位 0；`playerBase = originPtr - 0x28` |

- **必须在关卡内改值/验证**：主菜单阶段静态指针槽可能为空或为 0；一键脚本应先校验 `origin != 0` 且 `health` 在合理范围。
- 旧版 RVA `0x16BAF90` / `0x16BAF98` 在该 exe 中已经读到 0，**不要再使用**；2026-09-05 版用 `0x16BC1E0` / `0x16BC1E8`。

## 1. 核心静态地址与字段

```text
["quake_x64_steam.exe"+0x16BC1E0] → 玩家 origin_x（= entbase + 0x28）
["quake_x64_steam.exe"+0x16BC1E8] → 玩家 velocity_x（= entbase + 0x40，备用校验）
```

`id1` 与 `mg3` 共用同一静态槽和同一套字段偏移（均已实测）：

| 字段 | origin 基址偏移 | 类型 | 说明 |
| --- | --- | --- | --- |
| `health` | `+0x98` | Float | 生命值（id1 初始 100，mg3 初始 50） |
| `armorvalue` | `+0x120` | Float | 护甲值 |
| `armortype` | `+0x11C` | Float | 护甲吸收率；0.8 = 红甲 |
| `currentammo` | `+0xAC` | Float | 当前武器 HUD 弹药 |
| `ammo_shells` | `+0xB0` | Float | 霰弹 |
| `ammo_nails` | `+0xB4` | Float | 钉弹 |
| `ammo_rockets` | `+0xB8` | Float | 火箭弹 |
| `ammo_cells` | `+0xBC` | Float | 电池弹（Dawn 新武器也使用这一类） |
| `items` | `+0xC0` | Float（位掩码） | 武器 / 弹药 / 护甲 / 钥匙 / 强化道具位 |
| `weapon` | `+0xA0` | Float | 当前武器 ID |
| `max_health` | `+0x114` | Float | 最大生命 |

补充定位信息（非本表必需，但排查关卡/实体时有用）：

- 当前地图路径缓冲：`quake_x64_steam.exe + 0x168C500`，ASCII 文本如 `maps/map1.bsp`。
- 实体字段（entbase 偏移，均为 Float 或整数/指针字段）：`origin 0x28`、`velocity 0x40`、`classname 0x70`、`model 0x74`、`health 0xC0`、`items 0xE8`、`deadflag 0xF4`、`view_ofs 0xF8`。  
  注意：表内写的是 **origin 基址偏移**，所以 `items` 在表里是 `+0xC0`；entbase 偏移是 `+0xE8`。

## 2. `items` 位掩码（Float 存储）

`items` 是 float32 编码的整数位掩码：

```lua
local cur = math.floor(readFloat(origin + 0xC0) + 0.5)
writeFloat(origin + 0xC0, bOr(cur, 0x80FFFF))
```

- **不能按整数写**：`writeInt(addr, 0xFFFF)` 会变成极小浮点数，读回 0。
- 写武器/护甲位用 `bOr` 保留钥匙与强化道具高位，不要直接覆盖整个 `items`。

| 位 | 值 | 含义 |
| --- | --- | --- |
| 武器 | `0x0001` / `0x0002` / `0x0004` / `0x0008` / `0x0010` / `0x0020` / `0x0040` | 霰弹枪 / 双管霰弹 / 钉枪 / 超级钉枪 / 榴弹发射器 / 火箭筒 / 雷电枪 |
| 武器 | `0x0080` | Super Axe / Mjolnir（mg3；复用 `IT_EXTRA_WEAPON`，`weapon=128`） |
| 武器 | `0x1000` | 斧头（Axe） |
| 武器 | `0x800000` | Laser Cannon（mg3，`weapon=8388608`） |
| 弹药类型 | `0x0100` / `0x0200` / `0x0400` / `0x0800` | shells / nails / rockets / cells |
| 护甲 | `0x2000` / `0x4000` / `0x8000` | 绿 / 黄 / 红甲位 |
| 钥匙 | `0x20000` / `0x40000` | 银钥匙 / 金钥匙（IT_KEY1 / IT_KEY2） |

- mg3 的 `IT_ALL_WEAPONS = 0x10FF` 包含斧头与超级斧，但**不包含激光炮**；全武器位用 `0x8010FF`。
- 主一键位掩码用 `0x80FFFF`（全部武器含激光炮 + 四类弹药位 + 护甲位）；不触碰 `0x20000` 以上的钥匙/强化位。
- **Dawn of the Machine 没有新增弹药类型**：超级斧强化闪电每次 `SUB_F 15` 电池弹，激光炮每发 `SUB_F 1` 电池弹。
- 武器拥有权只由 `items` 位决定；`weapon` 只是当前武器 ID，`currentammo` 只是 HUD 弹药，没有单独的解锁字段。

## 3. 已知行为与坑

- **只写 `armorvalue` 不显示护甲**：必须同时让 `items` 含护甲位（`0xE000`；一键用 `0x80FFFF`）并设 `armortype=0.8`。
- **只写弹药储备不刷新 HUD**：按 `weapon` 同步 `currentammo`：霰弹枪/双管 `100`，钉枪/超级钉枪 `200`，榴弹/火箭筒 `100`，雷电枪/超级斧/激光炮 `300`，斧头（4096）不改；切枪时 `W_SetCurrentAmmo` 也会重算。
- **冻结弹药后 HUD 可能停在上限−1**：开火先 `ammo_shells -= 1` 再复制给 `currentammo`，冻结写回后 HUD 可能是 99/299；不会耗尽，切枪恢复满值，不是锁定失效。
- **只改弹药不会授予武器**：`W_ChangeWeapon` / `W_BestWeapon` 同时检查 `(items & 武器位)` 与对应弹药数；缺一个就切不过去。解锁武器后应同时保证对应弹药 > 0。
- **武器解锁脚本（持续保持）**：启用时 `items |= 位`，用 `createTimer(nil, true)`（250ms）持续补写，Timer 存在 `_G.__quake_weapon_unlock_timers[KEY]`；`[DISABLE]` 停止并 `destroy()`。取消勾选只停止补写，**不会清除已经写进 `items` 的武器位**。
- **记录名必须逐字符一致**：`getMemoryRecordByDescription(NAMES[i])` 找不到记录不会报错，只会静默漏锁；改名后同步改脚本里的 `NAMES`。
- **一键脚本校验**：`openProcess("quake_x64_steam.exe")` → 读 `m + 0x16BC1E0` → 检查指针非 0 → 读 `health` 检查范围；失败时给出“先进入关卡”的提示。
- **测试环境权限**：原游戏/CE 路径若带 `RUNASADMIN` 兼容性标记，启动会弹 UAC。自动化时复制游戏 `rerelease` 到临时镜像目录（子目录用 Junction）、复制 CE 到临时目录，两者普通权限运行；清理时先删 Junction 再删镜像，不能直接递归删除跟随链接。
- **不要用 `Start-Process -Verb RunAs ... -Wait` 启动常驻 CE**：会等待整个进程树卡住；提权内层脚本用 `Start-Process CE -PassThru` 后退出，外层轮询日志。
- **autorun 只在新 CE 进程执行**：验证前结束旧 CE；临时 `autorun\zz_*.lua` 测试完立即删除；`createTimer` 在后台会变慢，轮询日志完成标记，不按固定秒数判断。

## 4. 改表 / 验证流程

1. **确认版本与静态槽**：启动到 `id1 start` 与 `mg3 start`，确认 `+0x16BC1E0` 在两图都指向有效玩家（`health` 分别为 100/50），旧槽位 `0x16BAF90/0x16BAF98` 为 0。
2. **修改 .CT**：用 CE 7.6 内 Lua 构建并 `saveTable`（推荐），或直接改 XML；记录 `Address` 写 `"quake_x64_steam.exe"+16BC1E0`，字段偏移放在 `Offsets`。
3. **CE 内加载验证**：
   - `openProcess("quake_x64_steam.exe")` → `loadTable(path, false)`；
   - 逐条检查 `CurrentAddress`、`Value` 与 `health/items` 等；
   - 激活一键项，确认 7 条锁定记录 `Active=true`（生命、护甲、护甲吸收率、霰弹、钉弹、火箭弹、电池弹）；
   - 外部写小值（如 health=55），等冻结周期后应恢复；取消激活后写入值应保持；
   - 武器解锁：单武器写位 → `items` 变化；外部覆盖回原值后 250ms 定时器恢复；取消后覆盖保持原值且 Timer 已停止；
   - `mg3 start` 与 `id1 start` 都跑一遍回归。
4. **收尾**：恢复测试中改过的数值，结束游戏/CE，删除临时 autorun 与测试镜像（先删 Junction）。

## 5. 参考文件

- `references/worked_example_quake.md`：完整实测案例、基址/偏移、Dawn 更新、mg3 钥匙与门实体事实、验证结果与环境坑。
- `references/ce_lua_automation.md`：CE 7.6 下构建 `.CT`、一键 AA+Lua 脚本、加载验证的 Quake Enhanced 模板。