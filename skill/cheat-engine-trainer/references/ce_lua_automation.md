# CE 7.6 Lua 自动化：Quake Enhanced 构建与验证模板

CE 自带完整 API 文档：`<CE目录>\celua.txt`（查 `MemoryRecord Class`、`Addresslist Class`、`createTimer`、`openProcess`、`loadTable/saveTable`）。以下为 CE 7.6 对 Quake Enhanced 实测可用的写法，静态槽统一用 `quake_x64_steam.exe + 0x16BC1E0`。

## 1. 通过 autorun 构建表

把脚本临时放进 `<CE目录>\autorun\zz_quake_trainer_build.lua`，启动全新 CE 进程；脚本定时执行，构建后保存并写日志。完成后**立即删除** autorun 文件。

```lua
local LOG = [[C:\Temp\build.log]]
local OUT = [[C:\path\Quake Enhanced 修改器.CT]]
local function log(s) local f=io.open(LOG,'a'); if f then f:write(tostring(s)..'\n'); f:close() end end

local timer
timer = createTimer(1200)
timer.OnTimer = function(t)
  t.Enabled = false
  local ok, err = xpcall(function()
    local al = getAddressList()
    local root = al.createMemoryRecord()
    root.IsGroupHeader = true
    root.Description = "Quake Enhanced（64 位重制版）修改器"

    local mr = al.createMemoryRecord()
    mr.Description = "生命值（Health）"
    mr.Address = '"quake_x64_steam.exe"+16BC1E0'
    mr.OffsetCount = 1
    mr.Offset[0] = 0x98            -- origin 基址 + 0x98
    mr.Type = vtSingle             -- Float
    mr.Parent = root

    local slot = al.createMemoryRecord()
    slot.Description = "静态基址槽：[quake_x64_steam.exe+16BC1E0] → 玩家 origin_x（8字节指针）"
    slot.Address = '"quake_x64_steam.exe"+16BC1E0'
    slot.Type = vtQword            -- 8 字节指针
    slot.Parent = root

    local s = al.createMemoryRecord()
    s.Description = "★ 一键锁定"
    s.Type = vtAutoAssembler
    s.Script = [==[
[ENABLE]
{$lua}
if syntaxcheck then return end
-- 见下方一键脚本模板
{$asm}
[DISABLE]
{$lua}
if syntaxcheck then return end
-- 取消冻结
{$asm}
]==]
    s.Parent = root
  end, debug.traceback)
  log("BUILD "..tostring(ok).." "..tostring(err))
  if ok then log("SAVE "..tostring(saveTable(OUT))) end
  for i=0,getAddressList().Count-1 do
    local r=getAddressList().getMemoryRecord(i)
    log(string.format("%d|%s|type=%s|addr=%s|value=%s|ptr=%s", i, r.Description, tostring(r.Type), tostring(r.Address), tostring(r.Value), tostring(r.CurrentAddress)))
  end
end
```

- `Address` 写 `'"quake_x64_steam.exe"+16BC1E0'`（模块相对 RVA），CE 会规范化。
- `mr.Type`：`vtSingle`=Float、`vtQword`=8 Bytes、`vtAutoAssembler`=AA 脚本。
- 子项用 `mr.Parent = header`；分组头可设 `Collapsed=true`。
- 没有附加进程时 `r.Value` 为 `??`、`CurrentAddress=0` 属正常。
- 保存出的 XML 中偏移为十六进制文本（`<Offset>98</Offset>` 即 0x98）；CE 7.6 表版本为 46。

## 2. 一键脚本（AA + Lua）模板

```lua
[ENABLE]
{$lua}
if syntaxcheck then return end
local NAMES = {
  "生命值（Health）",
  "护甲值（Armor）",
  "护甲吸收率（Armortype，0.8=红甲）",
  "霰弹（Shells）",
  "钉弹（Nails）",
  "火箭弹（Rockets）",
  "电池弹（Cells）",
}
local m = getAddressSafe("quake_x64_steam.exe")
if getOpenedProcessID() == 0 or not m then
  if not openProcess("quake_x64_steam.exe") then error("未找到 quake_x64_steam.exe，请先启动游戏并进入关卡。") end
  m = getAddressSafe("quake_x64_steam.exe")
end
if not m then error("未能取得模块基址。") end
local origin = readPointer(m + 0x16BC1E0)
if not origin or origin == 0 then error("静态基址槽为空：请先进入关卡，再勾选本项。") end
local h = readFloat(origin + 0x98)
if not h or h ~= h or h <= 0 or h > 100000 then error("玩家实体校验失败。") end

local function wf(off, val) return writeFloat(origin + off, val) end
wf(0x98, 200)     -- health
wf(0x120, 200)    -- armorvalue
wf(0x11C, 0.8)    -- armortype（红甲）
local cur = readFloat(origin + 0xC0)
local items = math.floor(cur + 0.5)
writeFloat(origin + 0xC0, bOr(items, 0x80FFFF))  -- 武器(含 Super Axe + Laser Cannon) + 弹药位 + 护甲位
wf(0xB0, 100)     -- shells
wf(0xB4, 200)     -- nails
wf(0xB8, 100)     -- rockets
wf(0xBC, 300)     -- cells
local w = math.floor(readFloat(origin + 0xA0) + 0.5)
local ammoByWeapon = { [1]=100,[2]=100,[4]=200,[8]=200,[16]=100,[32]=100,[64]=300,[128]=300,[8388608]=300 }
if ammoByWeapon[w] then wf(0xAC, ammoByWeapon[w]) end

local al = getAddressList()
for _, name in ipairs(NAMES) do
  local rec = al.getMemoryRecordByDescription(name)
  if rec then rec.Active = true end           -- 激活后即持续冻结写回
end
{$asm}
[DISABLE]
{$lua}
if syntaxcheck then return end
local NAMES = {
  "生命值（Health）",
  "护甲值（Armor）",
  "护甲吸收率（Armortype，0.8=红甲）",
  "霰弹（Shells）",
  "钉弹（Nails）",
  "火箭弹（Rockets）",
  "电池弹（Cells）",
}
local al = getAddressList()
for _, name in ipairs(NAMES) do
  local rec = al.getMemoryRecordByDescription(name)
  if rec then rec.Active = false end
end
{$asm}
```

