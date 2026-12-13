using System.Runtime.InteropServices;

namespace MyNotch.Core;

/// <summary>
/// Запись с микрофона через waveIn (есть в любой Windows): 16 кГц, моно, 16 бит — именно так звук ждут сервисы распознавания.
/// Кадры по 100 мс отдаются событием <see cref="Frame"/> из фонового потока.
/// </summary>
public sealed class MicRecorder : IDisposable
{
    [StructLayout(LayoutKind.Sequential)] struct WAVEFORMATEX { public ushort wFormatTag, nChannels; public uint nSamplesPerSec, nAvgBytesPerSec; public ushort nBlockAlign, wBitsPerSample, cbSize; }
    [StructLayout(LayoutKind.Sequential)] struct WAVEHDR { public IntPtr lpData; public uint dwBufferLength, dwBytesRecorded; public IntPtr dwUser; public uint dwFlags, dwLoops; public IntPtr lpNext, reserved; }
    [DllImport("winmm.dll")] static extern int waveInOpen(out IntPtr h, uint dev, ref WAVEFORMATEX fmt, IntPtr cb, IntPtr inst, uint flags);
    [DllImport("winmm.dll")] static extern int waveInPrepareHeader(IntPtr h, IntPtr hdr, int size);
    [DllImport("winmm.dll")] static extern int waveInUnprepareHeader(IntPtr h, IntPtr hdr, int size);
    [DllImport("winmm.dll")] static extern int waveInAddBuffer(IntPtr h, IntPtr hdr, int size);
    [DllImport("winmm.dll")] static extern int waveInStart(IntPtr h);
    [DllImport("winmm.dll")] static extern int waveInReset(IntPtr h);
    [DllImport("winmm.dll")] static extern int waveInClose(IntPtr h);

    public const int Rate = 16000;
    const int FrameBytes = Rate / 10 * 2;      // 100 мс
    const int Buffers = 6;

    /// <summary>Новый кадр 100 мс (PCM 16 бит) и его громкость 0…1.</summary>
    public event Action<byte[], float> Frame;

    IntPtr h;
    readonly IntPtr[] hdrs = new IntPtr[Buffers];
    readonly IntPtr[] data = new IntPtr[Buffers];
    Thread thread;
    volatile bool running;
    public bool Running => running;
    public string Error { get; private set; }

    public bool Start()
    {
        if (running) return true;
        var fmt = new WAVEFORMATEX { wFormatTag = 1, nChannels = 1, nSamplesPerSec = Rate, wBitsPerSample = 16, nBlockAlign = 2, nAvgBytesPerSec = Rate * 2 };
        int r = waveInOpen(out h, 0xFFFFFFFF, ref fmt, IntPtr.Zero, IntPtr.Zero, 0);
        if (r != 0) { Error = "микрофон не открылся (код " + r + ")"; return false; }
        int hs = Marshal.SizeOf<WAVEHDR>();
        for (int i = 0; i < Buffers; i++)
        {
            data[i] = Marshal.AllocHGlobal(FrameBytes);
            hdrs[i] = Marshal.AllocHGlobal(hs);
            Marshal.StructureToPtr(new WAVEHDR { lpData = data[i], dwBufferLength = FrameBytes }, hdrs[i], false);
            waveInPrepareHeader(h, hdrs[i], hs);
            waveInAddBuffer(h, hdrs[i], hs);
        }
        waveInStart(h);
        running = true;
        thread = new Thread(Loop) { IsBackground = true, Name = "Floe mic", Priority = ThreadPriority.AboveNormal };
        thread.Start();
        return true;
    }

    void Loop()
    {
        int hs = Marshal.SizeOf<WAVEHDR>();
        int next = 0;
        while (running)
        {
            var hd = Marshal.PtrToStructure<WAVEHDR>(hdrs[next]);
            if ((hd.dwFlags & 1) == 0) { Thread.Sleep(8); continue; }   // WHDR_DONE ещё нет
            int n = (int)hd.dwBytesRecorded;
            if (n > 0)
            {
                var buf = new byte[n];
                Marshal.Copy(data[next], buf, 0, n);
                float lvl = Level(buf);
                try { Frame?.Invoke(buf, lvl); } catch (Exception ex) { Log.Write(ex); }
            }
            if (!running) break;
            hd.dwFlags &= ~1u; hd.dwBytesRecorded = 0;
            Marshal.StructureToPtr(hd, hdrs[next], false);
            waveInAddBuffer(h, hdrs[next], hs);
            next = (next + 1) % Buffers;
        }
    }

    /// <summary>Громкость кадра (среднеквадратичная), 0…1.</summary>
    public static float Level(byte[] pcm)
    {
        double sum = 0; int n = pcm.Length / 2;
        for (int i = 0; i < n; i++) { short s = (short)(pcm[i * 2] | (pcm[i * 2 + 1] << 8)); sum += (double)s * s; }
        return n == 0 ? 0 : (float)(Math.Sqrt(sum / n) / 32768.0);
    }

    public void Stop()
    {
        if (!running) return;
        running = false;
        thread?.Join(500);
        waveInReset(h);
        int hs = Marshal.SizeOf<WAVEHDR>();
        for (int i = 0; i < Buffers; i++)
        {
            waveInUnprepareHeader(h, hdrs[i], hs);
            Marshal.FreeHGlobal(hdrs[i]); Marshal.FreeHGlobal(data[i]);
        }
        waveInClose(h);
        h = IntPtr.Zero;
    }

    public void Dispose() => Stop();

    /// <summary>PCM → файл WAV в памяти.</summary>
    public static byte[] Wav(byte[] pcm)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write("RIFF"u8.ToArray()); w.Write(36 + pcm.Length); w.Write("WAVE"u8.ToArray());
        w.Write("fmt "u8.ToArray()); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8.ToArray()); w.Write(pcm.Length); w.Write(pcm);
        w.Flush();
        return ms.ToArray();
    }
}
