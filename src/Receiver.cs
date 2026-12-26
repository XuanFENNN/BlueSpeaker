using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows.Threading;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;
using Windows.Devices.Radios;
using Windows.Foundation;
using Windows.Media.Audio;
using Windows.Media.Devices;

namespace BlueSpeaker
{
    // Bridge the system WinMetadata assemblies without requiring a separate Windows SDK.
    static class WinAsync
    {
        public static TaskAwaiter<T> GetAwaiter<T>(this IAsyncOperation<T> operation)
        {
            var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            operation.Completed = (op, status) => {
                try { completion.TrySetResult(op.GetResults()); }
                catch (Exception e) { completion.TrySetException(e); }
            };
            return completion.Task.GetAwaiter();
        }
        public static TaskAwaiter GetAwaiter(this IAsyncAction operation)
        {
            var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            operation.Completed = (op, status) => {
                try { op.GetResults(); completion.TrySetResult(true); }
                catch (Exception e) { completion.TrySetException(e); }
            };
            return ((Task)completion.Task).GetAwaiter();
        }
    }

    enum Phase { Idle, Preparing, Connecting, Listening, Connected }

    interface ILink : IDisposable
    {
        event Action Changed;
        bool Opened { get; }
        Task Start();
        Task<string> Open();
    }

    sealed class BluetoothLink : ILink
    {
        readonly AudioPlaybackConnection connection;
        public event Action Changed;
        public BluetoothLink(string id)
        {
            connection = AudioPlaybackConnection.TryCreateFromId(id);
            if (connection == null) throw new InvalidOperationException("设备不可用，请重新配对");
            try { connection.StateChanged += OnChanged; }
            catch { connection.Dispose(); throw; }
        }

        void OnChanged(AudioPlaybackConnection source, object args)
        {
            var callback = Changed;
            if (callback != null) callback();
        }
        public bool Opened { get { return connection.State == AudioPlaybackConnectionState.Opened; } }
        public async Task Start() { await connection.StartAsync(); }
        public async Task<string> Open()
        {
            var result = await connection.OpenAsync();
            switch (result.Status)
            {
                case AudioPlaybackConnectionOpenResultStatus.Success: return null;
                case AudioPlaybackConnectionOpenResultStatus.RequestTimedOut: return "连接超时，请在手机上选择本机或重试";
                case AudioPlaybackConnectionOpenResultStatus.DeniedBySystem: return "系统拒绝了连接，请检查蓝牙配对";
                default: return "连接失败，请检查设备的媒体音频设置" +
                    (result.ExtendedError == null ? "" : " (" + result.ExtendedError.HResult.ToString("X8") + ")");
            }
        }
        public void Dispose()
        {
            try { connection.StateChanged -= OnChanged; }
            finally { connection.Dispose(); }
        }
    }

    // Keep an enabled sink after a remote disconnect so that the phone can initiate playback again.
    sealed class Receiver : IDisposable
    {
        readonly Func<string, ILink> create;
        readonly Action<Action> post;
        ILink link;
        Action handler;
        public string Id { get; private set; }
        public Phase State { get; private set; }
        public string Message { get; private set; }
        public event Action Changed = delegate {};
        public Receiver(Func<string, ILink> factory, Action<Action> dispatch)
        {
            create = factory;
            post = dispatch;
        }

