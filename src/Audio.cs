using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace SampCheck
{
    /// <summary>A playback device, by the id Windows gives it.</summary>
    public class Output
    {
        public string Id, Name;
        public override string ToString() { return Name; }
    }

    /// <summary>Low-latency output to a Windows playback device (WASAPI, shared mode).</summary>
    public class AudioOut : IDisposable
    {
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        class DeviceEnumerator { }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceEnumerator
        {
            void EnumAudioEndpoints(int flow, int mask, out IMMDeviceCollection devices);
            void GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
            void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
        }

        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceCollection
        {
            void GetCount(out int count);
            void Item(int index, out IMMDevice device);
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
        volatile string status = "Starting audio", problem = "", pick = "", normal = "";
        volatile Output[] outputs = new Output[0];

        /// <summary>The playback devices that are connected.</summary>
        public Output[] Outputs { get { return outputs; } }
        /// <summary>The id of the Windows default, or empty if there is none.</summary>
        public string Default { get { return normal; } }
        /// <summary>The id of the device to use, or empty for the Windows default, which also stands in while the picked one is gone.</summary>
        public string Pick { get { return pick; } set { pick = value; } }

        /// <summary>The sample rate and the buffer.</summary>
        public string Status { get { return status; } }
        /// <summary>Why there is no output, or empty.</summary>
        public string Problem { get { return problem; } }

        public AudioOut(Engine engine)
        {
            this.engine = engine;
            thread = new Thread(Run) { IsBackground = true, Priority = ThreadPriority.Highest, Name = "Audio" };
        }

        public void Start() { thread.Start(); }

        public void Dispose() { stop = true; thread.Join(1000); }

        void Run()
        {
            int index = 0;
            AvSetMmThreadCharacteristics("Pro Audio", ref index);
            try { Look((IMMDeviceEnumerator)new DeviceEnumerator()); } catch (Exception) { }        // the watcher tries again
            new Thread(Watch) { IsBackground = true, Name = "Playback devices" }.Start();
            while (!stop)
            {
                try { Play(); continue; }       // it only returns to move to another device
                catch (Exception e) { status = "No output, retrying"; problem = e.Message.Trim(); }
                for (int i = 0; i < 10 && !stop; i++) Thread.Sleep(50);
            }
        }

        // Keeps up with devices that come and go. On its own thread, as asking for their names could hold up the sound.
        void Watch()
        {
            IMMDeviceEnumerator devices = null;
            while (!stop)
            {
                for (int i = 0; i < 20 && !stop; i++) Thread.Sleep(50);
                try { Look(devices = devices ?? (IMMDeviceEnumerator)new DeviceEnumerator()); } catch (Exception) { devices = null; }
            }
        }

        void Look(IMMDeviceEnumerator devices)
        {
            IMMDeviceCollection all;
            devices.EnumAudioEndpoints(0, 1, out all);      // for playback, and connected
            int count;
            all.GetCount(out count);
            var found = new Output[count];
            for (int i = 0; i < count; i++)
            {
                IMMDevice device;
                all.Item(i, out device);
                found[i] = new Output();
                device.GetId(out found[i].Id);
                found[i].Name = NameOf(device);
                Marshal.ReleaseComObject(device);
            }
            Marshal.ReleaseComObject(all);
            string id = "";
            try
            {
                IMMDevice device;
                devices.GetDefaultAudioEndpoint(0, 0, out device);
                device.GetId(out id);
                Marshal.ReleaseComObject(device);
            }
            catch (COMException) { }        // there is none
            outputs = found;
            normal = id;
        }

        /// <summary>The device to play through: the picked one while it is there, or else the Windows default.</summary>
        public static string Target(string pick, string normal, Output[] outputs)
        {
            foreach (Output o in outputs) if (o.Id == pick) return pick;
            return normal;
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
                if (!string.IsNullOrEmpty(name)) return name;
            }
            catch (Exception) { }       // the sound matters more than the name
            return "Unknown device";
        }

        unsafe void Play()
        {
            var devices = (IMMDeviceEnumerator)new DeviceEnumerator();
            string id = Target(pick, normal, outputs);
            if (id == "") throw new Exception("there is no playback device");
            IMMDevice device;
            devices.GetDevice(id, out device);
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
                status = rate.ToString("N0") + " Hz, " + (size * 1000.0 / rate).ToString("0") + " ms buffer";
                try
                {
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
                        if (Target(pick, normal, outputs) != id) break;
                    }
                }
                finally { try { client.Stop(); } catch { } Marshal.ReleaseComObject(render); Marshal.ReleaseComObject(client); }
            }
        }
    }
}
