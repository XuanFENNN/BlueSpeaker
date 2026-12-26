using System;
using System.Runtime.InteropServices;

namespace BlueSpeaker
{
    // Only claim discovery on the local classic radio. Do not accept pairing on the user's behalf.
    sealed class BluetoothVisibility : IDisposable
    {
        [DllImport("bthprops.cpl")] static extern bool BluetoothIsDiscoverable(IntPtr radio);
        [DllImport("bthprops.cpl")] static extern bool BluetoothIsConnectable(IntPtr radio);
        [DllImport("bthprops.cpl")] static extern bool BluetoothEnableDiscovery(IntPtr radio, bool enable);
        [DllImport("bthprops.cpl")] static extern bool BluetoothEnableIncomingConnections(IntPtr radio, bool enable);
        [DllImport("bthprops.cpl")] static extern IntPtr BluetoothFindFirstRadio(ref uint size, out IntPtr handle);
        [DllImport("bthprops.cpl")] static extern bool BluetoothFindRadioClose(IntPtr search);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
        IntPtr handle;
        bool ownedIncoming, ownedDiscovery;

        public bool Visible { get; private set; }
        public static bool CanBeFound { get { return BluetoothIsDiscoverable(IntPtr.Zero); } }
        public static bool CanConnect { get { return BluetoothIsConnectable(IntPtr.Zero); } }

        public bool SetEnabled(bool enabled)
        {
            bool before = Visible;
            try {
                if (!enabled) { Release(); return before; }
                if (handle == IntPtr.Zero) {
                    uint size = 4;
                    IntPtr search = BluetoothFindFirstRadio(ref size, out handle);
                    if (search == IntPtr.Zero) { handle = IntPtr.Zero; Visible = false; return before; }
                    BluetoothFindRadioClose(search);
                }
                if (!BluetoothIsConnectable(handle))
                    ownedIncoming |= BluetoothEnableIncomingConnections(handle, true);
                if (!BluetoothIsDiscoverable(handle))
                    ownedDiscovery |= BluetoothEnableDiscovery(handle, true);
                Visible = BluetoothIsConnectable(handle) && BluetoothIsDiscoverable(handle);
                if (!Visible) Release();
            } catch (Exception) { Release(); }
            return before != Visible;
        }
        void Release()
        {
            Visible = false;
            if (handle == IntPtr.Zero) return;
            try {
                if (ownedDiscovery) BluetoothEnableDiscovery(handle, false);
                if (ownedIncoming && !BluetoothIsDiscoverable(handle)) BluetoothEnableIncomingConnections(handle, false);
            } finally {
                CloseHandle(handle);
                handle = IntPtr.Zero;
                ownedDiscovery = ownedIncoming = false;
            }
        }
        public void Dispose() { Release(); }
    }
}
