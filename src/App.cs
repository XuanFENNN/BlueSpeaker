using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using Shape = System.Windows.Shapes.Path;

[assembly: AssemblyTitle("蓝牙音箱")]
[assembly: AssemblyProduct("BlueSpeaker")]
[assembly: AssemblyVersion("1.3.2.0")]
namespace BlueSpeaker
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            bool trayOnly = LoginShortcut.IsTrayLaunch(args);
            if (Environment.OSVersion.Version.Build < 19041 || !Environment.Is64BitOperatingSystem) {
                if (!trayOnly) MessageBox.Show("需要 64 位 Windows 10 版本 2004 或更高版本。", "蓝牙音箱");
                return;
            }
            bool first;
            using (var signal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\BlueSpeaker.64018507", out first))
            {
                if (!first) {
                    if (!trayOnly) signal.Set();
                    return;
                }
                try {
                    var app = new Application();
                    var ui = new PanelWindow();
                    app.MainWindow = ui.Window;
                    app.ShutdownMode = ShutdownMode.OnMainWindowClose;
                    app.Startup += (sender, e) => ui.Start(trayOnly);
                    app.SessionEnding += (sender, e) => ui.AllowExit();
                    var registration = ThreadPool.RegisterWaitForSingleObject(signal, (o,timeout) =>
                        ui.Window.Dispatcher.BeginInvoke(new Action(ui.Restore)), null, Timeout.Infinite, false);
                    try { app.Run(); }
                    finally { registration.Unregister(null); }
                } catch (Exception ex) {
                    if (!trayOnly) MessageBox.Show(ex.GetBaseException().Message, "蓝牙音箱无法运行");
                }
            }
        }
    }

    static class LocalBluetooth
    {
        [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
        struct Info {
            public uint Size;
            public ulong Address;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst=248)] public string Name;
            public uint ClassOfDevice;
            public ushort Subversion, Manufacturer;
        }
        [DllImport("bthprops.cpl")] static extern IntPtr BluetoothFindFirstRadio(ref uint size, out IntPtr handle);
        [DllImport("bthprops.cpl")] static extern uint BluetoothGetRadioInfo(IntPtr handle, ref Info info);
        [DllImport("bthprops.cpl")] static extern bool BluetoothFindRadioClose(IntPtr search);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
        public static string GetName() {
            try {
                uint size = 4;
                IntPtr radio;
                var find = BluetoothFindFirstRadio(ref size, out radio);
                if (find != IntPtr.Zero) {
                    try {
                        Info info = new Info { Size = (uint)Marshal.SizeOf(typeof(Info)) };
                        if (BluetoothGetRadioInfo(radio, ref info) == 0 && !String.IsNullOrWhiteSpace(info.Name)) return info.Name;
                    } finally { CloseHandle(radio); BluetoothFindRadioClose(find); }
                }
            } catch (Exception) {}
            return Environment.MachineName;
        }
    }

    sealed class PanelWindow
    {
        public readonly Window Window;
        internal readonly AudioDevices Devices = new AudioDevices();
        internal readonly Speaker Sink;
        internal readonly BluetoothVisibility Discovery = new BluetoothVisibility();
        readonly DispatcherTimer timer = new DispatcherTimer();
        readonly CheckBox automatic, startup, atLogin, closeToTray;
        readonly LoginShortcut login;
        readonly bool usePreferences, allowAudio;
        Forms.NotifyIcon tray;
        bool closing, exitRequested;
        string last, pending;
        readonly string preferences;
        T Find<T>(string name) where T:FrameworkElement { return (T)Window.FindName(name); }
        static Brush ColorBrush(string hex) { return (Brush)new BrushConverter().ConvertFromString(hex); }

        public PanelWindow(bool usePreferences = true, bool allowAudio = true, LoginShortcut login = null,
            string preferencesFile = null, Func<string,ILink> linkFactory = null)
        {
            preferences = preferencesFile ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "BlueSpeaker", "settings.txt");
            this.login = login ?? new LoginShortcut(Environment.GetFolderPath(Environment.SpecialFolder.Startup,
                Environment.SpecialFolderOption.DoNotVerify), Assembly.GetExecutingAssembly().Location);
            this.usePreferences = usePreferences;
            this.allowAudio = allowAudio;
            using (var input = Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml"))
                Window = (Window)XamlReader.Load(input);
            if (SystemParameters.WorkArea.Height < Window.Height)
            {
                double ratio = Window.Width / Window.Height;
                Window.Height = SystemParameters.WorkArea.Height - 8;
                Window.Width = Math.Ceiling(Window.Height * ratio);
            }
            DrawWaves();
            automatic = Find<CheckBox>("Auto");
            startup = Find<CheckBox>("Startup");
            atLogin = Find<CheckBox>("AtLogin");
            closeToTray = Find<CheckBox>("CloseToTray");
            closeToTray.IsChecked = true;
            atLogin.Click += delegate { SetLogin(atLogin.IsChecked == true); };
            RefreshLogin();
            automatic.IsChecked = true;
            try {
                if (usePreferences && File.Exists(preferences)) {
                    var data = File.ReadAllLines(preferences);
                    startup.IsChecked = data.Length > 0 && data[0] == "1";
                    if (data.Length > 2) automatic.IsChecked = data[2] != "0";
                    if (data.Length > 3) closeToTray.IsChecked = data[3] != "0";
                    if (data.Length > 1) last = data[1];
                    if (startup.IsChecked == true) pending = last;
                }
            } catch (IOException) {} catch (UnauthorizedAccessException) {}
            startup.Click += delegate { pending = null; Save(); };
            automatic.Click += delegate { ToggleAutomatic(automatic.IsChecked == true); };
            closeToTray.Click += delegate { SetCloseMode(closeToTray.IsChecked == true, true); };
            SetCloseMode(closeToTray.IsChecked == true, false);
            Find<Grid>("Header").MouseLeftButtonDown += delegate {
                if (Mouse.LeftButton == MouseButtonState.Pressed) Window.DragMove();
            };
            Find<Button>("Minimize").Click += delegate { Window.WindowState = WindowState.Minimized; };
            Find<Button>("Quit").Click += delegate { Window.Close(); };
            Find<Button>("Guide").Click += delegate { ShowGuide(); };
            Find<Button>("Pair").Click += delegate { Settings("bluetooth"); };
            Find<Button>("RadioButton").Click += delegate { Settings("bluetooth"); };
            Find<Button>("Sound").Click += delegate { Settings("sound"); };
            Find<Button>("Refresh").Click += async delegate {
                if (Devices.Available) Devices.Refresh();
                await Devices.Check();
            };
            Sink = new Speaker(() => new Receiver(linkFactory ?? (id => new BluetoothLink(id)),
                action => Window.Dispatcher.BeginInvoke(action)), () => DateTime.UtcNow);
            Devices.Changed += OnDevices;
            Sink.Changed += delegate {
                if (closing) return;
                if (Sink.State == Phase.Connected && last != Sink.Id) {
                    last = Sink.Id;
                    Save();
                }
                Render();
            };
            timer.Interval = TimeSpan.FromSeconds(4);
            timer.Tick += async (s,e) => {
                await Devices.Check();
                if (closing) return;
                if (Discovery.SetEnabled(automatic.IsChecked == true && Devices.Available)) Render();
                Sink.Tick();
            };
            Window.Activated += async delegate {
                RefreshLogin();
                if (timer.IsEnabled) await Devices.Check();
            };
            Window.StateChanged += delegate {
                if (Window.WindowState == WindowState.Minimized && tray != null) Window.Hide();
            };
            Window.Closing += (sender, e) => {
                if (exitRequested || closeToTray.IsChecked != true || !TrayVisible) return;
                e.Cancel = true;
                Window.Hide();
            };
            Window.Closed += delegate {
                closing = true;
                timer.Stop();
                Devices.Dispose();
                Sink.Dispose();
                Discovery.Dispose();
                if (tray != null) { tray.Visible = false; tray.ContextMenuStrip.Dispose(); tray.Dispose(); }
            };
            Render();
        }
        internal bool TrayVisible { get { return tray != null && tray.Visible; } }
        internal Forms.ContextMenuStrip TrayMenu { get { return tray.ContextMenuStrip; } }
        internal void AllowExit() { exitRequested = true; }
        internal void Exit() {
            if (closing) return;
            AllowExit();
            Window.Close();
        }
        void SetCloseMode(bool toTray, bool persist) {
            closeToTray.IsChecked = toTray;
            var button = Find<Button>("Quit");
            button.ToolTip = toTray ? "隐藏到托盘，右键托盘图标可退出" : "退出并停止接收";
            System.Windows.Automation.AutomationProperties.SetName(button,
                toTray ? "最小化到系统托盘" : "退出蓝牙音箱");
            if (persist) Save();
        }
        internal static string GuidePath {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "连接指南.html"); }
        }
        void ShowGuide() {
            string target = File.Exists(GuidePath) ? GuidePath :
                "https://github.com/XuanFENNN/BlueSpeaker/blob/main/docs/guide.md";
            try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); }
            catch (Exception) {
                MessageBox.Show("请用浏览器打开以下地址或文件。\n" + target, "蓝牙音箱 · 连接指南");
            }
        }
        // Start receiving even when WPF never creates a main window handle.
        internal async void Start(bool trayOnly) {
            if (closing || tray != null) return;
            SetupTray();
            if (!trayOnly) Window.Show();
            timer.Start();
            await Devices.Check();
        }
        void RefreshLogin() {
            try {
                atLogin.IsChecked = login.Enabled;
                atLogin.ToolTip = "登录 Windows 时直接进入系统托盘，不弹出主窗口。";
            } catch (Exception e) {
                atLogin.IsChecked = false;
                atLogin.ToolTip = "无法读取启动快捷方式。" + e.Message;
            }
        }
        void SetLogin(bool enabled) {
            try { login.Set(enabled); }
            catch (Exception e) {
                MessageBox.Show("无法更改开机自启动设置。\n" + e.Message, "蓝牙音箱",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            RefreshLogin();
        }
        void Settings(string name) {
            try { Process.Start(new ProcessStartInfo("ms-settings:" + name) { UseShellExecute = true }); }
            catch (Exception) { MessageBox.Show(Window, "请按 Win + I，手动打开 Windows 设置。", "无法打开设置"); }
        }
        void Save() {
            if (!usePreferences) return;
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(preferences));
                File.WriteAllLines(preferences, new[] { startup.IsChecked == true ? "1" : "0", last ?? "",
                    automatic.IsChecked == true ? "1" : "0", closeToTray.IsChecked == true ? "1" : "0" });
            } catch (Exception) {
                if (Window.IsVisible) MessageBox.Show(Window, "无法保存偏好，本次连接仍可使用。", "蓝牙音箱");
            }
        }
        void SetupTray() {
            Forms.ContextMenuStrip menu = Forms.SystemInformation.HighContrast
                ? new Forms.ContextMenuStrip() : new TrayMenu();
            menu.Items.Add("显示蓝牙音箱", null, (s,e) => Restore());
            menu.Items.Add("连接指南", null, (s,e) => ShowGuide());
            menu.Items.Add(new Forms.ToolStripSeparator());
            var autoItem = new Forms.ToolStripMenuItem("允许手机搜索并自动接收");
            autoItem.Click += (s,e) => ToggleAutomatic(automatic.IsChecked != true);
            menu.Items.Add(autoItem);
            var loginItem = new Forms.ToolStripMenuItem("开机自启动");
            loginItem.Click += (s,e) => SetLogin(!loginItem.Checked);
            menu.Items.Add(loginItem);
            var closeItem = new Forms.ToolStripMenuItem("关闭时最小化到托盘") { Name = "CloseToTray" };
            closeItem.Click += (s,e) => SetCloseMode(closeToTray.IsChecked != true, true);
            menu.Items.Add(closeItem);
            menu.Items.Add(new Forms.ToolStripSeparator());
            var stopItem = menu.Items.Add("断开当前设备", null, (s,e) => { pending = null; Sink.Stop(); });
            menu.Items.Add("退出", null, (s,e) => Exit()).Name = "Exit";
            menu.Opening += (s,e) => {
                RefreshLogin();
                loginItem.Checked = atLogin.IsChecked == true;
                stopItem.Enabled = Sink.Id != null;
                autoItem.Checked = automatic.IsChecked == true;
                closeItem.Checked = closeToTray.IsChecked == true;
            };
            var styled = menu as TrayMenu;
            // NotifyIcon calculates the anchor before it fires Opening.
            if (styled != null) styled.PrepareForTray();
            tray = new Forms.NotifyIcon {
                Icon = System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location),
                ContextMenuStrip = menu, Text = "蓝牙音箱", Visible = true
            };
            if (styled != null) tray.MouseDown += (s,e) => {
                if (e.Button == Forms.MouseButtons.Right) styled.PrepareForTray();
            };
            tray.MouseClick += (s,e) => { if (e.Button == Forms.MouseButtons.Left) Restore(); };
        }
        public void Restore() {
            if (closing) return;
            Window.Show();
            Window.WindowState = WindowState.Normal;
            Window.Activate();
        }
        void ToggleAutomatic(bool value) {
            automatic.IsChecked = value;
            pending = null;
            Save();
            OnDevices();
        }
        void OnDevices() {
            if (closing) return;
            bool enabled = automatic.IsChecked == true && Devices.Available;
            Discovery.SetEnabled(enabled);
            string startupId = !Devices.Scanning && Devices.Available ? pending : null;
            if (startupId != null && Devices.Sources.ContainsKey(startupId)) pending = null;
            if (allowAudio) Sink.Observe(Devices.Sources.Keys, Devices.Online(), enabled,
                !Devices.Scanning, startupId);
            else Render();
        }
        void DrawWaves() {
            var canvas = Find<Canvas>("Waves");
            for (int layer = 0; layer < 25; layer++) {
                var line = new StreamGeometry();
                using (var pen = line.Open()) {
                    for (int x = 0; x <= 458; x += 2) {
                        double t = x / 458.0, k = layer / 24.0;
                        double a = (9 + 24 * Math.Pow(Math.Sin(2 * Math.PI * t), 2)) * Math.Pow(Math.Abs(Math.Cos(t*Math.PI)), .6);
                        double y = 61 + a * Math.Sin(t * 16 + k * 3.2 - 1.1) + (k - .5) * 15;
                        if (x == 0) pen.BeginFigure(new Point(x,y),false,false);
                        else pen.LineTo(new Point(x,y),true,false);
                    }
                }
                line.Freeze();
                var brush = new LinearGradientBrush(Color.FromRgb(102,202,255),Color.FromRgb(198,125,255),0);
                canvas.Children.Add(new Shape { Data = line, StrokeThickness = 1, Stroke = brush,
                    Opacity = .13 + .56 * Math.Pow(1 - layer/24.0, 3) });
            }
        }
        internal void Render() {
            var radio = Find<TextBlock>("RadioText");
            bool auto = automatic.IsChecked == true;
            radio.Text = Discovery.Visible ? "可被搜索" : Devices.RadioStatus;
            Find<System.Windows.Shapes.Ellipse>("RadioDot").Fill = ColorBrush(Discovery.Visible ? "#6EE5BD" :
                !auto && Devices.Available ? "#AAB8FF" : "#FFC77C");
            var pc = Find<TextBlock>("Computer");
            pc.Text = Devices.Computer;
            pc.ToolTip = "本机蓝牙名称  " + Devices.Computer;
            var output = Find<TextBlock>("Output");
            output.Text = Devices.Output;
            output.ToolTip = Devices.Output + "\n点击切换系统输出设备";
            var status = Find<TextBlock>("Status");
            var connected = Sink.State == Phase.Connected;
            string line = Devices.ScanError ?? Sink.Message ?? (Devices.Scanning ? "正在查找已配对设备…" :
                !auto ? "手动模式 · 选择设备以连接" :
                !Discovery.Visible ? "未能开启可发现模式，请打开蓝牙设置" :
                "在手机蓝牙列表中选择上方名称即可连接");
            if (!Devices.Available) line = Devices.RadioStatus == "蓝牙已关闭" ? "请先在系统设置中开启蓝牙" : Devices.RadioStatus;
            else if (Sink.Id != null && !connected) line = "正在建立音频连接…";
            else if (connected) line = "音频已连接 · 手机声音将通过电脑播放";
            status.Text = line;
            status.ToolTip = line;
            status.Foreground = ColorBrush(connected ? "#87F1CE" : Sink.Message != null || Devices.ScanError != null ? "#FFD199" : "#C4C9F2");
            if (tray != null) tray.Text = "蓝牙音箱 · " + line.Substring(0, Math.Min(line.Length, 48));
            Find<Grid>("Artwork").Opacity = Devices.Available ? 1 : .55;
            Find<Button>("Refresh").IsEnabled = !Devices.Scanning;
            var sources = Find<StackPanel>("SourceList");
            sources.Children.Clear();
            bool empty = Devices.Sources.Count == 0;
            Find<StackPanel>("Steps").Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
            bool direct = auto && Discovery.Visible;
            Find<TextBlock>("FirstStep").Text = direct ? "打开手机蓝牙，搜索并选择上方的电脑名称。" :
                "打开手机蓝牙，再点击本窗口的「蓝牙设置」。";
            Find<TextBlock>("SecondStep").Text = direct ? "首次配对时，请核对并确认两端的配对码。" :
                "在电脑上添加手机，确认两端的配对码。";
            Find<TextBlock>("ThirdStep").Text = auto ? "配对后自动接收，直接在手机上播放音乐即可。" :
                "在这里点击「连接」，然后在手机上播放音乐。";
            Find<ScrollViewer>("SourceScroll").Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
            foreach (var entry in Devices.Sources.OrderByDescending(d => d.Key == Sink.Id).ThenBy(d => d.Value.Name))
                sources.Children.Add(SourceRow(entry.Key,entry.Value.Name));
        }
        internal Grid SourceRow(string id, string name) {
            bool selected = Sink.Id == id;
            var row = new Grid { Height = 62, Margin = new Thickness(12,0,6,0) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(35) });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(new TextBlock { Text = "\uE8EA", FontSize = 22, Foreground = ColorBrush("#B5BEFF"),
                Style = (Style)Window.FindResource("symbol") });
            var labels = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0,0,8,0) };
            Grid.SetColumn(labels, 1);
            labels.Children.Add(new TextBlock { Text = String.IsNullOrEmpty(name) ? "蓝牙音频设备" : name, ToolTip = name,
                TextTrimming = TextTrimming.CharacterEllipsis, FontSize = 15, FontWeight = FontWeights.SemiBold });
            string state = selected ? (Sink.State == Phase.Connected ? "音频已连接" : "连接中…") :
                Sink.Paused(id) ? "已手动断开" : Sink.StateOf(id) == Phase.Listening ? "等待手机连接" :
                Sink.StateOf(id) == Phase.Preparing ? "正在准备接收…" : "已配对";
            labels.Children.Add(new TextBlock { Text = state, Margin = new Thickness(0,3,0,0), FontSize = 12,
                Foreground = ColorBrush(selected ? "#8CEACE" : "#A1AAC3") });
            row.Children.Add(labels);
            var actions = new StackPanel { Orientation = Orientation.Horizontal };
            Grid.SetColumn(actions,2);
            if (!selected) {
                var connect = new Button { Content = Sink.Id == null ? "连接" : "切换",
                    Background = ColorBrush("#353C61"), Foreground = ColorBrush("#DDE3FF"), MinWidth = 66 };
                connect.Click += delegate { pending = null; Sink.Connect(id); };
                actions.Children.Add(connect);
            }
            if (selected) {
                var stop = new Button { Content = Sink.State == Phase.Connected ? "断开" : "取消",
                    Background = ColorBrush("#46313F"), Foreground = ColorBrush("#FFBFD0"), Margin = new Thickness(6,0,0,0) };
                stop.Click += delegate { pending = null; Sink.Stop(); };
                actions.Children.Add(stop);
            }
            row.Children.Add(actions);
            return row;
        }
    }
}
