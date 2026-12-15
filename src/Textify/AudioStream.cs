using System.Runtime.InteropServices;

namespace Textify;

/// <summary>Keeps the sound output open for as long as a conversion runs, and plays beeps into it.
/// Short separate sounds were lost on some PCs: the sound device (often Bluetooth headphones) goes to sleep
/// between beeps and the beginning of each one is swallowed while it wakes up. An open stream keeps it awake.
/// Between beeps the stream carries a very faint noise far below hearing, because some headsets switch off on pure silence.</summary>
public sealed class AudioStream : IDisposable
{
    const int Rate = 22050, BufferSamples = Rate / 20, Buffers = 4; // 50 ms buffers, 200 ms queued
    readonly IntPtr device;
    readonly IntPtr[] headers = new IntPtr[Buffers];
    readonly IntPtr[] data = new IntPtr[Buffers];
    readonly AutoResetEvent done;
    readonly Thread thread;
    readonly object gate = new();
    readonly Random random = new();
    volatile bool stopping;
    int toneFrequency, toneLength, tonePos;
    double toneVolume;

    AudioStream(IntPtr device, AutoResetEvent done)
    {
        this.device = device;
        this.done = done;
        int headerSize = Marshal.SizeOf<WAVEHDR>();
        for (int i = 0; i < Buffers; i++)
        {
            data[i] = Marshal.AllocHGlobal(BufferSamples * 2);
            headers[i] = Marshal.AllocHGlobal(headerSize);
            var h = new WAVEHDR { lpData = data[i], dwBufferLength = BufferSamples * 2 };
            Marshal.StructureToPtr(h, headers[i], false);
            waveOutPrepareHeader(device, headers[i], (uint)headerSize);
        }
        thread = new Thread(Run) { IsBackground = true, Name = "Textify sound", Priority = ThreadPriority.AboveNormal };
        thread.Start();
    }

    /// <summary>Opens the default sound output, or returns null (and writes the reason to the log) if it can't.</summary>
    public static AudioStream? Open()
    {
        try
        {
            var format = new WAVEFORMATEX { wFormatTag = 1, nChannels = 1, nSamplesPerSec = Rate, nAvgBytesPerSec = Rate * 2, nBlockAlign = 2, wBitsPerSample = 16 };
            var evt = new AutoResetEvent(false);
            int r = waveOutOpen(out IntPtr dev, WAVE_MAPPER, ref format, evt.SafeWaitHandle.DangerousGetHandle(), IntPtr.Zero, CALLBACK_EVENT);
            if (r != 0) { Log.Write($"waveOutOpen failed, error {r}"); evt.Dispose(); return null; }
            return new AudioStream(dev, evt);
        }
        catch (Exception ex) { Log.Write("Opening the sound stream failed: " + ex.Message); return null; }
    }

    /// <summary>Plays a tone through the open stream. Returns at once.</summary>
    public void Beep(int frequency, int milliseconds, double volume = 0.35)
    {
        lock (gate)
        {
            toneFrequency = frequency;
            toneLength = Rate * milliseconds / 1000;
            tonePos = 0;
            toneVolume = volume;
        }
    }

    void Run()
    {
        try
        {
            int headerSize = Marshal.SizeOf<WAVEHDR>();
            var samples = new short[BufferSamples];
            // First fill all buffers, then refill each one as soon as the device has finished with it.
            for (int i = 0; i < Buffers && !stopping; i++) Submit(i, samples, headerSize);
            while (!stopping)
            {
                done.WaitOne(100);
                for (int i = 0; i < Buffers && !stopping; i++)
                {
                    var h = Marshal.PtrToStructure<WAVEHDR>(headers[i]);
                    if ((h.dwFlags & WHDR_DONE) != 0) Submit(i, samples, headerSize);
                }
            }
        }
        catch (Exception ex) { Log.Write("Sound stream stopped: " + ex.Message); }
    }

    void Submit(int i, short[] samples, int headerSize)
    {
        lock (gate)
        {
            int fade = Rate / 200; // 5 ms fade in and out, no clicks
            for (int n = 0; n < samples.Length; n++)
            {
                double v;
                if (tonePos < toneLength)
                {
                    double env = Math.Min(1.0, Math.Min(tonePos, toneLength - 1 - tonePos) / (double)fade);
                    v = Math.Sin(2 * Math.PI * toneFrequency * tonePos / Rate) * env * toneVolume * short.MaxValue;
                    tonePos++;
                }
                else v = random.Next(-2, 3); // about -84 dB: inaudible, but not digital silence
                samples[n] = (short)v;
            }
        }
        Marshal.Copy(samples, 0, data[i], samples.Length);
        var h = Marshal.PtrToStructure<WAVEHDR>(headers[i]);
        h.dwFlags &= ~WHDR_DONE;
        Marshal.StructureToPtr(h, headers[i], false);
        int r = waveOutWrite(device, headers[i], (uint)headerSize);
        if (r != 0) { Log.Write($"waveOutWrite failed, error {r}"); stopping = true; }
    }

    public void Dispose()
    {
        stopping = true;
        done.Set();
        thread.Join(1000);
        try
        {
            waveOutReset(device);
            int headerSize = Marshal.SizeOf<WAVEHDR>();
            for (int i = 0; i < Buffers; i++) waveOutUnprepareHeader(device, headers[i], (uint)headerSize);
            waveOutClose(device);
        }
        catch (Exception ex) { Log.Write("Closing the sound stream: " + ex.Message); }
        for (int i = 0; i < Buffers; i++) { Marshal.FreeHGlobal(headers[i]); Marshal.FreeHGlobal(data[i]); }
        done.Dispose();
    }

    const uint WAVE_MAPPER = 0xFFFFFFFF, CALLBACK_EVENT = 0x00050000, WHDR_DONE = 0x00000001;

    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    struct WAVEFORMATEX { public ushort wFormatTag, nChannels; public uint nSamplesPerSec, nAvgBytesPerSec; public ushort nBlockAlign, wBitsPerSample, cbSize; }

    [StructLayout(LayoutKind.Sequential)]
    struct WAVEHDR { public IntPtr lpData; public uint dwBufferLength, dwBytesRecorded; public IntPtr dwUser; public uint dwFlags, dwLoops; public IntPtr lpNext, reserved; }

    [DllImport("winmm.dll")] static extern int waveOutOpen(out IntPtr hwo, uint deviceId, ref WAVEFORMATEX format, IntPtr callback, IntPtr instance, uint flags);
    [DllImport("winmm.dll")] static extern int waveOutPrepareHeader(IntPtr hwo, IntPtr header, uint size);
    [DllImport("winmm.dll")] static extern int waveOutUnprepareHeader(IntPtr hwo, IntPtr header, uint size);
    [DllImport("winmm.dll")] static extern int waveOutWrite(IntPtr hwo, IntPtr header, uint size);
    [DllImport("winmm.dll")] static extern int waveOutReset(IntPtr hwo);
    [DllImport("winmm.dll")] static extern int waveOutClose(IntPtr hwo);
}
