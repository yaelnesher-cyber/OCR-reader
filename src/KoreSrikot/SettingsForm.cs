using System.Diagnostics;

namespace KoreSrikot;

public class SettingsForm : Form
{
    readonly Settings settings;
    readonly RadioButton geminiRadio = new() { Text = "&Gemini של גוגל: חינם, עם הגבלת קצב", AutoSize = true };
    readonly RadioButton claudeRadio = new() { Text = "&Claude: בתשלום לפי עמוד, הכי מדויק", AutoSize = true };
    readonly TextBox geminiKey = new() { Width = 900, AccessibleName = "מפתח Gemini" };
    readonly TextBox claudeKey = new() { Width = 900, AccessibleName = "מפתח Claude" };
    readonly CheckBox beeps = new() { Text = "&צפצופי התקדמות בזמן ההמרה, שמאיצים לקראת הסוף", AutoSize = true };
    readonly ColorButton testSound = new() { Text = "&בדיקת צליל" };
    readonly CheckBox autoSave = new() { Text = "לשמור &קובץ וורד אוטומטית בסוף ההמרה, בתיקיית ההורדות", AutoSize = true };

    /// <summary>Claude is hidden for now (Yael, 15 Dec 2026). Set to true to bring the option back; the engine code is unchanged.</summary>
    public const bool ShowClaude = false;

    public SettingsForm(Settings settings)
    {
        this.settings = settings;
        Text = "הגדרות";
        RightToLeft = RightToLeft.Yes;
        RightToLeftLayout = true;
        Font = new Font("Arial", 20);
        Padding = new Padding(20);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        var engineBox = new GroupBox { Text = "מנוע ההמרה", AutoSize = true, Dock = DockStyle.Fill };
        var engineFlow = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Dock = DockStyle.Fill };
        engineFlow.Controls.AddRange([geminiRadio, claudeRadio]);
        engineBox.Controls.Add(engineFlow);

        var privacy = new TextBox
        {
            ReadOnly = true, Multiline = true, Width = 900, Height = 230, TabStop = true, BackColor = SystemColors.Window,
            AccessibleName = ShowClaude ? "הסבר על המנועים" : "הסבר על המפתח",
            Text = "Gemini בחינם: צריך רק חשבון גוגל, בלי כרטיס אשראי. גוגל רשאית להשתמש בתוכן כדי לשפר את השירותים שלה, ולכן לא מכניסים מסמכים אישיים. מגיל 18 בלבד. "
                 + (ShowClaude ? "Claude: משלמים לבד לפי שימוש, בערך 3 סנט לעמוד, דרך חשבון ב-platform.claude.com. התוכן לא משמש לאימון." : "")
        };

        var getGemini = new ColorButton { Text = "קבלת מפתח Gemini חינם באתר של גוגל", AutoSize = true, Padding = new Padding(10, 6, 10, 6) };
        getGemini.Click += (_, _) => OpenUrl("https://aistudio.google.com/apikey");
        var getClaude = new ColorButton { Text = "קבלת מפתח Claude באתר של Anthropic", AutoSize = true, Padding = new Padding(10, 6, 10, 6) };
        getClaude.Click += (_, _) => OpenUrl("https://platform.claude.com/settings/keys");

        var ok = new ColorButton { Text = "אישור", DialogResult = DialogResult.OK, AutoSize = true, Padding = new Padding(20, 6, 20, 6) };
        var cancel = new ColorButton { Text = "ביטול", DialogResult = DialogResult.Cancel, AutoSize = true, Padding = new Padding(20, 6, 20, 6) };
        ok.Click += (_, _) => SaveAndClose();
        getGemini.Style(UiStyle.Blue, 20);
        getClaude.Style(UiStyle.Purple, 20);
        ok.Style(UiStyle.Green, 20);
        cancel.Style(UiStyle.Gray, 20);
        testSound.Style(UiStyle.Teal, 20);
        testSound.Click += (_, _) => TestSound();
        AcceptButton = ok;
        CancelButton = cancel;

        var grid = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, Dock = DockStyle.Fill };
        // Label directly before its text box in tab order gives the box its spoken name.
        if (ShowClaude) grid.Controls.Add(engineBox);
        grid.Controls.Add(privacy);
        grid.Controls.Add(new Label { Text = "מפתח &Gemini:", AutoSize = true });
        grid.Controls.Add(geminiKey);
        grid.Controls.Add(getGemini);
        if (ShowClaude)
        {
            grid.Controls.Add(new Label { Text = "מפתח C&laude:", AutoSize = true });
            grid.Controls.Add(claudeKey);
            grid.Controls.Add(getClaude);
        }
        grid.Controls.Add(autoSave);
        grid.Controls.Add(beeps);
        grid.Controls.Add(testSound);
        var buttons = new FlowLayoutPanel { AutoSize = true };
        buttons.Controls.AddRange([ok, cancel]);
        grid.Controls.Add(buttons);
        Controls.Add(grid);

        geminiRadio.Checked = settings.Engine == EngineKind.Gemini;
        claudeRadio.Checked = settings.Engine == EngineKind.Claude;
        geminiKey.Text = settings.GeminiKey;
        claudeKey.Text = settings.ClaudeKey;
        autoSave.Checked = settings.AutoSaveWord;
        beeps.Checked = settings.ProgressBeeps;
    }

    void SaveAndClose()
    {
        var engine = ShowClaude && claudeRadio.Checked ? EngineKind.Claude : EngineKind.Gemini;
        string key = engine == EngineKind.Gemini ? geminiKey.Text : claudeKey.Text;
        if (string.IsNullOrWhiteSpace(key))
        {
            MessageBox.Show(this, engine == EngineKind.Gemini ? "צריך להדביק מפתח Gemini." : "צריך להדביק מפתח Claude.", "חסר מפתח",
                MessageBoxButtons.OK, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button1, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
            DialogResult = DialogResult.None;
            (engine == EngineKind.Gemini ? geminiKey : claudeKey).Focus();
            return;
        }
        settings.Engine = engine;
        settings.GeminiKey = geminiKey.Text;
        settings.ClaudeKey = claudeKey.Text;
        settings.AutoSaveWord = autoSave.Checked;
        settings.ProgressBeeps = beeps.Checked;
        settings.Save();
    }

    void TestSound()
    {
        string? error = null;
        foreach (int f in new[] { 440, 720, 1000 })
            error ??= ProgressBeeper.Play(f, 200);
        if (error != null)
            MessageBox.Show(this, "לא הצלחתי להשמיע צליל. אם תשלחו לי את הקובץ log.txt מהתיקייה " + Path.GetDirectoryName(Log.FilePath) + " אוכל לבדוק למה.\n\n" + error,
                "בדיקת צליל", MessageBoxButtons.OK, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button1, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
    }

    static void OpenUrl(string url) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
}
