using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Media.Imaging;
using System.Windows.Media;
using System.Threading.Tasks;
using BlueSpeaker;
using System.IO;
using System.Collections.Generic;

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
        var image = new RenderTargetBitmap(762,939,144,144,PixelFormats.Pbgra32);
        image.Render(view);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using(var output=File.Create("build/"+name+".png")) encoder.Save(output);
    }
    [STAThread] public static int Main() {
        try {
            TestState().GetAwaiter().GetResult();
            TestSpeaker();
            var app = new Application();
            PanelWindow ui = new PanelWindow(false,false);
            var w = ui.Window;
            w.ShowInTaskbar=false;
            w.ShowActivated=false;
            w.WindowStartupLocation=WindowStartupLocation.Manual;
            w.Left=-10000;w.Top=-10000;
            int code=1;
            w.Loaded += async delegate {
                try {
                    for(int i=0;i<100 && (ui.Devices.Scanning || ui.Devices.Output.Contains("…"));i++) await Task.Delay(100);
                    await Task.Delay(300);
                    Console.WriteLine(ui.Devices.RadioStatus+" / sources="+ui.Devices.Sources.Count);
                    Verify(!ui.Devices.Scanning && ui.Devices.ScanError==null,"enumeration");
                    Console.WriteLine("Online audio sources: "+ui.Devices.Online().Count);
                    Verify(ui.Discovery.Visible && BluetoothVisibility.CanBeFound && BluetoothVisibility.CanConnect,"local radio discoverable and connectable");
                    var toggle = (CheckBox)w.FindName("Auto");
                    toggle.IsChecked=false;
                    toggle.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                    Verify(!ui.Discovery.Visible,"discovery checkbox releases request");
                    toggle.IsChecked=true;
                    toggle.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                    Verify(ui.Discovery.Visible && BluetoothVisibility.CanBeFound,"discovery checkbox restores request");
                    Verify(w.ActualWidth>480 && w.ActualHeight>590,"window dimensions");
                    // Only sample device labels may appear in the public documentation.
                    ((TextBlock)w.FindName("Computer")).Text="Studio-PC";
                    ((TextBlock)w.FindName("Output")).Text="扬声器 (High Definition Audio)";
                    ((StackPanel)w.FindName("Steps")).Visibility=Visibility.Visible;
                    ((ScrollViewer)w.FindName("SourceScroll")).Visibility=Visibility.Collapsed;
                    Shot(w,"quickstart");
                    ((StackPanel)w.FindName("Steps")).Visibility=Visibility.Collapsed;
                    ((ScrollViewer)w.FindName("SourceScroll")).Visibility=Visibility.Visible;
                    var list=(StackPanel)w.FindName("SourceList");
                    list.Children.Clear();
                    list.Children.Add(ui.SourceRow("demo","手机测试设备"));
                    list.Children.Add(ui.SourceRow("demo2","Tablet"));
                    Shot(w,"layout-test");
                    w.WindowState=WindowState.Minimized;
                    await Task.Delay(200);
                    Verify(!w.IsVisible,"minimize to tray");
                    ui.Restore();
                    Verify(w.IsVisible && w.WindowState==WindowState.Normal,"restore");
                    code=0;
                } catch(Exception e) { Console.WriteLine(e); }
                finally { w.Close(); }
            };
            app.Run(w);
            return code;
        } catch(Exception e) { Console.WriteLine(e); return 1; }
    }
}
