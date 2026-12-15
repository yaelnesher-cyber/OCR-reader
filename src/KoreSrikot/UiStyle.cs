namespace KoreSrikot;

/// <summary>Large, high-contrast coloured buttons with a thick yellow frame when focused. Falls back to system colours in Windows high contrast mode.</summary>
public static class UiStyle
{
    public static readonly Color Blue = Color.FromArgb(11, 92, 173);
    public static readonly Color Green = Color.FromArgb(30, 123, 52);
    public static readonly Color Purple = Color.FromArgb(107, 47, 160);
    public static readonly Color Teal = Color.FromArgb(0, 112, 107);
    public static readonly Color Red = Color.FromArgb(179, 38, 30);
    public static readonly Color Gray = Color.FromArgb(68, 68, 68);
    static readonly Color FocusFrame = Color.FromArgb(255, 210, 0);

    public static void Button(Button b, Color back, float fontSize)
    {
        b.AutoSize = true;
        b.Font = new Font("Arial", fontSize, FontStyle.Bold);
        b.Padding = new Padding(18, 10, 18, 10);
        b.Margin = new Padding(8);
        b.MinimumSize = new Size(0, (int)(fontSize * 3.2));
        if (SystemInformation.HighContrast) return;

        b.FlatStyle = FlatStyle.Flat;
        b.UseVisualStyleBackColor = false;
        b.BackColor = back;
        b.ForeColor = Color.White;
        b.FlatAppearance.BorderSize = 4;
        b.FlatAppearance.BorderColor = back;
        b.FlatAppearance.MouseOverBackColor = ControlPaint.Dark(back, 0.1f);
        b.GotFocus += (_, _) => b.FlatAppearance.BorderColor = FocusFrame;
        b.LostFocus += (_, _) => b.FlatAppearance.BorderColor = back;
        b.EnabledChanged += (_, _) => b.BackColor = b.Enabled ? back : Color.FromArgb(160, 160, 160);
    }
}
