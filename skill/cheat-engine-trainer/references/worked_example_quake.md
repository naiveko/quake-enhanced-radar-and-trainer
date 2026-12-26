# 实测案例：Quake Enhanced x64（CE 7.6，2026-12-26，含 Dawn of the Machine）

## 目标与环境

- 进程：`<游戏目录>\rerelease\quake_x64_steam.exe`（PE x64，窗口标题 `Quake- Version Date: Sep 5 2026 (Vulkan)`）。
- 内容：`id1` 主线 + `mg3` Dawn of the Machine；`mg3\pak0.pak` 内含 `progs.dat`（version 6，entityfields=249；`id1` 为 201）。
- CE：7.6，`cheatengine-x86_64-SSE4-AVX2.exe`；表版本 `CheatEngineTableVersion=46`。
- 成品：`cheat-table/Quake Enhanced 修改器.CT`（30 条记录，含一键锁定、9 个单武器 + 1 个全武器解锁、状态/弹药/进阶/静态槽参考）。
- 启动技巧：`+set developer 1 +map start` 或 `+map e1m1` 可直接进关卡（约 20 秒），避免停在主菜单时静态槽为空。

## 内存来源与玩家结构

- `id1\pak0.pak` 提取 `progs.dat`（QuakeC v6，201 个 entityfield）；`mg3\pak0.pak` 的 `progs.dat` 为 249 个 entityfield。字段均为 4 字节。
- `entvars` 基址 = `origin_x` 地址 − `0x28`；实体池槽 0 为玩家。
- 扫描唯一玩家特征（id1）：`health=100, currentammo=25, ammo_shells=25, nails/rockets/cells=0, max_health=100`，在多个独立进程唯一命中。
- 外部实体扫描/雷达共用同一布局：`stride = entityfields * 4 + 0xDC`（id1 `0x400`，mg3 `0x4C0`）；`classname 0x70`、`model 0x74`、`health 0xC0`、`items 0xE8`、`deadflag 0xF4`、`view_ofs 0xF8`（均为 entbase 偏移）。

### 静态基址链

```text
["quake_x64_steam.exe"+0x16BC1E0] → 玩家 origin_x（= entbase + 0x28）
["quake_x64_steam.exe"+0x16BC1E8] → 玩家 velocity_x（= entbase + 0x40，备用校验）
```

- 旧版 RVA `0x16BAF90` / `0x16BAF98` 在 Sep 5 2026 exe 中读到 0，已废弃。
- 在 `id1 start` 与 `mg3 start` 两个关卡均验证 `+0x16BC1E0` 解析到当前玩家实体；字段偏移不变。
- 模块基址受 ASLR 影响，表内必须写 `"quake_x64_steam.exe"+RVA`，不能写死绝对地址。
- 当前地图路径缓冲：`quake_x64_steam.exe + 0x168C500`（ASCII，如 `maps/map1.bsp`、`maps/e1m3.bsp`），可用来确认当前关卡/模式。

### 相对 origin_x 的字段偏移

| 字段 | entbase 偏移 | origin 基址偏移 | 表中类型 | 说明 |
| --- | --- | --- | --- | --- |
| `health` | 0xC0 | 0x98 | Float | id1 初始 100，mg3 初始 50 |
| `currentammo` | 0xD4 | 0xAC | Float | HUD 当前弹药 |
| `ammo_shells` | 0xD8 | 0xB0 | Float | 霰弹 |
| `ammo_nails` | 0xDC | 0xB4 | Float | 钉弹 |
| `ammo_rockets` | 0xE0 | 0xB8 | Float | 火箭弹 |
| `ammo_cells` | 0xE4 | 0xBC | Float | 电池弹 |
| `items` | 0xE8 | 0xC0 | Float | 位掩码（float32 存整数） |
| `weapon` | 0xC8 | 0xA0 | Float | 当前武器 ID |
| `max_health` | 0x13C | 0x114 | Float | 最大生命 |
| `armortype` | 0x144 | 0x11C | Float | 0.8 = 红甲 |
| `armorvalue` | 0x148 | 0x120 | Float | 护甲值 |

## `items` 位与武器/弹药解锁

