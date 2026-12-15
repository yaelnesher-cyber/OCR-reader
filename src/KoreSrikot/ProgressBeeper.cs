using System.Runtime.InteropServices;

namespace KoreSrikot;

/// <summary>Beeps while a conversion runs. The closer to the end, the faster and higher the beeps,
/// so someone who can't see the screen can hear how far it got.
/// The tone is a short generated WAV played through the normal sound output (Console.Beep is silent on many PCs).</summary>
public sealed class ProgressBeeper : IDisposable
{
    volatile bool running = true;
    double fraction;
    readonly Thread thread;

    public ProgressBeeper()
    {
        thread = new Thread(Loop) { IsBackground = true, Name = "ProgressBeeper" };
        thread.Start();
    }

    /// <summary>0 at the start, 1 when all pages are done.</summary>
    public double Fraction { set => Interlocked.Exchange(ref fraction, Math.Clamp(value, 0, 1)); }

    void Loop()
    {
        while (running)
        {
            double f = Volatile.Read(ref fraction);
            int interval = (int)(2500 - 2100 * f);   // every 2.5 seconds at the start, every 0.4 seconds near the end
            int pitch = (int)(440 + 560 * f);        // rising tone, 440 to 1000 Hz
            Play(pitch, 90);
            for (int waited = 90; waited < interval && running; waited += 50) Thread.Sleep(50);
        }
    }

    const uint SND_SYNC = 0x0000, SND_NODEFAULT = 0x0002, SND_MEMORY = 0x0004;

    [DllImport("winmm.dll", SetLastError = true)]
    static extern bool PlaySound(byte[] sound, IntPtr module, uint flags);

    /// <summary>Plays one tone and waits until it ends. Returns null on success, or the reason it failed (also written to the log).</summary>
    public static string? Play(int frequency, int milliseconds)
    {
        try
        {
            using var wav = Tone(frequency, milliseconds);
            if (PlaySound(wav.ToArray(), IntPtr.Zero, SND_MEMORY | SND_SYNC | SND_NODEFAULT)) return null;
            string why = $"PlaySound failed, Windows error {Marshal.GetLastWin32Error()}";
            Log.Write(why);
            return why;
        }
        catch (Exception ex)
        {
            Log.Write("PlaySound exception: " + ex);
            return ex.Message;
        }
    }

    public static MemoryStream Tone(int frequency, int milliseconds, double volume = 0.35)
    {
        const int rate = 22050;
        int samples = rate * milliseconds / 1000;
        var ms = new MemoryStream();
        var w = new BinaryWriter(ms);
        w.Write("RIFF"u8); w.Write(36 + samples * 2); w.Write("WAVE"u8);
        w.Write("fmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8); w.Write(samples * 2);
        int fade = rate / 200; // 5 ms fade in and out, no clicks
        for (int i = 0; i < samples; i++)
        {
            double env = Math.Min(1.0, Math.Min(i, samples - 1 - i) / (double)fade);
            w.Write((short)(Math.Sin(2 * Math.PI * frequency * i / rate) * env * volume * short.MaxValue));
        }
        w.Flush();
        ms.Position = 0;
        return ms;
    }

    public void Dispose() => running = false;
}
