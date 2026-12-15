namespace KoreSrikot;

/// <summary>Beeps while a conversion runs. The closer to the end, the faster and higher the beeps,
/// so someone who can't see the screen can hear how far it got.</summary>
public sealed class ProgressBeeper : IDisposable
{
    volatile bool running;
    double fraction;
    readonly Thread thread;

    public ProgressBeeper()
    {
        running = true;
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
            try { Console.Beep(pitch, 70); } catch { }
            for (int waited = 0; waited < interval && running; waited += 50) Thread.Sleep(50);
        }
    }

    public void Dispose() => running = false;
}