| 位 | 值 | 说明 |
| --- | --- | --- |
| 标准武器 | `0x0001` ~ `0x0040` | Shotgun / Super Shotgun / Nailgun / Super Nailgun / Grenade Launcher / Rocket Launcher / Lightning Gun |
| Super Axe / Mjolnir | `0x0080` | mg3 新增；复用 `IT_EXTRA_WEAPON`，`weapon=128`；耗 `ammo_cells`，强化闪电单次 `SUB_F 15` |
| Axe | `0x1000` | 斧头，默认武器 ID 4096 |
| Laser Cannon | `0x800000` | mg3 新增；`weapon=8388608`；耗 `ammo_cells`，每发 `SUB_F 1`；`wwheel.txt` 中 `impulse=225`、`ammoicon=sb_cells` |
| 弹药类型 | `0x0100` / `0x0200` / `0x0400` / `0x0800` | shells / nails / rockets / cells |
| 护甲 | `0x2000` / `0x4000` / `0x8000` | 绿 / 黄 / 红甲位 |
| 钥匙 | `0x20000` / `0x40000` | IT_KEY1 银 / IT_KEY2 金 |

- `mg3` 的 `IT_ALL_WEAPONS = 0x10FF` 包含斧头与超级斧，**不含激光炮**；完整武器位为 `0x8010FF`。
- 主一键写 `items |= 0x80FFFF`（标准武器 + 超级斧 + 激光炮 + 四类弹药位 + 三个护甲位），不触碰 `0x20000` 以上的钥匙/强化高位。
- **Dawn of the Machine 没有新增弹药类型**；两把新武器都复用 `ammo_cells`。
- `items` 是 float32 编码的整数：必须 `math.floor(readFloat(addr)+0.5)` 后 `writeFloat`；用 `writeInt` 会变成极小浮点数，读回 0。
- 武器拥有权只由 `items` 位决定；`weapon` 只是当前武器 ID，`currentammo` 只是 HUD 弹药，不存在单独的“解锁字段”。

## 关键坑与修正

- 只写 `armorvalue` 时 HUD 不显示护甲；需同时 `items |= 护甲位`（一键含 `0xE000`）并设 `armortype=0.8`。
- 只改弹药储备不会立即刷新 HUD `currentammo`；脚本按当前 `weapon` 同步：
  - 霰弹枪/双管（weapon 1/2）→ 100
  - 钉枪/超级钉枪（weapon 4/8）→ 200
  - 榴弹/火箭筒（weapon 16/32）→ 100
  - 雷电枪/超级斧/激光炮（weapon 64/128/8388608）→ 300
  - 斧头（weapon 4096）不改
- 只写弹药不会授予武器：`W_ChangeWeapon` / `W_BestWeapon` 同时检查 `(items & 武器位)` 与对应弹药数；缺一个就切不过去。
- 冻结四类弹药后开火：游戏先 `ammo_shells -= 1` 再复制给 `currentammo`，冻结随即写回上限后 HUD 可能停在 99/299；不会耗尽，切枪恢复满值。
- 武器解锁记录在 `[ENABLE]` 把对应位 OR 进 `items`，用 `createTimer(nil, true)`（250ms）持续补写，Timer 存在 `_G.__quake_weapon_unlock_timers[KEY]`；`[DISABLE]` 停止并 `destroy()`。取消勾选只停止补写，不清除已写入的位。
- 脚本 `NAMES` 必须与 CE 记录 `Description` 逐字符一致（含全角标点）；不一致不会报错，只会漏锁。实测曾因 `护甲吸收率（Armortype）` 漏了 `，0.8=红甲` 导致 armortype 未冻结，后已修正。

## CE 7.6 成品与验证结果

成品表结构（30 条记录，表版本 46）：

- 根分组 `Quake Enhanced（64 位重制版）修改器`
- `★ 一键应用并锁定（满血200 / 满甲200 / 满弹）`（AA 内嵌 Lua）
- `② 武器解锁` 分组：全解锁 `items |= 0x8010FF` + 9 个单武器脚本（0x0001..0x0040、0x0080、0x800000）
- `③ 状态`：Health / Armor / Armortype
- `④ 四类弹药`：Shells / Nails / Rockets / Cells
- `⑤ 进阶`：当前武器弹药 / 当前武器 ID / items / max_health
- `⑥ 静态基址链`：`+16BC1E0` 玩家 origin 指针、`+16BC1E8` velocity 指针

