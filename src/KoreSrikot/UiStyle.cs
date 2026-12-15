namespace KoreSrikot;

/// <summary>Large coloured button that draws its own text, so the text stays readable in every state
/// (Windows draws disabled text in dark grey, which was unreadable on dark colours).
/// Enabled: white bold text on a strong colour. Disabled: near-black text on light grey.
/// Focused: thick yellow frame. In Windows high contrast mode the normal system button is used.</summary>
public class ColorButton : Button
{
    static readonly Color FocusFrame = Color.FromArgb(255, 210, 0);
    static readonly Color DisabledBack = Color.FromArgb(215, 215, 215);
    static readonly Color DisabledText = Color.FromArgb(30, 30, 30);
    Color color = SystemColors.Control;
    bool custom;

    public void Style(Color back, float fontSize)
    {
        color = back;
        AutoSize = true;
        Font = new Font("Arial", fontSize, FontStyle.Bold);
        Padding = new Padding(18, 10, 18, 10);
        Margin = new Padding(8);
        MinimumSize = new Size(0, (int)(fontSize * 3.2));
        custom = !SystemInformation.HighContrast;
        if (custom)
        {
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
        }
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (!custom) { base.OnPaint(e); return; }
        var g = e.Graphics;
        var rect = ClientRectangle;
        Color back = Enabled ? color : DisabledBack;
        Color fore = Enabled ? Color.White : DisabledText;
        using (var brush = new SolidBrush(back)) g.FillRectangle(brush, rect);
        if (Focused)
            using (var pen = new Pen(FocusFrame, 6)) g.DrawRectangle(pen, 3, 3, rect.Width - 6, rect.Height - 6);
        else if (!Enabled)
            using (var pen = new Pen(Color.FromArgb(120, 120, 120), 2)) g.DrawRectangle(pen, 1, 1, rect.Width - 2, rect.Height - 2);
        var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak;
        if (RightToLeft == RightToLeft.Yes) flags |= TextFormatFlags.RightToLeft;
        if (!ShowKeyboardCues) flags |= TextFormatFlags.HidePrefix;
        TextRenderer.DrawText(g, Text, Font, rect, fore, flags);
    }

    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
}

public static class UiStyle
{
    // All colours give white text a contrast ratio above 6:1.
    public static readonly Color Blue = Color.FromArgb(0, 74, 153);
    public static readonly Color Green = Color.FromArgb(18, 102, 40);
    public static readonly Color Purple = Color.FromArgb(94, 36, 145);
    public static readonly Color Teal = Color.FromArgb(0, 94, 90);
    public static readonly Color Red = Color.FromArgb(170, 28, 22);
    public static readonly Color Gray = Color.FromArgb(55, 55, 55);
}
