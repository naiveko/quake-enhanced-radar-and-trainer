# Quake Enhanced 雷达 Mod v1.0.0

Quake Enhanced（Kex 原生引擎，2026-09-05 版本，含 `id1` 主线与 `mg3` Dawn of the Machine）的外部雷达覆盖层：只读取游戏进程内存并在游戏窗口上叠加透明指引，**不注入 DLL、不修改游戏文件、不改动游戏存档或配置**。

- 红色标记：距离玩家最近的存活敌人（`敌人 xx m`；模型或类名含 `boss` / `shub` 时显示 `BOSS xx m`）。
- 黄色标记：按固定队列逐个指引的秘密地点（`秘密 xx m`）；发现当前秘密后队列才推进到下一个，不会因玩家靠近别的秘密而切换。
- 青绿色标记：按本关钥匙阶段指引的钥匙或钥匙门（`银钥匙 / 金钥匙 / 银钥匙门 / 金钥匙门 xx m`）；拿到当前颜色的钥匙后指向同色未打开的门，门打开或钥匙触发器失效后才进入下一颜色。
- 目标在画面内：目标位置画菱形 + 标签；在画面外或背后：屏幕边缘画同色方向箭头 + 标签。
- 左上角摘要条一行显示三类目标与距离；多个标签自动避让；左上角目标摘要条与画面内标记均带深色描边底。
- 按 **F8** 开关全部指引（默认开启，写回配置文件），底部显示 1.2 秒 `雷达：开` / `雷达：关`。
- 托盘图标：双击切换显示，右键菜单可切换或退出。
- 游戏不是前台窗口、最小化或玩家死亡时自动隐藏覆盖层，回到游戏后自动恢复。
- 每 200ms 重新扫描一次；游戏进程退出后自动等待并在新进程启动后重新附着（已验证重启游戏进程）。
- 高 DPI 适配：进程声明 Per-Monitor V2 DPI 感知，按物理客户区计算覆盖层位置与缩放；在 Windows 150% 缩放的 1024×768 客户区实机验证。

## 文件结构

```text
Quake 雷达Mod\
├─ src\QuakeRadar.cs             单文件 C# 源码（WinForms + ReadProcessMemory）
├─ build.ps1                     编译脚本（.NET Framework 4.x csc）
├─ bin\QuakeRadar.exe            编译产物（运行本程序）
├─ bin\QuakeRadar.ini            默认配置（放在 exe 同目录）
├─ 启动雷达.bat                  普通权限启动
├─ 以管理员身份启动雷达.bat      UAC 提权启动（游戏以管理员身份运行时使用）
├─ screenshots\                  实机截图
├─ README.md                     本文件
└─ Quake 雷达Mod v1.0.0.zip      可分发压缩包（exe、ini、启动脚本、README）
```

