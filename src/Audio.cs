using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace SampCheck
{
    /// <summary>Low-latency output to the default Windows playback device (WASAPI, shared mode).</summary>
    public class AudioOut : IDisposable
    {
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        class DeviceEnumerator { }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceEnumerator
        {
            void EnumAudioEndpoints(int flow, int mask, out IntPtr devices);
            void GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDevice
        {
            void Activate(ref Guid iid, int context, IntPtr args, [MarshalAs(UnmanagedType.IUnknown)] out object obj);
            void OpenPropertyStore(int access, out IPropertyStore store);
            void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        }

        [StructLayout(LayoutKind.Sequential, Pack = 4)] struct PropertyKey { public Guid Group; public int Id; }
        [StructLayout(LayoutKind.Sequential)] struct Variant { public short Type, A, B, C; public IntPtr Value, More; }

        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPropertyStore
        {
            void GetCount(); void GetAt();
            void GetValue(ref PropertyKey key, out Variant value);
        }

        [DllImport("ole32.dll")] static extern int PropVariantClear(ref Variant value);

        [ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioClient
        {
            void Initialize(int mode, uint flags, long buffer, long period, IntPtr format, IntPtr session);
            void GetBufferSize(out int frames);
            void GetStreamLatency(out long latency);
            void GetCurrentPadding(out int frames);
            void IsFormatSupported(int mode, IntPtr format, out IntPtr closest);
            void GetMixFormat(out IntPtr format);
            void GetDevicePeriod(out long normal, out long minimum);
            void Start();
            void Stop();
            void Reset();
            void SetEventHandle(IntPtr handle);
            void GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object service);
        }

        [ComImport, Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioRenderClient
        {
            void GetBuffer(int frames, out IntPtr data);
            void ReleaseBuffer(int frames, int flags);
        }

        [DllImport("avrt.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr AvSetMmThreadCharacteristics(string task, ref int index);

        readonly Engine engine;
        readonly Thread thread;
        volatile bool stop;
        volatile string status = "Starting audio", problem = "";

        /// <summary>The device, its sample rate and the buffer.</summary>
        public string Status { get { return status; } }
        /// <summary>Why there is no output, or empty.</summary>
        public string Problem { get { return problem; } }

        public AudioOut(Engine engine)
        {
            this.engine = engine;
            thread = new Thread(Run) { IsBackground = true, Priority = ThreadPriority.Highest, Name = "Audio" };
            thread.Start();
        }

        public void Dispose() { stop = true; thread.Join(1000); }

        void Run()
        {
            int index = 0;
            AvSetMmThreadCharacteristics("Pro Audio", ref index);
            // If the device is unplugged or changed, pick up the new default one.
            while (!stop)
            {
                try { Play(); }
                catch (Exception e) { status = "No output, retrying"; problem = e.Message.Trim(); }
                for (int i = 0; i < 10 && !stop; i++) Thread.Sleep(50);
            }
        }

        static string DefaultId(IMMDeviceEnumerator devices, out IMMDevice device)
        {
            devices.GetDefaultAudioEndpoint(0, 0, out device);
            string id;
            device.GetId(out id);
            return id;
        }

        // As Windows shows it, such as "Speakers (USB Audio)".
        static string NameOf(IMMDevice device)
        {
            try
            {
                IPropertyStore store; Variant v;
                device.OpenPropertyStore(0, out store);
                var key = new PropertyKey { Group = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), Id = 14 };
                store.GetValue(ref key, out v);
                string name = v.Type == 31 ? Marshal.PtrToStringUni(v.Value) : null;
                PropVariantClear(ref v);
                Marshal.ReleaseComObject(store);
                if (!string.IsNullOrEmpty(name)) return name.Length > 45 ? name.Substring(0, 44) + "\u2026" : name;
            }
            catch (Exception) { }       // the sound matters more than the name
            return "Default device";
        }

        unsafe void Play()
        {
            var devices = (IMMDeviceEnumerator)new DeviceEnumerator();
            IMMDevice device;
            string id = DefaultId(devices, out device);
            Guid clientId = typeof(IAudioClient).GUID, renderId = typeof(IAudioRenderClient).GUID;
            object o;
            device.Activate(ref clientId, 23, IntPtr.Zero, out o);
            var client = (IAudioClient)o;

            IntPtr mix;
            client.GetMixFormat(out mix);
            int rate = Marshal.ReadInt32(mix, 4);
            Marshal.FreeCoTaskMem(mix);

            // Stereo float at the device's own rate. Windows maps it to the speaker layout.
            IntPtr format = Marshal.AllocHGlobal(18);
            using (var ready = new AutoResetEvent(false))
            {
                try
                {
                    Marshal.WriteInt16(format, 0, 3); Marshal.WriteInt16(format, 2, 2);
                    Marshal.WriteInt32(format, 4, rate); Marshal.WriteInt32(format, 8, rate * 8);
                    Marshal.WriteInt16(format, 12, 8); Marshal.WriteInt16(format, 14, 32); Marshal.WriteInt16(format, 16, 0);
                    client.Initialize(0, 0x80000000 | 0x08000000 | 0x00040000, 200000, 0, format, IntPtr.Zero);
                }
                finally { Marshal.FreeHGlobal(format); }
                client.SetEventHandle(ready.SafeWaitHandle.DangerousGetHandle());
                int size;
                client.GetBufferSize(out size);
                client.GetService(ref renderId, out o);
                var render = (IAudioRenderClient)o;
                client.Start();
                problem = "";
                status = NameOf(device) + ", " + rate.ToString("N0") + " Hz, " + (size * 1000.0 / rate).ToString("0") + " ms buffer";
                try
                {
                    DateTime check = DateTime.UtcNow.AddSeconds(1);
                    while (!stop)
                    {
                        if (!ready.WaitOne(2000)) throw new Exception("device stopped responding");
                        int used;
                        client.GetCurrentPadding(out used);
                        if (size > used)
                        {
                            IntPtr data;
                            render.GetBuffer(size - used, out data);
                            engine.Render((float*)data, size - used, rate);
                            render.ReleaseBuffer(size - used, 0);
                        }
                        if (DateTime.UtcNow > check)
                        {
                            check = DateTime.UtcNow.AddSeconds(1);
                            IMMDevice now;
                            if (DefaultId(devices, out now) != id) break;
                        }
                    }
                }
                finally { try { client.Stop(); } catch { } Marshal.ReleaseComObject(render); Marshal.ReleaseComObject(client); }
            }
        }
    }
}
