using System;
using System.ComponentModel;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Threading;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

[assembly: AssemblyFileVersion("0.1.3.0")]
[assembly: AssemblyInformationalVersion("0.1.3")]

public static class ZBookLed
{
    private const int CaptureFlow = 1;
    private const int ConsoleRole = 0;
    private const int CommunicationsRole = 2;

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class Enumerator { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDevices
    {
        void EnumAudioEndpoints(int flow, int mask, out IDeviceCollection collection);
        void GetDefaultAudioEndpoint(int flow, int role, out IDevice endpoint);
        void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IDevice endpoint);
        void RegisterEndpointNotificationCallback(IDeviceEvents callback);
        void UnregisterEndpointNotificationCallback(IDeviceEvents callback);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDevice
    {
        void Activate(ref Guid iid, int context, IntPtr parameters,
            [MarshalAs(UnmanagedType.IUnknown)] out object endpoint);
        void OpenPropertyStore(uint access, out IPropertyStore properties);
        void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDeviceCollection
    {
        void GetCount(out uint count);
        void Item(uint index, out IDevice device);
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        void GetCount(out uint count);
        void GetAt(uint index, out PropertyKey key);
        void GetValue(ref PropertyKey key, out PropertyValue value);
    }

    [StructLayout(LayoutKind.Explicit, Size = 24)]
    private struct PropertyValue
    {
        [FieldOffset(0)] public ushort Type;
        [FieldOffset(8)] public IntPtr String;
    }

    [DllImport("ole32.dll")]
    private static extern int PropVariantClear(ref PropertyValue value);

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IVolume
    {
        void RegisterControlChangeNotify(IVolumeEvents callback);
        void UnregisterControlChangeNotify(IVolumeEvents callback);
        void GetChannelCount(out uint count);
        void SetMasterVolumeLevel(float db, IntPtr context);
        void SetMasterVolumeLevelScalar(float level, IntPtr context);
        void GetMasterVolumeLevel(out float db);
        void GetMasterVolumeLevelScalar(out float level);
        void SetChannelVolumeLevel(uint channel, float db, IntPtr context);
        void SetChannelVolumeLevelScalar(uint channel, float level, IntPtr context);
        void GetChannelVolumeLevel(uint channel, out float db);
        void GetChannelVolumeLevelScalar(uint channel, out float level);
        void SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, IntPtr context);
        void GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct HotkeyMessage
    {
        public IntPtr Window;
        public uint Message;
        public UIntPtr WParam;
        public IntPtr LParam;
        public uint Time;
        public int X;
        public int Y;
        public uint Private;
    }

    private delegate IntPtr WindowProcedure(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
    private static readonly WindowProcedure rawWindowProcedure = OnRawMessage;
    private static readonly byte[] rawPacket = new byte[64];
    private static Thread rawThread;
    private static uint rawThreadId;
    private static Exception rawStartupError;
    private static bool micPrefixSeen;
    private static bool standardF8Down;
    private static IntPtr internalKeyboard;
    private static int micPresses;
    private static Action micKeyPressed;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WindowClass
    {
        public uint Style;
        public WindowProcedure Procedure;
        public int ClassExtra;
        public int WindowExtra;
        public IntPtr Instance, Icon, Cursor, Background;
        public string MenuName, ClassName;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawDevice
    {
        public ushort UsagePage, Usage;
        public uint Flags;
        public IntPtr Target;
    }

    [DllImport("user32.dll", EntryPoint="RegisterClassW", CharSet=CharSet.Unicode, SetLastError=true)]
    private static extern ushort RegisterClass(ref WindowClass windowClass);

    [DllImport("user32.dll", EntryPoint="UnregisterClassW", CharSet=CharSet.Unicode)]
    private static extern bool UnregisterClass(string className, IntPtr instance);

    [DllImport("user32.dll", EntryPoint="CreateWindowExW", CharSet=CharSet.Unicode, SetLastError=true)]
    private static extern IntPtr CreateWindow(uint exStyle, string className, string name, uint style,
        int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(IntPtr window);

    [DllImport("user32.dll", EntryPoint="DefWindowProcW")]
    private static extern IntPtr DefWindowProc(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError=true)]
    private static extern bool RegisterRawInputDevices(RawDevice[] devices, uint count, uint size);

    [DllImport("user32.dll", SetLastError=true)]
    private static extern uint GetRawInputData(IntPtr input, uint command,
        [Out] byte[] data, ref uint dataSize, uint headerSize);

    [DllImport("user32.dll", EntryPoint="GetRawInputDeviceInfoW", CharSet=CharSet.Unicode)]
    private static extern uint GetRawInputDeviceInfo(IntPtr device, uint command, StringBuilder name, ref uint size);

    private static bool IsInternalKeyboard(IntPtr device)
    {
        if (device == IntPtr.Zero) return false;
        if (device == internalKeyboard) return true;
        const uint deviceName = 0x20000007;
        uint size = 0;
        if (GetRawInputDeviceInfo(device, deviceName, null, ref size) == uint.MaxValue ||
            size == 0 || size > 4096) return false;
        var name = new StringBuilder((int)size + 1);
        if (GetRawInputDeviceInfo(device, deviceName, name, ref size) == uint.MaxValue ||
            !name.ToString().StartsWith(@"\\?\ACPI#HPQ8002#", StringComparison.OrdinalIgnoreCase)) return false;
        internalKeyboard = device;
        return true;
    }

    [DllImport("user32.dll", EntryPoint="GetMessageW")]
    private static extern int GetMessage(out HotkeyMessage message, IntPtr window, uint first, uint last);

    [DllImport("user32.dll", EntryPoint="DispatchMessageW")]
    private static extern IntPtr DispatchMessage(ref HotkeyMessage message);

    [DllImport("user32.dll", EntryPoint="PostThreadMessageW")]
    private static extern bool PostThreadMessage(uint thread, uint message, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", EntryPoint="GetModuleHandleW")]
    private static extern IntPtr GetMainModule(IntPtr name);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    public static void BindMicKey(Action onPress)
    {
        micPrefixSeen = false;
        standardF8Down = false;
        internalKeyboard = IntPtr.Zero;
        micPresses = 0;
        rawStartupError = null;
        micKeyPressed = onPress;
        using (var ready = new ManualResetEventSlim())
        {
            rawThread = new Thread(() => RunRawInput(ready)) { IsBackground = true };
            rawThread.Start();
            ready.Wait();
        }
        if (rawStartupError != null) throw rawStartupError;
    }

    public static void UnbindMicKey()
    {
        if (rawThread == null || !rawThread.IsAlive) return;
        bool queued = PostThreadMessage(rawThreadId, 0x0012, IntPtr.Zero, IntPtr.Zero);
        if (!rawThread.Join(queued ? 2000 : 100))
            throw new InvalidOperationException("The keyboard notification thread did not exit.");
        micKeyPressed = null;
    }

    private static void RunRawInput(ManualResetEventSlim ready)
    {
        const string className = "ZBookMuteLeds.RawKeyboard";
        IntPtr instance = GetMainModule(IntPtr.Zero);
        IntPtr window = IntPtr.Zero;
        bool classRegistered = false;
        try
        {
            rawThreadId = GetCurrentThreadId();
            var windowClass = new WindowClass { Procedure = rawWindowProcedure, Instance = instance, ClassName = className };
            classRegistered = RegisterClass(ref windowClass) != 0;
            if (!classRegistered)
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Cannot register Raw Input window class");
            window = CreateWindow(0, className, className, 0, 0, 0, 0, 0,
                new IntPtr(-3), IntPtr.Zero, instance, IntPtr.Zero);
            if (window == IntPtr.Zero)
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Cannot create Raw Input window");

            // Receive keyboard notifications in the background; keep Windows' normal input path enabled.
            var keyboard = new RawDevice { UsagePage = 1, Usage = 6, Flags = 0x2100, Target = window };
            if (!RegisterRawInputDevices(new[] { keyboard }, 1, (uint)Marshal.SizeOf(typeof(RawDevice))))
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Cannot register for keyboard Raw Input");
        }
        catch (Exception error) { rawStartupError = error; }
        finally { ready.Set(); }

        try
        {
            if (rawStartupError != null) return;
            HotkeyMessage message;
            while (GetMessage(out message, IntPtr.Zero, 0, 0) > 0)
                DispatchMessage(ref message);
        }
        finally
        {
            if (window != IntPtr.Zero) DestroyWindow(window);
            if (classRegistered) UnregisterClass(className, instance);
        }
    }

    private static IntPtr OnRawMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam)
    {
        if (message == 0x00FE && wParam.ToInt64() == 2 && lParam == internalKeyboard)
        {
            internalKeyboard = IntPtr.Zero;
            micPrefixSeen = false;
            standardF8Down = false;
        }

        if (message == 0x00FF) // WM_INPUT
        {
            uint size = (uint)rawPacket.Length;
            uint header = (uint)(8 + 2 * IntPtr.Size);
            uint read = GetRawInputData(lParam, 0x10000003, rawPacket, ref size, header);
            if (read != uint.MaxValue && read >= header + 16 && BitConverter.ToUInt32(rawPacket, 0) == 1)
            {
                int keyboard = (int)header;
                ushort makeCode = BitConverter.ToUInt16(rawPacket, keyboard);
                ushort flags = BitConverter.ToUInt16(rawPacket, keyboard + 2);
                bool extendedPrefix = makeCode == 0x01 && (flags & 0x06) == 0x02;
                bool f8 = makeCode == 0x42 && (flags & 0x06) == 0 &&
                    BitConverter.ToUInt16(rawPacket, keyboard + 6) == 0x77;
                if ((extendedPrefix || f8) &&
                    IsInternalKeyboard(new IntPtr(BitConverter.ToInt64(rawPacket, 8))) &&
                    IsMicKeyRelease(extendedPrefix, (flags & 0x01) != 0))
                {
                    Interlocked.Increment(ref micPresses);
                    micKeyPressed();
                }
            }
        }
        return DefWindowProc(window, message, wParam, lParam);
    }

    private static bool IsMicKeyRelease(bool extendedPrefix, bool released)
    {
        // Brightness keys also emit E0 01. The microphone key adds an F8 release.
        if (extendedPrefix)
        {
            if (!released) micPrefixSeen = true;
            return false;
        }

        bool micReleased = released && !standardF8Down && micPrefixSeen;
        micPrefixSeen = false;
        standardF8Down = !released;
        return micReleased;
    }

    public static bool TakeMicKey()
    {
        if (Volatile.Read(ref micPresses) == 0) return false;
        Interlocked.Decrement(ref micPresses);
        return true;
    }

    [DllImport("kernel32.dll", EntryPoint="CreateFileW", CharSet=CharSet.Unicode, SetLastError=true)]
    private static extern SafeFileHandle OpenDevice(string path, uint access, uint share,
        IntPtr security, uint disposition, uint flags, IntPtr template);

    [DllImport("kernel32.dll", SetLastError=true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeviceIoControl(SafeFileHandle handle, uint command,
        uint[] input, uint inputLength, IntPtr output, uint outputLength,
        out uint returned, IntPtr overlapped);

    public static SafeFileHandle Open(string path)
    {
        SafeFileHandle handle = OpenDevice(path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
        if (handle.IsInvalid)
        {
            int error = Marshal.GetLastWin32Error();
            handle.Dispose();
            throw new Win32Exception(error, "Cannot open the Conexant LED interface");
        }
        return handle;
    }

    [ComVisible(true), Guid("657804FA-D6AD-4496-8A60-352752AF4F89"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IVolumeEvents
    {
        [PreserveSig] int OnNotify(IntPtr notification);
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PropertyKey
    {
        public Guid Format;
        public uint Id;
    }

    private static readonly PropertyKey DeviceInstanceId = new PropertyKey
    {
        Format = new Guid("78C34FC8-104A-4ACA-9EA4-524D52996E57"),
        Id = 256 // DEVPKEY_Device_InstanceId / PKEY_Device_InstanceId
    };

    [DllImport("cfgmgr32.dll", EntryPoint="CM_Get_Device_Interface_PropertyW", CharSet=CharSet.Unicode)]
    private static extern uint GetInterfaceProperty(string path, ref PropertyKey key, out uint type,
        [Out] char[] buffer, ref uint size, uint flags);

    [DllImport("cfgmgr32.dll", EntryPoint="CM_Locate_DevNodeW", CharSet=CharSet.Unicode)]
    private static extern uint LocateDevNode(out uint device, string instanceId, uint flags);

    [DllImport("cfgmgr32.dll", EntryPoint="CM_Get_Parent")]
    private static extern uint GetParent(out uint parent, uint device, uint flags);

    internal static string GetInterfaceOwner(string path)
    {
        var buffer = new char[200]; // MAX_DEVICE_ID_LEN, including the null terminator.
        uint size = (uint)buffer.Length * sizeof(char);
        uint type;
        var key = DeviceInstanceId;
        const uint stringProperty = 0x12; // DEVPROP_TYPE_STRING
        if (GetInterfaceProperty(path, ref key, out type, buffer, ref size, 0) != 0 || type != stringProperty)
            throw new InvalidOperationException("Cannot identify the device that owns the Conexant LED interface.");
        return new string(buffer).TrimEnd('\0');
    }

    internal static uint FindCodec(string instanceId)
    {
        uint codec;
        if (LocateDevNode(out codec, instanceId, 0) != 0)
            throw new InvalidOperationException("The Conexant device that owns the LED interface is unavailable.");
        return codec;
    }

    [ComVisible(true), Guid("7991EEC9-7E89-4D85-8390-6C703CEC60C0"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IDeviceEvents
    {
        [PreserveSig] int OnDeviceStateChanged([MarshalAs(UnmanagedType.LPWStr)] string id, uint state);
        [PreserveSig] int OnDeviceAdded([MarshalAs(UnmanagedType.LPWStr)] string id);
        [PreserveSig] int OnDeviceRemoved([MarshalAs(UnmanagedType.LPWStr)] string id);
        [PreserveSig] int OnDefaultDeviceChanged(int flow, int role, [MarshalAs(UnmanagedType.LPWStr)] string id);
        [PreserveSig] int OnPropertyValueChanged([MarshalAs(UnmanagedType.LPWStr)] string id, PropertyKey key);
    }

    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    public sealed class VolumeEvents : IVolumeEvents
    {
        private readonly Action signal;
        private int lastMute = -1;

        public VolumeEvents(Action signal) { this.signal = signal; }

        public int OnNotify(IntPtr notification)
        {
            if (notification != IntPtr.Zero)
            {
                // AUDIO_VOLUME_NOTIFICATION_DATA starts with a GUID and then a BOOL.
                int mute = Marshal.ReadInt32(notification, 16) == 0 ? 0 : 1;
                if (Interlocked.Exchange(ref lastMute, mute) != mute) signal();
            }
            return 0;
        }
    }

    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    public sealed class DeviceEvents : IDeviceEvents
    {
        private readonly Action signal;
        private readonly bool followWindowsDefaults;

        public DeviceEvents(Action signal, bool followWindowsDefaults)
        {
            this.signal = signal;
            this.followWindowsDefaults = followWindowsDefaults;
        }

        public int OnDeviceStateChanged(string id, uint state) { signal(); return 0; }
        public int OnDeviceAdded(string id) { signal(); return 0; }
        public int OnDeviceRemoved(string id) { signal(); return 0; }
        public int OnDefaultDeviceChanged(int flow, int role, string id)
        {
            if (followWindowsDefaults && flow == CaptureFlow &&
                (role == ConsoleRole || role == CommunicationsRole)) signal();
            return 0;
        }
        public int OnPropertyValueChanged(string id, PropertyKey key) { return 0; }
    }

    public sealed class AudioDevices : IDisposable
    {
        private readonly IDevices devices = (IDevices)new Enumerator();
        private readonly DeviceEvents callback;

        public AudioDevices(Action signal, bool followWindowsDefaults)
        {
            if (signal == null) return;
            callback = new DeviceEvents(signal, followWindowsDefaults);
            try { devices.RegisterEndpointNotificationCallback(callback); }
            catch { Marshal.ReleaseComObject(devices); throw; }
        }

        public AudioEndpoint OpenCodecEndpoint(int flow, uint codec, Action signal)
        {
            IDeviceCollection collection;
            devices.EnumAudioEndpoints(flow, 1, out collection); // DEVICE_STATE_ACTIVE
            AudioEndpoint match = null;
            try
            {
                uint count;
                collection.GetCount(out count);
                for (uint index = 0; index < count; index++)
                {
                    IDevice device;
                    collection.Item(index, out device);
                    try
                    {
                        if (!MatchesCodec(device, codec)) continue;
                        if (match != null) throw new InvalidOperationException("More than one endpoint matches the Conexant codec.");
                        match = OpenEndpoint(device, signal);
                    }
                    finally { Marshal.ReleaseComObject(device); }
                }
                return match;
            }
            catch { if (match != null) match.Dispose(); throw; }
            finally { Marshal.ReleaseComObject(collection); }
        }

        public void OpenDefaultCaptureEndpoints(Action signal, out AudioEndpoint recording,
            out AudioEndpoint communications)
        {
            recording = null;
            communications = null;
            IDevice recordingDevice = null, communicationsDevice = null;
            try
            {
                recordingDevice = GetDefaultCaptureDevice(ConsoleRole);
                communicationsDevice = GetDefaultCaptureDevice(CommunicationsRole);
                bool sameDevice = false;
                if (recordingDevice != null && communicationsDevice != null)
                {
                    string recordingId, communicationsId;
                    recordingDevice.GetId(out recordingId);
                    communicationsDevice.GetId(out communicationsId);
                    sameDevice = string.Equals(recordingId, communicationsId, StringComparison.Ordinal);
                }

                if (recordingDevice != null) recording = OpenEndpoint(recordingDevice, signal);
                if (communicationsDevice != null && !sameDevice)
                    communications = OpenEndpoint(communicationsDevice, signal);
            }
            catch
            {
                if (recording != null) recording.Dispose();
                recording = null;
                throw;
            }
            finally
            {
                if (communicationsDevice != null) Marshal.ReleaseComObject(communicationsDevice);
                if (recordingDevice != null) Marshal.ReleaseComObject(recordingDevice);
            }
        }

        private IDevice GetDefaultCaptureDevice(int role)
        {
            IDevice device;
            try { devices.GetDefaultAudioEndpoint(CaptureFlow, role, out device); }
            catch (COMException error)
            {
                const int notFound = unchecked((int)0x80070490);
                if (error.ErrorCode == notFound) return null;
                throw;
            }
            return device;
        }

        private static AudioEndpoint OpenEndpoint(IDevice device, Action signal)
        {
            Guid iid = typeof(IVolume).GUID;
            object endpoint;
            device.Activate(ref iid, 23, IntPtr.Zero, out endpoint);
            return new AudioEndpoint(endpoint, signal);
        }

        private static bool MatchesCodec(IDevice device, uint codec)
        {
            string instanceId = GetEndpointInstanceId(device);
            uint endpoint, parent;
            return LocateDevNode(out endpoint, instanceId, 0) == 0 &&
                GetParent(out parent, endpoint, 0) == 0 && parent == codec;
        }

        private static string GetEndpointInstanceId(IDevice device)
        {
            var key = DeviceInstanceId;
            IPropertyStore properties;
            device.OpenPropertyStore(0, out properties);
            try
            {
                PropertyValue value;
                properties.GetValue(ref key, out value);
                try
                {
                    const ushort wideString = 31;
                    if (value.Type == wideString && value.String != IntPtr.Zero)
                        return Marshal.PtrToStringUni(value.String);
                }
                finally { PropVariantClear(ref value); }
            }
            finally { Marshal.ReleaseComObject(properties); }

            // Some endpoint stores omit PKEY_Device_InstanceId. Windows registers
            // the endpoint's opaque Core Audio ID under its MMDEVAPI PnP enumerator.
            string id;
            device.GetId(out id);
            return @"SWD\MMDEVAPI\" + id;
        }

        public void Dispose()
        {
            try { if (callback != null) devices.UnregisterEndpointNotificationCallback(callback); }
            catch (COMException) { }
            finally { Marshal.ReleaseComObject(devices); }
        }
    }

    public sealed class AudioEndpoint : IDisposable
    {
        private readonly IVolume volume;
        private readonly VolumeEvents callback;

        public AudioEndpoint(object endpoint, Action signal)
        {
            volume = (IVolume)endpoint;
            if (signal == null) return;
            callback = new VolumeEvents(signal);
            try { volume.RegisterControlChangeNotify(callback); }
            catch { Marshal.ReleaseComObject(volume); throw; }
        }

        public bool GetMute()
        {
            bool muted;
            volume.GetMute(out muted);
            return muted;
        }

        public void SetMute(bool muted)
        {
            volume.SetMute(muted, IntPtr.Zero);
        }

        public void Dispose()
        {
            try { if (callback != null) volume.UnregisterControlChangeNotify(callback); }
            catch (COMException) { }
            finally { Marshal.ReleaseComObject(volume); }
        }
    }

    public sealed class ResumeEvents : IDisposable
    {
        private delegate uint PowerCallback(IntPtr context, uint type, IntPtr setting);

        [StructLayout(LayoutKind.Sequential)]
        private struct PowerSubscription
        {
            public PowerCallback Callback;
            public IntPtr Context;
        }

        [DllImport("powrprof.dll")]
        private static extern uint PowerRegisterSuspendResumeNotification(uint flags,
            ref PowerSubscription subscription, out IntPtr registration);

        [DllImport("powrprof.dll")]
        private static extern uint PowerUnregisterSuspendResumeNotification(IntPtr registration);

        private readonly PowerCallback callback;
        private readonly IntPtr registration;

        public ResumeEvents(Action signal)
        {
            callback = (context, type, setting) =>
            {
                if (type == 0x07 || type == 0x12) signal();
                return 0;
            };
            var subscription = new PowerSubscription { Callback = callback };
            uint result = PowerRegisterSuspendResumeNotification(2, ref subscription, out registration);
            if (result != 0) throw new Win32Exception((int)result, "Cannot subscribe to wake notifications");
        }

        public void Dispose()
        {
            PowerUnregisterSuspendResumeNotification(registration);
            GC.KeepAlive(callback);
        }
    }

    public static void Sync(SafeFileHandle device, uint pin, bool muted)
    {
        // Matches the original MicTray command: two DWORDs, level followed by pin.
        uint[] request = { muted ? 1u : 0u, pin };
        uint returned;
        if (!DeviceIoControl(device, 0x2207BC, request, 8, IntPtr.Zero, 0, out returned, IntPtr.Zero))
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Conexant LED request rejected for GPIO" + pin);
    }
}

internal static class ZBookMuteLedApp
{
    // Both editions and the original release share these per-session names.
    private const string RunMutex = @"Local\ZBookMuteLeds.103C844F.Running";
    private const string StopEvent = @"Local\ZBookMuteLeds.103C844F.Stop";
    private const string InterfaceGuid = "{a265f694-adb4-4205-a43c-19da17ef25e6}";
#if CLASSIC
    private static readonly bool FollowWindowsDefaults = false;
#else
    private static readonly bool FollowWindowsDefaults = true;
#endif
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int MessageBox(IntPtr owner, string text, string caption, uint type);

    [MTAThread]
    private static int Main(string[] args)
    {
        try
        {
            if (args.Length == 1 && args[0] == "--stop")
            {
                EventWaitHandle running;
                if (EventWaitHandle.TryOpenExisting(StopEvent, out running))
                    using (running) running.Set();
                return 0;
            }

            bool once = args.Length == 1 && args[0] == "--once";
            if (args.Length != 0 && !once)
                throw new ArgumentException("Supported options: --once, --stop.");

            if (once)
            {
                Run(null);
                return 0;
            }

            bool firstInstance;
            using (var mutex = new Mutex(true, RunMutex, out firstInstance))
            {
                if (!firstInstance) return 0;
                try
                {
                    using (var stop = new EventWaitHandle(false, EventResetMode.ManualReset, StopEvent))
                        Run(stop);
                }
                finally { mutex.ReleaseMutex(); }
            }
            return 0;
        }
        catch (Exception error)
        {
            MessageBox(IntPtr.Zero, error.Message, "ZBook Mute LEDs", 0x10);
            return 1;
        }
    }

    [DllImport("cfgmgr32.dll", EntryPoint="CM_Get_Device_Interface_List_SizeW")]
    private static extern uint GetInterfaceListSize(out uint size, ref Guid interfaceClass, IntPtr device, uint flags);

    [DllImport("cfgmgr32.dll", EntryPoint="CM_Get_Device_Interface_ListW", CharSet=CharSet.Unicode)]
    private static extern uint GetInterfaceList(ref Guid interfaceClass, IntPtr device, [Out] char[] list, uint size, uint flags);

    private static string FindInterface()
    {
        Guid id = new Guid(InterfaceGuid);
        const uint present = 0, bufferSmall = 0x1A;
        for (int attempt = 0; attempt < 3; attempt++)
        {
            uint size;
            uint result = GetInterfaceListSize(out size, ref id, IntPtr.Zero, present);
            if (result != 0 || size == 0)
                throw new InvalidOperationException("Cannot enumerate the Conexant LED interface.");
            var buffer = new char[size];
            result = GetInterfaceList(ref id, IntPtr.Zero, buffer, size, present);
            if (result == bufferSmall) continue;
            if (result != 0) throw new InvalidOperationException("Cannot read the Conexant LED interface list.");
            return SelectLedInterface(new string(buffer).Split(new[] { '\0' },
                StringSplitOptions.RemoveEmptyEntries));
        }
        throw new InvalidOperationException("The Conexant device list changed during enumeration.");
    }

    private static string SelectLedInterface(string[] paths)
    {
        string match = null;
        foreach (string path in paths)
        {
            if (!path.EndsWith(@"\adragentinterface", StringComparison.OrdinalIgnoreCase)) continue;

            if (match != null)
                throw new InvalidOperationException("More than one Conexant LED interface was found.");
            match = path;
        }
        if (match == null)
            throw new InvalidOperationException("No Conexant LED interface was found. Check that the audio driver providing this interface is installed and enabled.");
        return match;
    }

    private static bool TryReadMicTrayPins(RegistryView view, out uint speakerPin, out uint micPin)
    {
        speakerPin = micPin = 0;
        try
        {
            using (RegistryKey machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view))
            using (RegistryKey hotKey = machine.OpenSubKey(@"SOFTWARE\Conexant\MicTray\HotKey"))
            {
                if (hotKey == null) return false;

                int playback = hotKey.GetValue("PlaybackGPIO", null, RegistryValueOptions.DoNotExpandEnvironmentNames) as int? ?? -1;
                int capture = hotKey.GetValue("CaptureGPIO", null, RegistryValueOptions.DoNotExpandEnvironmentNames) as int? ?? -1;
                // HD Audio GPIO data has one bit per pin in an eight-bit field.
                if (playback < 0 || playback > 7 || capture < 0 || capture > 7 || playback == capture)
                    return false;

                speakerPin = (uint)playback;
                micPin = (uint)capture;
                return true;
            }
        }
        catch (UnauthorizedAccessException) { return false; }
        catch (SecurityException) { return false; }
        catch (IOException) { return false; }
    }

    private static void SelectMuteLedPins(string instanceId, out uint speakerPin, out uint micPin)
    {
        if (TryReadMicTrayPins(RegistryView.Registry64, out speakerPin, out micPin) ||
            TryReadMicTrayPins(RegistryView.Registry32, out speakerPin, out micPin))
            return;

        string subsystem = Array.Find(instanceId.Split('\\', '&'),
            part => part.StartsWith("SUBSYS_", StringComparison.OrdinalIgnoreCase));
        // The Conexant mappings and their Windows, Linux, or predicted evidence are in AGENTS.md.
        switch ((subsystem ?? string.Empty).ToUpperInvariant())
        {
            case "SUBSYS_103C814F":
            case "SUBSYS_103C822C":
            case "SUBSYS_103C822E":
            case "SUBSYS_103C8231":
            case "SUBSYS_103C8234":
            case "SUBSYS_103C826B":
            case "SUBSYS_103C828C":
            case "SUBSYS_103C836E":
            case "SUBSYS_103C8370":
            case "SUBSYS_103C8377":
            case "SUBSYS_103C837B":
            case "SUBSYS_103C837D":
            case "SUBSYS_103C837F":
            case "SUBSYS_103C83B2":
            case "SUBSYS_103C83B3":
            case "SUBSYS_103C83D3":
            case "SUBSYS_103C8402":
            case "SUBSYS_103C84D8":
                speakerPin = 0;
                micPin = 1;
                break;
            case "SUBSYS_103C8427":
            case "SUBSYS_103C842A":
            case "SUBSYS_103C842D":
            case "SUBSYS_103C844F":
            default:
                speakerPin = 4;
                micPin = 5;
                break;
        }
    }

    private static void Run(EventWaitHandle stop)
    {
        if (stop == null)
        {
            using (var audio = new ZBookLed.AudioDevices(null, FollowWindowsDefaults))
            using (var binding = new AudioBinding(audio, null))
                binding.Sync();
            return;
        }

        using (var changed = new AutoResetEvent(false))
        {
            int rebind = 0;
            Action signal = () =>
            {
                try { changed.Set(); }
                catch (ObjectDisposedException) { }
            };
            Action requestRebind = () =>
            {
                Interlocked.Exchange(ref rebind, 1);
                signal();
            };

            using (var resume = new ZBookLed.ResumeEvents(requestRebind))
            {
                ZBookLed.BindMicKey(signal);
                try
                {
                    var signals = new WaitHandle[] { stop, changed };
                    AudioBinding binding = null;
                    ZBookLed.AudioDevices audio = null;
                    int retryDelay = 1000;
                    try
                    {
                        if (stop.WaitOne(0)) return;
                        audio = new ZBookLed.AudioDevices(requestRebind, FollowWindowsDefaults);
                        binding = new AudioBinding(audio, signal);
                        binding.Sync();

                        while (!stop.WaitOne(0))
                        {
                            try
                            {
                                if (audio == null)
                                    audio = new ZBookLed.AudioDevices(requestRebind, FollowWindowsDefaults);
                                bool needsRebind = Interlocked.Exchange(ref rebind, 0) != 0;
                                if (binding == null || needsRebind)
                                {
                                    if (binding != null) binding.Dispose();
                                    binding = null;
                                    binding = new AudioBinding(audio, signal);
                                }

                                while (Thread.VolatileRead(ref rebind) == 0 && ZBookLed.TakeMicKey())
                                    binding.ToggleMicrophones();
                                if (Thread.VolatileRead(ref rebind) != 0) continue;
                                binding.Sync();
                                retryDelay = 1000;

                                if (WaitHandle.WaitAny(signals) == 0) break;
                            }
                            catch (Exception error)
                            {
                                if (!(error is COMException) && !(error is Win32Exception) &&
                                    !(error is InvalidOperationException)) throw;
                                if (binding != null) binding.Dispose();
                                binding = null;
                                if (error is COMException && audio != null)
                                {
                                    audio.Dispose();
                                    audio = null;
                                }
                                while (ZBookLed.TakeMicKey()) { }
                                // Endpoint or codec can be temporarily unavailable immediately after resume.
                                int wake = WaitHandle.WaitAny(signals, retryDelay);
                                if (wake == 0) break;
                                retryDelay = Math.Min(retryDelay * 2, 16000);
                            }
                        }
                    }
                    finally
                    {
                        if (binding != null) binding.Dispose();
                        if (audio != null) audio.Dispose();
                    }
                }
                finally { ZBookLed.UnbindMicKey(); }
            }
        }
    }

    private sealed class AudioBinding : IDisposable
    {
        private readonly SafeFileHandle driver;
        private readonly ZBookLed.AudioEndpoint speaker;
        private readonly ZBookLed.AudioEndpoint recording, communications;
        private readonly uint speakerLedPin, micLedPin;
        private bool? lastSpeakerMute, lastMicMute;

        public AudioBinding(ZBookLed.AudioDevices audio, Action signal)
        {
            string path = FindInterface();
            string instanceId = ZBookLed.GetInterfaceOwner(path);
            SelectMuteLedPins(instanceId, out speakerLedPin, out micLedPin);
            uint codec = ZBookLed.FindCodec(instanceId);
            driver = ZBookLed.Open(path);
            try
            {
                speaker = audio.OpenCodecEndpoint(0, codec, signal);
                if (FollowWindowsDefaults)
                    audio.OpenDefaultCaptureEndpoints(signal, out recording, out communications);
                else
                {
                    recording = audio.OpenCodecEndpoint(1, codec, signal);
                    if (recording == null)
                        throw new InvalidOperationException("No active recording endpoint belongs to the audio device that owns the LED interface. Check that the built-in microphone is enabled.");
                }
            }
            catch { Dispose(); throw; }
        }

        public void Sync()
        {
            if (speaker != null) SyncLed(speakerLedPin, speaker.GetMute(), ref lastSpeakerMute);
            if (FollowWindowsDefaults || recording != null) SyncLed(micLedPin, AreMicrophonesMuted(), ref lastMicMute);
        }

        public void ToggleMicrophones()
        {
            bool mute = !AreMicrophonesMuted();
            if (recording != null) recording.SetMute(mute);
            if (communications != null) communications.SetMute(mute);
        }

        private bool AreMicrophonesMuted()
        {
            return (recording != null || communications != null) &&
                (recording == null || recording.GetMute()) &&
                (communications == null || communications.GetMute());
        }

        private void SyncLed(uint pin, bool muted, ref bool? previous)
        {
            if (previous == muted) return;
            ZBookLed.Sync(driver, pin, muted);
            previous = muted;
        }

        public void Dispose()
        {
            if (communications != null) communications.Dispose();
            if (recording != null) recording.Dispose();
            if (speaker != null) speaker.Dispose();
            driver.Dispose();
        }
    }
}