正式版本只包含 `bin\`、启动脚本和本说明，不含任何测试脚本、内存注入组件或进程附加器；测试脚本只在临时目录使用过。

## 使用

1. 先启动 Quake Enhanced（`rerelease\quake_x64_steam.exe`）并进入关卡。
2. 运行压缩包或 `bin\` 目录中的启动脚本：
   - 游戏普通权限运行：双击 `启动雷达.bat`。
   - 游戏通过兼容性“以管理员身份运行”：双击 `以管理员身份启动雷达.bat`，在 UAC 提示中允许。
   - 也可以直接运行 `QuakeRadar.exe`；如果游戏是管理员权限，托盘会弹出提示无法读取游戏内存。
3. 雷达默认自动附着并显示，无需输入命令或切换窗口。未启动游戏时程序停在托盘，游戏启动后自动附着。
4. 按 **F8** 开关，或在托盘图标上双击切换；右键托盘图标可退出。

- 雷达不要求放在游戏目录，可放在任意可写目录；默认从自身目录读取 `QuakeRadar.ini`。不要把程序放在只读目录（如 `Program Files`），否则无法保存 `Enabled` 状态。
- 未要求以管理员身份运行雷达；只有游戏进程以更高权限运行时才需要提权，否则使用普通脚本即可。

## 判定规则与内存依据

以下偏移和实体特征均来自对本机 `quake_x64_steam.exe`（2026-09-05 Vulkan 版）内存的实测，主要针对 `id1` 与 `mg3`，并在 `hipnotic` 上做了扩展验证。

### 模块静态地址（RVA）

| 用途 | RVA | 读取方式 |
| --- | --- | --- |
| 玩家 `origin` 指针 | `0x16BC1E0` | `moduleBase + RVA` 处 8 字节指针 `originPtr`；`playerBase = originPtr - 0x28`，槽位 0 为玩家实体 |
| 玩家 `velocity` 指针 | `0x16BC1E8` | 仅作为邻近布局校验参考，不参与目标判定 |
| 当前地图路径缓冲 | `0x168C500` | 模块内联 ASCII 缓冲，内容为 `maps/<map>.bsp`（`id1`、`mg3`、`hipnotic` 均已验证） |

- 玩家在实体池的槽位 0，其余实体依次按步长排列；扫描槽数从 4096 开始向下探测可读块（4096/3072/2048/…）。
- 程序不依赖固定基址：每次附着都从当前进程模块基址计算 RVA；重启游戏后自动重算。
- 只读取游戏进程内存，不调用 `WriteProcessMemory`；不向游戏注入代码，不创建远程线程。

### progs 与实体步长

- 自动枚举游戏目录及子目录（`id1`、`mg3`、`hipnotic`、`rogue`、`mg1`、`dopa`、`ctf`），从 `*.pak` 中读取 `progs.dat`（找不到 pak 时读取散装 `progs.dat`）。
- 校验 `progs.dat` 头部 `version == 6`，读取 `numstrings`、字符串表与 `entityfields`；实体步长 `stride = entityfields * 4 + 0xDC`。
- 通过玩家实体的 `classname == "player"` 且 `model == "progs/player.mdl"` 匹配当前生效的 progs 表，从而区分 `id1` 与 `mg3`。
- 实体字段偏移（字节）：

| 字段 | 偏移 | 字段 | 偏移 |
| --- | --- | --- | --- |
| `absmin` | `0x04` | `origin` | `0x28` |
| `absmax` | `0x10` | `velocity` | `0x40` |
| `solid` | `0x24` | `classname` / `model` | `0x70` / `0x74` |
| `mins` / `maxs` | `0x84` / `0x90` | `touch` / `think` | `0xA8` / `0xB0` |
| `health` | `0xC0` | `items` | `0xE8`（float 取整成位掩码） |
| `deadflag` | `0xF4` | `view_ofs` | `0xF8` |
| `v_angle` | `0x118` | `spawnflags` | `0x164` |
| `message` | `0x18C` | | |

### 敌人

- 条件：`solid == 3`（SOLID_SLIDEBOX）、`health > 0`、`deadflag == 0`、`model` 以 `.mdl` 结尾、且不是 `progs/v_*` 第一人称模型或 `progs/player.mdl`。
- 扫描全部槽位每次重新选择与玩家眼睛位置（`origin + view_ofs`）欧氏距离最近的一个；水平/竖直相同按先出现的槽位。
- 只读 `model` / `classname` 判断 Boss 标签；地图实体来自 BSP 的 `classname` 可能是动态字符串偏移，无法解析时只看 `model` 路径（如 `progs/boss.mdl`）。

### 秘密地点（固定队列）

- 识别 `message == "$qc_found_secret"` 的实体（标准 `trigger_secret`），中心取 `mins`/`maxs` 几何中心。
- 激活条件：`solid == 1` 且 `think == 0`。
- 进入关卡第一次扫描时，把全部仍激活的秘密按到玩家出生点的距离升序排列成固定队列；此后永远只取队列中第一个仍激活的秘密作为唯一目标，不因玩家靠近其他秘密切换。
- 当前目标满足以下任一条件视为已发现并推进下一个：实体从实体池消失、`solid`/`think` 改变、`touch` 函数索引改变、或中心位置变化超过 4 单位。
- 玩家死亡重生或重新加载同一地图时实体恢复激活，队列会自动回到第一个仍激活的秘密。

### 钥匙与钥匙门（分阶段状态机）

- 玩家钥匙位：`items & 0x20000` 为银钥匙，`items & 0x40000` 为金钥匙。
- **钥匙拾取物**：`solid == 1`、`model` 路径含 `key`、`items` 含钥匙位；位置取 `origin`。
- **钥匙门/钥匙触发器**：
  - `solid == 4` 且 `items` 含钥匙位：`id1` / `mg3` 的带钥匙 `func_door`，位置取 `absmin`/`absmax` 中心；
  - `solid == 1`、`items` 含钥匙位且不是钥匙模型：`hipnotic` 的 `trigger_usekey` 触发体积，位置取 `absmin`/`absmax` 中心。
- 阶段顺序：
  1. 尚未持有当前颜色钥匙：在进入该颜色阶段时锁定离玩家最近的该色钥匙拾取物，之后不因同色其他拾取物更近而切换；拾取后（玩家 `items` 出现钥匙位）进入该颜色的门阶段。
  2. 已持有当前颜色钥匙：选一扇同色仍关闭的门并锁定。同色有多扇门时，有下一把待拿钥匙则优先离下一把钥匙最近的门，否则选离玩家最近的门；选中后不随距离切换。门中心相对初始位置移动超过 16 单位、`solid` 变化、实体消失或 `items` 清空即判定已打开；`trigger_usekey` 触摸触发后会变为 `solid=0` 并被移除。
  3. 当前颜色钥匙阶段完成后进入下一种颜色；全部完成后钥匙目标显示 `—`。
- 已提前拿到后面阶段的钥匙时，轮到该颜色会跳过拾取物直接指门。
- **内置钥匙颜色顺序表**（`S = 银 -> 银门，G = 金 -> 金门`，仅对 `id1` 以下关卡）：

| 关卡 | 顺序 | 关卡 | 顺序 |
| --- | --- | --- | --- |
| e1m5 | S → G | e1m6 | G → S |
| e2m1 | S → G | e2m4 | G → S |
| e3m2 | S → G | e4m3 | G → S |
| e4m5 | G → S | e4m6 | G → S |
| e4m8 | G → S | | |

- 未列出的关卡（包括 `mg3` 多色钥匙关卡、`hipnotic` 等扩展）：按各颜色最近钥匙拾取物到出生点的距离升序推断颜色顺序；单色关卡不受影响。

### 投影与绘制

- 使用 Quake `AngleVectors` 公式把目标世界坐标投影到屏幕：`focal = (W/2) / tan(Fov/2)`，FOV 默认 90（配置范围 40–150）。
- 目标在当前视角前方且投影落在客户区内：菱形标记 + 标签；在背后或画面外：按相机空间方向 `(dx, -dy)` 画屏幕边缘箭头 + 标签。
- 距离换算：`1 Quake unit = 0.0254 m`。
- 覆盖层为无边框、鼠标穿透、不抢焦点的透明 WinForms 顶层窗口；`TransparencyKey` 透明底，硬边矩形 + 抗锯齿菱形/箭头避免紫红描边。
- 隐藏条件：游戏窗口不是前台窗口、最小化、`health <= 0` 或 `deadflag != 0`。

## 配置

配置文件与 exe 同目录，文件名 `QuakeRadar.ini`（UTF-8）。首次修改用 F8 切换时程序会写回该文件。

```ini
[General]
Enabled=true
ShowEnemies=true
ShowSecrets=true
ShowKeys=true
ShowDistance=true
ShowSummary=true
MarkerScale=1.00
ToggleKey=F8
Fov=90
PlayerOriginRva=0x16BC1E0
MapNameRva=0x168C500

