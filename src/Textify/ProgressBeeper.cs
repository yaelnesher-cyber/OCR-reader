using System.Runtime.InteropServices;

namespace Textify;

/// <summary>Beeps while a conversion runs. The closer to the end, the faster and higher the beeps,
/// so someone who can't see the screen can hear how far it got.
/// The tone is a short generated WAV played through the normal sound output (Console.Beep is silent on many PCs).</summary>
public sealed class ProgressBeeper : IDisposable
{
    // Played from a WinForms timer on the window's own thread: the sound test in settings (played from that thread)
    // was the only thing Yael could hear reliably; tones from a background thread came and went.
    readonly System.Windows.Forms.Timer timer = new();
    readonly Func<bool> enabled;
    double fraction;
    byte[]? current; // the buffer must stay alive while an async sound plays
    readonly AudioStream? stream = AudioStream.Open(); // keeps the sound device awake; null means fall back to PlaySound

    /// <param name="enabled">Checked before every beep, so the mute button works in the middle of a conversion.</param>
    public ProgressBeeper(Func<bool> enabled)
    {
        this.enabled = enabled;
        timer.Tick += (_, _) => Beep();
        timer.Interval = 2500;
        timer.Start();
        Beep();
    }

    /// <summary>0 at the start, 1 when all pages are done.</summary>
    public double Fraction { set => fraction = Math.Clamp(value, 0, 1); }

    void Beep()
    {
        timer.Interval = (int)(2500 - 2100 * fraction);   // every 2.5 seconds at the start, every 0.4 seconds near the end
        if (!enabled()) return;
        int pitch = (int)(440 + 560 * fraction);           // rising tone, 440 to 1000 Hz
        if (stream != null) { stream.Beep(pitch, 90); return; }
        try
        {
            using var wav = Tone(pitch, 90);
            current = wav.ToArray();
            if (!PlaySound(current, IntPtr.Zero, SND_MEMORY | SND_ASYNC | SND_NODEFAULT))
                Log.Write($"PlaySound (beep) failed, Windows error {Marshal.GetLastWin32Error()}");
        }
        catch (Exception ex) { Log.Write("Beep exception: " + ex.Message); }
    }

    public void Dispose()
    {
        timer.Stop();
        timer.Dispose();
        stream?.Dispose();
    }

    /// <summary>Plays a silent sample once at start-up, so the sound system is ready before the first beep.</summary>
    public static void WarmUp()
    {
        try
        {
            using var wav = Tone(440, 30, volume: 0);
            PlaySound(wav.ToArray(), IntPtr.Zero, SND_MEMORY | SND_SYNC | SND_NODEFAULT);
        }
        catch (Exception ex) { Log.Write("Sound warm-up failed: " + ex.Message); }
    }

    const uint SND_SYNC = 0x0000, SND_ASYNC = 0x0001, SND_NODEFAULT = 0x0002, SND_MEMORY = 0x0004;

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

}
