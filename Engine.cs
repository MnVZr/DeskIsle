using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.IO;
using System.Runtime.InteropServices;
using System.Xml.Serialization;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Text.RegularExpressions;
using Forms = System.Windows.Forms;

[ComImport, Guid("6d5140c1-7436-11ce-8034-00aa006009fa"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface SP { void Query(ref Guid service, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out SB browser); }
[ComImport, Guid("000214e2-0000-0000-c000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface SB { void A(); void B(); void C(); void D(); void E(); void F(); void G(); void H(); void I(); void J(); void K(); void L(); void Active([MarshalAs(UnmanagedType.Interface)] out FV view); }
[ComImport, Guid("cde725b0-ccc9-4519-917e-325d72fab4ce"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface FV
{
    void A(); void B(); void C(); void Item(int i, out IntPtr p); void Count(int flags, out int n);
    void D(); void E(); void F(); void Pos(IntPtr p, out PT t); void Space(out PT t); void G();
    [PreserveSig] int Auto(); void H(); void Move(int n, [MarshalAs(UnmanagedType.LPArray)] IntPtr[] p, [MarshalAs(UnmanagedType.LPArray)] PT[] t, int flags);
}
[StructLayout(LayoutKind.Sequential)]
public struct PT
{
    public int x, y;
    public PT(int a, int b) { x = a; y = b; }
}
public class PointRecord { public string Key; public PT At; }
public class Snapshot
{
    public string Screen;
    public List<PointRecord> Icons = new List<PointRecord>();
    public DateTime When;
}
public class Section
{
    public string Name, Color, Symbol;
    public bool Fold, Custom, Floating, Pinned, Rolled; public double Left, Top, Width, Height;
    public Section() { }
    public Section(string n, string c, string s) { Name = n; Color = c; Symbol = s; }
}
public class Rule { public string Key, Group; }
public class Preferences
{
    public bool Dark, Compact, Tray, Right;
    public List<Section> Groups = new List<Section>();
    public List<Rule> Rules = new List<Rule>();
    public List<Rule> Types = new List<Rule>();
    public static Preferences Fresh()
    {
        var p = new Preferences();
        p.Groups.AddRange(new[]{
 new Section("开发与 AI","5471DA","\uE943"),new Section("办公与文献","168976","\uE8F1"),
 new Section("网络与工具","397FC0","\uE774"),new Section("设计与工程","9460C6","\uE790"),
 new Section("文档资料","CC7732","\uE8A5"),new Section("通讯与影音","D65C7F","\uE8BD"),
 new Section("文件夹","AE842D","\uE8B7"),new Section("其他","708097","\uECA5")});
        return p;
    }
    internal int Classify(Entry e)
    {
        var rule = Rules.Find(r => r.Key == e.Key);
        if (rule != null) { int i = Groups.FindIndex(g => g.Name == rule.Group); if (i >= 0) return i; }
        if (e.Key.StartsWith("::")) return 2;
        if (e.Folder) return 6;
        string ext = Path.GetExtension(e.Key).ToLowerInvariant(), name = e.Name.ToLowerInvariant();
        var type = Types.Find(r => r.Key == ext);
        if (type != null) { int i = Groups.FindIndex(g => g.Name == type.Group); if (i >= 0) return i; }
        if (Regex.IsMatch(ext, @"^\.(docx?|pdf|pptx?|xlsx?|txt|md|csv|rtf|wps|odt|epub|caj|tex|et)$")) return 4;
        if (Regex.IsMatch(ext, @"^\.(jpg|jpeg|webp|png|gif|bmp|mp[34]|mov|mkv|wav|flac|avi|heic|m4a|svg)$")) return 5;
        if (Regex.IsMatch(ext, @"^\.(py|c|cpp|cs|java|js|json|html|ts|ipynb|h|go|rs|sql|ps1|bat|css)$")) return 0;
        if (Regex.IsMatch(ext, @"^\.(dwg|ai|psd|obj|step|stl|blend|dxf|m|fig)$")) return 3;
        if (Regex.IsMatch(name, "code|cursor|trae|docker|deepseek|chatgpt|pycharm|visual studio|idea|git|copilot|claude|codex|python|android studio|eclipse|豆包|通义|ollama")) return 0;
        if (Regex.IsMatch(name, "word|excel|powerpoint|wps|office|acrobat|zotero|cajviewer|小绿鲸|翻译|课堂|notion|onenote|obsidian|金山|有道")) return 1;
        if (Regex.IsMatch(name, "matlab|autocad|cloudcompare|origin|剪映|adobe|blender|figma|solidworks|ansys|photoshop|unity|sketchup|illustrator")) return 3;
        if (Regex.IsMatch(name, "微信|会议|qq|音乐|哔哩|邮箱|钉钉|飞书|steam|telegram|discord|teams|spotify|vlc|抖音|视频|zoom|wecom|outlook")) return 5;
        if (Regex.IsMatch(name, "chrome|edge|firefox|网盘|夸克|clash|工具|filezilla|远程|浏览器|加速器|vpn|驱动|迅雷|7-zip|winrar|同步|设置|控制面板")) return 2;
        return 7;
    }
}
static class Store
{
    public static string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DeskIsle");
    public static T Read<T>(string file) where T : class
    {
        string p = Path.Combine(Dir, file + ".xml"); if (!File.Exists(p)) return null;
        using (var s = File.OpenRead(p)) return (T)new XmlSerializer(typeof(T)).Deserialize(s);
    }
    public static void Save<T>(string file, T obj)
    {
        Directory.CreateDirectory(Dir); string p = Path.Combine(Dir, file + ".xml"), tmp = p + ".tmp";
        using (var s = File.Create(tmp)) new XmlSerializer(typeof(T)).Serialize(s, obj);
        if (File.Exists(p)) File.Replace(tmp, p, null); else File.Move(tmp, p);
    }
}
class Entry
{
    public string Key, Name; public bool Folder; public PT At; public int Group; public ImageSource Icon;
}
class Desktop : IDisposable
{
    [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr v);
    [DllImport("shell32.dll")] static extern int SHGetNameFromIDList(IntPtr pidl, uint flags, [MarshalAs(UnmanagedType.LPWStr)] out string name);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct SFI { public IntPtr icon; public int index; public uint attrs; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string display; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string type; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SHGetFileInfo(IntPtr pidl, uint attrs, out SFI info, int size, uint flags);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    public List<Entry> Items = new List<Entry>();
    public int W, H, DX, DY, X, Y, Cols, Rows;
    public string Reason = "", Signature;
    FV view; List<IntPtr> ids = new List<IntPtr>();
    List<object> com = new List<object>();
    public void Dispose() { foreach (var id in ids) Marshal.FreeCoTaskMem(id); ids.Clear(); foreach (var c in com.AsEnumerable().Reverse()) if (c != null && Marshal.IsComObject(c)) Marshal.ReleaseComObject(c); com.Clear(); }
    public static Desktop Get(Preferences p, List<Entry> cache = null, bool icons = true)
    {
        var d = new Desktop(); try { d.Read(p, cache, icons); return d; } catch { d.Dispose(); throw; }
    }
    static int Offset(IEnumerable<int> coords, int size, int fallback)
    {
        return coords.Select(c => ((c % size) + size) % size).Where(v => v <= size / 2).GroupBy(v => v).OrderByDescending(g => g.Count()).Select(g => g.Key).DefaultIfEmpty(fallback).First();
    }
    void Read(Preferences pref, List<Entry> cache, bool icons)
    {
        object shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); com.Add(shell);
        object windows = shell.GetType().InvokeMember("Windows", BindingFlags.InvokeMethod, null, shell, null); com.Add(windows);
        object[] args = { 0, null, 8, 0, 1 };
        var pm = new ParameterModifier(5); pm[0] = pm[1] = pm[3] = true;
        object desk = windows.GetType().InvokeMember("FindWindowSW", BindingFlags.InvokeMethod, null, windows, args, new[] { pm }, null, null); com.Add(desk);
        Guid guid = new Guid("4c96be40-915c-11cf-99d3-00aa004ae837"), iid = typeof(SB).GUID; SB b;
        ((SP)desk).Query(ref guid, ref iid, out b); com.Add(b); b.Active(out view); com.Add(view);
        int count; view.Count(2, out count); PT step; view.Space(out step); DX = step.x; DY = step.y;
        if (DX < 1 || DY < 1) throw new Exception("请先在 Windows 桌面启用图标视图。");
        var screen = Forms.Screen.PrimaryScreen; var area = screen.WorkingArea; W = area.Width; H = area.Height;
        if (Forms.Screen.AllScreens.Length != 1) Reason = "多屏模式下仅使用分区面板，保留各屏幕的原有排列。";
        else if (view.Auto() != 1) Reason = "请先在桌面右键菜单的「查看」中取消自动排列图标。";
        else if (area.X != 0 || area.Y != 0) Reason = "当前工作区有左侧或顶部偏移，已保护原布局。";
        var existing = cache == null ? null : cache.ToDictionary(e => e.Key);
        var seen = new HashSet<string>();
        for (int i = 0; i < count; i++)
        {
            IntPtr id; view.Item(i, out id); ids.Add(id);
            PT pt; view.Pos(id, out pt); string key, name;
            if (SHGetNameFromIDList(id, 0x80028000, out key) != 0 || string.IsNullOrEmpty(key) || !seen.Add(key)) throw new Exception("桌面项目发生变化，请刷新。");
            SHGetNameFromIDList(id, 0, out name);
            if (string.IsNullOrEmpty(name)) name = Path.GetFileName(key);
            if (!key.StartsWith("::")) name = Regex.Replace(Path.GetFileName(key), @"\.(lnk|url)$", "", RegexOptions.IgnoreCase);
            var e = new Entry { Key = key, Name = name, At = pt, Folder = !key.StartsWith("::") && Directory.Exists(key) };
            e.Group = pref.Classify(e); Items.Add(e);
            Entry old;
            if (existing != null && existing.TryGetValue(key, out old)) e.Icon = old.Icon;
            if (icons && e.Icon == null)
            {
                SFI info; SHGetFileInfo(id, 0, out info, Marshal.SizeOf(typeof(SFI)), 0x108);
                if (info.icon != IntPtr.Zero) try
                    {
                        var img = Imaging.CreateBitmapSourceFromHIcon(info.icon, System.Windows.Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); img.Freeze(); e.Icon = img;
                    }
                    finally { DestroyIcon(info.icon); }
            }
        }
        X = Offset(Items.Select(e => e.At.x), DX, DX / 6); Y = Offset(Items.Select(e => e.At.y), DY, 2);
        Cols = W / DX; Rows = H / DY;
        Signature = string.Join("/", W, H, DX, DY, screen.DeviceName);
        if (Items.Count == 0) Reason = "桌面没有可排列的图标。";
        else if (Items.Count > Cols * Rows) Reason = "网格空间不足，已保留原布局。";
    }
    public Snapshot Capture() { return new Snapshot { Screen = Signature, When = DateTime.Now, Icons = Items.Select(e => new PointRecord { Key = e.Key, At = e.At }).ToList() }; }
    public PT[] Match(Snapshot s)
    {
        if (s == null || s.Screen != Signature || s.Icons.Count != Items.Count) return null;
        var map = s.Icons.ToDictionary(a => a.Key, a => a.At);
        if (Items.Any(e => !map.ContainsKey(e.Key))) return null;
        return Items.Select(e => map[e.Key]).ToArray();
    }
    public bool Same(PT[] pts) { return pts != null && Items.Select(e => e.At).SequenceEqual(pts); }
    public bool Valid(PT[] pts)
    {
        if (pts == null || pts.Length != Items.Count || pts.Any(t => t.x < 0 || t.y < 0 || t.x + DX / 2 > W || t.y + DY * 4 / 5 > H)) return false;
        for (int i = 0; i < pts.Length; i++) for (int j = 0; j < i; j++) if (Math.Abs(pts[i].x - pts[j].x) < DX - 2 && Math.Abs(pts[i].y - pts[j].y) < DY - 2) return false;
        return true;
    }
    public void Move(PT[] pts)
    {
        if (Reason != "" || !Valid(pts) || view.Auto() != 1) throw new Exception("当前坐标不满足安全条件，未应用。");
        int n; view.Count(2, out n); if (n != ids.Count) throw new Exception("桌面已变化，请刷新。");
        view.Move(ids.Count, ids.ToArray(), pts, 128);
    }
}
static class Planner
{
    public static IEnumerable<Entry> Sorted(IEnumerable<Entry> items)
    {
        return items.OrderBy(e => e.Group).ThenBy(e => e.Name.Replace("第一周", "第1周").Replace("第二周", "第2周").Replace("第三周", "第3周").Replace("第四周", "第4周"), StringComparer.CurrentCultureIgnoreCase);
    }
    public static PT[] Plan(Desktop d, bool sides)
    {
        if (d.Cols * d.Rows < d.Items.Count) return null;
        var groups = Sorted(d.Items).GroupBy(e => e.Group).Select(g => g.ToList()).ToList();
        var positions = new Dictionary<Entry, PT>();
        int c = d.Cols, r = d.Rows;
        foreach (int gap in new[] { 1, 0 })
        {
            positions.Clear(); var used = new bool[c, r];
            foreach (var group in groups)
            {
                int n = group.Count; double best = double.MaxValue; int bx = -1, by = 0, bw = 0;
                for (int w = 1; w <= Math.Min(c, n); w++)
                {
                    int h = (n + w - 1) / w; if (h > r) continue;
                    for (int x = 0; x <= c - w; x++) for (int y = 0; y <= r - h; y++)
                    {
                        double score = (w * h - n) * 1.6 + Math.Abs(w - h * 1.35) * 1.4;
                        score += sides ? Math.Min(x, c - x - w) * 7 + y * 1.65 + (x > c / 2 ? 0.4 : 0) : y * 7 + x * 1.8;
                        if (score >= best) continue;
                        bool free = true; for (int i = x; i < x + w && free; i++) for (int j = y; j < y + h; j++) if (used[i, j]) { free = false; break; }
                        if (free) { best = score; bx = x; by = y; bw = w; }
                    }
                }
                if (bx < 0) break;
                int height = (n + bw - 1) / bw;
                for (int i = Math.Max(0, bx - gap); i < Math.Min(c, bx + bw + gap); i++) for (int j = Math.Max(0, by - gap); j < Math.Min(r, by + height + gap); j++) used[i, j] = true;
                for (int k = 0; k < n; k++) positions[group[k]] = new PT(d.X + (bx + k % bw) * d.DX, d.Y + (by + k / bw) * d.DY);
            }
            if (positions.Count == d.Items.Count) return d.Items.Select(e => positions[e]).ToArray();
        }
        int index = 0; foreach (var e in Sorted(d.Items))
        {
            int col = index % c, row = index / c;
            if (sides) { row = index % r; int a = index / r; col = a % 2 == 0 ? a / 2 : c - 1 - a / 2; }
            positions[e] = new PT(d.X + col * d.DX, d.Y + row * d.DY); index++;
        }
        return d.Items.Select(e => positions[e]).ToArray();
    }
}