[Diagnostics]
VerboseLog=false
```

| 配置项 | 默认 | 说明 |
| --- | --- | --- |
| `Enabled` | `true` | 启动时是否显示；F8 切换后自动写回 |
| `ShowEnemies` / `ShowSecrets` / `ShowKeys` | `true` | 分别开关敌人 / 秘密 / 钥匙指引 |
| `ShowDistance` | `true` | 标签和摘要是否附带米数 |
| `ShowSummary` | `true` | 是否显示左上角摘要条 |
| `MarkerScale` | `1.00` | 标记整体缩放，限制 0.5–2.0 |
| `ToggleKey` | `F8` | 开关按键（`F1`–`F12`、`A`–`Z`、`0`–`9`、`SPACE`、`TAB`、`INSERT`、`DELETE`、`HOME`、`END`、`PAGEUP`、`PAGEDOWN` 等） |
| `Fov` | `90` | 相机垂直 FOV，限制 40–150 |
| `PlayerOriginRva` | `0x16BC1E0` | 玩家 origin 指针槽 RVA；游戏更新后可在此改 |
| `MapNameRva` | `0x168C500` | 当前地图路径缓冲 RVA |
| `VerboseLog` | `false` | 写入同目录 `QuakeRadar.log`：附着、progs/步长、关卡计划、秘密/钥匙目标切换 |

## 已验证内容

测试环境：Windows 150% DPI，测试镜像 `_quake_radar_test`（复制自真实游戏目录的 `rerelease` 与子目录，不改真实游戏目录），游戏标题 `Quake- Version Date: Sep 5 2026 (Vulkan)`。

| 项目 | 结果 |
| --- | --- |
| `mg3` `map1` | 识别 `mod=mg3 fields=249 stride=0x4C0 scanSlots=4096`；计划 `secrets=6 pickups=1（银钥匙#190）doors=2（银钥匙门#129/#135）keyOrder=S`；截图 `screenshots\mg3_map1.png`：摘要 `敌人 35m / 秘密 23m / 银钥匙 57m` |
| `id1` `e1m3` | `mod=id1 fields=201 stride=0x400`；计划 `secrets=3 pickups=1（金钥匙#75）doors=2（#39/#40）keyOrder=G`；截图 `screenshots\id1_e1m3.png` |
| `id1` 拾取钥匙→门 | 向玩家 `items` 写入金钥匙位后日志由 `金钥匙#75` 切为 `金钥匙门#40`；摘要与绿色箭头切换，截图 `screenshots\id1_e1m3_keydoor.png`；同色两扇门中锁定离玩家更近的 #40 |
| 秘密队列 | 在 `mg3 map1` 触发第一个秘密后日志由 `#69（1/6）` 推进到 `#74（2/6）`，不因其他秘密距离切换 |
| 钥匙门锁定与推进 | `mg3 map1` 拾取银钥匙后切为 `银钥匙门#129`，同色更近的 #135 未被改选；模拟把 #129 中心上移 120 单位后日志变为 `钥匙目标 -> 无` |
| 多色状态机（`hipnotic` `hip1m2`） | `fields=243 stride=0x4A8`；计划 `secrets=2 pickups=2（银#101/金#208）doors=2（触发器#188 银 / #202 金）keyOrder=G→S`；实测给金钥匙→`金钥匙门#202`→触发器失效后→`银钥匙#101`→给银钥匙→`银钥匙门#188`→失效后→`无` |
| `trigger_usekey` 实机触发 | 把玩家移入银触发体积并持有银钥匙后，实体由 `solid=1` 变为 `solid=0`、`nextthink=-1` 并被移除，符合门判定 |
| F8 开关与配置写回 | 按 F8 后日志 `用户切换雷达: 关`、INI `Enabled=false`；再按恢复 `Enabled=true`，底部显示 `雷达：开` 提示条 |
| 游戏失焦/恢复 | 切换前台窗口后覆盖层窗口不可见；恢复游戏前台后重新可见 |
| 死亡隐藏与恢复 | 玩家 `deadflag=3` 后覆盖层隐藏；恢复 `health=100 / deadflag=0 / solid=3` 后显示 |
| 进程重启重附着 | 关闭游戏后日志 `游戏进程已退出`；启动新进程后自动 `已附着进程` 并重建关卡计划 |
| 帧内敌人/秘密/钥匙渲染 | `mg3 map1`、`id1 e1m3` 实机截图核对菱形、屏幕边缘箭头方向、标签避让、摘要条全部正常 |