        void Update(Phase state, string message)
        {
            State = state;
            Message = message;
            Changed();
        }
        void Sync(ILink current)
        {
            if (link != current || State == Phase.Connecting || State == Phase.Preparing) return;
            try {
                if (current.Opened) Update(Phase.Connected, null);
                else if (State == Phase.Connected) Update(Phase.Listening, "已断开，可从手机重新连接");
            } catch (Exception) { Stop("设备已离线，请重新连接"); }
        }
        bool requestOpen;
        Task preparing;
        public Task Listen(string id)
        {
            if (Id == id && link != null) return preparing ?? Task.FromResult(0);
            requestOpen = false;
            return preparing = Start(id);
        }
        public Task Connect(string id)
        {
            requestOpen = true;
            if (Id != id || link == null) return preparing = Start(id);
            if (State == Phase.Listening) return Open(link);
            return preparing ?? Task.FromResult(0);
        }
        async Task Start(string id)
        {
            if (link != null) Stop(null);
            ILink current = null;
            try {
                Id = id;
                current = link = create(id);
                handler = () => post(() => Sync(current));
                current.Changed += handler;
                Update(requestOpen ? Phase.Connecting : Phase.Preparing, null);
                await current.Start();
                if (link != current) return;
                if (current.Opened) Update(Phase.Connected, null);
                else if (requestOpen) await Open(current);
                else Update(Phase.Listening, null);
            }
            catch (Exception e) {
                if (link != current) return;
                Stop(e is InvalidOperationException && current == null ? e.Message :
                    "无法开启接收，请检查配对 (" + e.HResult.ToString("X8") + ")");
            }
        }
        async Task Open(ILink current)
        {
            Update(Phase.Connecting, null);
            try {
                string failure = current.Opened ? null : await current.Open();
                if (link != current) return;
                if (current.Opened) Update(Phase.Connected, null);
                else Update(Phase.Listening, failure ?? "已开启接收，请在手机上选择本机");
            }
            catch (Exception) {
                if (link == current) {
                    Update(Phase.Listening, "请在手机上选择本机，或点击重试");
                    Sync(current);
                }
            }
        }
        public void Stop(string reason)
        {
            var old = link;
            link = null;
            Id = null;
            if (old != null) {
                old.Changed -= handler;
                try { old.Dispose(); } catch (Exception) { /* device may already be gone */ }
            }
            handler = null;
            Update(Phase.Idle, reason);
        }
        public void Dispose() { Stop(null); }
    }

    sealed class AudioDevices : IDisposable
    {
        readonly Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
        DeviceWatcher watcher;
        DeviceWatcher connections;
        readonly Dictionary<string, DeviceInformation> endpoints = new Dictionary<string, DeviceInformation>();
        const string SourceContainer = "System.Devices.ContainerId";
        const string PeerContainer = "System.Devices.Aep.ContainerId";
        const string PeerConnected = "System.Devices.Aep.IsConnected";
        const string PeerPaired = "System.Devices.Aep.IsPaired";
        static readonly string[] PeerFields = {PeerContainer, PeerConnected, PeerPaired};
        bool closed, checking;
        public readonly Dictionary<string,DeviceInformation> Sources = new Dictionary<string,DeviceInformation>();
        public string Computer = Environment.MachineName;
        public string RadioStatus = "检测蓝牙中";
        public string Output = "正在检测输出设备…";
        public bool Available, Scanning;
        public string ScanError;
        public event Action Changed = delegate {};
        static string Container(DeviceInformation device, string key) {
            object value;
            return device.Properties.TryGetValue(key,out value) && value != null ? value.ToString() : null;
        }
        static bool Flag(DeviceInformation device, string key) {
            object value;
            return device.Properties.TryGetValue(key,out value) && true.Equals(value);
        }
        public HashSet<string> Online() {
            var containers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var peer in endpoints.Values) {
                string id = Container(peer, PeerContainer);
                if (!String.IsNullOrEmpty(id) && Flag(peer,PeerConnected) && Flag(peer,PeerPaired))
                    containers.Add(id);
            }
            var ids = new HashSet<string>();
            foreach (var source in Sources)
                if (containers.Contains(Container(source.Value,SourceContainer))) ids.Add(source.Key);
            return ids;
        }
        void FromPeer(DeviceWatcher sender, Action action) {
            dispatcher.BeginInvoke(new Action(() => {
                if (!closed && sender == connections) { action(); Changed(); }
            }));
        }
        void WatchPeers() {
            try {
                connections = DeviceInformation.CreateWatcher(
                    BluetoothDevice.GetDeviceSelectorFromPairingState(true), PeerFields);
                connections.Added += (s,d) => FromPeer(s, () => endpoints[d.Id] = d);
                connections.Updated += (s,d) => FromPeer(s, () => {
                    DeviceInformation peer;
                    if (endpoints.TryGetValue(d.Id, out peer)) {
                        try { peer.Update(d); } catch (Exception) { StopPeers(); }
                    }
                });
                connections.Removed += (s,d) => FromPeer(s, () => endpoints.Remove(d.Id));
                connections.Stopped += (s,d) => FromPeer(s, StopPeers);
                connections.Start();
            } catch (Exception) { StopPeers(); }
        }
        void StopPeers() {
            var old = connections;
            connections = null;
            endpoints.Clear();
            if (old != null) try { old.Stop(); } catch (Exception) {}
        }

