using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace QuakeRadar
{
    internal static class Native
    {
        public const int PROCESS_VM_READ = 0x0010;
        public const int PROCESS_QUERY_INFORMATION = 0x0400;

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr OpenProcess(int access, bool inheritHandle, int processId);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool CloseHandle(IntPtr handle);

        [DllImport("kernel32.dll", SetLastError = true, EntryPoint = "ReadProcessMemory")]
        public static extern bool ReadProcessMemory(IntPtr hProcess, IntPtr baseAddress, byte[] buffer, IntPtr size, out IntPtr bytesRead);

        [DllImport("user32.dll")]
        public static extern bool GetClientRect(IntPtr hWnd, out RECT rect);

        [DllImport("user32.dll")]
        public static extern bool ClientToScreen(IntPtr hWnd, ref POINT point);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern IntPtr GetAncestor(IntPtr hWnd, uint flags);

        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern short GetAsyncKeyState(int vKey);

        [DllImport("user32.dll")]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SetProcessDPIAware();

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SetProcessDpiAwarenessContext(IntPtr dpiContext);

        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint SWP_SHOWWINDOW = 0x0040;
        public const uint GA_ROOT = 2;

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;
        }

        public static void EnableDpiAwareness()
        {
            try
            {
                SetProcessDpiAwarenessContext(new IntPtr(-4));
                return;
            }
            catch
            {
            }
            try
            {
                SetProcessDPIAware();
            }
            catch
            {
            }
        }
    }

    internal sealed class RadarConfig
    {
        public bool Enabled = true;
        public bool ShowEnemies = true;
        public bool ShowSecrets = true;
        public bool ShowKeys = true;
        public bool ShowDistance = true;
        public bool ShowSummary = true;
        public float MarkerScale = 1.0f;
        public string ToggleKey = "F8";
        public float Fov = 90.0f;
        public string PlayerOriginRva = "0x16BC1E0";
        public string MapNameRva = "0x168C500";
        public bool VerboseLog = false;

        public string IniPath;

        public static RadarConfig Load(string path)
        {
            RadarConfig cfg = new RadarConfig();
            cfg.IniPath = path;
            try
            {
                if (File.Exists(path))
                {
                    foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
                    {
                        string line = raw.Trim();
                        if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";") || line.StartsWith("["))
                        {
                            continue;
                        }
                        int eq = line.IndexOf('=');
                        if (eq <= 0)
                        {
                            continue;
                        }
                        string key = line.Substring(0, eq).Trim();
                        string val = line.Substring(eq + 1).Trim();
                        switch (key.ToLowerInvariant())
                        {
                            case "enabled": cfg.Enabled = ParseBool(val, cfg.Enabled); break;
                            case "showenemies": cfg.ShowEnemies = ParseBool(val, cfg.ShowEnemies); break;
                            case "showsecrets": cfg.ShowSecrets = ParseBool(val, cfg.ShowSecrets); break;
                            case "showkeys": cfg.ShowKeys = ParseBool(val, cfg.ShowKeys); break;
                            case "showdistance": cfg.ShowDistance = ParseBool(val, cfg.ShowDistance); break;
                            case "showsummary": cfg.ShowSummary = ParseBool(val, cfg.ShowSummary); break;
                            case "markerscale":
                                {
                                    float f;
                                    if (float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out f))
                                    {
                                        cfg.MarkerScale = Math.Max(0.5f, Math.Min(2.0f, f));
                                    }
                                }
                                break;
                            case "togglekey": cfg.ToggleKey = val; break;
                            case "fov":
                                {
                                    float f;
                                    if (float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out f))
                                    {
                                        cfg.Fov = Math.Max(40f, Math.Min(150f, f));
                                    }
                                }
                                break;
                            case "playeroriginrva": cfg.PlayerOriginRva = val; break;
                            case "mapnamerva": cfg.MapNameRva = val; break;
                            case "verboselog": cfg.VerboseLog = ParseBool(val, cfg.VerboseLog); break;
                        }
                    }
                }
            }
            catch
            {
            }
            return cfg;
        }

        public void Save()
        {
            if (string.IsNullOrEmpty(IniPath))
            {
                return;
            }
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("; Quake Enhanced 雷达 Mod 配置文件（UTF-8）");
                sb.AppendLine("; Enabled 控制启动时是否显示雷达；游戏内按 ToggleKey 切换后会自动写回这里。");
                sb.AppendLine("[General]");
                sb.AppendLine("Enabled=" + (Enabled ? "true" : "false"));
                sb.AppendLine("ShowEnemies=" + (ShowEnemies ? "true" : "false"));
                sb.AppendLine("ShowSecrets=" + (ShowSecrets ? "true" : "false"));
                sb.AppendLine("ShowKeys=" + (ShowKeys ? "true" : "false"));
                sb.AppendLine("ShowDistance=" + (ShowDistance ? "true" : "false"));
                sb.AppendLine("ShowSummary=" + (ShowSummary ? "true" : "false"));
                sb.AppendLine("MarkerScale=" + MarkerScale.ToString("0.##", CultureInfo.InvariantCulture));
                sb.AppendLine("ToggleKey=" + ToggleKey);
                sb.AppendLine("Fov=" + Fov.ToString("0.##", CultureInfo.InvariantCulture));
                sb.AppendLine("PlayerOriginRva=" + PlayerOriginRva);
                sb.AppendLine("MapNameRva=" + MapNameRva);
                sb.AppendLine();
                sb.AppendLine("[Diagnostics]");
                sb.AppendLine("VerboseLog=" + (VerboseLog ? "true" : "false"));
                File.WriteAllText(IniPath, sb.ToString(), new UTF8Encoding(false));
            }
            catch
            {
            }
        }

        public long GetPlayerOriginRva()
        {
            return ParseHexOrDec(PlayerOriginRva, 0x16BC1E0L);
        }

        public long GetMapNameRva()
        {
            return ParseHexOrDec(MapNameRva, 0x168C500L);
        }

        public int GetToggleVk()
        {
            string s = (ToggleKey ?? "").Trim().ToUpperInvariant();
            if (s.Length == 0)
            {
                return 0x77; // F8
            }
            if (s.Length >= 2 && s[0] == 'F')
            {
                int n;
                if (int.TryParse(s.Substring(1), out n) && n >= 1 && n <= 12)
                {
                    return 0x70 + (n - 1);
                }
            }
            if (s == "SPACE") return 0x20;
            if (s == "TAB") return 0x09;
            if (s == "INSERT") return 0x2D;
            if (s == "DELETE") return 0x2E;
            if (s == "HOME") return 0x24;
            if (s == "END") return 0x23;
            if (s == "PAGEUP") return 0x21;
            if (s == "PAGEDOWN") return 0x22;
            if (s.Length == 1)
            {
                char c = s[0];
                if (c >= 'A' && c <= 'Z') return 0x41 + (c - 'A');
                if (c >= '0' && c <= '9') return 0x30 + (c - '0');
            }
            return 0x77;
        }

        private static bool ParseBool(string s, bool fallback)
        {
            if (string.IsNullOrEmpty(s)) return fallback;
            s = s.Trim().ToLowerInvariant();
            if (s == "true" || s == "1" || s == "yes" || s == "on") return true;
            if (s == "false" || s == "0" || s == "no" || s == "off") return false;
            return fallback;
        }

        private static long ParseHexOrDec(string s, long fallback)
        {
            if (string.IsNullOrEmpty(s)) return fallback;
            s = s.Trim();
            try
            {
                if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                {
                    return Convert.ToInt64(s.Substring(2), 16);
                }
                return Convert.ToInt64(s, CultureInfo.InvariantCulture);
            }
            catch
            {
                return fallback;
            }
        }
    }

    internal sealed class ProgsTable
    {
        public string ModName;
        public int Fields;
        public byte[] Strings;

        public int Stride
        {
            get { return Fields * 4 + 0xDC; }
        }

        public string Resolve(int offset)
        {
            if (Strings == null || offset <= 0 || offset >= Strings.Length)
            {
                return null;
            }
            int end = offset;
            while (end < Strings.Length && Strings[end] != 0)
            {
                end++;
            }
            if (end <= offset)
            {
                return null;
            }
            return Encoding.UTF8.GetString(Strings, offset, end - offset);
        }

        public static List<ProgsTable> Discover(string gameDir)
        {
            List<ProgsTable> result = new List<ProgsTable>();
            if (string.IsNullOrEmpty(gameDir) || !Directory.Exists(gameDir))
            {
                return result;
            }

            List<string> dirs = new List<string>();
            dirs.Add(gameDir);
            try
            {
                string[] subs = Directory.GetDirectories(gameDir);
                Array.Sort(subs, StringComparer.OrdinalIgnoreCase);
                dirs.AddRange(subs);
            }
            catch
            {
            }

            HashSet<string> signatures = new HashSet<string>();
            foreach (string dir in dirs)
            {
                byte[] progs = null;
                try
                {
                    string[] paks = Directory.GetFiles(dir, "*.pak");
                    Array.Sort(paks, StringComparer.OrdinalIgnoreCase);
                    foreach (string pak in paks)
                    {
                        progs = ReadPakEntry(pak, "progs.dat");
                        if (progs != null)
                        {
                            break;
                        }
                    }
                    if (progs == null)
                    {
                        string loose = Path.Combine(dir, "progs.dat");
                        if (File.Exists(loose))
                        {
                            progs = File.ReadAllBytes(loose);
                        }
                    }
                }
                catch
                {
                    continue;
                }
                if (progs == null)
                {
                    continue;
                }
                ProgsTable table = TryParse(progs, Path.GetFileName(dir));
                if (table == null)
                {
                    continue;
                }
                string sig = table.Fields + ":" + table.Strings.Length + ":" + ComputeSimpleHash(table.Strings);
                if (signatures.Contains(sig))
                {
                    continue;
                }
                signatures.Add(sig);
                result.Add(table);
            }
            return result;
        }

        private static string ComputeSimpleHash(byte[] data)
        {
            unchecked
            {
                ulong h = 1469598103934665603UL;
                for (int i = 0; i < data.Length; i++)
                {
                    h ^= data[i];
                    h *= 1099511628211UL;
                }
                return h.ToString("x16");
            }
        }

        private static ProgsTable TryParse(byte[] data, string modName)
        {
            if (data == null || data.Length < 68)
            {
                return null;
            }
            int version = BitConverter.ToInt32(data, 0);
            if (version != 6)
            {
                return null;
            }
            int ofsStrings = BitConverter.ToInt32(data, 40);
            int numStrings = BitConverter.ToInt32(data, 44);
            int fields = BitConverter.ToInt32(data, 56);
            if (fields < 50 || fields > 2000 || ofsStrings <= 0 || numStrings <= 0 || ofsStrings + numStrings > data.Length)
            {
                return null;
            }
            byte[] strings = new byte[numStrings];
            Buffer.BlockCopy(data, ofsStrings, strings, 0, numStrings);
            ProgsTable t = new ProgsTable();
            t.ModName = modName;
            t.Fields = fields;
            t.Strings = strings;
            return t;
        }

        private static byte[] ReadPakEntry(string pakPath, string entryName)
        {
            try
            {
                using (FileStream fs = new FileStream(pakPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    if (fs.Length < 12)
                    {
                        return null;
                    }
                    byte[] header = ReadExact(fs, 12);
                    if (header == null
                        || header[0] != (byte)'P' || header[1] != (byte)'A' || header[2] != (byte)'C' || header[3] != (byte)'K')
                    {
                        return null;
                    }
                    int dirOffset = BitConverter.ToInt32(header, 4);
                    int dirSize = BitConverter.ToInt32(header, 8);
                    if (dirOffset <= 0 || dirSize <= 0 || dirSize > 16 * 1024 * 1024 || (long)dirOffset + dirSize > fs.Length)
                    {
                        return null;
                    }
                    fs.Seek(dirOffset, SeekOrigin.Begin);
                    byte[] dir = ReadExact(fs, dirSize);
                    if (dir == null)
                    {
                        return null;
                    }
                    int count = dir.Length / 64;
                    for (int i = 0; i < count; i++)
                    {
                        int off = i * 64;
                        int nameLen = 0;
                        while (nameLen < 56 && dir[off + nameLen] != 0)
                        {
                            nameLen++;
                        }
                        string name = Encoding.ASCII.GetString(dir, off, nameLen);
                        if (!string.Equals(name, entryName, StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }
                        int fileOffset = BitConverter.ToInt32(dir, off + 56);
                        int fileSize = BitConverter.ToInt32(dir, off + 60);
                        if (fileOffset < 0 || fileSize <= 0 || (long)fileOffset + fileSize > fs.Length || fileSize > 32 * 1024 * 1024)
                        {
                            return null;
                        }
                        fs.Seek(fileOffset, SeekOrigin.Begin);
                        return ReadExact(fs, fileSize);
                    }
                }
            }
            catch
            {
            }
            return null;
        }

        private static byte[] ReadExact(FileStream fs, int count)
        {
            byte[] buf = new byte[count];
            int total = 0;
            while (total < count)
            {
                int n = fs.Read(buf, total, count - total);
                if (n <= 0)
                {
                    return null;
                }
                total += n;
            }
            return buf;
        }
    }

    internal sealed class GameMemory : IDisposable
    {
        public Process Proc;
        public IntPtr Handle = IntPtr.Zero;
        public long PlayerOriginRva;
        public long MapNameRva;

        public List<ProgsTable> Tables = new List<ProgsTable>();
        public ProgsTable Progs;
        public int Stride;
        public int ScanSlots;
        public long PlayerOriginPtr;
        public long PlayerBase;
        public long QBase;
        public bool Ready;
        public string LastError = "";

        private long _qbase;
        private byte[] _ptrBuf = new byte[8];

        public bool Open(Process proc, long playerOriginRva, long mapNameRva)
        {
            Close();
            Proc = proc;
            PlayerOriginRva = playerOriginRva;
            MapNameRva = mapNameRva;
            Ready = false;
            LastError = "";

            string exePath = null;
            try
            {
                exePath = proc.MainModule.FileName;
                _qbase = proc.MainModule.BaseAddress.ToInt64();
            }
            catch (Exception ex)
            {
                LastError = "无法访问游戏模块（可能需以管理员身份运行）：" + ex.Message;
                return false;
            }

            Handle = Native.OpenProcess(Native.PROCESS_VM_READ | Native.PROCESS_QUERY_INFORMATION, false, proc.Id);
            if (Handle == IntPtr.Zero)
            {
                int code = Marshal.GetLastWin32Error();
                LastError = "OpenProcess 失败（错误码 " + code + "，可能需以管理员身份运行）";
                return false;
            }

            QBase = _qbase;
            string gameDir = Path.GetDirectoryName(exePath);
            Tables = ProgsTable.Discover(gameDir);
            if (Tables.Count == 0)
            {
                LastError = "未在游戏目录找到可用的 progs.dat： " + gameDir;
                return false;
            }
            return true;
        }

        public bool TryDetect()
        {
            if (Handle == IntPtr.Zero)
            {
                return false;
            }
            Ready = false;
            if (!ReadRaw(_qbase + PlayerOriginRva, _ptrBuf, 8))
            {
                return false;
            }
            long ptr = BitConverter.ToInt64(_ptrBuf, 0);
            if (ptr < 0x10000L || ptr > 0x7FFFFFFFFFFFL)
            {
                return false;
            }
            long pbase = ptr - 0x28L;
            byte[] head = ReadBytes(pbase, 0x140);
            if (head == null)
            {
                return false;
            }
            int classRaw = BitConverter.ToInt32(head, 0x70);
            int modelRaw = BitConverter.ToInt32(head, 0x74);
            ProgsTable match = null;
            foreach (ProgsTable t in Tables)
            {
                if (t.Resolve(classRaw) == "player" && string.Equals(t.Resolve(modelRaw), "progs/player.mdl", StringComparison.OrdinalIgnoreCase))
                {
                    match = t;
                    break;
                }
            }
            if (match == null)
            {
                return false;
            }
            int stride = match.Stride;
            if (stride < 0x200 || stride > 0x1000)
            {
                return false;
            }

            float ox = BitConverter.ToSingle(head, 0x28);
            float oy = BitConverter.ToSingle(head, 0x2C);
            float oz = BitConverter.ToSingle(head, 0x30);
            if (!Finite(ox) || !Finite(oy) || !Finite(oz) || Math.Abs(ox) > 1e6f || Math.Abs(oy) > 1e6f || Math.Abs(oz) > 1e6f)
            {
                return false;
            }

            int[] candidates = new int[] { 4096, 3072, 2048, 1536, 1024, 768, 512, 384, 256 };
            int chosen = 0;
            foreach (int cand in candidates)
            {
                byte[] tmp = new byte[cand * stride];
                if (ReadRaw(pbase, tmp, tmp.Length))
                {
                    chosen = cand;
                    break;
                }
            }
            if (chosen == 0)
            {
                return false;
            }

            Progs = match;
            Stride = stride;
            ScanSlots = chosen;
            PlayerOriginPtr = ptr;
            PlayerBase = pbase;
            Ready = true;
            return true;
        }

        public bool ReadPool(byte[] buffer)
        {
            if (!Ready || Handle == IntPtr.Zero)
            {
                return false;
            }
            return ReadRaw(PlayerBase, buffer, buffer.Length);
        }

        public string ReadMapName()
        {
            if (Handle == IntPtr.Zero)
            {
                return null;
            }
            byte[] buf = new byte[64];
            if (!ReadRaw(_qbase + MapNameRva, buf, buf.Length))
            {
                return null;
            }
            int len = 0;
            while (len < buf.Length && buf[len] != 0)
            {
                if (buf[len] < 0x20 || buf[len] > 0x7E)
                {
                    return null;
                }
                len++;
            }
            if (len < 5)
            {
                return null;
            }
            string s = Encoding.ASCII.GetString(buf, 0, len);
            if (!s.EndsWith(".bsp", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }
            return s;
        }

        public byte[] ReadBytes(long address, int length)
        {
            byte[] buf = new byte[length];
            if (!ReadRaw(address, buf, length))
            {
                return null;
            }
            return buf;
        }

        private bool ReadRaw(long address, byte[] buffer, int length)
        {
            if (Handle == IntPtr.Zero)
            {
                return false;
            }
            IntPtr read;
            bool ok = Native.ReadProcessMemory(Handle, new IntPtr(address), buffer, new IntPtr(length), out read);
            return ok && read.ToInt64() == length;
        }

        private static bool Finite(float f)
        {
            return !float.IsNaN(f) && !float.IsInfinity(f);
        }

        public void Close()
        {
            if (Handle != IntPtr.Zero)
            {
                try { Native.CloseHandle(Handle); } catch { }
                Handle = IntPtr.Zero;
            }
            Proc = null;
            Ready = false;
            PlayerBase = 0;
            PlayerOriginPtr = 0;
        }

        public void Dispose()
        {
            Close();
        }
    }

    internal struct V3
    {
        public float X, Y, Z;
        public V3(float x, float y, float z) { X = x; Y = y; Z = z; }
    }

    internal sealed class SecretSnap
    {
        public int Slot;
        public V3 Center;
        public float Solid;
        public int Touch;
        public int Think;
        public bool IsActive;
    }

    internal sealed class SecretInfo
    {
        public int Slot;
        public V3 Center;
        public int InitTouch;
    }

    internal sealed class PickupInfo
    {
        public int Slot;
        public V3 Center;
        public int Color; // 1 = silver (0x20000), 2 = gold (0x40000)
    }

    internal sealed class DoorInfo
    {
        public int Slot;
        public V3 Center;
        public V3 InitialCenter;
        public int KeyMask;
        public bool IsTrigger;
    }

    internal sealed class FrameState
    {
        public bool HasPlayer;
        public V3 Eye;
        public V3 Angles;
        public int Items;
        public float Health;

        public bool HasEnemy;
        public V3 EnemyPoint;
        public bool EnemyBoss;
        public float EnemyDistance;

        public bool HasSecret;
        public V3 SecretPoint;
        public float SecretDistance;

        public bool HasKey;
        public V3 KeyPoint;
        public int KeyColor;
        public bool KeyIsDoor;
        public float KeyDistance;

        public void Clear()
        {
            HasPlayer = false;
            HasEnemy = false;
            HasSecret = false;
            HasKey = false;
        }
    }

    internal sealed class RadarAnalyzer
    {
        private const int KeySilver = 0x20000;
        private const int KeyGold = 0x40000;
        private const int KeyMaskAll = 0x60000;

        private byte[] _buf;
        private bool _planValid;
        private string _mapKey = "";
        private string _secretSig = "";
        private string _mapBasename = "";

        private List<SecretInfo> _secrets = new List<SecretInfo>();
        private List<PickupInfo> _planPickups = new List<PickupInfo>();
        private List<DoorInfo> _planDoors = new List<DoorInfo>();
        private List<int> _keyOrder = new List<int>();
        private int _keyStage;
        private int _lockedPickupSlot = -1;
        private int _lockedDoorSlot = -1;
        private int _lastSecretLogSlot = -2;
        private string _lastKeyLog = "";

        public FrameState Frame = new FrameState();
        private readonly HashSet<int> _activePickupSlots = new HashSet<int>();
        private readonly Dictionary<int, SecretSnap> _secretBySlot = new Dictionary<int, SecretSnap>();
        private readonly Dictionary<int, DoorInfo> _currentDoors = new Dictionary<int, DoorInfo>();

        public void Reset()
        {
            _planValid = false;
            _mapKey = "";
            _secretSig = "";
            _mapBasename = "";
            _secrets.Clear();
            _planPickups.Clear();
            _planDoors.Clear();
            _keyOrder.Clear();
            _keyStage = 0;
            _lockedPickupSlot = -1;
            _lockedDoorSlot = -1;
            _lastSecretLogSlot = -2;
            _lastKeyLog = "";
            Frame.Clear();
        }

        public bool Scan(GameMemory mem, RadarConfig cfg)
        {
            Frame.Clear();
            if (mem == null || !mem.Ready || mem.Progs == null || mem.Stride <= 0 || mem.ScanSlots <= 0)
            {
                return false;
            }
            int stride = mem.Stride;
            int total = mem.ScanSlots * stride;
            if (_buf == null || _buf.Length != total)
            {
                _buf = new byte[total];
            }
            if (!mem.ReadPool(_buf))
            {
                return false;
            }

            // Slot 0 is the player (PlayerBase was derived from the player origin pointer).
            float health = F(0, 0xC0);
            float deadflag = F(0, 0xF4);
            float solid0 = F(0, 0x24);
            V3 porigin = Vec(0, 0x28);
            V3 viewofs = Vec(0, 0xF8);
            V3 vangle = Vec(0, 0x118);
            int playerItems = ReadItemBits(0);
            if (!Finite(porigin) || !Finite(vangle) || !(solid0 >= 0f) || health <= 0f || deadflag != 0f)
            {
                return true;
            }

            Frame.HasPlayer = true;
            Frame.Eye = new V3(porigin.X + viewofs.X, porigin.Y + viewofs.Y, porigin.Z + viewofs.Z);
            Frame.Angles = vangle;
            Frame.Health = health;
            Frame.Items = playerItems;

            List<SecretSnap> curSecrets = new List<SecretSnap>();
            List<PickupInfo> curPickups = new List<PickupInfo>();
            List<DoorInfo> curDoors = new List<DoorInfo>();

            V3 bestEnemyPoint = new V3();
            float bestEnemyDistSq = float.MaxValue;
            bool bestEnemyBoss = false;
            bool hasEnemy = false;

            int slots = _buf.Length / stride;
            for (int k = 1; k < slots; k++)
            {
                int b = k * stride;
                float solid = F(b, 0x24);
                if (!(solid >= 0f && solid <= 6f))
                {
                    continue;
                }
                V3 orig = Vec(b, 0x28);
                if (!Finite(orig))
                {
                    continue;
                }
                int cRaw = I(b, 0x70);
                int mRaw = I(b, 0x74);
                string model = mem.Progs.Resolve(mRaw);
                int msgRaw = I(b, 0x18C);

                if (msgRaw > 0)
                {
                    string msg = mem.Progs.Resolve(msgRaw);
                    if (msg == "$qc_found_secret")
                    {
                        V3 mins = Vec(b, 0x84);
                        V3 maxs = Vec(b, 0x90);
                        if (Finite(mins) && Finite(maxs))
                        {
                            SecretSnap snap = new SecretSnap();
                            snap.Slot = k;
                            snap.Center = new V3((mins.X + maxs.X) * 0.5f, (mins.Y + maxs.Y) * 0.5f, (mins.Z + maxs.Z) * 0.5f);
                            snap.Solid = solid;
                            snap.Touch = I(b, 0xA8);
                            snap.Think = I(b, 0xB0);
                            snap.IsActive = Math.Abs(solid - 1f) < 0.01f && snap.Think == 0;
                            curSecrets.Add(snap);
                        }
                    }
                }

                float healthVal = F(b, 0xC0);
                float deadVal = F(b, 0xF4);
                if (Math.Abs(solid - 3f) < 0.01f && Finite(healthVal) && healthVal > 0f && deadVal == 0f
                    && !string.IsNullOrEmpty(model)
                    && model.EndsWith(".mdl", StringComparison.OrdinalIgnoreCase)
                    && !model.StartsWith("progs/v_", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(model, "progs/player.mdl", StringComparison.OrdinalIgnoreCase))
                {
                    V3 ep = new V3(orig.X, orig.Y, orig.Z + 12f);
                    float dsq = DistSq(ep, Frame.Eye);
                    if (dsq < bestEnemyDistSq)
                    {
                        bestEnemyDistSq = dsq;
                        bestEnemyPoint = ep;
                        hasEnemy = true;
                        string cls = mem.Progs.Resolve(cRaw);
                        bestEnemyBoss = IsBoss(model, cls);
                    }
                }

                int itemBits = ReadItemBits(b);
                int keyBits = itemBits & KeyMaskAll;
                bool isPickup = Math.Abs(solid - 1f) < 0.01f && model != null && model.IndexOf("key", StringComparison.OrdinalIgnoreCase) >= 0;
                if (keyBits != 0 && isPickup)
                {
                    PickupInfo p = new PickupInfo();
                    p.Slot = k;
                    p.Center = orig;
                    if ((keyBits & KeySilver) != 0)
                    {
                        p.Color = 1;
                    }
                    else
                    {
                        p.Color = 2;
                    }
                    curPickups.Add(p);
                }
                else if (keyBits != 0 && (Math.Abs(solid - 4f) < 0.01f || Math.Abs(solid - 1f) < 0.01f))
                {
                    // solid 4: locked func_door (id1/mg3/...); solid 1: hipnotic trigger_usekey volume.
                    V3 absmin = Vec(b, 0x04);
                    V3 absmax = Vec(b, 0x10);
                    if (Finite(absmin) && Finite(absmax))
                    {
                        DoorInfo d = new DoorInfo();
                        d.Slot = k;
                        d.KeyMask = keyBits;
                        d.IsTrigger = Math.Abs(solid - 1f) < 0.01f;
                        d.Center = new V3((absmin.X + absmax.X) * 0.5f, (absmin.Y + absmax.Y) * 0.5f, (absmin.Z + absmax.Z) * 0.5f);
                        d.InitialCenter = d.Center;
                        curDoors.Add(d);
                    }
                }
            }

            string mapName = mem.ReadMapName();
            string mapBase = MapBasename(mapName);
            string secretSig = BuildSecretSignature(curSecrets);

            bool rebuild = false;
            if (!_planValid)
            {
                rebuild = true;
            }
            else if (mapName != null && !string.Equals(mapBase, _mapBasename, StringComparison.OrdinalIgnoreCase))
            {
                rebuild = true;
            }
            else if (mapName == null)
            {
                // Fallback when the map-name buffer is unavailable: a secret trigger set that
                // contains anything not seen at plan-build time means a different map loaded.
                if (SecretSignatureDiffers(curSecrets))
                {
                    rebuild = true;
                }
            }

            if (rebuild)
            {
                BuildPlan(porigin, mapName, mapBase, curSecrets, curPickups, curDoors, mem.Progs.ModName, cfg);
            }
            else
            {
                // Same map reloaded (player respawned/restarted map) with no keys held:
                // reset the key stage so it points at the first pickup again.
                if (_keyOrder.Count > 0 && (playerItems & KeyMaskAll) == 0
                    && (_keyStage > 0 || _lockedDoorSlot >= 0) && curPickups.Count > 0)
                {
                    _keyStage = 0;
                    _lockedPickupSlot = -1;
                    _lockedDoorSlot = -1;
                    Log(cfg, "关卡重新开始，重置钥匙进度");
                }
            }

            _secretBySlot.Clear();
            foreach (SecretSnap s in curSecrets)
            {
                _secretBySlot[s.Slot] = s;
            }
            _currentDoors.Clear();
            foreach (DoorInfo d in curDoors)
            {
                _currentDoors[d.Slot] = d;
            }
            _activePickupSlots.Clear();
            foreach (PickupInfo p in curPickups)
            {
                _activePickupSlots.Add(p.Slot);
            }

            Frame.HasEnemy = hasEnemy;
            Frame.EnemyPoint = bestEnemyPoint;
            Frame.EnemyBoss = bestEnemyBoss;
            Frame.EnemyDistance = hasEnemy ? (float)Math.Sqrt(bestEnemyDistSq) : 0f;

            // Secrets: strictly fixed queue; only the first still-active secret is targeted.
            int secretLogSlot = -1;
            int secretLogIndex = -1;
            for (int si = 0; si < _secrets.Count; si++)
            {
                SecretInfo s = _secrets[si];
                SecretSnap snap;
                if (_secretBySlot.TryGetValue(s.Slot, out snap)
                    && snap.IsActive
                    && snap.Touch == s.InitTouch
                    && Math.Abs(snap.Center.X - s.Center.X) < 4f
                    && Math.Abs(snap.Center.Y - s.Center.Y) < 4f
                    && Math.Abs(snap.Center.Z - s.Center.Z) < 4f)
                {
                    Frame.HasSecret = true;
                    Frame.SecretPoint = s.Center;
                    Frame.SecretDistance = Dist(Frame.Eye, s.Center);
                    secretLogSlot = s.Slot;
                    secretLogIndex = si;
                    break;
                }
            }
            if (cfg.VerboseLog && secretLogSlot != _lastSecretLogSlot)
            {
                _lastSecretLogSlot = secretLogSlot;
                if (secretLogSlot >= 0)
                {
                    Log(cfg, "秘密目标 -> #" + secretLogSlot + " (队列第 " + (secretLogIndex + 1) + "/" + _secrets.Count + " 个)");
                }
                else
                {
                    Log(cfg, "秘密目标 -> 无（队列已清空）");
                }
            }

            UpdateKeyTarget(curPickups, playerItems, porigin, cfg);
            return true;
        }

        private void UpdateKeyTarget(List<PickupInfo> curPickups, int playerItems, V3 porigin, RadarConfig cfg)
        {
            int guard = 0;
            while (guard++ < 8 && _keyStage < _keyOrder.Count)
            {
                int color = _keyOrder[_keyStage];
                int bit = color == 1 ? KeySilver : KeyGold;

                if ((playerItems & bit) == 0)
                {
                    _lockedDoorSlot = -1;
                    if (_lockedPickupSlot < 0)
                    {
                        PickupInfo chosen = null;
                        float best = float.MaxValue;
                        foreach (PickupInfo p in curPickups)
                        {
                            if (p.Color != color) continue;
                            float d = DistSq(p.Center, porigin);
                            if (d < best) { best = d; chosen = p; }
                        }
                        if (chosen != null)
                        {
                            _lockedPickupSlot = chosen.Slot;
                        }
                    }

                    PickupInfo locked = FindCurrentPickup(curPickups, _lockedPickupSlot, color);
                    if (locked != null)
                    {
                        Frame.HasKey = true;
                        Frame.KeyIsDoor = false;
                        Frame.KeyColor = color;
                        Frame.KeyPoint = locked.Center;
                        Frame.KeyDistance = Dist(Frame.Eye, locked.Center);
                        LogKeyTarget(cfg, locked.Slot, color, false);
                        return;
                    }
                    // No active pickup of this color and key not held: skip this stage.
                    _keyStage++;
                    _lockedPickupSlot = -1;
                    _lockedDoorSlot = -1;
                    continue;
                }

                _lockedPickupSlot = -1;
                if (_lockedDoorSlot >= 0)
                {
                    if (!IsDoorClosed(_lockedDoorSlot, color))
                    {
                        // Current door was opened (or vanished): advance to the next color.
                        _keyStage++;
                        _lockedDoorSlot = -1;
                        continue;
                    }
                }
                else
                {
                    V3 refPoint = porigin;
                    bool hasNextRef = false;
                    if (_keyStage + 1 < _keyOrder.Count)
                    {
                        int nextColor = _keyOrder[_keyStage + 1];
                        int nextBit = nextColor == 1 ? KeySilver : KeyGold;
                        if ((playerItems & nextBit) == 0)
                        {
                            PickupInfo next = NearestPickupToPoint(curPickups, nextColor, porigin);
                            if (next != null)
                            {
                                refPoint = next.Center;
                                hasNextRef = true;
                            }
                        }
                    }

                    DoorInfo chosenDoor = null;
                    float best = float.MaxValue;
                    foreach (DoorInfo d in _planDoors)
                    {
                        if ((d.KeyMask & bit) == 0) continue;
                        if (!IsDoorClosed(d.Slot, color)) continue;
                        DoorInfo cur;
                        if (!_currentDoors.TryGetValue(d.Slot, out cur)) continue;
                        float score = DistSq(cur.Center, refPoint);
                        if (hasNextRef)
                        {
                            score += DistSq(cur.Center, porigin) * 0.001f;
                        }
                        if (score < best)
                        {
                            best = score;
                            chosenDoor = d;
                        }
                    }
                    if (chosenDoor != null)
                    {
                        _lockedDoorSlot = chosenDoor.Slot;
                    }
                }

                if (_lockedDoorSlot >= 0)
                {
                    DoorInfo cur;
                    if (_currentDoors.TryGetValue(_lockedDoorSlot, out cur) && IsDoorClosed(_lockedDoorSlot, color))
                    {
                        Frame.HasKey = true;
                        Frame.KeyIsDoor = true;
                        Frame.KeyColor = color;
                        Frame.KeyPoint = cur.Center;
                        Frame.KeyDistance = Dist(Frame.Eye, cur.Center);
                        LogKeyTarget(cfg, cur.Slot, color, true);
                        return;
                    }
                }

                // No closed door of this color left: advance.
                _keyStage++;
                _lockedPickupSlot = -1;
                _lockedDoorSlot = -1;
            }
            LogNoKeyTarget(cfg);
        }

        private void LogKeyTarget(RadarConfig cfg, int slot, int color, bool isDoor)
        {
            string d = (color == 1 ? "银钥匙" : "金钥匙") + (isDoor ? "门" : "") + "#" + slot;
            if (d != _lastKeyLog)
            {
                _lastKeyLog = d;
                Log(cfg, "钥匙目标 -> " + d + " (阶段 " + Math.Min(_keyStage + 1, _keyOrder.Count) + "/" + _keyOrder.Count + ")");
            }
        }

        private void LogNoKeyTarget(RadarConfig cfg)
        {
            if (_lastKeyLog != "无")
            {
                _lastKeyLog = "无";
                Log(cfg, "钥匙目标 -> 无");
            }
        }

        private PickupInfo FindCurrentPickup(List<PickupInfo> curPickups, int slot, int color)
        {
            if (slot < 0) return null;
            foreach (PickupInfo p in curPickups)
            {
                if (p.Slot == slot && p.Color == color) return p;
            }
            return null;
        }

        private PickupInfo NearestPickupToPoint(List<PickupInfo> curPickups, int color, V3 point)
        {
            PickupInfo best = null;
            float bestD = float.MaxValue;
            foreach (PickupInfo p in curPickups)
            {
                if (p.Color != color) continue;
                float d = DistSq(p.Center, point);
                if (d < bestD) { bestD = d; best = p; }
            }
            return best;
        }

        private bool IsDoorClosed(int slot, int color)
        {
            int bit = color == 1 ? KeySilver : KeyGold;
            DoorInfo cur;
            if (!_currentDoors.TryGetValue(slot, out cur)) return false;
            if ((cur.KeyMask & bit) == 0) return false;
            DoorInfo initial = null;
            foreach (DoorInfo d in _planDoors)
            {
                if (d.Slot == slot && (d.KeyMask & bit) != 0) { initial = d; break; }
            }
            if (initial == null) return false;
            return DistSq(cur.Center, initial.InitialCenter) <= 16f * 16f;
        }

        private void BuildPlan(V3 spawn, string mapName, string mapBase, List<SecretSnap> curSecrets,
            List<PickupInfo> curPickups, List<DoorInfo> curDoors, string modName, RadarConfig cfg)
        {
            _planValid = true;
            _mapKey = mapName ?? "";
            _mapBasename = mapBase ?? "";
            _secretSig = BuildSecretSignature(curSecrets);
            _secrets.Clear();
            _planPickups.Clear();
            _planDoors.Clear();
            _keyOrder.Clear();
            _keyStage = 0;
            _lockedPickupSlot = -1;
            _lockedDoorSlot = -1;

            List<SecretInfo> sorted = new List<SecretInfo>();
            foreach (SecretSnap snap in curSecrets)
            {
                SecretInfo s = new SecretInfo();
                s.Slot = snap.Slot;
                s.Center = snap.Center;
                s.InitTouch = snap.Touch;
                sorted.Add(s);
            }
            sorted.Sort(delegate(SecretInfo a, SecretInfo b)
            {
                float da = DistSq(a.Center, spawn);
                float db = DistSq(b.Center, spawn);
                int cmp = da.CompareTo(db);
                if (cmp == 0) cmp = a.Slot.CompareTo(b.Slot);
                return cmp;
            });
            _secrets = sorted;

            foreach (PickupInfo p in curPickups)
            {
                PickupInfo c = new PickupInfo();
                c.Slot = p.Slot;
                c.Center = p.Center;
                c.Color = p.Color;
                _planPickups.Add(c);
            }
            foreach (DoorInfo d in curDoors)
            {
                DoorInfo c = new DoorInfo();
                c.Slot = d.Slot;
                c.Center = d.Center;
                c.InitialCenter = d.Center;
                c.KeyMask = d.KeyMask;
                _planDoors.Add(c);
            }

            bool hasSilver = false, hasGold = false;
            bool pickupSilver = false, pickupGold = false;
            float dSilver = float.MaxValue, dGold = float.MaxValue;
            foreach (PickupInfo p in _planPickups)
            {
                float d = DistSq(p.Center, spawn);
                if (p.Color == 1 && d < dSilver) { dSilver = d; pickupSilver = true; }
                if (p.Color == 2 && d < dGold) { dGold = d; pickupGold = true; }
            }
            foreach (DoorInfo d in _planDoors)
            {
                if ((d.KeyMask & KeySilver) != 0) hasSilver = true;
                if ((d.KeyMask & KeyGold) != 0) hasGold = true;
            }
            hasSilver |= pickupSilver;
            hasGold |= pickupGold;

            string forced = ForcedKeyOrder(mapBase);
            List<int> order = new List<int>();
            if (!string.IsNullOrEmpty(forced))
            {
                foreach (char ch in forced)
                {
                    int c = ch == 'S' || ch == 's' ? 1 : (ch == 'G' || ch == 'g' ? 2 : 0);
                    if (c == 1 && hasSilver && !order.Contains(1)) order.Add(1);
                    if (c == 2 && hasGold && !order.Contains(2)) order.Add(2);
                }
            }
            if (order.Count == 0)
            {
                List<int> colors = new List<int>();
                if (hasSilver) colors.Add(1);
                if (hasGold) colors.Add(2);
                colors.Sort(delegate(int a, int b)
                {
                    float da = a == 1 ? dSilver : dGold;
                    float db = b == 1 ? dSilver : dGold;
                    if (da == float.MaxValue && db == float.MaxValue) return a.CompareTo(b);
                    int cmp = da.CompareTo(db);
                    if (cmp == 0) cmp = a.CompareTo(b);
                    return cmp;
                });
                order = colors;
            }
            _keyOrder = order;

            StringBuilder sb = new StringBuilder();
            sb.Append("载入关卡计划: mod=").Append(modName).Append(" map=").Append(mapName ?? "(未知)")
              .Append(" spawn=(").Append(Fmt(spawn.X)).Append(",").Append(Fmt(spawn.Y)).Append(",").Append(Fmt(spawn.Z)).Append(")");
            sb.Append(" secrets=").Append(_secrets.Count).Append(" [");
            for (int i = 0; i < _secrets.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append("#").Append(_secrets[i].Slot).Append("@").Append(Fmt(_secrets[i].Center.X)).Append(",").Append(Fmt(_secrets[i].Center.Y)).Append(",").Append(Fmt(_secrets[i].Center.Z));
            }
            sb.Append("] pickups=").Append(_planPickups.Count).Append(" [");
            for (int i = 0; i < _planPickups.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(ColorName(_planPickups[i].Color)).Append("#").Append(_planPickups[i].Slot).Append("@").Append(Fmt(_planPickups[i].Center.X)).Append(",").Append(Fmt(_planPickups[i].Center.Y)).Append(",").Append(Fmt(_planPickups[i].Center.Z));
            }
            sb.Append("] doors=").Append(_planDoors.Count).Append(" [");
            for (int i = 0; i < _planDoors.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append("0x").Append(_planDoors[i].KeyMask.ToString("X")).Append("#").Append(_planDoors[i].Slot).Append("@").Append(Fmt(_planDoors[i].Center.X)).Append(",").Append(Fmt(_planDoors[i].Center.Y)).Append(",").Append(Fmt(_planDoors[i].Center.Z));
            }
            sb.Append("] keyOrder=");
            foreach (int c in _keyOrder) sb.Append(ColorLetter(c));
            if (!string.IsNullOrEmpty(forced)) sb.Append("(内置顺序)");
            Log(cfg, sb.ToString());
        }

        private bool SecretSignatureDiffers(List<SecretSnap> curSecrets)
        {
            if (curSecrets.Count == 0)
            {
                return _secrets.Count > 0;
            }
            foreach (SecretSnap s in curSecrets)
            {
                bool known = false;
                foreach (SecretInfo k in _secrets)
                {
                    if (k.Slot == s.Slot
                        && Math.Abs(k.Center.X - s.Center.X) < 4f
                        && Math.Abs(k.Center.Y - s.Center.Y) < 4f
                        && Math.Abs(k.Center.Z - s.Center.Z) < 4f)
                    {
                        known = true;
                        break;
                    }
                }
                if (!known)
                {
                    return true;
                }
            }
            return false;
        }

        private static string BuildSecretSignature(List<SecretSnap> list)
        {
            List<string> parts = new List<string>();
            foreach (SecretSnap s in list)
            {
                parts.Add(s.Slot + ":" + Fmt(s.Center.X) + "," + Fmt(s.Center.Y) + "," + Fmt(s.Center.Z));
            }
            parts.Sort(StringComparer.Ordinal);
            return string.Join("|", parts.ToArray());
        }

        private static string ForcedKeyOrder(string mapBase)
        {
            if (string.IsNullOrEmpty(mapBase)) return null;
            switch (mapBase.ToLowerInvariant())
            {
                case "e1m5": return "SG";
                case "e1m6": return "GS";
                case "e2m1": return "SG";
                case "e2m4": return "GS";
                case "e3m2": return "SG";
                case "e4m3": return "GS";
                case "e4m5": return "GS";
                case "e4m6": return "GS";
                case "e4m8": return "GS";
                default: return null;
            }
        }

        private static string MapBasename(string mapName)
        {
            if (string.IsNullOrEmpty(mapName)) return "";
            string s = mapName.Replace('\\', '/');
            int slash = s.LastIndexOf('/');
            if (slash >= 0) s = s.Substring(slash + 1);
            if (s.EndsWith(".bsp", StringComparison.OrdinalIgnoreCase)) s = s.Substring(0, s.Length - 4);
            return s;
        }

        private static bool IsBoss(string model, string cls)
        {
            if (!string.IsNullOrEmpty(model))
            {
                string m = model.ToLowerInvariant();
                if (m.IndexOf("boss", StringComparison.Ordinal) >= 0 || m.IndexOf("shub", StringComparison.Ordinal) >= 0) return true;
            }
            if (!string.IsNullOrEmpty(cls))
            {
                string c = cls.ToLowerInvariant();
                if (c.IndexOf("boss", StringComparison.Ordinal) >= 0 || c.IndexOf("shub", StringComparison.Ordinal) >= 0) return true;
            }
            return false;
        }

        private string ColorName(int c) { return c == 1 ? "银钥匙" : "金钥匙"; }
        private string ColorLetter(int c) { return c == 1 ? "S" : "G"; }

        private int ReadItemBits(int baseOffset)
        {
            float f = F(baseOffset, 0xE8);
            if (!Finite(f)) return 0;
            double d = Math.Round((double)f);
            if (d < 0 || d > 2147483647.0) return 0;
            return (int)d;
        }

        private float F(int baseOffset, int off)
        {
            return BitConverter.ToSingle(_buf, baseOffset + off);
        }

        private int I(int baseOffset, int off)
        {
            return BitConverter.ToInt32(_buf, baseOffset + off);
        }

        private V3 Vec(int baseOffset, int off)
        {
            return new V3(F(baseOffset, off), F(baseOffset, off + 4), F(baseOffset, off + 8));
        }

        private static bool Finite(V3 v)
        {
            return Finite(v.X) && Finite(v.Y) && Finite(v.Z);
        }

        private static bool Finite(float f)
        {
            return !float.IsNaN(f) && !float.IsInfinity(f);
        }

        private static float DistSq(V3 a, V3 b)
        {
            float dx = a.X - b.X, dy = a.Y - b.Y, dz = a.Z - b.Z;
            return dx * dx + dy * dy + dz * dz;
        }

        private static float Dist(V3 a, V3 b)
        {
            return (float)Math.Sqrt(DistSq(a, b));
        }

        private static string Fmt(float f)
        {
            return Math.Round(f).ToString(CultureInfo.InvariantCulture);
        }

        internal static void Log(RadarConfig cfg, string message)
        {
            if (cfg == null || !cfg.VerboseLog || string.IsNullOrEmpty(cfg.IniPath))
            {
                return;
            }
            try
            {
                string logPath = Path.Combine(Path.GetDirectoryName(cfg.IniPath), "QuakeRadar.log");
                string line = "[" + DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + "] " + message + Environment.NewLine;
                File.AppendAllText(logPath, line, new UTF8Encoding(false));
            }
            catch
            {
            }
        }
    }

    internal sealed class RadarForm : Form
    {
        private static readonly Color EnemyColor = Color.FromArgb(255, 64, 56);
        private static readonly Color SecretColor = Color.FromArgb(255, 219, 46);
        private static readonly Color KeyColor = Color.FromArgb(64, 242, 158);
        private static readonly Color AccentCyan = Color.FromArgb(140, 242, 255);
        private static readonly Color ToastOffColor = Color.FromArgb(255, 140, 140);
        private static readonly Color DimTextColor = Color.FromArgb(158, 163, 173);
        private static readonly Color PanelDark = Color.FromArgb(6, 6, 8);
        private static readonly Color ShadowDark = Color.FromArgb(0, 0, 0);
        private static readonly Color KeyTextColor = Color.FromArgb(140, 245, 190);
        private static readonly Color EnemyTextColor = Color.FromArgb(255, 115, 108);
        private static readonly Color SecretTextColor = Color.FromArgb(255, 232, 120);
        private static readonly Color AccentTextColor = Color.FromArgb(190, 248, 255);

        private readonly RadarConfig _cfg;
        private readonly GameMemory _mem = new GameMemory();
        private readonly RadarAnalyzer _analyzer = new RadarAnalyzer();
        private readonly System.Windows.Forms.Timer _timer = new System.Windows.Forms.Timer();
        private readonly NotifyIcon _tray = new NotifyIcon();
        private readonly Stopwatch _scanWatch = new Stopwatch();
        private readonly Stopwatch _clock = Stopwatch.StartNew();

        private Process _game;
        private IntPtr _gameHwnd = IntPtr.Zero;
        private bool _gameForeground;
        private bool _needAdminNotified;
        private int _attachFailCount;
        private bool _toggleWasDown;
        private bool _overlayVisible;
        private bool _ready;
        private double _toastUntilMs;
        private string _toastText = "";
        private Color _toastColor = AccentCyan;
        private string _status = "等待 Quake Enhanced";
        private Rectangle _bounds = Rectangle.Empty;
        private double _nextAttachAttemptMs;

        private Font _font;
        private float _fontPx = -1f;
        private readonly StringFormat _typographic = new StringFormat(StringFormat.GenericTypographic);

        public RadarForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.Fuchsia;
            TransparencyKey = Color.Fuchsia;
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.Opaque, true);
            Text = "Quake Enhanced 雷达";
            _cfg = RadarConfig.Load(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "QuakeRadar.ini"));
            _typographic.Alignment = StringAlignment.Center;
            _typographic.LineAlignment = StringAlignment.Center;
            _typographic.FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip;

            SetupTray();
            _timer.Interval = 50;
            _timer.Tick += OnTick;
            _scanWatch.Start();
            _timer.Start();
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x080000A0; // WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
                return cp;
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // Do not call base; OnPaint clears to the transparency key.
        }

        private void SetupTray()
        {
            _tray.Icon = SystemIcons.Application;
            _tray.Text = "Quake 雷达：等待游戏";
            _tray.Visible = true;
            ContextMenuStrip menu = new ContextMenuStrip();
            ToolStripMenuItem toggleItem = new ToolStripMenuItem("显示/隐藏雷达（" + _cfg.ToggleKey + "）");
            toggleItem.Click += delegate { ToggleRadar(); };
            ToolStripMenuItem exitItem = new ToolStripMenuItem("退出");
            exitItem.Click += delegate { Application.Exit(); };
            menu.Items.Add(toggleItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(exitItem);
            _tray.ContextMenuStrip = menu;
            _tray.DoubleClick += delegate { ToggleRadar(); };
        }

        private void OnTick(object sender, EventArgs e)
        {
            try
            {
                UpdateProcess();
                UpdateWindowState();
                UpdateToggleKey();

                if (_gameHwnd == IntPtr.Zero || _game == null)
                {
                    _analyzer.Reset();
                    SetOverlay(false);
                    UpdateStatus("等待 Quake Enhanced");
                    return;
                }

                if (_scanWatch.ElapsedMilliseconds >= 200)
                {
                    _scanWatch.Restart();
                    ScanOnce();
                }

                bool toast = _clock.Elapsed.TotalMilliseconds < _toastUntilMs;
                bool alive = _analyzer.Frame.HasPlayer;
                bool showMarkers = _cfg.Enabled && alive;
                bool shouldShow = _gameForeground && (showMarkers || toast);
                SetOverlay(shouldShow);
                if (shouldShow)
                {
                    Invalidate();
                }
            }
            catch (Exception ex)
            {
                RadarAnalyzer.Log(_cfg, "tick 异常: " + ex);
                UpdateStatus("雷达异常");
            }
        }

        private void UpdateProcess()
        {
            if (_game != null)
            {
                bool exited = false;
                try { exited = _game.HasExited; } catch { exited = true; }
                if (exited)
                {
                    RadarAnalyzer.Log(_cfg, "游戏进程已退出");
                    _mem.Close();
                    _analyzer.Reset();
                    try { _game.Dispose(); } catch { }
                    _game = null;
                    _gameHwnd = IntPtr.Zero;
                    _ready = false;
                    UpdateStatus("等待 Quake Enhanced");
                }
                else
                {
                    if (_mem.Handle == IntPtr.Zero)
                    {
                        // A previous Open/attach attempt failed. Retry after a short delay.
                        try { _game.Dispose(); } catch { }
                        _game = null;
                        _gameHwnd = IntPtr.Zero;
                    }
                    else
                    {
                        try
                        {
                            _game.Refresh();
                            _gameHwnd = _game.MainWindowHandle;
                        }
                        catch
                        {
                            _gameHwnd = IntPtr.Zero;
                        }
                        if (_gameHwnd != IntPtr.Zero)
                        {
                            return;
                        }
                        // Still starting up; MainWindowHandle may be 0 briefly.
                        return;
                    }
                }
            }

            double nowMs = _clock.Elapsed.TotalMilliseconds;
            if (nowMs < _nextAttachAttemptMs)
            {
                return;
            }

            Process found = null;
            Process[] procs = null;
            try
            {
                procs = Process.GetProcessesByName("quake_x64_steam");
                foreach (Process p in procs)
                {
                    try
                    {
                        if (p.MainWindowHandle != IntPtr.Zero)
                        {
                            found = p;
                            break;
                        }
                    }
                    catch
                    {
                    }
                }
                if (found == null)
                {
                    foreach (Process p in procs)
                    {
                        try
                        {
                            if (!p.HasExited)
                            {
                                found = p;
                                break;
                            }
                        }
                        catch
                        {
                        }
                    }
                }
            }
            catch
            {
            }
            finally
            {
                if (procs != null)
                {
                    foreach (Process p in procs)
                    {
                        if (p != found)
                        {
                            try { p.Dispose(); } catch { }
                        }
                    }
                }
            }

            if (found == null)
            {
                UpdateStatus("等待 Quake Enhanced");
                return;
            }

            try
            {
                bool opened = _mem.Open(found, _cfg.GetPlayerOriginRva(), _cfg.GetMapNameRva());
                if (!opened)
                {
                    _nextAttachAttemptMs = _clock.Elapsed.TotalMilliseconds + 750.0;
                    RadarAnalyzer.Log(_cfg, "附着失败: " + _mem.LastError);
                    UpdateStatus(_mem.LastError);
                    _attachFailCount++;
                    if (_attachFailCount >= 4 && !_needAdminNotified)
                    {
                        _needAdminNotified = true;
                        try
                        {
                            _tray.ShowBalloonTip(4000, "Quake 雷达无法读取游戏内存", "如果游戏以管理员身份运行，请右键以管理员身份运行 QuakeRadar.exe（或使用“以管理员身份启动雷达.bat”）。", ToolTipIcon.Warning);
                        }
                        catch
                        {
                        }
                    }
                    try { found.Dispose(); } catch { }
                    return;
                }
            }
            catch (Exception ex)
            {
                _nextAttachAttemptMs = _clock.Elapsed.TotalMilliseconds + 750.0;
                RadarAnalyzer.Log(_cfg, "附着异常: " + ex.Message);
                UpdateStatus("无法访问游戏（需管理员权限）");
                _attachFailCount++;
                if (_attachFailCount >= 4 && !_needAdminNotified)
                {
                    _needAdminNotified = true;
                    try
                    {
                        _tray.ShowBalloonTip(4000, "Quake 雷达需要管理员权限", "请关闭本程序，右键 QuakeRadar.exe 选择“以管理员身份运行”。", ToolTipIcon.Warning);
                    }
                    catch
                    {
                    }
                }
                try { found.Dispose(); } catch { }
                return;
            }

            _game = found;
            _gameHwnd = found.MainWindowHandle;
            _ready = false;
            _attachFailCount = 0;
            _needAdminNotified = false;
            RadarAnalyzer.Log(_cfg, "已附着进程 PID=" + found.Id + " 模块基址=0x" + _mem.QBase.ToString("X") + " progs表=" + _mem.Tables.Count + " 目录=" + Path.GetDirectoryName(SafeMainModule(found)));
            UpdateStatus("等待进入关卡");
        }

        private static string SafeMainModule(Process p)
        {
            try { return p.MainModule.FileName; } catch { return ""; }
        }

        private void UpdateWindowState()
        {
            _gameForeground = false;
            if (_game == null || _gameHwnd == IntPtr.Zero)
            {
                return;
            }
            try
            {
                if (!Native.IsWindowVisible(_gameHwnd) || Native.IsIconic(_gameHwnd))
                {
                    return;
                }
                IntPtr fg = Native.GetForegroundWindow();
                IntPtr root = fg == IntPtr.Zero ? IntPtr.Zero : Native.GetAncestor(fg, Native.GA_ROOT);
                _gameForeground = fg == _gameHwnd || root == _gameHwnd;

                Native.RECT rc;
                if (!Native.GetClientRect(_gameHwnd, out rc))
                {
                    return;
                }
                int w = rc.Right - rc.Left;
                int h = rc.Bottom - rc.Top;
                if (w <= 0 || h <= 0)
                {
                    return;
                }
                Native.POINT pt = new Native.POINT();
                pt.X = 0; pt.Y = 0;
                Native.ClientToScreen(_gameHwnd, ref pt);
                Rectangle nr = new Rectangle(pt.X, pt.Y, w, h);
                if (nr != _bounds)
                {
                    _bounds = nr;
                    if (_overlayVisible)
                    {
                        Bounds = nr;
                    }
                }
            }
            catch
            {
            }
        }

        private void UpdateToggleKey()
        {
            int vk = _cfg.GetToggleVk();
            bool down = (Native.GetAsyncKeyState(vk) & 0x8000) != 0;
            if (down && !_toggleWasDown && _gameForeground && _gameHwnd != IntPtr.Zero)
            {
                ToggleRadar();
            }
            _toggleWasDown = down;
        }

        private void ToggleRadar()
        {
            _cfg.Enabled = !_cfg.Enabled;
            _cfg.Save();
            _toastText = _cfg.Enabled ? "雷达：开" : "雷达：关";
            _toastColor = _cfg.Enabled ? AccentCyan : ToastOffColor;
            _toastUntilMs = _clock.Elapsed.TotalMilliseconds + 1200.0;
            RadarAnalyzer.Log(_cfg, "用户切换雷达: " + (_cfg.Enabled ? "开" : "关"));
            if (_overlayVisible)
            {
                Invalidate();
            }
        }

        private void ScanOnce()
        {
            if (_game == null || _gameHwnd == IntPtr.Zero)
            {
                return;
            }
            if (!_mem.Ready)
            {
                if (!_mem.TryDetect())
                {
                    UpdateStatus("等待进入关卡");
                    return;
                }
                _ready = true;
                _analyzer.Reset();
                RadarAnalyzer.Log(_cfg, "已识别 progs=" + _mem.Progs.ModName + " fields=" + _mem.Progs.Fields + " stride=0x" + _mem.Stride.ToString("X") + " scanSlots=" + _mem.ScanSlots + " playerBase=0x" + _mem.PlayerBase.ToString("X"));
            }
            bool ok = _analyzer.Scan(_mem, _cfg);
            if (!ok)
            {
                RadarAnalyzer.Log(_cfg, "读取实体池失败，重新检测玩家指针");
                _mem.Ready = false;
                _analyzer.Reset();
                UpdateStatus("读取实体池失败");
                return;
            }
            if (_analyzer.Frame.HasPlayer)
            {
                UpdateStatus("雷达运行中");
            }
            else
            {
                UpdateStatus("等待进入关卡");
            }
        }

        private void SetOverlay(bool show)
        {
            if (show)
            {
                if (!_overlayVisible)
                {
                    Bounds = _bounds;
                    Show();
                    _overlayVisible = true;
                }
                else if (Bounds != _bounds)
                {
                    Bounds = _bounds;
                }
                if (_gameHwnd != IntPtr.Zero)
                {
                    Native.SetWindowPos(Handle, Native.HWND_TOPMOST, _bounds.X, _bounds.Y, _bounds.Width, _bounds.Height, Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW);
                }
            }
            else
            {
                if (_overlayVisible)
                {
                    Hide();
                    _overlayVisible = false;
                }
            }
        }

        private void UpdateStatus(string status)
        {
            if (status == _status) return;
            _status = status;
            try
            {
                string t = "Quake 雷达：" + status;
                if (t.Length > 63) t = t.Substring(0, 63);
                _tray.Text = t;
            }
            catch
            {
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Color.Fuchsia);
            bool toast = _clock.Elapsed.TotalMilliseconds < _toastUntilMs;
            if (_bounds.Width <= 0 || _bounds.Height <= 0)
            {
                return;
            }
            if (!_cfg.Enabled && !toast)
            {
                return;
            }

            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            float scale = Math.Max(0.72f, Math.Min(2.6f, _bounds.Height / 1080f)) * Math.Max(0.5f, Math.Min(2.0f, _cfg.MarkerScale));
            EnsureFont(scale);
            float w = _bounds.Width;
            float h = _bounds.Height;

            if (toast)
            {
                float tw = Math.Max(260f * scale, MeasureText(g, _toastText) + 44f * scale);
                float th = 40f * scale;
                DrawLabelCentered(g, new RectangleF((w - tw) * 0.5f, h - 82f * scale - th * 0.5f, tw, th), _toastText, _toastColor, scale);
            }

            if (!_cfg.Enabled || !_ready || !_analyzer.Frame.HasPlayer)
            {
                return;
            }

            List<RectangleF> placed = new List<RectangleF>();
            if (_cfg.ShowSummary)
            {
                RectangleF sr = DrawSummary(g, w, h, scale);
                if (sr.Width > 0f)
                {
                    placed.Add(sr);
                }
            }

            FrameState st = _analyzer.Frame;
            if (_cfg.ShowEnemies && st.HasEnemy)
            {
                string label = st.EnemyBoss ? "BOSS" : "敌人";
                if (_cfg.ShowDistance) label += " " + FormatDistance(st.EnemyDistance * 0.0254f);
                RectangleF r = DrawMarker(g, w, h, st.Eye, st.Angles, st.EnemyPoint, label, EnemyColor, scale, placed);
                placed.Add(r);
            }
            if (_cfg.ShowSecrets && st.HasSecret)
            {
                string label = "秘密";
                if (_cfg.ShowDistance) label += " " + FormatDistance(st.SecretDistance * 0.0254f);
                RectangleF r = DrawMarker(g, w, h, st.Eye, st.Angles, st.SecretPoint, label, SecretColor, scale, placed);
                placed.Add(r);
            }
            if (_cfg.ShowKeys && st.HasKey)
            {
                string label = (st.KeyColor == 1 ? "银钥匙" : "金钥匙") + (st.KeyIsDoor ? "门" : "");
                if (_cfg.ShowDistance) label += " " + FormatDistance(st.KeyDistance * 0.0254f);
                RectangleF r = DrawMarker(g, w, h, st.Eye, st.Angles, st.KeyPoint, label, KeyColor, scale, placed);
                placed.Add(r);
            }
        }

        private void EnsureFont(float scale)
        {
            float px = Math.Max(12f, 20f * scale);
            if (_font != null && Math.Abs(px - _fontPx) < 0.2f)
            {
                return;
            }
            if (_font != null)
            {
                try { _font.Dispose(); } catch { }
                _font = null;
            }
            _fontPx = px;
            string[] names = new string[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Arial Unicode MS", "Arial" };
            foreach (string name in names)
            {
                try
                {
                    Font f = new Font(name, px, FontStyle.Bold, GraphicsUnit.Pixel);
                    if (string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase) || name == "Arial")
                    {
                        _font = f;
                        break;
                    }
                    f.Dispose();
                }
                catch
                {
                }
            }
            if (_font == null)
            {
                _font = new Font(FontFamily.GenericSansSerif, px, FontStyle.Bold, GraphicsUnit.Pixel);
            }
        }

        private float MeasureText(Graphics g, string text)
        {
            if (string.IsNullOrEmpty(text) || _font == null) return 0f;
            return g.MeasureString(text, _font, new SizeF(4000f, 1000f), _typographic).Width;
        }

        private RectangleF DrawSummary(Graphics g, float w, float h, float scale)
        {
            List<string> texts = new List<string>();
            List<Color> colors = new List<Color>();
            List<bool> active = new List<bool>();

            FrameState st = _analyzer.Frame;
            if (_cfg.ShowEnemies)
            {
                if (st.HasEnemy)
                {
                    string t = st.EnemyBoss ? "BOSS" : "敌人";
                    if (_cfg.ShowDistance) t += " " + FormatDistance(st.EnemyDistance * 0.0254f);
                    texts.Add(t); colors.Add(EnemyColor); active.Add(true);
                }
                else
                {
                    texts.Add("敌人 —"); colors.Add(EnemyColor); active.Add(false);
                }
            }
            if (_cfg.ShowSecrets)
            {
                if (st.HasSecret)
                {
                    string t = "秘密";
                    if (_cfg.ShowDistance) t += " " + FormatDistance(st.SecretDistance * 0.0254f);
                    texts.Add(t); colors.Add(SecretColor); active.Add(true);
                }
                else
                {
                    texts.Add("秘密 —"); colors.Add(SecretColor); active.Add(false);
                }
            }
            if (_cfg.ShowKeys)
            {
                if (st.HasKey)
                {
                    string t = (st.KeyColor == 1 ? "银钥匙" : "金钥匙") + (st.KeyIsDoor ? "门" : "");
                    if (_cfg.ShowDistance) t += " " + FormatDistance(st.KeyDistance * 0.0254f);
                    texts.Add(t); colors.Add(KeyColor); active.Add(true);
                }
                else
                {
                    texts.Add("钥匙 —"); colors.Add(KeyColor); active.Add(false);
                }
            }
            if (texts.Count == 0)
            {
                return RectangleF.Empty;
            }

            float pad = 12f * scale;
            float chipPad = 9f * scale;
            float square = 10f * scale;
            float squareGap = 7f * scale;
            float barH = 34f * scale;
            float[] widths = new float[texts.Count];
            float total = pad * 2f;
            for (int i = 0; i < texts.Count; i++)
            {
                float textW = MeasureText(g, texts[i]);
                widths[i] = chipPad + square + squareGap + textW + chipPad + 4f * scale;
                total += widths[i];
            }

            float x0 = 18f * scale;
            float y0 = 16f * scale;
            RectangleF bar = new RectangleF(x0, y0, total, barH);
            FillRect(g, new RectangleF(bar.X - 2f, bar.Y - 2f, bar.Width + 4f, bar.Height + 4f), ShadowDark);
            FillRect(g, bar, PanelDark);
            FillRect(g, new RectangleF(bar.X, bar.Y, bar.Width, 2f * scale), AccentCyan);

            float x = bar.X + pad;
            for (int i = 0; i < texts.Count; i++)
            {
                float cw = widths[i];
                Color c = colors[i];
                bool on = active[i];
                float sqX = x + chipPad;
                float sqY = bar.Y + (barH - square) * 0.5f;
                FillRect(g, new RectangleF(sqX - 1f, sqY - 1f, square + 2f, square + 2f), ShadowDark);
                Color sq = on ? c : Color.FromArgb((int)(c.R * 0.45f), (int)(c.G * 0.45f), (int)(c.B * 0.45f));
                FillRect(g, new RectangleF(sqX, sqY, square, square), sq);

                Color tc = on ? Mix(c, Color.White, 0.25f) : DimTextColor;
                RectangleF tr = new RectangleF(sqX + square + squareGap, bar.Y, cw - chipPad * 2f - square - squareGap + 4f * scale, barH);
                using (SolidBrush br = new SolidBrush(tc))
                {
                    StringFormat leftFmt = new StringFormat(StringFormat.GenericTypographic);
                    leftFmt.Alignment = StringAlignment.Near;
                    leftFmt.LineAlignment = StringAlignment.Center;
                    leftFmt.FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip;
                    g.DrawString(texts[i], _font, br, tr, leftFmt);
                    leftFmt.Dispose();
                }
                x += cw;
            }
            return bar;
        }

        private RectangleF DrawMarker(Graphics g, float w, float h, V3 eye, V3 angles, V3 point, string label, Color color, float scale, List<RectangleF> placed)
        {
            float pitch = angles.X * (float)Math.PI / 180f;
            float yaw = angles.Y * (float)Math.PI / 180f;
            float roll = angles.Z * (float)Math.PI / 180f;
            float sp = (float)Math.Sin(pitch), cp = (float)Math.Cos(pitch);
            float sy = (float)Math.Sin(yaw), cy = (float)Math.Cos(yaw);
            float sr = (float)Math.Sin(roll), cr = (float)Math.Cos(roll);

            // Quake AngleVectors (positive pitch looks down).
            float fx = cp * cy;
            float fy = cp * sy;
            float fz = -sp;
            float rx = -sr * sp * cy + cr * sy;
            float ry = -sr * sp * sy - cr * cy;
            float rz = -sr * cp;
            float ux = cr * sp * cy + sr * sy;
            float uy = cr * sp * sy - sr * cy;
            float uz = cr * cp;

            float dxw = point.X - eye.X;
            float dyw = point.Y - eye.Y;
            float dzw = point.Z - eye.Z;
            float dx = dxw * rx + dyw * ry + dzw * rz;
            float dy = dxw * ux + dyw * uy + dzw * uz;
            float dz = dxw * fx + dyw * fy + dzw * fz;

            float fovH = _cfg.Fov;
            float focal = (w * 0.5f) / (float)Math.Tan(fovH * Math.PI / 360.0);
            float margin = 52f * scale;
            float sx = 0f, sy2 = 0f;
            bool onScreen = false;
            if (dz > 0.01f)
            {
                sx = w * 0.5f + dx * focal / dz;
                sy2 = h * 0.5f - dy * focal / dz;
                if (sx >= margin && sx <= w - margin && sy2 >= margin && sy2 <= h - margin)
                {
                    onScreen = true;
                }
            }

            float labelW = Math.Max(132f * scale, MeasureText(g, label) + 44f * scale);
            float labelH = 32f * scale;

            if (onScreen)
            {
                DrawDiamond(g, sx, sy2, 11f * scale, color);
                RectangleF rect = BuildLabelRect(sx, sy2 + 28f * scale, labelW, labelH);
                rect = AvoidOverlap(rect, placed, w, h);
                rect = ClampLabelRect(rect, w, h);
                DrawLabelCentered(g, rect, label, color, scale);
                return rect;
            }

            float dirX = dx;
            float dirY = -dy;
            if (dz > 0.01f)
            {
                // Off-screen but in front: use perspective-projected direction from center.
                dirX = sx - w * 0.5f;
                dirY = sy2 - h * 0.5f;
            }
            float len = (float)Math.Sqrt(dirX * dirX + dirY * dirY);
            if (len < 0.0001f)
            {
                dirX = 0f;
                dirY = 1f;
                len = 1f;
            }
            dirX /= len;
            dirY /= len;

            float halfW = w * 0.5f - margin;
            float halfH = h * 0.5f - margin;
            float t = float.MaxValue;
            if (Math.Abs(dirX) > 0.0001f) t = Math.Min(t, halfW / Math.Abs(dirX));
            if (Math.Abs(dirY) > 0.0001f) t = Math.Min(t, halfH / Math.Abs(dirY));
            if (t == float.MaxValue) t = 0f;
            float edgeX = w * 0.5f + dirX * t;
            float edgeY = h * 0.5f + dirY * t;
            float arrowSize = 38f * scale;

            float push = arrowSize * 0.5f + 8f * scale + Math.Abs(dirX) * labelW * 0.5f + Math.Abs(dirY) * labelH * 0.5f;
            RectangleF labelCenter = BuildLabelRect(edgeX - dirX * push, edgeY - dirY * push, labelW, labelH);
            labelCenter = ClampLabelRect(labelCenter, w, h);
            labelCenter = AvoidOverlap(labelCenter, placed, w, h);
            labelCenter = ClampLabelRect(labelCenter, w, h);

            DrawLabelCentered(g, labelCenter, label, color, scale);
            DrawArrow(g, edgeX, edgeY, arrowSize, dirX, dirY, color);
            return labelCenter;
        }

        private void DrawDiamond(Graphics g, float cx, float cy, float radius, Color color)
        {
            float outer = radius * 1.28f;
            float inner = radius * 0.96f;
            PointF[] outerPts = new PointF[]
            {
                new PointF(cx, cy - outer), new PointF(cx + outer, cy),
                new PointF(cx, cy + outer), new PointF(cx - outer, cy)
            };
            PointF[] innerPts = new PointF[]
            {
                new PointF(cx, cy - inner), new PointF(cx + inner, cy),
                new PointF(cx, cy + inner), new PointF(cx - inner, cy)
            };
            // Hard dark outer diamond over the color-key background, then an anti-aliased
            // colored inner diamond whose AA pixels blend into the dark backing only.
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.None;
            using (SolidBrush sb = new SolidBrush(ShadowDark))
            {
                g.FillPolygon(sb, outerPts);
            }
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush sb = new SolidBrush(color))
            {
                g.FillPolygon(sb, innerPts);
            }
            g.SmoothingMode = old;
        }

        private void DrawArrow(Graphics g, float cx, float cy, float size, float dirX, float dirY, Color color)
        {
            float perpX = -dirY;
            float perpY = dirX;
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.None;
            DrawArrowShape(g, cx, cy, size * 1.28f, dirX, dirY, perpX, perpY, ShadowDark);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            DrawArrowShape(g, cx, cy, size, dirX, dirY, perpX, perpY, color);
            g.SmoothingMode = old;
        }

        private static void DrawArrowShape(Graphics g, float cx, float cy, float size, float dirX, float dirY, float perpX, float perpY, Color color)
        {
            float tipX = cx + dirX * size * 0.55f;
            float tipY = cy + dirY * size * 0.55f;
            float backX = cx - dirX * size * 0.40f;
            float backY = cy - dirY * size * 0.40f;
            float half = size * 0.42f;
            float notchX = cx - dirX * size * 0.10f;
            float notchY = cy - dirY * size * 0.10f;
            PointF[] pts = new PointF[]
            {
                new PointF(tipX, tipY),
                new PointF(backX + perpX * half, backY + perpY * half),
                new PointF(notchX, notchY),
                new PointF(backX - perpX * half, backY - perpY * half)
            };
            using (SolidBrush sb = new SolidBrush(color))
            {
                g.FillPolygon(sb, pts);
            }
        }

        private void DrawLabelCentered(Graphics g, RectangleF rect, string text, Color accent, float scale)
        {
            FillRect(g, new RectangleF(rect.X - 2f, rect.Y - 2f, rect.Width + 4f, rect.Height + 4f), ShadowDark);
            FillRect(g, rect, PanelDark);
            FillRect(g, new RectangleF(rect.X, rect.Y, 4f * scale, rect.Height), accent);
            Color tc = Mix(accent, Color.White, 0.28f);
            using (SolidBrush br = new SolidBrush(tc))
            {
                RectangleF tr = new RectangleF(rect.X + 4f * scale, rect.Y, rect.Width - 4f * scale, rect.Height);
                g.DrawString(text, _font, br, tr, _typographic);
            }
        }

        private void FillRect(Graphics g, RectangleF rect, Color color)
        {
            // Hard edges on the color-key background; anti-aliased rectangle edges would
            // blend with the transparency key and leave a magenta fringe.
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.None;
            using (SolidBrush sb = new SolidBrush(color))
            {
                g.FillRectangle(sb, rect.X, rect.Y, rect.Width, rect.Height);
            }
            g.SmoothingMode = old;
        }

        private static RectangleF BuildLabelRect(float centerX, float centerY, float width, float height)
        {
            return new RectangleF(centerX - width * 0.5f, centerY - height * 0.5f, width, height);
        }

        private static RectangleF ClampLabelRect(RectangleF r, float w, float h)
        {
            float x = r.X;
            float y = r.Y;
            if (x < 6f) x = 6f;
            if (y < 6f) y = 6f;
            if (x + r.Width > w - 6f) x = Math.Max(6f, w - 6f - r.Width);
            if (y + r.Height > h - 6f) y = Math.Max(6f, h - 6f - r.Height);
            return new RectangleF(x, y, r.Width, r.Height);
        }

        private static RectangleF AvoidOverlap(RectangleF rect, List<RectangleF> placed, float w, float h)
        {
            if (placed == null || placed.Count == 0) return rect;
            float gap = 4f;
            for (int pass = 0; pass < 10; pass++)
            {
                RectangleF hit = RectangleF.Empty;
                bool found = false;
                for (int i = 0; i < placed.Count; i++)
                {
                    RectangleF p = placed[i];
                    if (rect.X < p.X + p.Width && rect.X + rect.Width > p.X && rect.Y < p.Y + p.Height && rect.Y + rect.Height > p.Y)
                    {
                        hit = p;
                        found = true;
                        break;
                    }
                }
                if (!found) return rect;
                float downY = hit.Y + hit.Height + gap;
                if (downY + rect.Height <= h - 6f)
                {
                    rect.Y = downY;
                    continue;
                }
                float upY = hit.Y - gap - rect.Height;
                if (upY >= 6f)
                {
                    rect.Y = upY;
                    continue;
                }
                return rect;
            }
            return rect;
        }

        private static Color Mix(Color a, Color b, float t)
        {
            int r = (int)Math.Round(a.R + (b.R - a.R) * t);
            int g = (int)Math.Round(a.G + (b.G - a.G) * t);
            int bl = (int)Math.Round(a.B + (b.B - a.B) * t);
            return Color.FromArgb(Math.Max(0, Math.Min(255, r)), Math.Max(0, Math.Min(255, g)), Math.Max(0, Math.Min(255, bl)));
        }

        private static string FormatDistance(float meters)
        {
            if (meters < 10f)
            {
                return meters.ToString("F1", CultureInfo.InvariantCulture) + "m";
            }
            return Math.Round(meters).ToString(CultureInfo.InvariantCulture) + "m";
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _timer.Stop();
            try { _tray.Visible = false; _tray.Dispose(); } catch { }
            try { _mem.Dispose(); } catch { }
            try { if (_font != null) _font.Dispose(); } catch { }
            try { _typographic.Dispose(); } catch { }
            base.OnFormClosing(e);
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            bool created;
            using (Mutex mutex = new Mutex(true, "QuakeRadarMod_SingleInstance", out created))
            {
                if (!created)
                {
                    return;
                }
                Native.EnableDpiAwareness();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new RadarForm());
            }
        }
    }
}