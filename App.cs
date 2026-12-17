using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Shell;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using System.Reflection;
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly: AssemblyTitle("屿桌 · DeskIsle")]
[assembly: AssemblyVersion("1.0.0.0")]
class Isle : Window
{
    Preferences pref; Desktop desk; List<Entry> entries = new List<Entry>();
    int active = -1; bool busy, exiting, preview, testing, setting, restored;
    string query = ""; TextBox search; StackPanel nav; Grid main, body; ScrollViewer scroll; TextBlock message, heading;
    Dictionary<Section, Window> floats = new Dictionary<Section, Window>();
    DispatcherTimer relayout = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(115) };
    DispatcherTimer debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
    List<FileSystemWatcher> watchers = new List<FileSystemWatcher>(); bool pending;
    Forms.NotifyIcon tray;
    static readonly FontFamily regular = new FontFamily("Microsoft YaHei UI"), symbols = new FontFamily("Segoe MDL2 Assets");
    static readonly Dictionary<string, SolidColorBrush> brushes = new Dictionary<string, SolidColorBrush>();
    static SolidColorBrush B(string code)
    {
        if (!brushes.ContainsKey(code)) { var v = (SolidColorBrush)new BrushConverter().ConvertFromString("#" + code); v.Freeze(); brushes[code] = v; }
        return brushes[code];
    }
    bool dark => pref.Dark;
    string bg => dark ? "171C24" : "F3F6FA"; string paper => dark ? "212833" : "FFFFFF"; string ink => dark ? "F0F4FA" : "202B40"; string sub => dark ? "A1AEC1" : "64728A"; string line => dark ? "333F50" : "E3E9F1"; string accent => dark ? "65DCC5" : "007D70"; string tint => dark ? "193E3C" : "DEF4EF"; string hover => dark ? "303C4C" : "ECF1F7";
    string ColorOf(Section g)
    {
        if (!dark) return g.Color;
        var c = B(g.Color).Color; return ((c.R + 255) / 2).ToString("X2") + ((c.G + 255) / 2).ToString("X2") + ((c.B + 255) / 2).ToString("X2");
    }
    static Thickness M(double x, double y = 0) => new Thickness(x, y, x, y);
    static T Add<T>(Panel p, T child, int col = 0, int row = 0) where T : UIElement { p.Children.Add(child); Grid.SetColumn(child, col); Grid.SetRow(child, row); return child; }
    static Grid G(string cols = "*", string rows = "*")
    {
        var g = new Grid(); Func<string, GridLength> parse = s => s == "*" ? new GridLength(1, GridUnitType.Star) : s == "a" ? GridLength.Auto : new GridLength(double.Parse(s, System.Globalization.CultureInfo.InvariantCulture));
        foreach (var s in cols.Split(',')) g.ColumnDefinitions.Add(new ColumnDefinition { Width = parse(s) });
        foreach (var s in rows.Split(',')) g.RowDefinitions.Add(new RowDefinition { Height = parse(s) }); return g;
    }
    TextBlock T(string text, double size = 13, string color = null, bool bold = false)
    {
        return new TextBlock { Text = text, Foreground = B(color ?? ink), FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
    }
    TextBlock I(string s, string color = null, double size = 16) { var t = T(s, size, color ?? sub); t.FontFamily = symbols; t.HorizontalAlignment = HorizontalAlignment.Center; return t; }
    Border Box(UIElement child, string fill, double radius = 10, string edge = null)
    {
        return new Border { Child = child, Background = B(fill), CornerRadius = new CornerRadius(radius), BorderBrush = edge == null ? null : B(edge), BorderThickness = new Thickness(edge == null ? 0 : 1) };
    }
    static ControlTemplate buttonTemplate;
    Button Btn(object label, Action run, string tip = null, string fill = null, string over = null, double height = 34)
    {
        if (buttonTemplate == null)
        {
            var b = new FrameworkElementFactory(typeof(Border)); b.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            b.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter)); cp.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center); cp.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
            b.AppendChild(cp); buttonTemplate = new ControlTemplate(typeof(Button)) { VisualTree = b }; buttonTemplate.Seal();
        }
        var btn = new Button { Height = height, Content = label, Template = buttonTemplate, Cursor = Cursors.Hand, Background = B(fill ?? "00000000"), ToolTip = tip };
        btn.MouseEnter += (s, e) => btn.Background = B(over ?? hover); btn.MouseLeave += (s, e) => btn.Background = B(fill ?? "00000000");
        btn.Click += (s, e) => { try { run(); } catch (Exception ex) { Note(ex.Message); } }; return btn;
    }
    Button Glyph(string icon, Action run, string tip, double size = 32) { var b = Btn(I(icon), run, tip, null, null, size); b.Width = size; return b; }
    Button ActionBtn(string label, Action run, bool primary = false, string symbol = null)
    {
        string color = primary ? "FFFFFF" : ink; var panel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = M(15) };
        if (symbol != null) Add(panel, I(symbol, color, 14)).Margin = new Thickness(0, 0, 8, 0); Add(panel, T(label, 13, color, true));
        return Btn(panel, run, null, primary ? "087F73" : paper, primary ? "086B62" : hover, 38);
    }
    void Note(string text) { if (message != null) { message.Text = text; message.ToolTip = text; } }
    void Save() { try { Store.Save("preferences", pref); } catch (Exception ex) { Note("设置未保存 · " + ex.Message); } }
    void WindowStyleFor(Window w)
    {
        w.WindowStyle = WindowStyle.None; w.FontFamily = regular; w.UseLayoutRounding = true; w.Background = B(bg); w.Foreground = B(ink);
        WindowChrome.SetWindowChrome(w, new WindowChrome { CaptionHeight = 0, GlassFrameThickness = new Thickness(0), ResizeBorderThickness = new Thickness(5), CornerRadius = new CornerRadius(0), UseAeroCaptionButtons = false });
        TextOptions.SetTextFormattingMode(w, TextFormattingMode.Display);
        w.SourceInitialized += (s, e) => { try { int round = 2; DwmSetWindowAttribute(new WindowInteropHelper(w).Handle, 33, ref round, 4); } catch { } };
    }
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int key, ref int v, int n);
    void DragBar(Window w, UIElement area, bool max = false)
    {
        area.MouseLeftButtonDown += (s, e) =>
        {
            if (e.Handled) return;
            if (e.ClickCount == 2 && max) ToggleMax(); else if (e.LeftButton == MouseButtonState.Pressed && w.WindowState != WindowState.Maximized) w.DragMove();
        };
    }
    void ToggleMax() { WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; }
    void ShowMain() { if (!IsVisible) Show(); if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; Activate(); }
    public Isle(bool test)
    {
        testing = test; Title = "屿桌  ·  DeskIsle"; try { pref = Store.Read<Preferences>("preferences") ?? Preferences.Fresh(); } catch { pref = Preferences.Fresh(); }
        WindowStyleFor(this);
        Application.Current.Resources[typeof(ScrollBar)] = (Style)System.Windows.Markup.XamlReader.Parse(@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='{x:Type ScrollBar}' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
 <Setter Property='Width' Value='10'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>
 <Grid Background='Transparent' Margin='2,2,1,2'><Track Name='PART_Track' IsDirectionReversed='True' Orientation='Vertical'>
 <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0'/></Track.DecreaseRepeatButton>
 <Track.Thumb><Thumb MinHeight='18'><Thumb.Template><ControlTemplate TargetType='Thumb'><Border Background='#608597AB' Margin='1,0' CornerRadius='3'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
 <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0'/></Track.IncreaseRepeatButton>
 </Track></Grid></ControlTemplate></Setter.Value></Setter></Style>");
        var a = SystemParameters.WorkArea; Width = Math.Min(1160, a.Width - 20); Height = Math.Min(800, a.Height - 20);
        MinWidth = Math.Min(670, Width); MinHeight = Math.Min(440, Height); WindowStartupLocation = WindowStartupLocation.CenterScreen;
        relayout.Tick += (s, e) => { relayout.Stop(); Render(); }; Build(); Note("正在读取桌面…");
        StateChanged += (s, e) => { if (main != null) main.Margin = new Thickness(WindowState == WindowState.Maximized ? 7 : 0); };
        PreviewKeyDown += (s, e) =>
        {
            if (e.Key == Key.F5) Refresh(true);
            if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control) { if (preview || setting) Home(); search.Focus(); search.SelectAll(); }
            if (e.Key == Key.Escape) { if (preview || setting) Home(); else if (query != "") search.Clear(); else if (pref.Tray) Hide(); }
        };
        Closing += (s, e) => { if (!exiting && pref.Tray && !testing) { e.Cancel = true; Hide(); } };
        Closed += (s, e) => { exiting = true; if (!testing && restored) { foreach (var pair in floats) Remember(pair.Key, pair.Value); Save(); } debounce.Stop(); relayout.Stop(); foreach (var f in floats.Values.ToArray()) f.Close(); foreach (var w in watchers) w.Dispose(); if (tray != null) tray.Dispose(); };
        if (test) return;
        Loaded += (s, e) => { SetTray(); Watch(); Refresh(); };
    }
    void SetTray()
    {
        if (testing) return;
        if (!pref.Tray) { if (tray != null) { tray.Dispose(); tray = null; } return; }
        if (tray != null) return;
        tray = new Forms.NotifyIcon { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location), Text = "屿桌 · 打开分区", Visible = true };
        tray.MouseClick += (s, e) => { if (e.Button == Forms.MouseButtons.Left) ShowMain(); };
        var m = new Forms.ContextMenuStrip(); m.Items.Add("打开屿桌", null, (s, e) => ShowMain()); m.Items.Add("退出", null, (s, e) => { exiting = true; Close(); }); tray.ContextMenuStrip = m;
    }
    void Watch()
    {
        debounce.Tick += (s, e) => { debounce.Stop(); if (busy || preview) { pending = true; Note("桌面有变化，返回后将刷新"); } else Refresh(); };
        foreach (var f in new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.CommonDesktopDirectory }) try
            {
                var w = new FileSystemWatcher(Environment.GetFolderPath(f)) { NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName };
                FileSystemEventHandler ev = (s, e) => Dispatcher.BeginInvoke(new Action(() => { debounce.Stop(); debounce.Start(); }));
                w.Created += ev; w.Deleted += ev; w.Renamed += (s, e) => ev(s, e); w.EnableRaisingEvents = true; watchers.Add(w);
            }
            catch { }
    }
    void Refresh(bool full = false)
    {
        if (busy) return; busy = true; pending = false; Note("正在同步桌面…");
        var cache = full ? null : entries; var prefs = Preferences.Fresh();
        var worker = new Thread(() =>
        {
            try
            {
                Desktop fresh; using (fresh = Desktop.Get(prefs, cache)) { }
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    desk = fresh; entries = desk.Items; foreach (var e in entries) e.Group = pref.Classify(e); busy = false;
                    Render();
                    if (!restored) { restored = true; foreach (var group in pref.Groups.Where(g => g.Floating).ToList()) Float(pref.Groups.IndexOf(group)); }
                    Note(entries.Count + " 个项目已同步    ·    拖动归类，双击打开，右键更多"); if (pending && !preview) Refresh();
                }));
            }
            catch (Exception ex) { Dispatcher.BeginInvoke(new Action(() => { busy = false; Note("读取失败，请按 F5 重试 · " + ex.Message); })); }
        }); worker.SetApartmentState(ApartmentState.STA); worker.IsBackground = true; worker.Start();
    }
    void Build()
    {
        Background = B(bg); main = G("202,*", "*"); main.Background = B(bg); Content = main;
        if (WindowState == WindowState.Maximized) main.Margin = new Thickness(7);
        var side = G("*", "88,*,a"); Add(main, Box(side, paper, 0, line));
        var brand = Add(side, G("48,*")); brand.Margin = M(22); brand.Background = Brushes.Transparent; DragBar(this, brand, true);
        var logo = new Image { Source = IconSource(), Width = 37, Height = 37, HorizontalAlignment = HorizontalAlignment.Left }; Add(brand, logo);
        var labels = Add(brand, new StackPanel { VerticalAlignment = VerticalAlignment.Center }, 1);
        Add(labels, T("屿桌", 19, ink, true)); Add(labels, T("DESK ISLE", 10, sub, true));
        nav = new StackPanel { Margin = M(13) }; Add(side, new ScrollViewer { Content = nav, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled }, 0, 1);
        var foot = Add(side, new StackPanel { Margin = M(14, 14) }, 0, 2);
        Add(foot, new Border { Background = B(line), Height = 1, Margin = M(6, 8) });
        Add(foot, NavBtn("\uE790", "外观与偏好", null, () => { setting = true; preview = false; Render(); }, setting));
        Add(foot, NavBtn(dark ? "\uE706" : "\uE708", dark ? "浅色模式" : "深色模式", null, () => { pref.Dark = !dark; Save(); Build(); Render(); }, false));
        var content = Add(main, G("*", "42,68,*,38"), 1); content.Margin = M(24);
        var title = Add(content, G("*,38,38,38")); title.Margin = new Thickness(0, 0, -14, 0);
        var cap = Add(title, new Border { Background = Brushes.Transparent }); DragBar(this, cap, true);
        Add(title, Glyph("\uE921", () => WindowState = WindowState.Minimized, "最小化"), 1);
        Add(title, Glyph("\uE922", ToggleMax, "最大化 / 还原"), 2);
        Add(title, Glyph("\uE8BB", Close, "关闭"), 3);
        var head = Add(content, G("*,a,a,a"), 0, 1); head.Margin = new Thickness(0, 0, 0, 14);
        heading = Add(head, T("桌面分区", 25, ink, true));
        var sg = G("32,*,28"); var sb = Add(head, Box(sg, paper, 10, line), 1); sb.Height = 38; sb.Width = 210; sb.Tag = "search";
        Add(sg, I("\uE721", sub, 14)); var hint = Add(sg, T("搜索桌面   Ctrl+F", 12, sub), 1);
        search = Add(sg, new TextBox { Text = query, FontSize = 13, Foreground = B(ink), Background = Brushes.Transparent, BorderThickness = new Thickness(0), VerticalContentAlignment = VerticalAlignment.Center, CaretBrush = B(accent) }, 1);
        var clear = Add(sg, Glyph("\uE894", () => search.Clear(), "清空", 24), 2);
        Action update = () => { hint.Visibility = search.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden; clear.Visibility = search.Text.Length == 0 ? Visibility.Hidden : Visibility.Visible; }; update();
        search.KeyDown += (s, e) => { if (e.Key == Key.Enter && query.Trim().Length != 0) { var hits = entries.Where(a => a.Name.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0).Take(2).ToArray(); if (hits.Length == 1) Open(hits[0]); else Note("匹配多个项目时，请双击选择要打开的项目。"); } };
        search.TextChanged += (s, e) => { query = search.Text; update(); if (query.Length > 0) active = -1; Render(); };
        var reload = Add(head, Glyph("\uE72C", () => Refresh(true), "刷新桌面  F5", 38), 2); reload.Margin = M(8);
        var layout = Add(head, ActionBtn("整理桌面", () => { preview = true; setting = false; Render(); Refresh(); }, true, "\uE8A9"), 3);
        body = Add(content, G(), 0, 2); body.Tag = new UIElement[] { sb, reload, layout };
        message = Add(content, T("分区仅在本机保存    ·    不移动原文件", 12, sub), 0, 3);
        body.SizeChanged += (s, e) => { if (e.PreviousSize.Width == 0) Render(); else if (e.WidthChanged) { relayout.Stop(); relayout.Start(); } };
    }
    static ImageSource IconSource()
    {
        using (var icon = System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location))
        {
            var img = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); img.Freeze(); return img;
        }
    }
    Button NavBtn(string symbol, string text, string count, Action act, bool selected, string color = null)
    {
        var g = G("34,*,a"); g.Margin = M(6); Add(g, I(symbol, selected ? accent : color ?? sub, 16)); Add(g, T(text, 13, selected ? accent : ink, selected), 1);
        if (count != null) Add(g, T(count, 12, selected ? accent : sub), 2).Margin = M(6);
        var b = Btn(g, act, text, selected ? tint : null, selected ? tint : hover, 41); b.Margin = M(0, 2); return b;
    }
    void Home(int group = -1) { active = group; preview = setting = false; query = ""; search.Clear(); Render(); if (scroll != null) scroll.ScrollToTop(); if (pending) Refresh(); }
    void Render()
    {
        relayout.Stop(); if (body == null) return;
        bool home = !preview && !setting; var tools = (UIElement[])body.Tag;
        for (int i = 0; i < 3; i++) tools[i].Visibility = home ? Visibility.Visible : Visibility.Collapsed;
        ((Border)tools[0]).Width = body.ActualWidth > 0 && body.ActualWidth < 520 ? 130 : 210;
        heading.FontSize = body.ActualWidth > 0 && body.ActualWidth < 500 ? 19 : 25;
        nav.Children.Clear();
        Add(nav, NavBtn("\uECA5", "全部分区", entries.Count.ToString(), () => Home(), home && active == -1));
        var label = Add(nav, G("*,32")); label.Margin = new Thickness(12, 17, 2, 4);
        Add(label, T("我的分区", 12, sub, true)); Add(label, Glyph("\uE710", NewSection, "新建分区"), 1);
        foreach (int i in Enumerable.Range(0, pref.Groups.Count))
        {
            var g = pref.Groups[i]; int n = entries.Count(e => e.Group == i);
            if (n == 0 && !g.Custom && i == 7) continue;
            var btn = Add(nav, NavBtn(g.Symbol, g.Name, n.ToString(), () => Home(i), home && active == i, ColorOf(g)));
            BindDrop(btn, i); btn.ContextMenu = SectionMenu(i);
        }
        heading.Text = preview ? "布局预览" : setting ? "外观与偏好" : query != "" ? "搜索结果" : active == -1 ? "桌面分区" : pref.Groups[active].Name;
        double offset = scroll == null ? 0 : scroll.VerticalOffset; body.Children.Clear();
        if (preview) { Preview(); return; }
        if (setting) { Settings(); return; }
        var grid = G(); scroll = Add(body, new ScrollViewer { Content = grid, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });
        var width = body.ActualWidth > 1 ? body.ActualWidth : Width - 250;
        int cols = active != -1 ? 1 : width >= 1250 ? 3 : width >= 750 ? 2 : 1;
        grid.ColumnDefinitions.Clear(); grid.RowDefinitions.Clear();
        for (int j = 0; j < cols; j++) grid.ColumnDefinitions.Add(new ColumnDefinition());
        int k = 0;
        foreach (int i in Enumerable.Range(0, pref.Groups.Count))
        {
            if (active != -1 && active != i) continue;
            var group = pref.Groups[i]; var items = Planner.Sorted(entries.Where(e => e.Group == i && (query == "" || e.Name.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0))).ToList();
            if (items.Count == 0 && (query != "" || (!group.Custom && active == -1))) continue;
            if (k % cols == 0) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var card = Add(grid, Card(i, items, (width - 20) / cols, false), k % cols, k / cols); card.VerticalAlignment = VerticalAlignment.Top;
            card.Margin = new Thickness(k % cols == 0 ? 0 : 7, 0, k % cols == cols - 1 ? 0 : 7, 14); k++;
        }
        if (k == 0) Add(grid, T(query == "" ? "暂无桌面项目" : "没有匹配的文件或应用", 15, sub)).HorizontalAlignment = HorizontalAlignment.Center;
        scroll.ScrollToVerticalOffset(offset);
        foreach (var f in floats.ToArray()) FillFloat(f.Key, f.Value);
    }

    Border Card(int id, List<Entry> items, double width, bool floating)
    {
        var g = pref.Groups[id]; string c = ColorOf(g);
        var panel = G("*", "50,a"); var card = Box(panel, paper, 15, line); card.Padding = new Thickness(11, 3, 11, 8); BindDrop(card, id);
        var row = Add(panel, G("36,a,a,*,32,32")); row.Margin = M(3);
        var symbol = Add(row, Box(I(g.Symbol, c, 16), (dark ? "24" : "19") + c, 8)); symbol.Height = symbol.Width = 30;
        var groupTitle = Add(row, T(g.Name, 14, ink, true), 1); groupTitle.Margin = M(7); groupTitle.MaxWidth = Math.Max(70, width - 225); Add(row, T(items.Count.ToString(), 12, sub), 2);
        var space = Add(row, new Border { Background = Brushes.Transparent }, 3);
        Window win = null;
        if (floating)
        {
            win = floats[g]; DragBar(win, space); DragBar(win, groupTitle); space.Cursor = Cursors.SizeAll;
            Add(row, Glyph(win.Topmost ? "\uE77A" : "\uE718", () => { win.Topmost = !win.Topmost; FillFloat(g, win); }, win.Topmost ? "取消置顶" : "置顶"), 4);
            Add(row, Glyph("\uE8BB", () => win.Close(), "关闭悬浮窗"), 5);
        }
        else
        {
            Add(row, Glyph("\uE8A7", () => Float(id), "独立悬浮窗"), 4);
            Add(row, Glyph(g.Fold && query == "" ? "\uE70D" : "\uE70E", () => { g.Fold = !g.Fold; Save(); Render(); }, "折叠 / 展开"), 5);
        }
        row.ContextMenu = SectionMenu(id);
        if ((floating && win.Tag is bool && (bool)win.Tag) || (!floating && g.Fold && query == "")) return card;
        var wrap = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center };
        int cols = Math.Max(1, (int)((width - 40) / (pref.Compact ? 65 : 78)));
        double tileWidth = Math.Min(110, Math.Floor((width - 43) / cols));
        foreach (var e in items) Add(wrap, Tile(e, Math.Max(58, tileWidth)));
        if (items.Count == 0) Add(wrap, T("拖动桌面分区中的项目到这里", 12, sub)).Margin = M(0, 15);
        if (floating) Add(panel, new ScrollViewer { Content = wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = Math.Max(80, win.Height - 68) }, 0, 1);
        else Add(panel, wrap, 0, 1);
        return card;
    }
    Border Tile(Entry entry, double width)
    {
        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, pref.Compact ? 2 : 5, 0, 0) };
        var tile = Box(stack, "00000000", 9); tile.Width = width; tile.Height = pref.Compact ? 63 : 79; tile.ToolTip = entry.Name + "\n" + entry.Key;
        tile.Cursor = Cursors.Hand; tile.Focusable = true;
        int size = pref.Compact ? 27 : 35;
        if (entry.Icon != null)
        {
            var img = new Image { Width = size, Height = size, Source = entry.Icon }; RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            if (entry.Name == "ChatGPT" && !dark) Add(stack, Box(img, "233042", 9)).Width = size; else Add(stack, img);
        }
        else Add(stack, I("\uE8A5", accent, size));
        string caption = System.Text.RegularExpressions.Regex.Replace(entry.Name, @"\s*-\s*快捷方式$", "");
        var week = System.Text.RegularExpressions.Regex.Match(caption, @"^毕设周记_(第[^_]+周)_.*(\.[^.]+)$");
        if (week.Success) caption = week.Groups[1].Value + week.Groups[2].Value;
        var name = Add(stack, T(caption, pref.Compact ? 11 : 12)); name.TextAlignment = TextAlignment.Center;
        name.TextWrapping = TextWrapping.Wrap; name.LineHeight = pref.Compact ? 14 : 16; name.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
        name.MaxHeight = name.LineHeight * 2; name.Margin = new Thickness(4, 5, 4, 0);
        tile.MouseEnter += (s, e) => tile.Background = B(hover); tile.MouseLeave += (s, e) => tile.Background = Brushes.Transparent;
        Point start = new Point(); bool pressed = false;
        tile.MouseLeftButtonDown += (s, e) => { tile.Focus(); start = e.GetPosition(tile); pressed = true; if (e.ClickCount == 2) { pressed = false; Open(entry); } e.Handled = true; };
        tile.MouseLeftButtonUp += (s, e) => pressed = false;
        tile.MouseMove += (s, e) =>
        {
            if (!pressed || e.LeftButton != MouseButtonState.Pressed) return;
            if ((e.GetPosition(tile) - start).Length < 6) return; pressed = false;
            DragDrop.DoDragDrop(tile, new DataObject("DeskIsle.Item", entry.Key), DragDropEffects.Move);
        };
        tile.KeyDown += (s, e) => { if (e.Key == Key.Enter) Open(entry); };
        tile.ContextMenuOpening += (s, e) => { tile.ContextMenu = EntryMenu(entry); }; tile.ContextMenu = new ContextMenu();
        return tile;
    }
    void BindDrop(FrameworkElement element, int group)
    {
        element.AllowDrop = true;
        element.DragOver += (s, e) => { e.Effects = e.Data.GetDataPresent("DeskIsle.Item") ? DragDropEffects.Move : DragDropEffects.None; e.Handled = true; };
        element.DragEnter += (s, e) => { if (e.Data.GetDataPresent("DeskIsle.Item")) element.Opacity = 0.65; };
        element.DragLeave += (s, e) => element.Opacity = 1;
        element.Drop += (s, e) =>
        {
            element.Opacity = 1; e.Handled = true; if (!e.Data.GetDataPresent("DeskIsle.Item")) return;
            var entry = entries.Find(a => a.Key == e.Data.GetData("DeskIsle.Item") as string); if (entry != null) Assign(entry, group);
        };
    }
    void Assign(Entry e, int id)
    {
        pref.Rules.RemoveAll(r => r.Key == e.Key); if (id >= 0) pref.Rules.Add(new Rule { Key = e.Key, Group = pref.Groups[id].Name });
        e.Group = pref.Classify(e); Save(); Render(); Note(e.Name + "  →  " + pref.Groups[e.Group].Name + "    ·    原文件位置未变");
    }
    void Open(Entry e, bool reveal = false)
    {
        try
        {
            if (e.Key.StartsWith("::")) Process.Start("explorer.exe", "shell:" + e.Key);
            else if (reveal) Process.Start("explorer.exe", "/select,\"" + e.Key + "\"");
            else Process.Start(new ProcessStartInfo(e.Key) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(e.Key) });
        }
        catch (Exception ex) { Note("无法打开 · " + ex.Message); }
    }
    MenuItem Item(string label, Action run)
    {
        var item = new MenuItem { Header = label, Padding = M(9, 5) }; item.Click += (s, e) => run(); return item;
    }
    ContextMenu EntryMenu(Entry e)
    {
        var m = new ContextMenu(); m.Items.Add(Item("打开", () => Open(e)));
        if (!e.Key.StartsWith("::")) m.Items.Add(Item("在资源管理器中显示", () => Open(e, true)));
        var to = new MenuItem { Header = "移到分区", Padding = M(9, 5) };
        foreach (int j in Enumerable.Range(0, pref.Groups.Count)) { var i = Item(pref.Groups[j].Name, () => Assign(e, j)); i.IsChecked = e.Group == j; to.Items.Add(i); }
        m.Items.Add(to); m.Items.Add(Item("恢复自动分类", () => Assign(e, -1)));
        string ext = Path.GetExtension(e.Key).ToLowerInvariant();
        if (!e.Folder && !e.Key.StartsWith("::") && ext.Length > 1 && ext != ".lnk" && ext != ".url")
        {
            var menu = new MenuItem { Header = ext + " 文件的默认分区", Padding = M(9, 5) };
            var rule = pref.Types.Find(r => r.Key == ext);
            Action<int> set = id =>
            {
                pref.Types.RemoveAll(r => r.Key == ext); if (id >= 0) pref.Types.Add(new Rule { Key = ext, Group = pref.Groups[id].Name });
                foreach (var entry in entries) entry.Group = pref.Classify(entry);
                Save(); Render(); Note(ext + " 分类已更新，单独指定过分区的项目保持原分类");
            };
            var reset = Item("内置分类", () => set(-1)); reset.IsChecked = rule == null; menu.Items.Add(reset);
            foreach (int j in Enumerable.Range(0, pref.Groups.Count)) { var i = Item(pref.Groups[j].Name, () => set(j)); i.IsChecked = rule != null && rule.Group == pref.Groups[j].Name; menu.Items.Add(i); }
            m.Items.Add(menu);
        }
        return m;
    }
    ContextMenu SectionMenu(int id)
    {
        var m = new ContextMenu(); var g = pref.Groups[id]; m.Items.Add(Item("打开悬浮窗", () => Float(id)));
        m.Items.Add(Item("重命名分区", () => EditSection(g)));
        if (g.Custom) m.Items.Add(Item("解散分区（保留文件）", () =>
        {
            if (MessageBox.Show(this, "项目将回到自动分类，原文件不变。", "解散「" + g.Name + "」？", MessageBoxButton.OKCancel) != MessageBoxResult.OK) return;
            if (floats.ContainsKey(g)) floats[g].Close(); pref.Rules.RemoveAll(r => r.Group == g.Name); pref.Types.RemoveAll(r => r.Group == g.Name); pref.Groups.Remove(g); foreach (var e in entries) e.Group = pref.Classify(e); Save(); Home();
        }));
        return m;
    }
    void NewSection() { EditSection(null); }
    void EditSection(Section g)
    {
        var dlg = new Window { Owner = this, Title = g == null ? "新建分区" : "重命名分区", WindowStartupLocation = WindowStartupLocation.CenterOwner, Width = 350, Height = 192, ShowInTaskbar = false, ResizeMode = ResizeMode.NoResize, Background = B(bg), FontFamily = regular };
        var p = new StackPanel { Margin = new Thickness(18) }; dlg.Content = p;
        var field = Add(p, new TextBox { Text = g == null ? "" : g.Name, MaxLength = 10, FontSize = 15, Padding = M(10, 7), Background = B(paper), Foreground = B(ink), CaretBrush = B(accent), BorderBrush = B(line) });
        var hint = Add(p, T("输入分区名称，最多 10 个字", 12, sub)); hint.Margin = M(0, 7);
        var ok = Add(p, ActionBtn("确定", () =>
        {
            string n = field.Text.Trim();
            if (n == "" || pref.Groups.Any(a => a != g && a.Name == n)) { hint.Text = "名称为空或已存在"; return; }
            if (g == null) { g = new Section(n, "338E96", "\uE8B7") { Custom = true }; pref.Groups.Add(g); }
            else
            {
                foreach (var rule in pref.Rules.Concat(pref.Types).Where(r => r.Group == g.Name)) rule.Group = n; g.Name = n;
            }
            Save(); dlg.DialogResult = true;
        }, true)); ok.IsDefault = true;
        dlg.Loaded += (s, e) => { field.Focus(); field.SelectAll(); }; if (dlg.ShowDialog() == true) Home();
    }
    void Remember(Section g, Window f)
    {
        g.Floating = true; g.Pinned = f.Topmost; g.Left = f.Left; g.Top = f.Top; g.Width = f.Width; g.Height = f.Height; g.Rolled = f.Tag is bool && (bool)f.Tag;
    }
    void Float(int id)
    {
        var g = pref.Groups[id]; Window f;
        if (floats.TryGetValue(g, out f)) { f.Activate(); return; }
        var a = SystemParameters.WorkArea; f = new Window { Title = g.Name + " · 屿桌", Width = Math.Min(426, a.Width), Height = Math.Min(270, a.Height), MinWidth = 310, MinHeight = 63, ShowInTaskbar = true, WindowStartupLocation = WindowStartupLocation.CenterScreen };
        WindowStyleFor(f); floats[g] = f;
        if (g.Floating && g.Width >= 310 && g.Height >= 63)
        {
            f.WindowStartupLocation = WindowStartupLocation.Manual; f.Width = Math.Min(g.Width, a.Width); f.Height = Math.Min(g.Height, a.Height);
            f.Left = Math.Max(a.Left, Math.Min(g.Left, a.Right - f.Width)); f.Top = Math.Max(a.Top, Math.Min(g.Top, a.Bottom - f.Height)); f.Topmost = g.Pinned; f.Tag = g.Rolled;
        }
        f.Closed += (s, e) => { floats.Remove(g); if (!exiting) { g.Floating = false; Save(); } }; f.SizeChanged += (s, e) => FillFloat(g, f);
        f.PreviewMouseDoubleClick += (s, e) =>
        {
            if (e.GetPosition(f).Y > 50 || e.GetPosition(f).X > f.ActualWidth - 86) return;
            bool fold = !(f.Tag is bool && (bool)f.Tag); f.Tag = fold; f.Height = fold ? 63 : 270; FillFloat(g, f);
        };
        FillFloat(g, f); f.Show(); Note("拖动标题空白处移动悬浮窗，双击标题折叠");
    }
    void FillFloat(Section g, Window f)
    {
        int i = pref.Groups.IndexOf(g); if (i < 0) return;
        f.Title = g.Name + " · 屿桌"; f.Background = B(paper);
        f.Content = Card(i, Planner.Sorted(entries.Where(e => e.Group == i)).ToList(), f.Width, true);
    }
    void Settings()
    {
        var p = new StackPanel(); Add(body, new ScrollViewer { Content = p, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Action<string, string, bool, Action> option = (title, desc, on, act) =>
        {
            var r = G("*,a"); r.Margin = M(20, 17); var text = Add(r, new StackPanel()); Add(text, T(title, 15, ink, true)); Add(text, T(desc, 12, sub)).Margin = new Thickness(0, 5, 0, 0);
            var sw = G(); var dot = Add(sw, new Border { Background = B("FFFFFF"), Height = 16, Width = 16, CornerRadius = new CornerRadius(8), HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left, Margin = M(4) });
            var button = Add(r, Btn(sw, () => { act(); Save(); SetTray(); Render(); }, title, on ? "098476" : "96A4B6", on ? "007063" : "8190A2", 24), 1); button.Width = 44;
            Add(p, Box(r, paper, 12, line)).Margin = new Thickness(0, 0, 0, 12);
        };
        option("紧凑视图", "缩小分区内的图标和间距，不改变 Windows 图标大小。", pref.Compact, () => pref.Compact = !pref.Compact);
        option("关闭时保留在托盘", "左键托盘图标重新打开，右键可完全退出。", pref.Tray, () => pref.Tray = !pref.Tray);
        var about = Add(p, T("屿桌  1.0    ·    本地运行，无需账户\n\n分区不会移动或复制文件。外部新增或删除的桌面项目会自动同步。\n拖放仅限屿桌内部。右键分区可更名，双击悬浮窗标题可折叠。\n\n设置和上一次布局备份保存在 %LOCALAPPDATA%\\DeskIsle", 13, sub)); about.TextWrapping = TextWrapping.Wrap; about.Margin = M(6, 18);
        Add(p, ActionBtn("返回分区", () => Home(), true)).HorizontalAlignment = HorizontalAlignment.Left;
    }

    void Preview()
    {
        var page = Add(body, G("*", "54,*,58,56"));
        var row = Add(page, G("a,a,a,*,a")); Add(row, ActionBtn("返回分区", () => Home(), false, "\uE72B"));
        foreach (bool right in new[] { false, true })
        {
            var opt = Add(row, ActionBtn(right ? "两侧留中" : "顶部紧凑", () => { pref.Right = right; Save(); Render(); }, pref.Right == right), right ? 2 : 1); opt.Margin = M(4);
        }
        if (desk == null) { Add(page, T("正在读取当前布局…", 14, sub), 0, 1); return; }
        var d = desk; var pts = Planner.Plan(d, pref.Right);
        if (body.ActualWidth > 580) Add(row, T(d.W + " × " + d.H + "    ·    " + d.Items.Count + " 个图标", 12, sub), 4);
        var canvas = new Canvas { Width = d.W, Height = d.H, ClipToBounds = true, Background = B(dark ? "121C29" : "E6EDF5") };
        var vb = new Viewbox { Child = canvas, Stretch = Stretch.Uniform }; Add(page, Box(vb, paper, 12, line), 0, 1).Padding = new Thickness(14);
        if (pts != null)
        {
            foreach (var set in d.Items.Select((item, i) => new { item, i }).GroupBy(a => a.item.Group))
            {
                var color = ColorOf(pref.Groups[set.Key]);
                foreach (var pair in set)
                {
                    PT pt = pts[pair.i];
                    var cell = Box(null, "20" + color, 14); cell.Width = d.DX - 3; cell.Height = d.DY - 3;
                    double x = pt.x - d.X + 1, y = pt.y - d.Y + 1;
                    Canvas.SetLeft(cell, x); Canvas.SetTop(cell, y);
                    var st = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; cell.Child = st;
                    double size = Math.Min(d.DX, d.DY) * 0.55; Add(st, new Image { Source = pair.item.Icon, Width = size, Height = size });
                    var txt = Add(st, T(pair.item.Name, Math.Max(12, d.DX * 0.16))); txt.TextAlignment = TextAlignment.Center; txt.Margin = M(3, 4);
                    cell.ToolTip = pref.Groups[set.Key].Name + "  ·  " + pair.item.Name; Add(canvas, cell);
                }
            }
        }
        bool safe = d.Reason == "" && d.Valid(pts) && d.Valid(d.Match(d.Capture()));
        string reason = d.Reason != "" ? d.Reason : !safe ? "原布局存在重叠或越界，已暂停调整。" : busy ? "正在刷新，请稍候…" : "仅调整 Windows 图标位置，应用前将自动备份当前坐标。";
        var tip = Add(page, T(reason, 13, safe ? sub : "C67F30"), 0, 2); tip.TextWrapping = TextWrapping.Wrap;
        var actions = Add(page, G("a,*,a"), 0, 3);
        Snapshot backup = null; try { backup = Store.Read<Snapshot>("undo"); } catch { }
        var prior = d.Match(backup); bool canUndo = prior != null && d.Valid(prior) && !d.Same(prior);
        var back = Add(actions, ActionBtn("撤销上次排列", () => Apply(d, prior, true), false, "\uE7A7"));
        back.IsEnabled = safe && canUndo && !busy; back.Opacity = back.IsEnabled ? 1 : 0.5;
        back.ToolTip = backup == null ? "暂无备份" : prior == null ? "桌面项目或屏幕已变化" : backup.When.ToString("yyyy-MM-dd HH:mm");
        var ok = Add(actions, ActionBtn(d.Same(pts) ? "已是当前布局" : "应用布局", () => Apply(d, pts, false), true, "\uE73E"), 2);
        ok.IsEnabled = safe && !busy && !d.Same(pts); ok.Opacity = ok.IsEnabled ? 1 : 0.5;
    }
    void Apply(Desktop shown, PT[] target, bool undo)
    {
        if (busy || testing) return;
        var previous = shown.Capture();
        var next = shown.Capture(); for (int i = 0; i < target.Length; i++) next.Icons[i].At = target[i];
        string result;
        try
        {
            using (var current = Desktop.Get(pref, null, false))
            {
                if (current.Reason != "" || !current.Same(current.Match(previous)) || !current.Valid(current.Match(next))) throw new Exception("桌面已变化，请核对更新后的预览。");
                Store.Save("undo", previous);
                current.Move(current.Match(next));
            }
            using (var after = Desktop.Get(pref, null, false))
            {
                if (!after.Same(after.Match(next)))
                {
                    var original = after.Match(previous);
                    if (original != null && after.Reason == "" && after.Valid(original))
                    {
                        after.Move(original);
                        using (var restored = Desktop.Get(pref, null, false)) { if (restored.Same(restored.Match(previous))) throw new Exception("Windows 调整了坐标，已恢复原布局。"); }
                    }
                    throw new Exception("坐标校验未通过，原布局备份已保留。");
                }
            }
            result = undo ? "已恢复上一次布局" : "桌面已整理，原文件位置未变";
        }
        catch (Exception ex) { result = ex.Message; }
        MessageBox.Show(this, result, "屿桌"); Refresh();
    }
#if TESTUI
 void Capture(string dest){
 UpdateLayout();var bmp=new RenderTargetBitmap((int)main.ActualWidth,(int)main.ActualHeight,96,96,PixelFormats.Pbgra32);
 bmp.Render(main);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));using(var stream=File.Create(dest))encoder.Save(stream);}
 void Audit(string dest){
 pref=Preferences.Fresh();if(!dest.EndsWith("idle"))Build();Watch();Refresh();
 Width=1160;Height=800;ShowInTaskbar=false;Opacity=0;Show();
 var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(250)};int retries=0;
 timer.Tick+=(s,e)=>{
 if(busy&&++retries<30)return;
 timer.Stop();
 try{
 if(desk==null)throw new Exception(message.Text);
 if(!dest.EndsWith("idle")){
 var snap=desk.Capture();if(entries.Any(it=>it.Icon==null))throw new Exception("missing icons");Store.Save("undo",snap);
 if(!desk.Same(desk.Match(Store.Read<Snapshot>("undo"))))throw new Exception("undo mismatch");
 var e0=entries.First();
 int first=e0.Group;
 Assign(e0,first==0?1:0);
 if(Store.Read<Preferences>("preferences").Classify(e0)==first)throw new Exception("rule failed");
 Assign(e0,-1);
 if(e0.Group!=first)throw new Exception("reset failed");
 search.Text=e0.Name;search.Clear();
 Render();Note(entries.Count+" 个项目已同步    ·    拖动归类，双击打开，右键更多");Capture(dest+"-home.png");
 preview=true;Render();Capture(dest+"-preview.png");
 preview=false;pref.Dark=true;Width=780;Height=570;Build();Render();Capture(dest+"-dark.png");
 setting=true;Render();Capture(dest+"-settings.png");
 setting=false;Home();}
 var proc=Process.GetCurrentProcess();var before=proc.TotalProcessorTime;
 var idle=new DispatcherTimer{Interval=TimeSpan.FromSeconds(5)};idle.Tick+=(sender,ev)=>{
 idle.Stop();proc.Refresh();File.WriteAllText(dest+".txt","WS "+proc.WorkingSet64/1048576+" Managed "+GC.GetTotalMemory(false)/1048576+" OK "+entries.Count+"; idle CPU time ms over 5s "+(proc.TotalProcessorTime-before).TotalMilliseconds+"; private MB "+(proc.PrivateMemorySize64/1048576));
 Close();};idle.Start();return;
 }catch(Exception ex){File.WriteAllText(dest+".txt",ex.ToString());}
 Close();};timer.Start();}
#endif
    [STAThread]
    public static void Main(string[] args)
    {
        bool test = false; string path = null;
#if TESTUI
 test=args.Length==2&&args[0]=="--render-test";path=test?Path.GetFullPath(args[1]):null;
#endif
        try
        {
            if (test) Store.Dir = path + ".test";
            bool first; using (var mutex = new Mutex(true, test ? Guid.NewGuid().ToString() : @"Local\DeskIsle_10", out first))
            {
                if (!first) { using (var evt = EventWaitHandle.OpenExisting(@"Local\DeskIsle_Show_10")) evt.Set(); return; }
                RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly; var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
                var w = new Isle(test); app.MainWindow = w;
#if TESTUI
 if(test){w.Audit(path);app.Run();return;}
#endif
                using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\DeskIsle_Show_10"))
                {
                    var reg = ThreadPool.RegisterWaitForSingleObject(show, (s, t) => w.Dispatcher.BeginInvoke(new Action(w.ShowMain)), null, -1, false);
                    app.Run(w); reg.Unregister(null);
                }
            }
        }
        catch (Exception ex) { if (test) File.WriteAllText(path + ".txt", ex.ToString()); else MessageBox.Show("无法完成操作，请重试。\n" + ex.Message, "屿桌"); }
    }
}