- 对 `rec.Active=true` 设置后可在验证脚本里查 `rec.Active` 为 true。
- 启动时没有附加进程也可工作：脚本先 `openProcess` 再写。
- `items` 必须按 Float 写：`bOr(math.floor(readFloat(addr)+0.5), mask)`；不要 `writeInt`。
- 一键写 `0x80FFFF` 不触碰钥匙高位（`0x20000` 银 / `0x40000` 金）；如果只做普通武器解锁用 `0x8010FF`，不要带护甲/弹药位。
- **描述不匹配不会报错，只会漏锁**；新增/改名记录后同步更新 NAMES。

## 3. 武器解锁持续补写脚本模板（以 Laser Cannon `0x800000` 为例）

```lua
[ENABLE]
{$lua}
if syntaxcheck then return end
local BIT = 0x800000
local KEY = "w800000"
local function apply()
  local m = getAddressSafe("quake_x64_steam.exe")
  if not m or getOpenedProcessID() == 0 then return false end
  local okp, origin = pcall(readPointer, m + 0x16BC1E0)
  if not okp or not origin or origin == 0 then return false end
  local okh, h = pcall(readFloat, origin + 0x98)
  if not okh or not h or h ~= h or h <= 0 or h > 100000 then return false end
  local okI, itemsF = pcall(readFloat, origin + 0xC0)
  if not okI or not itemsF or itemsF ~= itemsF or itemsF < 0 or itemsF > 16777216 then return false end
  local items = math.floor(itemsF + 0.5)
  if bAnd(items, BIT) == BIT then return true end
  local okw, res = pcall(writeFloat, origin + 0xC0, bOr(items, BIT))
  return okw and res and true or false
end
local m = getAddressSafe("quake_x64_steam.exe")
if getOpenedProcessID() == 0 or not m then
  if not openProcess("quake_x64_steam.exe") then error("未找到 quake_x64_steam.exe，请先启动游戏并进入关卡。") end
  m = getAddressSafe("quake_x64_steam.exe")
end
if not m then error("未能取得模块基址。") end
local origin = readPointer(m + 0x16BC1E0)
if not origin or origin == 0 then error("静态基址槽为空：请先进入关卡，再勾选本项。") end
if not apply() then error("写入 items 失败：请确认玩家实体有效。") end
local reg = _G.__quake_weapon_unlock_timers
if not reg then reg = {}; _G.__quake_weapon_unlock_timers = reg end
if reg[KEY] then
  reg[KEY].Enabled = false
  if reg[KEY].destroy then reg[KEY].destroy() end
  reg[KEY] = nil
end
local t = createTimer(nil, true)
t.Interval = 250
t.OnTimer = function() apply() end
t.Enabled = true
reg[KEY] = t
{$asm}
[DISABLE]
{$lua}
if syntaxcheck then return end
local KEY = "w800000"
local reg = _G.__quake_weapon_unlock_timers
if reg and reg[KEY] then
  reg[KEY].Enabled = false
  if reg[KEY].destroy then reg[KEY].destroy() end
  reg[KEY] = nil
end
{$asm}
```

- Dawn 新武器位：Super Axe / Mjolnir `BIT=0x0080`、`KEY="w0080"`；Laser Cannon `BIT=0x800000`、`KEY="w800000"`；全解锁 `BIT=0x8010FF`、`KEY="all"`。
- 取消勾选只停止 Timer，不会撤销已写入的 `items` 位；要复原请手动写回或重进关卡。
- 只解锁武器位不给弹药；对应的 `ammo_cells > 0` 才能切换（新武器都用电池弹）。

## 4. 在 CE 内加载成品并验证