验证记录：

- `id1 start`：初始 `health=100, items=0x1101`；主一键后 `health=200, armor=200, armortype=0.8, ammo=100/200/100/300, items=0x80FFFF, currentammo=100`；7 条锁定记录全部 `Active=true`。
- `mg3 start`：初始 `health=50, items=0x1101`；单超级斧 → `items=0x1181`；再加激光炮 → `0x801181`；外部覆盖回 `0x1101` 后 250ms 定时器恢复 `0x801181`；取消两把武器解锁后覆盖回 `0x1101` 不再被补写。
- 全解锁 `items |= 0x8010FF` → `items=0x8011FF`（保留初始 `0x100` 弹药位）；取消后停止补写。
- 主一键（mg3，当前武器设为激光炮 `8388608`）：`health=200, armor=200, armortype=0.8, ammo=100/200/100/300, items=0x80FFFF, currentammo=300`；取消后 7 条锁定项全部释放。
- `id1` 复验主一键同样通过；外部篡改数值后冻结写回恢复，取消激活后写入值保持。

## Dawn of the Machine 钥匙/门实体补充

以下来自解包本机 `mg3\pak0.pak` 全部 19 张 BSP + 官方 QuakeC 源码（`id-Software/quake-rerelease-qc` 的 `quakec_mg3/`），与 CE 修改 `items` 高位/钥匙时直接相关：

- 全部 `mg3` 地图只出现两种钥匙实体：`item_key1`（IT_KEY1=`0x20000`，银）与 `item_key2`（IT_KEY2=`0x40000`，金），没有第三种钥匙；按 worldtype 显示为钥匙 / 符文钥匙 / 钥匙卡。
- 门的钥匙标志是 `DOOR_GOLD_KEY=8`、`DOOR_SILVER_KEY=16`（与 Quake 原版不同）；门/按钮检查 `(items & other.items) == items`，使用后直接扣钥匙：`other.items -= self.items`；已持有同色钥匙时再捡同色不会叠加。
- `mg3` 没有全局固定颜色顺序。多色图结构：
  - `map4 Of Shattered Minds`：银1/金1，4 个按钮共用一套钥匙卡；起点侧两个按钮汇入 `key_door_count (count=2) → key_door`，后段另有按钮控制 `key_grate` / `train_bloody`；提前把钥匙耗在起点门会导致后面机关无法使用。
  - `map6 The Matriarch of Decay`：银1/金1，两个按钮汇入 `hellevator_cnt (count=2) → hellevator_door`，两把必须同时留到后面。
  - `map5 Requiem`：银2/金2；`map7 Revelation of the Arcane`：银1/金2；同色会分多阶段使用。`map2/map2b/map3/secret2/secret3` 均为银1金1加门组。
- 给修改器加“钥匙/全解锁”功能时，不要覆盖 `0x20000/0x40000` 位，也不要用“先银后金”之类的固定顺序假设去推断地图流程；直接按 `items` 当前值 OR 目标位最安全。

## 环境与自动化坑

- 采样/测试游戏与 CE 若带 `RUNASADMIN` 兼容性标记，UAC 会拦截自动化。做法：把 `<游戏目录>\rerelease` 复制成临时同名镜像（子目录使用 Junction 指向真实目录），把 CE 便携目录复制到临时目录，两者普通权限运行并互相附加；测试后先删 7 个 Junction 链接，再删镜像和 CE 副本，真实目录保持不动。
- 自动化前检查旧 CE 进程；autorun 只在全新 CE 进程执行。临时 `autorun\zz_*.lua` 完成后立即删除。
- `createTimer` 在 CE 后台/最小化时可能远慢于设定间隔；不要按固定秒数判断，轮询日志完成标记或留足余量。
- 提权启动常驻 CE 不要用 `Start-Process ... -Verb RunAs ... -Wait`（会等整个进程树卡住）；让内层脚本 `Start-Process CE -PassThru` 后退出，外层轮询日志。
- CE 记录 `vtSingle` / `vtQword` / `vtAutoAssembler`；`loadTable(path,false)`、`saveTable(path)`；记录偏移 0 基下标 `mr.Offset[0]`；表版本 46。