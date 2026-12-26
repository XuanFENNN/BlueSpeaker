using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Media;
using System.Threading.Tasks;
using BlueSpeaker;
using System.IO;
using System.Collections.Generic;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

class StubLink : ILink {
    public bool IsOpen, Closed, FailStart;
    public int Calls;
    public Task StartTask = Task.FromResult(0);
    public TaskCompletionSource<string> Completion = new TaskCompletionSource<string>();
    public event Action Changed = delegate {};
    public bool Opened { get { return IsOpen; } }
    public Task Start() {
        if (FailStart) throw new InvalidOperationException();
        return StartTask;
    }
    public Task<string> Open() { Calls++; return Completion.Task; }
    public void Dispose() { Closed = true; }
    public void Notify(bool open) { IsOpen = open; Changed(); }
}

class Tests {
    static bool HasColor(Drawing.Bitmap bitmap, Drawing.Rectangle area, int rgb) {
        for (int y=area.Top; y<area.Bottom; y++)
            for (int x=area.Left; x<area.Right; x++)
                if ((bitmap.GetPixel(x,y).ToArgb() & 0xffffff)==rgb) return true;
        return false;
    }
    static void TestTray(PanelWindow panel) {
        var menu=panel.TrayMenu as TrayMenu;
        if (Forms.SystemInformation.HighContrast) {
            Verify(menu==null,"honor Windows high contrast");
            return;
        }
        Verify(menu!=null && !menu.ShowImageMargin,"custom tray renderer replaces default icon gutter");
        var area=Forms.Screen.FromPoint(Forms.Cursor.Position).WorkingArea;
        var anchor=new Drawing.Point(area.Right-40,area.Bottom-6);
        var initial=menu.Size;
        try {
            menu.Opacity=0;
            menu.Show(anchor,Forms.ToolStripDropDownDirection.AboveLeft);
            var first=menu.Bounds;
            Verify(initial==menu.Size && area.Contains(first),"tray menu pre-sized and inside work area");
            if (area.Width>=334 && area.Height>=322)
                Verify(first.Size==new Drawing.Size(326,314) && menu.Items[0].Font.Size==18 &&
                    menu.Items["Exit"].Font.Size==19 && menu.Items[0].Font.Unit==Drawing.GraphicsUnit.Pixel,
                    "first tray popup uses 100% pixel dimensions and fonts regardless of desktop DPI");
            menu.Close();
            menu.Show(anchor,Forms.ToolStripDropDownDirection.AboveLeft);
            Verify(menu.Bounds==first,"identical first and subsequent opening positions");
            Verify(((Forms.ToolStripMenuItem)menu.Items[3]).Checked &&
                !((Forms.ToolStripMenuItem)menu.Items[4]).Checked &&
                ((Forms.ToolStripMenuItem)menu.Items["CloseToTray"]).Checked &&
                !menu.Items[7].Enabled,"tray checks and disconnect state reflect actual options");
            var sizes=new Dictionary<Drawing.Size,Drawing.Size> {
                {new Drawing.Size(1920,1040),new Drawing.Size(326,314)},
                {new Drawing.Size(3840,2100),new Drawing.Size(326,314)},
                {new Drawing.Size(269,600),new Drawing.Size(261,251)},
                {new Drawing.Size(600,244),new Drawing.Size(245,236)},
                {new Drawing.Size(334,322),new Drawing.Size(326,314)}
            };
            foreach (var size in sizes) {
                menu.FitToWorkArea(size.Key);
                menu.PerformLayout();
                float scale=((TrayRenderer)menu.Renderer).Scale;
                if (menu.Size!=size.Value)
                    throw new Exception("Unexpected menu size "+menu.Size+" for "+size.Key);
                var exit=menu.Items["Exit"];
                exit.Select();
                int bottom=0;
                foreach (Forms.ToolStripItem item in menu.Items) {
                    var bounds=item.Bounds;
                    if (!menu.ClientRectangle.Contains(bounds) || bounds.Top < bottom)
                        throw new Exception("Overlapping or clipped tray items at scale "+scale);
                    bottom=bounds.Bottom;
                    if (item is Forms.ToolStripSeparator) continue;
                    int textWidth=Forms.TextRenderer.MeasureText(item.Text,item.Font,
                        new Drawing.Size(int.MaxValue,int.MaxValue),Forms.TextFormatFlags.NoPadding).Width;
                    if (textWidth > bounds.Width-54*scale ||
                        menu.GetItemAt(bounds.Left+bounds.Width/2,bounds.Top+bounds.Height/2)!=item)
                        throw new Exception("Tray text or hit target at scale "+scale);
                }
                using(var bitmap=new Drawing.Bitmap(menu.Width,menu.Height)) {
                    menu.DrawToBitmap(bitmap,menu.ClientRectangle);
                    Verify(!menu.Region.IsVisible(0,0) && menu.Region.IsVisible(menu.Width/2,menu.Height/2) &&
                        exit.Bounds.Left==menu.Width-exit.Bounds.Right && exit.Font.Bold &&
                        HasColor(bitmap,exit.Bounds,0x323a64) && HasColor(bitmap,exit.Bounds,0xb4c1ff) &&
                        HasColor(bitmap,menu.Items[3].Bounds,0x80e8c4) && !HasColor(bitmap,menu.Items[4].Bounds,0x80e8c4),
                        "tray size, rounding, checkmarks and focus colors in "+size.Key);
                }
            }
        } finally {
            menu.Close();
            menu.Opacity=1;
            menu.PrepareForTray();
        }
    }
    static void TestShortcut(string folder, LoginShortcut login) {
        Verify(!LoginShortcut.IsTrayLaunch(new string[0]),"manual launch shows panel");
        Verify(LoginShortcut.IsTrayLaunch(new[]{"--tray"}),"startup argument selects tray");
        Verify(!login.Enabled,"startup is opt-in");
        login.Set(true);
        Verify(login.Enabled,"startup link round trip with spaces and Chinese characters");
        login.Set(true);
        Verify(Directory.GetFiles(folder,"*.lnk").Length==1,"enabling twice creates one shortcut");
        var moved = new LoginShortcut(folder,Path.Combine(folder,"moved","BlueSpeaker.exe"));
        Verify(!moved.Enabled,"different installation detected");
        moved.Set(false);
        Verify(login.Enabled,"other copy cannot remove active shortcut");
        moved.Set(true);
        Verify(moved.Enabled && !login.Enabled,"explicit enable updates moved installation");
        moved.Set(false);
        Verify(!File.Exists(Path.Combine(folder,"BlueSpeaker.lnk")),"disable removes link");
    }
    static void TestSpeaker() {
        DateTime now = DateTime.UtcNow;
        var links = new Dictionary<string,StubLink>();
        var speaker = new Speaker(() => new Receiver(id=>links[id]=new StubLink(),cb=>cb()),()=>now);
        var ids = new List<string>{"phone"};
        var online = new HashSet<string>();
        speaker.Observe(ids,online,true,false,null);
        Verify(links["phone"].Calls==0 && speaker.StateOf("phone")==Phase.Listening,"wait for phone without taking its audio");
        var phone=links["phone"];
        online.Add("phone");
        speaker.Observe(ids,online,true,true,null);
        speaker.Observe(ids,online,true,true,null);
        Verify(phone.Calls==1 && speaker.Id=="phone","one automatic Open for a link transition");
        phone.Notify(true);
        phone.Completion.SetResult(null);
        Verify(speaker.State==Phase.Connected,"automatic link opened");
        phone.Notify(false);
        speaker.Observe(ids,online,true,true,null);
        now=now.AddMinutes(1);
        speaker.Tick();
        Verify(phone.Calls==1 && speaker.Id==null,"do not undo remote disconnect");
        phone.Notify(true);
        Verify(speaker.Id=="phone","remote reconnect without clicking");
        ids.Add("second");
        speaker.Observe(ids,online,true,true,null);
        var second=links["second"];
        Verify(second.Calls==1 && speaker.Id=="phone","new pair opens without prematurely dropping active stream");
        second.IsOpen=true;
        second.Completion.SetResult(null);
        Verify(speaker.Id=="second" && phone.Closed,"new media connection takes over");
        online.Add("second");
        speaker.Observe(ids,online,true,true,null);
        speaker.Stop();
        speaker.Observe(ids,online,true,true,null);
        Verify(speaker.Id==null && second.Closed && speaker.Paused("second"),"manual stop respected");
        online.Remove("second");
        speaker.Observe(ids,online,true,true,null);
        online.Add("second");
        speaker.Observe(ids,online,true,true,null);
        Verify(links["second"]!=second && links["second"].Calls==1,"new physical connection re-arms after stop");
        links["second"].Completion.SetResult("timeout");
        now=now.AddSeconds(5);speaker.Tick();
        now=now.AddSeconds(11);speaker.Tick();
        now=now.AddMinutes(1);speaker.Tick();
        Verify(links["second"].Calls==3,"limited retry after initial service delay");
        speaker.Observe(ids,online,false,true,null);
        Verify(links["second"].Closed,"disable passive reception");
        speaker.Observe(ids,online,true,true,null);
        var inFlight=links[speaker.Id];
        var returningId=speaker.Id;
        speaker.Observe(new string[0],new HashSet<string>(),false,false,null);
        Verify(inFlight.Closed && speaker.Id==null,"radio off discards in-flight requests");
        speaker.Observe(new[]{returningId},new HashSet<string>{returningId},true,false,null);
        inFlight.Completion.SetResult(null);
        Verify(speaker.Id==returningId && speaker.State==Phase.Connecting,"rapid radio cycle ignores previous attempt on same device");
        links[returningId].IsOpen=true;
        links[returningId].Completion.SetResult(null);
        Verify(speaker.State==Phase.Connected,"radio recovers after restart");
        speaker.Dispose();
        var delayed = new TaskCompletionSource<bool>();
        var slow = new StubLink { StartTask = delayed.Task };
        speaker = new Speaker(()=> new Receiver(id=>slow, cb=>cb()),()=>now);
        speaker.Observe(new[]{"phone"},new HashSet<string>(),true,false,null);
        speaker.Observe(new[]{"phone"},new HashSet<string>{"phone"},true,true,null);
        delayed.SetResult(true);
        Verify(slow.Calls==1,"incoming request while listener is starting");
        speaker.Dispose();
        slow.Completion.SetResult(null);
        Verify(slow.Closed && speaker.Id==null,"shutdown releases listeners");
    }
    static void Verify(bool ok, string label) {
        if (!ok) throw new Exception(label);
        Console.WriteLine("PASS " + label);
    }
    static async Task TestState() {
        StubLink link = null;
        var sink = new Receiver(id=>link=new StubLink { FailStart = id=="error" }, cb=>cb());
        var attempt = sink.Connect("phone");
        Verify(sink.State==Phase.Connecting,"connecting");
        link.Notify(true);
        link.Completion.SetResult(null);
        await attempt;
        Verify(sink.State==Phase.Connected,"opened");
        link.Notify(false);
        Verify(sink.State==Phase.Listening,"keeps incoming connections enabled");
        link.Notify(true);
        Verify(sink.State==Phase.Connected,"remote reconnect");
        sink.Stop(null);
        Verify(sink.Id==null && link.Closed && sink.State==Phase.Idle,"user stop");
        attempt = sink.Connect("one");
        var previous=link;
        var next=sink.Connect("two");
        previous.Completion.SetResult(null);
        await attempt;
        Verify(previous.Closed && sink.Id=="two" && sink.State==Phase.Connecting,"ignore stale callback");
        link.Completion.SetResult("timeout");
        await next;
        Verify(sink.State==Phase.Listening && sink.Message=="timeout","open timeout");
        await sink.Connect("error");
        Verify(sink.Id==null && link.Closed && sink.State==Phase.Idle,"failed start cleanup");
        attempt = sink.Connect("cancel");
        sink.Dispose();
        link.Completion.SetException(new TaskCanceledException());
        await attempt;
        Verify(sink.Id==null && link.Closed && sink.State==Phase.Idle,"cancel");
    }