## 未验证与已知限制

- 同进程控制台 `map` 切图未在实机跑通；已实现按 `0x168C500` 地图名变化重建关卡计划，已实测的是重启进程后的重新附着。
- `mg3` 实际上只有银、金两种钥匙（`item_key1` / `item_key2`），不存在第三色钥匙或全局固定颜色顺序。多色关卡（`map2`、`map2b`、`map3`、`map4`、`map5`、`map6`、`map7`、`secret2`、`secret3`）里存在同一套钥匙供多处机关选择消耗（`map4`）、两色钥匙同时计数才开门（`map6`）、同色钥匙多阶段使用（`map5`、`map7`）等情况；当前按出生点距离推断的单一颜色链只适用于简单单阶段流程，不能保证与这些地图的实际流程一致。
- `hipnotic` 仅验证 `hip1m2` 的计划与多色触发器状态；`rogue` / `mg1` / `dopa` / `ctf` 只按同一 progs 字段布局与步长公式做了代码支持，未逐关实机验证。非官方 mod 不在支持范围。
- 只覆盖钥匙拾取物、带钥匙的门/`trigger_usekey` 与 `trigger_secret` 秘密；未覆盖 `rune` 门、`trigger_rune_relay` 等其他推进机关。
- 游戏暂停菜单、控制台打开时不会自动隐藏；Vulkan 独占全屏下的覆盖层未测试（窗口化 / 无边框窗口 Vulkan 正常）。
- 高权限（兼容性“以管理员身份运行”）的游戏进程未在测试中实际启动对比；程序会在无法打开进程时通过托盘气泡提示使用管理员启动脚本。
- 依赖 2026-09-05 版本的静态 RVA；游戏更新后 RVA 可能变化，需要重新校验并修改 `PlayerOriginRva` / `MapNameRva`（或重新发布版本）。不承诺对其他版本可用。

