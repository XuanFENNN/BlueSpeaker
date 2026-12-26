using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace BlueSpeaker
{
    // One StartAsync per paired source allows the phone to initiate the audio connection.
    // Only open proactively on a newly paired source or a rising classic Bluetooth link.
    sealed class Speaker : IDisposable
    {
        sealed class Slot {
            public Receiver Sink;
            public bool Online, Paused, Opening, WasPlaying;
            public int Attempts, Generation;
            public DateTime RetryAt;
        }
        readonly Func<Receiver> create;
        readonly Func<DateTime> clock;
        readonly Dictionary<string,Slot> slots = new Dictionary<string,Slot>();
        bool automatic, closed;
        public string Id { get; private set; }
        public Phase State { get { return StateOf(Id); } }
        public string Message {
            get {
                if (Id != null) return slots[Id].Sink.Message;
                return slots.Values.Where(x => !x.Paused && (x.Sink.State == Phase.Idle || x.Attempts > 0))
                    .Select(x => x.Sink.Message).FirstOrDefault(m => m != null);
            }
        }
        public Phase StateOf(string id) {
            Slot slot;
            return id != null && slots.TryGetValue(id, out slot) ? slot.Sink.State : Phase.Idle;
        }
        public bool Paused(string id) {
            Slot slot;
            return slots.TryGetValue(id, out slot) && slot.Paused;
        }
        public event Action Changed = delegate {};
        public Speaker(Func<Receiver> create, Func<DateTime> clock) {
            this.create = create;
            this.clock = clock;
        }
        Slot Ensure(string id) {
            Slot item;
            if (!slots.TryGetValue(id, out item)) {
                item = new Slot { Sink = create() };
                slots.Add(id,item);
                item.Sink.Changed += () => OnChanged(id,item);
            }
            return item;
        }
        void OnChanged(string id, Slot item) {
            Slot current;
            if (closed || !slots.TryGetValue(id,out current) || current != item) return;
            Phase phase = item.Sink.State;
            if (phase == Phase.Connected) {
                string previous = Id;
                Id = id;
                item.WasPlaying = true;
                item.Attempts = 0;
                item.RetryAt = DateTime.MaxValue;
                // Only an actual incoming media session may take over an active stream.
                // Unrelated Bluetooth profile changes must not disconnect the current phone.
                if (previous != null && previous != id) Pause(slots[previous]);
            } else if (phase == Phase.Listening || phase == Phase.Idle) {
                if (Id == id) Id = null;
                if (item.WasPlaying) {
                    item.WasPlaying = false;
                    item.RetryAt = phase == Phase.Idle ? clock().AddSeconds(4) : DateTime.MaxValue;
                    if (!automatic && phase == Phase.Listening) item.Sink.Stop(null);
                    ArmAll();
                }
            }
            Changed();
        }
        void ArmAll() {
            if (closed || !automatic) return;
            foreach (var pair in slots.ToArray()) {
                var item = pair.Value;
                if (!item.Paused && !item.Opening && item.Sink.State == Phase.Idle &&
                    (item.Sink.Message == null || clock() >= item.RetryAt))
                    Listen(pair.Key,item);
            }
        }
        async void Listen(string id, Slot item) {
            item.RetryAt = clock().AddSeconds(15);
            await item.Sink.Listen(id);
        }
        public void Observe(IEnumerable<string> sources, ISet<string> online, bool enabled, bool live, string startup)
        {
            if (closed) return;
            var ids = new HashSet<string>(sources);
            bool switched = enabled != automatic;
            automatic = enabled;
            foreach (string key in slots.Keys.Where(k => !ids.Contains(k)).ToArray()) {
                var removed = slots[key];
                removed.Generation++;
                slots.Remove(key);
                if (Id == key) Id = null;
                removed.Sink.Dispose();
            }
            string request = null, newlyPaired = null;
            foreach (string id in ids) {
                bool added = !slots.ContainsKey(id);
                var item = Ensure(id);
                bool connected = online.Contains(id);
                bool rising = connected && !item.Online;
                if (switched || rising || (!connected && item.Online)) item.Paused = false;
                if (!connected && item.Online) {
                    item.RetryAt = item.Sink.State == Phase.Idle ? clock() : DateTime.MaxValue;
                    item.Attempts = 0;
                }
                item.Online = connected;
                if (!enabled && switched && item.Sink.State != Phase.Connected) {
                    item.Generation++;
                    item.Opening = false;
                    item.Attempts = 0;
                    item.Sink.Stop(null);
                }
                if (automatic && !item.Paused) {
                    if (added && live) newlyPaired = id;
                    if (rising || (connected && switched)) request = id;
                }
            }
            if (startup != null && ids.Contains(startup) && request == null) request = startup;
            if (newlyPaired != null) Begin(newlyPaired, false);
            else if (request != null && Id == null) Begin(request, false);
            ArmAll();
            Changed();
        }

        // Retry a failed initial setup briefly while Bluetooth services are still appearing.
        public void Tick() {
            if (!automatic || closed) return;
            if (Id != null) { ArmAll(); return; }
            foreach (var pair in slots.ToArray()) {
                var item = pair.Value;
                if (!item.Paused && item.Online && item.Attempts > 0 && item.Attempts < 3 &&
                    !item.Opening && item.RetryAt <= clock()) {
                    Begin(pair.Key,true);
                    break;
                }
            }
            ArmAll();
        }
        async void Begin(string id, bool retry) {
            var item = Ensure(id);
            if (item.Opening || closed) return;
            if (Id == null) Id = id;
            item.Paused = false;
            item.Opening = true;
            item.Attempts = retry ? item.Attempts + 1 : 1;
            item.RetryAt = DateTime.MaxValue;
            int version = ++item.Generation;
            await item.Sink.Connect(id);
            if (item.Generation != version) return;
            item.Opening = false;
            if (closed || item.Paused || item.Sink.State == Phase.Connected) return;
            if (Id == id) Id = null;
            item.RetryAt = clock().AddSeconds(item.Attempts <= 1 ? 3 : 10);
            Changed();
        }
        public void Connect(string id) {
            if (closed || Id == id) return;
            if (Id != null) Stop();
            Begin(id,false);
        }
        void Pause(Slot item) {
            item.Generation++;
            item.Opening = false;
            item.Attempts = 0;
            item.Paused = true;
            item.RetryAt = DateTime.MaxValue;
            item.Sink.Stop(null);
        }
        public void Stop() {
            if (Id == null) return;
            var item = slots[Id];
            Id = null;
            Pause(item);
            ArmAll();
            Changed();
        }
        public void Dispose() {
            closed = true;
            Id = null;
            foreach (var item in slots.Values) item.Sink.Dispose();
            slots.Clear();
        }
    }
}
