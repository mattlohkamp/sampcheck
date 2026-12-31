using System;
using System.IO;
using System.Runtime.InteropServices;

namespace SampCheck
{
    /// <summary>Decodes whatever Windows itself can play (MP3, FLAC, AAC, WMA), using Media Foundation.</summary>
    public static class MediaFile
    {
        // Only the methods in use have real signatures. The others hold their place in the interface.
        [ComImport, Guid("44AE0FA8-EA31-4109-8D2E-4CAE4997C555"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMFMediaType
        {
            void GetItem(); void GetItemType(); void CompareItem(); void Compare();
            void GetUINT32(ref Guid key, out int value);
            void GetUINT64(); void GetDouble(); void GetGUID(); void GetStringLength(); void GetString(); void GetAllocatedString();
            void GetBlobSize(); void GetBlob(); void GetAllocatedBlob(); void GetUnknown(); void SetItem(); void DeleteItem(); void DeleteAllItems();
            void SetUINT32(); void SetUINT64(); void SetDouble();
            void SetGUID(ref Guid key, ref Guid value);
        }

        [ComImport, Guid("2CD2D921-C447-44A7-A13C-4ADABFC247E3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMFAttributes
        {
            void GetItem(); void GetItemType(); void CompareItem(); void Compare(); void GetUINT32(); void GetUINT64(); void GetDouble(); void GetGUID();
            void GetStringLength(); void GetString(); void GetAllocatedString(); void GetBlobSize(); void GetBlob(); void GetAllocatedBlob(); void GetUnknown();
            void SetItem(); void DeleteItem(); void DeleteAllItems(); void SetUINT32(); void SetUINT64(); void SetDouble(); void SetGUID();
            void SetString(ref Guid key, [MarshalAs(UnmanagedType.LPWStr)] string value);
        }

        [ComImport, Guid("70AE66F2-C809-4E4F-8915-BDCB406B7993"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMFSourceReader
        {
            void GetStreamSelection();
            void SetStreamSelection(uint stream, bool on);
            void GetNativeMediaType();
            void GetCurrentMediaType(uint stream, out IMFMediaType type);
            void SetCurrentMediaType(uint stream, IntPtr reserved, IMFMediaType type);
            void SetCurrentPosition();
            void ReadSample(uint stream, int control, out int actual, out int flags, out long time, out IMFSample sample);
        }

        [ComImport, Guid("C40A00F2-B93A-4D80-AE8C-5A1C634F58E4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMFSample
        {
            void GetItem(); void GetItemType(); void CompareItem(); void Compare(); void GetUINT32(); void GetUINT64(); void GetDouble(); void GetGUID();
            void GetStringLength(); void GetString(); void GetAllocatedString(); void GetBlobSize(); void GetBlob(); void GetAllocatedBlob(); void GetUnknown();
            void SetItem(); void DeleteItem(); void DeleteAllItems(); void SetUINT32(); void SetUINT64(); void SetDouble(); void SetGUID(); void SetString();
            void SetBlob(); void SetUnknown(); void LockStore(); void UnlockStore(); void GetCount(); void GetItemByIndex(); void CopyAllItems();
            void GetSampleFlags(); void SetSampleFlags(); void GetSampleTime(); void SetSampleTime(); void GetSampleDuration(); void SetSampleDuration();
            void GetBufferCount(); void GetBufferByIndex();
            void ConvertToContiguousBuffer(out IMFMediaBuffer buffer);
        }

        [ComImport, Guid("045FA593-8799-42B8-BC8D-8968C6453507"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMFMediaBuffer
        {
            void Lock(out IntPtr data, out int max, out int length);
            void Unlock();
        }

        [DllImport("mfplat.dll", PreserveSig = false)] static extern void MFStartup(int version, int flags);
        [DllImport("mfplat.dll", PreserveSig = false)] static extern void MFCreateMediaType(out IMFMediaType type);
        [DllImport("mfplat.dll", PreserveSig = false)] static extern void MFCreateMFByteStreamOnStream(IntPtr stream, [MarshalAs(UnmanagedType.IUnknown)] out object bytes);
        [DllImport("mfreadwrite.dll", PreserveSig = false)] static extern void MFCreateSourceReaderFromByteStream([MarshalAs(UnmanagedType.IUnknown)] object bytes, IntPtr attributes, out IMFSourceReader reader);
        [DllImport("shlwapi.dll")] static extern IntPtr SHCreateMemStream(byte[] data, int length);

        static readonly object gate = new object();
        static bool started;

        const uint AllStreams = 0xFFFFFFFE, FirstAudio = 0xFFFFFFFD;

        /// <summary>Decodes a file that has been read already, because Windows would keep the file itself in use. The path is only a hint of the format.
        /// Returns the left side of a stereo file and gives its right side too. Anything else comes back mixed to mono, and right is null.</summary>
        public static unsafe float[] Decode(byte[] file, string path, Func<bool> cancelled, out float[] right, out int rate, out int channels)
        {
            IMFSourceReader reader = null; object bytes = null; IntPtr stream = IntPtr.Zero;
            right = null;
            try
            {
                lock (gate) if (!started) { MFStartup(0x20070, 0); started = true; }
                stream = SHCreateMemStream(file, file.Length);
                if (stream == IntPtr.Zero) throw new OutOfMemoryException();
                MFCreateMFByteStreamOnStream(stream, out bytes);
                Guid name = new Guid("FC358288-3CB6-460C-A424-B6681260375A");
                ((IMFAttributes)bytes).SetString(ref name, path);
                MFCreateSourceReaderFromByteStream(bytes, IntPtr.Zero, out reader);
                Guid major = new Guid("48EBA18E-F8C9-4687-BF11-0A74C9F96A8F"), sub = new Guid("F7E34C9A-42E8-4714-B74B-CB29D72C35E5"),
                    audio = new Guid("73647561-0000-0010-8000-00AA00389B71"), pcmFloat = new Guid("00000003-0000-0010-8000-00AA00389B71"),
                    channelKey = new Guid("37E48BF5-645E-4C5B-89DE-ADA9E29B696A"), rateKey = new Guid("5FAEEAE7-0290-4C31-9E8A-C534F68D9DBA");
                IMFMediaType type;
                MFCreateMediaType(out type);
                type.SetGUID(ref major, ref audio);
                type.SetGUID(ref sub, ref pcmFloat);
                reader.SetStreamSelection(AllStreams, false);       // skips cover art and video
                reader.SetStreamSelection(FirstAudio, true);
                reader.SetCurrentMediaType(FirstAudio, IntPtr.Zero, type);
                reader.GetCurrentMediaType(FirstAudio, out type);
                type.GetUINT32(ref channelKey, out channels);
                type.GetUINT32(ref rateKey, out rate);
                if (channels < 1 || rate < 1) throw new InvalidDataException("No usable audio in this file.");

                float[] left = new float[1 << 16], other = null;
                int n = 0;
                while (true)
                {
                    if (cancelled != null && cancelled()) throw new OperationCanceledException();
                    int actual, flags; long time; IMFSample sample;
                    reader.ReadSample(FirstAudio, 0, out actual, out flags, out time, out sample);
                    if ((flags & 0x20) != 0)
                    {
                        // Some decoders only settle on a format with the first sound they give.
                        int newRate, newChannels;
                        reader.GetCurrentMediaType(FirstAudio, out type);
                        type.GetUINT32(ref channelKey, out newChannels);
                        type.GetUINT32(ref rateKey, out newRate);
                        if (newChannels < 1 || newRate < 1 || (n > 0 && (newChannels != channels || newRate != rate))) break;
                        channels = newChannels; rate = newRate;
                    }
                    if (sample != null)
                    {
                        IMFMediaBuffer buffer;
                        sample.ConvertToContiguousBuffer(out buffer);
                        IntPtr data; int max, length;
                        buffer.Lock(out data, out max, out length);
                        try
                        {
                            int frames = length / 4 / channels;
                            if (n + (long)frames > Wave.MaxSamples) throw new InvalidDataException(Wave.TooLong);
                            while (left.Length < n + frames) Array.Resize(ref left, left.Length * 2);
                            if (channels == 2 && (other == null || other.Length < left.Length)) Array.Resize(ref other, left.Length);
                            var p = (float*)data;
                            if (channels == 2) for (int i = 0; i < frames; i++) { left[n] = *p++; other[n++] = *p++; }
                            else for (int i = 0; i < frames; i++) { float sum = 0; for (int c = 0; c < channels; c++) sum += *p++; left[n++] = sum / channels; }
                        }
                        finally { buffer.Unlock(); }
                        Marshal.ReleaseComObject(buffer);
                        Marshal.ReleaseComObject(sample);
                    }
                    if ((flags & 3) != 0) break;      // error or end of stream
                }
                Array.Resize(ref left, n);
                if (other != null) Array.Resize(ref other, n);
                right = other;
                return left;
            }
            catch (DllNotFoundException) { throw new InvalidDataException("This format needs Windows' free Media Feature Pack. Get it in Settings, under Optional features, then restart."); }
            catch (COMException e)
            {
                throw new InvalidDataException("Windows can't decode this file (0x" + e.ErrorCode.ToString("X8") + "). It may be damaged or not really audio.");
            }
            finally
            {
                if (reader != null) Marshal.ReleaseComObject(reader);
                if (bytes != null) Marshal.ReleaseComObject(bytes);
                if (stream != IntPtr.Zero) Marshal.Release(stream);
            }
        }
    }
}