```lua
local OUT = [[C:\path\Quake Enhanced 修改器.CT]]
local LOG = [[C:\Temp\test.log]]
local function log(s) local f=io.open(LOG,'a'); if f then f:write(tostring(s)..'\n'); f:close() end end

local timer
timer = createTimer(100)
local state, tick = 0, 0
timer.OnTimer = function(t)
  tick = tick + 1
  if state == 0 and tick >= 20 then
    state, tick = 1, 0
    local ok, err = xpcall(function()
      log("OPEN "..tostring(openProcess("quake_x64_steam.exe")).." pid="..tostring(getOpenedProcessID()))
      loadTable(OUT, false)                 -- 文件用 2 参数
      local al = getAddressList()
      local m = getAddress("quake_x64_steam.exe")
      local origin = readPointer(m + 0x16BC1E0)
      for i=0,al.Count-1 do
        local r=al.getMemoryRecord(i)
        log(string.format("[%02d] active=%s addr=0x%X val=%s | %s", i, tostring(r.Active), tonumber(r.CurrentAddress) or 0, tostring(r.Value), r.Description))
      end
      log(string.format("origin=0x%X health=%.2f items=%.0f", origin, readFloat(origin+0x98), readFloat(origin+0xC0)))
    end, debug.traceback)
    log("STATE0 ok="..tostring(ok).." "..tostring(err))
  elseif state == 1 and tick >= 10 then
    state, tick = 2, 0
    local al = getAddressList()
    local mainRec = al.getMemoryRecordByDescription("★ 一键应用并锁定（满血200 / 满甲200 / 满弹）")
    mainRec.OnActivationFailure = function(rec, reason, text) log("FAIL "..tostring(reason).." "..tostring(text)); return false end
    mainRec.Active = true
    log("ACTIVATED active="..tostring(mainRec.Active))
  elseif state == 2 and tick >= 15 then
    state, tick = 3, 0
    -- 直接篡改内存，模拟受伤/开火
    local origin = readPointer(getAddress("quake_x64_steam.exe") + 0x16BC1E0)
    writeFloat(origin + 0x98, 55)
    log("SABOTAGE health="..readFloat(origin+0x98))
  elseif state == 3 and tick >= 20 then
    state, tick = 4, 0
    local origin = readPointer(getAddress("quake_x64_steam.exe") + 0x16BC1E0)
    log("AFTER_FREEZE health="..readFloat(origin+0x98))   -- 应恢复为 200
    local mainRec = getAddressList().getMemoryRecordByDescription("★ 一键应用并锁定（满血200 / 满甲200 / 满弹）")
    mainRec.Active = false
    writeFloat(origin + 0x98, 77)
    log("UNFROZEN health="..readFloat(origin+0x98))
  elseif state == 4 and tick >= 15 then
    state = 5; t.Enabled = false
    log("TEST_DONE")
  end
end
```

- 验证武器解锁：启用单武器记录后读 `items` 确认位已置；直接 `writeFloat(origin+0xC0, 原值)` 覆盖，等待超过 250ms（考虑 CE 后台 Timer 变慢，多留时间）确认恢复；取消激活后再覆盖回原值，确认保持不被补写，Timer 注册表对应键为 `nil`。
- 验证主一键：检查 7 条状态/弹药记录 `Active=true`，值应为 200/200/0.8/100/200/100/300；外部写小值后恢复；取消激活后写入值保持。
- `mg3 start` 与 `id1 start` 都跑一遍：初始 `health` 分别为 50 / 100，`items` 均为 `0x1101`；主一键后 `items=0x80FFFF`，`currentammo` 按武器为 300（mg3 选激光炮）或 100（id1 霰弹枪）。

## 5. 常见坑（Quake Enhanced）

- 旧 RVA `0x16BAF90/0x16BAF98` 在新版 exe 为 0，必须用 `0x16BC1E0/0x16BC1E8`；主菜单静态槽可能为空，先进关卡。
- `items` 是 Float 位掩码；`writeInt` 写入会坏值；写掩码用 `bOr`，不要覆盖钥匙高位。
- 只写 `armorvalue` 不显示护甲；需要护甲位与 `armortype`。只写弹药不刷新 HUD；按 `weapon` 同步 `currentammo`。
- 冻结弹药后 HUD 可能停在上限−1，切枪会恢复；不是锁定失败。
- 自动化前先结束旧 CE（新进程可能只把命令转交给旧实例，新 autorun 不执行）；临时 `autorun\zz_*.lua` 必须在结束前删除。
- `createTimer` 在 CE 后台/最小化/受到模态框影响时触发远慢于设定值；轮询日志的 `TEST_DONE`，不要按固定秒数判断。
- 激活脚本期间不要让错误弹窗出现；`OnActivationFailure` 只记录不重试。
- 返回多个字节要用 `readBytes(addr, n, true)`；验证结束把测试修改的数值恢复，保持可继续游玩的状态。
- 原游戏/CE 路径若带 `RUNASADMIN` 兼容性标记，提权/UAC 会卡自动化；用临时镜像目录（复制 `rerelease` + 子目录 Junction，复制 CE 到临时目录）普通权限跑，清理时先删 Junction 再删目录。
- 提权启动常驻 CE 不要用 `Start-Process ... -Verb RunAs ... -Wait`（会等待整个进程树）；让内层脚本 `Start-Process CE -PassThru` 后退出，外层轮询日志。