        public async Task Check()
        {
            if (closed || checking) return;
            checking = true;
            bool previous = Available;
            var status = RadioStatus;
            var output = Output;
            var name = Computer;
            try {
                try {
                    var adapter = await BluetoothAdapter.GetDefaultAsync();
                    if (adapter == null) { Available = false; RadioStatus = "未找到蓝牙适配器"; }
                    else if (!adapter.IsClassicSupported) { Available = false; RadioStatus = "不支持经典蓝牙"; }
                    else {
                        var radio = await adapter.GetRadioAsync();
                        var state = radio == null ? RadioState.Unknown : radio.State;
                        Available = state != RadioState.Off && state != RadioState.Disabled;
                        RadioStatus = state == RadioState.On ? "蓝牙已开启" : Available ? "蓝牙状态未知" : "蓝牙已关闭";
                        if (!previous && Available) Computer = LocalBluetooth.GetName();
                    }
                } catch (Exception) { Available = true; RadioStatus = "蓝牙状态未知"; }
                try {
                    var id = MediaDevice.GetDefaultAudioRenderId(AudioDeviceRole.Default);
                    Output = String.IsNullOrEmpty(id) ? "暂无输出设备，请打开声音设置" :
                        (await DeviceInformation.CreateFromIdAsync(id)).Name;
                } catch (Exception) { Output = "无法读取输出设备，请检查声音设置"; }
                if (closed) return;
                if (!Available && (watcher != null || connections != null)) {
                    StopWatcher();
                    StopPeers();
                    Sources.Clear();
                }
                if (Available && connections == null) WatchPeers();
                if (Available && (!previous || watcher == null || ScanError != null)) Refresh();
                else if (status != RadioStatus || output != Output || name != Computer || previous != Available) Changed();
            } finally { checking = false; }
        }
        void FromWatcher(DeviceWatcher sender, Action action)
        {
            dispatcher.BeginInvoke(new Action(() => {
                if (!closed && sender == watcher) { action(); Changed(); }
            }));
        }
        public void Refresh()
        {
            if (closed || !Available) return;
            StopWatcher();
            Scanning = true;
            ScanError = null;
            var seen = new HashSet<string>();
            try {
                watcher = DeviceInformation.CreateWatcher(AudioPlaybackConnection.GetDeviceSelector(), new[] {SourceContainer});
                watcher.Added += (s,d) => FromWatcher(s, () => { seen.Add(d.Id); Sources[d.Id] = d; });
                watcher.Updated += (s,d) => FromWatcher(s, () => {
                    DeviceInformation old;
                    if (Sources.TryGetValue(d.Id, out old)) {
                        try { old.Update(d); } catch (Exception) { ScanError = "设备信息已变化，请刷新"; }
                    }
                });
                watcher.Removed += (s,d) => FromWatcher(s, () => {
                    seen.Remove(d.Id);
                    Sources.Remove(d.Id);
                });
                watcher.EnumerationCompleted += (s,a) => FromWatcher(s, () => {
                    foreach (string id in new List<string>(Sources.Keys))
                        if (!seen.Contains(id)) Sources.Remove(id);
                    Scanning = false;
                });
                watcher.Stopped += (s,a) => FromWatcher(s, () => {
                    Scanning = false;
                    ScanError = "搜索已停止，请刷新";
                });
                watcher.Start();
            } catch (Exception e) {
                Scanning = false;
                ScanError = "搜索失败，请刷新 (" + e.HResult.ToString("X8") + ")";
            }
            Changed();
        }
        void StopWatcher()
        {
            var old = watcher;
            watcher = null;
            Scanning = false;
            if (old != null) {
                try { old.Stop(); } catch (Exception) {}
            }
        }
        public void Dispose() { closed = true; StopPeers(); StopWatcher(); }
    }
}