## 重新编译

```powershell
cd .\radar-mod
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

- `build.ps1` 使用系统自带 `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`（C# 5），先把源码和输出复制到 `%TEMP%\QuakeRadarBuild` 编译，再覆盖 `bin\QuakeRadar.exe`；`bin\QuakeRadar.ini` 不存在时会生成默认配置。
- 依赖仅为 .NET Framework 4.x 的 `System.dll`、`System.Core.dll`、`System.Drawing.dll`、`System.Windows.Forms.dll`；Windows 10/11 已内置，无需安装额外运行库。
- 修改代码前先关闭正在运行的 `QuakeRadar.exe`（否则 `bin\QuakeRadar.exe` 被占用，复制会失败）。

## 实现说明

- 选择外部覆盖层而不是 BepInEx/注入插件：Quake Enhanced 是 Kex 原生引擎，没有可直接挂载 HUD Mod 的官方脚本接口；实体数据来自 QuakeC progs 实体池，适合用只读 `ReadProcessMemory` 扫描。外部覆盖层不需要修改游戏目录或注入代码，游戏更新导致 RVA 失效时也只需调整静态地址。
- 程序为单实例（互斥量 `QuakeRadarMod_SingleInstance`），重复启动会直接退出。
- 每次扫描只读取实体池约 4096 × 步长（`id1` 约 4MB、`mg3` 约 4.9MB），200ms 一次；所有目标选择与状态推进均在雷达进程内完成，不写入游戏内存。
- 没有使用任何第三方库或运行库；托盘图标使用系统默认图标。