    static void Shot(Window w,string name) {
        w.UpdateLayout();
        var view = (FrameworkElement)w.Content;
        var image = new RenderTargetBitmap((int)Math.Ceiling(w.Width*1.5),(int)Math.Ceiling(w.Height*1.5),
            144,144,PixelFormats.Pbgra32);
        image.Render(view);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using(var output=File.Create("build/"+name+".png")) encoder.Save(output);
    }
    [STAThread] public static int Main() {
        try {
            TestState().GetAwaiter().GetResult();
            TestSpeaker();
            string folder = Path.GetFullPath(Path.Combine("build","登录 测试 "+Guid.NewGuid().ToString("N")));
            var login = new LoginShortcut(folder,Path.Combine(folder,"蓝牙 音箱","BlueSpeaker.exe"));
            TestShortcut(folder,login);
            var app = new Application();
            var fake = new StubLink { IsOpen = true };
            PanelWindow ui = new PanelWindow(false,false,login,null,id=>fake);
            var w = ui.Window;
            app.MainWindow=w;
            app.ShutdownMode=ShutdownMode.OnMainWindowClose;
            w.ShowInTaskbar=false;
            w.ShowActivated=false;
            w.WindowStartupLocation=WindowStartupLocation.Manual;
            w.Left=-10000;w.Top=-10000;
            int code=1;
            bool wasShown=false;
            w.IsVisibleChanged += delegate { if(w.IsVisible) wasShown=true; };
            app.Startup += async delegate {
                try {
                    ui.Start(true);
                    for(int i=0;i<100 && (ui.Devices.Scanning || ui.Devices.Output.Contains("…"));i++) await Task.Delay(100);
                    await Task.Delay(300);
                    Verify(ui.TrayVisible && !wasShown && !w.IsVisible && new WindowInteropHelper(w).Handle==IntPtr.Zero,
                        "tray startup never creates or flashes a main window");
                    Console.WriteLine(ui.Devices.RadioStatus+" / sources="+ui.Devices.Sources.Count);
                    Verify(!ui.Devices.Scanning && ui.Devices.ScanError==null,"enumeration");
                    Console.WriteLine("Online audio sources: "+ui.Devices.Online().Count);
                    Verify(ui.Discovery.Visible && BluetoothVisibility.CanBeFound && BluetoothVisibility.CanConnect,"local radio discoverable and connectable");
                    ui.Restore();
                    await Task.Delay(150);
                    Verify(w.IsVisible && w.IsLoaded && ui.TrayVisible,"first manual restore from silent startup");
                    var loginToggle=(CheckBox)w.FindName("AtLogin");
                    var reconnect=(CheckBox)w.FindName("Startup");
                    loginToggle.IsChecked=true;
                    loginToggle.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                    Verify(login.Enabled && loginToggle.IsChecked==true && reconnect.IsChecked!=true,"startup independent of reconnect");
                    loginToggle.IsChecked=false;
                    loginToggle.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                    Verify(!login.Enabled && loginToggle.IsChecked==false,"unchecking removes only test shortcut");
                    var toggle = (CheckBox)w.FindName("Auto");
                    toggle.IsChecked=false;
                    toggle.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                    Verify(!ui.Discovery.Visible,"discovery checkbox releases request");
                    toggle.IsChecked=true;
                    toggle.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                    Verify(ui.Discovery.Visible && BluetoothVisibility.CanBeFound,"discovery checkbox restores request");
                    Verify(w.ActualWidth>480 && w.ActualHeight>590,"window dimensions");
                    var closeToggle = (CheckBox)w.FindName("CloseToTray");
                    Verify(closeToggle.IsChecked==true,"close to tray enabled by default");
                    Verify(w.FindName("Guide") is Button && ui.TrayMenu.Items[1].Text=="连接指南",
                        "connection guide accessible from app and tray");
                    TestTray(ui);
                    // Only sample device labels may appear in the public documentation.
                    ((TextBlock)w.FindName("Computer")).Text="Studio-PC";
                    ((TextBlock)w.FindName("Output")).Text="扬声器 (High Definition Audio)";
                    ((StackPanel)w.FindName("Steps")).Visibility=Visibility.Visible;
                    ((ScrollViewer)w.FindName("SourceScroll")).Visibility=Visibility.Collapsed;
                    Shot(w,"quickstart");
                    ui.Sink.Connect("demo");
                    ((TextBlock)w.FindName("Computer")).Text="Studio-PC";
                    ((TextBlock)w.FindName("Output")).Text="扬声器 (High Definition Audio)";
                    ((StackPanel)w.FindName("Steps")).Visibility=Visibility.Collapsed;
                    ((ScrollViewer)w.FindName("SourceScroll")).Visibility=Visibility.Visible;
                    var list=(StackPanel)w.FindName("SourceList");
                    list.Children.Clear();
                    list.Children.Add(ui.SourceRow("demo","我的手机"));
                    Shot(w,"connected");
                    list.Children.Add(ui.SourceRow("demo2","Tablet"));
                    Shot(w,"layout-test");
                    var closeButton = (Button)w.FindName("Quit");
                    closeButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Verify(!w.IsVisible && ui.TrayVisible && ui.Sink.State==Phase.Connected && !fake.Closed,
                        "X hides the panel and preserves audio");
                    ui.TrayMenu.Items[0].PerformClick();
                    Verify(w.IsVisible && ui.Sink.State==Phase.Connected,"tray restores after X");
                    ui.TrayMenu.Items["CloseToTray"].PerformClick();
                    Verify(closeToggle.IsChecked==false,"tray and panel close setting stay in sync");
                    closeToggle.IsChecked=true;
                    closeToggle.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                    w.Close();
                    Verify(!w.IsVisible && ui.TrayVisible,"system close also hides");
                    ui.Restore();
                    w.WindowState=WindowState.Minimized;
                    await Task.Delay(200);
                    Verify(!w.IsVisible,"minimize to tray");
                    ui.Restore();
                    Verify(w.IsVisible && w.WindowState==WindowState.Normal,"restore");
                    var traySession = new PanelWindow(false,false,login);
                    traySession.Start(true);
                    traySession.TrayMenu.Items["Exit"].PerformClick();
                    Verify(!traySession.TrayVisible && !traySession.Window.IsVisible,
                        "exit from tray before first restore releases resources");
                    string prefs=Path.Combine(folder,"test-settings.txt");
                    File.WriteAllLines(prefs,new[]{"1","sample","0"});
                    var old = new PanelWindow(true,false,login,prefs);
                    var oldToggle = (CheckBox)old.Window.FindName("CloseToTray");
                    Verify(oldToggle.IsChecked==true && ((CheckBox)old.Window.FindName("Startup")).IsChecked==true &&
                        ((CheckBox)old.Window.FindName("Auto")).IsChecked==false,"preserve preferences from v1.2");
                    oldToggle.IsChecked=false;
                    oldToggle.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                    old.Exit();
                    var next = new PanelWindow(true,false,login,prefs);
                    Verify(((CheckBox)next.Window.FindName("CloseToTray")).IsChecked==false &&
                        File.ReadAllLines(prefs)[1]=="sample","remember close mode without losing device");
                    next.Start(true);
                    ((Button)next.Window.FindName("Quit")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Verify(!next.TrayVisible,"X exits when close to tray is disabled");
                    File.Delete(prefs);
                    ui.TrayMenu.Items["Exit"].PerformClick();
                    Verify(!ui.TrayVisible && fake.Closed,"tray exit disposes audio even with close to tray on");
                    code=0;
                } catch(Exception e) { Console.WriteLine(e); }
                finally { ui.Exit(); }
            };
            app.Run();
            Verify(!ui.TrayVisible,"closing disposes tray");
            if (Directory.Exists(folder)) Directory.Delete(folder);
            return code;
        } catch(Exception e) { Console.WriteLine(e); return 1; }
    }
}
