using System;
using System.Runtime.InteropServices;

namespace SkyTrio
{
    // Polled by the main thread. WinMM owns each submitted block until WHDR_DONE.
    internal sealed class WaveOutput : IDisposable
    {
        internal const int Rate = 48000, Frames = 480;
        private const int Blocks = 5, Channels = 2, Bytes = Frames * Channels * sizeof(short);
        private const uint WaveMapper = uint.MaxValue, InvalidHandle = 5;
        private const int Done = 1;

        [StructLayout(LayoutKind.Sequential, Pack = 2)]
        private struct WaveFormat
        {
            public ushort formatTag, channels;
            public uint samplesPerSec, avgBytesPerSec;
            public ushort blockAlign, bitsPerSample, extraSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Header
        {
            public IntPtr data;
            public uint length, recorded;
            public UIntPtr user;
            public uint flags, loops;
            public IntPtr next;
            public UIntPtr reserved;
        }

        private static readonly int HeaderSize = Marshal.SizeOf(typeof(Header));
        private static readonly int FlagsOffset = Marshal.OffsetOf(typeof(Header), nameof(Header.flags)).ToInt32();
        private readonly short[] samples = new short[Frames * Channels];
        private IntPtr device, memory;
        private int prepared, head, pending, generation;
        private bool disposed, pumping;

        internal bool IsOpen { get; private set; }
        internal int QueuedFrames
        {
            get
            {
                if (!IsOpen) return 0;
                while (pending > 0 && (Marshal.ReadInt32(Block(head), FlagsOffset) & Done) != 0)
                {
                    head = (head + 1) % Blocks;
                    pending--;
                }
                return pending * Frames;
            }
        }

        private IntPtr Block(int index) => IntPtr.Add(memory, index * (HeaderSize + Bytes));

        internal bool Open()
        {
            if (IsOpen) return true;
            if (disposed || (device != IntPtr.Zero && !Close())) return false;
            var format = new WaveFormat
            {
                formatTag = 1, channels = Channels, samplesPerSec = Rate,
                avgBytesPerSec = Rate * Channels * sizeof(short),
                blockAlign = Channels * sizeof(short), bitsPerSample = 16
            };
            try
            {
                if (waveOutOpen(out var handle, WaveMapper, ref format, IntPtr.Zero, IntPtr.Zero, 0) != 0)
                    return false;
                device = handle;
                // Headers and PCM must both stay at stable addresses between pumps.
                memory = Marshal.AllocHGlobal(Blocks * (HeaderSize + Bytes));
                for (; prepared < Blocks; prepared++)
                {
                    IntPtr ptr = Block(prepared);
                    var header = new Header { data = IntPtr.Add(ptr, HeaderSize), length = Bytes };
                    Marshal.StructureToPtr(header, ptr, false);
                    if (waveOutPrepareHeader(device, ptr, HeaderSize) != 0) return false;
                }
                return IsOpen = true;
            }
            catch (DllNotFoundException) { return false; }
            catch (EntryPointNotFoundException) { return false; }
            finally { if (!IsOpen) Close(); }
        }

        internal void Pump(Action<short[]> render)
        {
            if (!IsOpen || pumping) return;
            int free = Blocks - QueuedFrames / Frames;
            int current = generation;
            pumping = true;
            try
            {
                for (int i = 0; i < free; i++)
                {
                    Array.Clear(samples, 0, samples.Length);
                    render(samples);
                    if (generation != current) return; // Flush or Dispose inside the renderer.
                    IntPtr ptr = Block((head + pending) % Blocks);
                    Marshal.Copy(samples, 0, IntPtr.Add(ptr, HeaderSize), samples.Length);
                    if (waveOutWrite(device, ptr, HeaderSize) != 0)
                    {
                        Close();
                        return;
                    }
                    pending++;
                }
            }
            finally { pumping = false; }
        }

        internal void Flush()
        {
            if (!IsOpen) return;
            generation++;
            if (waveOutReset(device) != 0) Close();
            head = pending = 0;
        }

        private bool Close()
        {
            IsOpen = false;
            generation++;
            head = pending = 0;
            if (device != IntPtr.Zero)
            {
                // Reset returns pending buffers. If a driver still owns one,
                // retain its storage and retry on the next Open or Dispose.
                waveOutReset(device);
                while (prepared > 0)
                {
                    uint result = waveOutUnprepareHeader(device, Block(prepared - 1), HeaderSize);
                    if (result != 0 && result != InvalidHandle) return false;
                    prepared--;
                }
                uint status = waveOutClose(device);
                if (status != 0 && status != InvalidHandle) return false;
                device = IntPtr.Zero;
            }
            if (memory != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(memory);
                memory = IntPtr.Zero;
            }
            return true;
        }

        public void Dispose()
        {
            disposed = true;
            if (Close()) GC.SuppressFinalize(this);
        }

        ~WaveOutput()
        {
            try { Close(); }
            catch { } // Native libraries can be unavailable during runtime shutdown.
        }

        [DllImport("winmm.dll", ExactSpelling = true)]
        private static extern uint waveOutOpen(out IntPtr device, uint id, ref WaveFormat format,
            IntPtr callback, IntPtr instance, uint flags);
        [DllImport("winmm.dll", ExactSpelling = true)]
        private static extern uint waveOutPrepareHeader(IntPtr device, IntPtr header, int size);
        [DllImport("winmm.dll", ExactSpelling = true)]
        private static extern uint waveOutWrite(IntPtr device, IntPtr header, int size);
        [DllImport("winmm.dll", ExactSpelling = true)]
        private static extern uint waveOutReset(IntPtr device);
        [DllImport("winmm.dll", ExactSpelling = true)]
        private static extern uint waveOutUnprepareHeader(IntPtr device, IntPtr header, int size);
        [DllImport("winmm.dll", ExactSpelling = true)]
        private static extern uint waveOutClose(IntPtr device);
    }
}
