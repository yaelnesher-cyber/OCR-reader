using System.Text;

namespace Textify;

public class MainForm : Form
{
    const string AppName = "Textify";
    static readonly string VersionText = "גרסה " + (typeof(MainForm).Assembly.GetName().Version is { } v ? $"{v.Major}.{v.Minor}" : "");
    const string Tagline = "מגדלאור - רואים אחרת";
    const MessageBoxOptions Rtl = MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign;

    readonly Settings settings = Settings.Load();
    readonly ColorButton openButton = new() { Text = "&פתח קובץ", AutoSize = true, AccessibleDescription = "Control+O. PDF סרוק או צילומי עמודים" };
    readonly ColorButton saveButton = new() { Text = "&שמור בשם", AutoSize = true, AccessibleDescription = "Control+S. וורד או טקסט", Enabled = false };
    readonly ColorButton copyButton = new() { Text = "&העתק הכל", AutoSize = true, Enabled = false };
    readonly ColorButton resumeButton = new() { Text = "ה&משך המרה", AutoSize = true, AccessibleDescription = "F5", Enabled = false };
    readonly ColorButton stopButton = new() { Text = "&עצור", AutoSize = true, AccessibleDescription = "Escape", Enabled = false };
    readonly ColorButton muteButton = new() { AutoSize = true, AccessibleDescription = "Control+M" };
    readonly ColorButton settingsButton = new() { Text = "הגד&רות", AutoSize = true, AccessibleDescription = "F2" };
    readonly TextBox status = new() { ReadOnly = true, Dock = DockStyle.Top, AccessibleName = "מצב", BackColor = SystemColors.Window, TabStop = true };
    readonly ProgressBar progress = new() { Dock = DockStyle.Top, Height = 36, Minimum = 0, Maximum = 1, AccessibleName = "התקדמות ההמרה", Visible = false };
    readonly LinkLabel savedLink = new()
    {
        Dock = DockStyle.Top, AutoSize = true, Visible = false, Font = new Font("Arial", 26, FontStyle.Bold), Padding = new Padding(10),
        LinkColor = Color.FromArgb(0, 74, 153), ActiveLinkColor = Color.FromArgb(170, 28, 22), TabStop = true, AccessibleName = "פתיחת הקובץ ששמרתי"
    };
    string? savedPath;
    readonly TextBox textView = new()
    {
        ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, WordWrap = true,
        AccessibleName = "טקסט המסמך", BackColor = SystemColors.Window, MaxLength = int.MaxValue, HideSelection = false
    };

    PageSource? source;
    string?[] pages = [];
    CancellationTokenSource? cts;
    bool Busy => cts != null;

    public MainForm(string[] args)
    {
        Text = $"{AppName} {VersionText}";
        RightToLeft = RightToLeft.Yes;
        RightToLeftLayout = true;
        Font = new Font("Arial", 22);
        Size = new Size(1300, 900);
        StartPosition = FormStartPosition.CenterScreen;
        WindowState = FormWindowState.Maximized;
        openButton.Style(UiStyle.Blue, 22);
        saveButton.Style(UiStyle.Green, 22);
        copyButton.Style(UiStyle.Purple, 22);
        resumeButton.Style(UiStyle.Teal, 22);
        stopButton.Style(UiStyle.Red, 22);
        settingsButton.Style(UiStyle.Gray, 22);
        muteButton.Style(UiStyle.Blue, 22);
        UpdateMuteButton();
        ApplyTextSize();
        KeyPreview = true;
        AllowDrop = true;

        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8) };
        bar.Controls.AddRange([openButton, saveButton, copyButton, resumeButton, stopButton, muteButton, settingsButton]);
        Controls.Add(textView);
        Controls.Add(BuildFooter());
        Controls.Add(savedLink);
        Controls.Add(progress);
        Controls.Add(status);
        Controls.Add(bar);

        savedLink.LinkClicked += (_, _) => OpenSaved();
        openButton.Click += (_, _) => ChooseFiles();
        saveButton.Click += (_, _) => SaveAs();
        copyButton.Click += (_, _) => CopyAll();
        resumeButton.Click += async (_, _) => await RunAsync();
        stopButton.Click += (_, _) => cts?.Cancel();
        settingsButton.Click += (_, _) => { ShowSettings(); UpdateMuteButton(); };
        muteButton.Click += (_, _) => ToggleSound();
        DragEnter += (_, e) => e.Effect = e.Data?.GetDataPresent(DataFormats.FileDrop) == true ? DragDropEffects.Copy : DragDropEffects.None;
        DragDrop += async (_, e) => { if (e.Data?.GetData(DataFormats.FileDrop) is string[] files) await OpenAsync(files); };

        Shown += async (_, _) =>
        {
            ProgressBeeper.WarmUp();
            SetStatus("פתחו קובץ עם Control+O. אפשר לבחור PDF סרוק או כמה צילומי עמודים ביחד.", speak: false);
            if (string.IsNullOrWhiteSpace(settings.ActiveKey) && !ShowSettings()) return;
            if (args.Length > 0) await OpenAsync(args);
            else openButton.Focus();
        };
        FormClosing += (_, e) =>
        {
            if (Busy && Ask("ההמרה עדיין רצה. לסגור בכל זאת?") != DialogResult.Yes) e.Cancel = true;
            else cts?.Cancel();
        };
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Control | Keys.O: ChooseFiles(); return true;
            case Keys.Control | Keys.S: if (saveButton.Enabled) SaveAs(); return true;
            case Keys.Control | Keys.Enter: if (savedPath != null) OpenSaved(); return true;
            case Keys.Control | Keys.M: ToggleSound(); return true;
            case Keys.F5: if (resumeButton.Enabled) resumeButton.PerformClick(); return true;
            case Keys.F2: ShowSettings(); return true;
            case Keys.Escape: if (Busy) { cts!.Cancel(); return true; } break;
            case Keys.F1: ShowHelp(); return true;
            case Keys.Control | Keys.Oemplus:
            case Keys.Control | Keys.Shift | Keys.Oemplus:
            case Keys.Control | Keys.Add: ChangeTextSize(+2); return true;
            case Keys.Control | Keys.OemMinus:
            case Keys.Control | Keys.Subtract: ChangeTextSize(-2); return true;
            case Keys.Control | Keys.D0:
            case Keys.Control | Keys.NumPad0: ChangeTextSize(0); return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    /// <summary>Bottom strip with the Migdal Or logo (if the image is embedded as Assets/logo.png) and the tagline.</summary>
    Control BuildFooter()
    {
        var footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(10), WrapContents = false };
        using var stream = typeof(MainForm).Assembly.GetManifestResourceStream("logo.png");
        if (stream != null)
        {
            var img = Image.FromStream(stream);
            int h = 110;
            footer.Controls.Add(new PictureBox
            {
                Image = img, SizeMode = PictureBoxSizeMode.Zoom, Height = h, Width = img.Width * h / Math.Max(img.Height, 1),
                AccessibleName = "הלוגו של מגדלאור", AccessibleRole = AccessibleRole.Graphic, Margin = new Padding(6)
            });
        }
        footer.Controls.Add(new Label
        {
            Text = Tagline, AutoSize = true, Font = new Font("Arial", 22, FontStyle.Bold), ForeColor = UiStyle.Blue,
            Anchor = AnchorStyles.None, Margin = new Padding(12, 18, 12, 6), AccessibleName = Tagline
        });
        return footer;
    }

    const int MinTextSize = 12, MaxTextSize = 72, DefaultTextSize = 26;

    void ApplyTextSize()
    {
        int size = Math.Clamp(settings.TextSize, MinTextSize, MaxTextSize);
        textView.Font = new Font("Arial", size);
        status.Font = new Font("Arial", Math.Max(size - 4, MinTextSize));
    }

    /// <summary>Control+plus / Control+minus change the text size, Control+0 resets it. The size is remembered.</summary>
    void ChangeTextSize(int delta)
    {
        settings.TextSize = delta == 0 ? DefaultTextSize : Math.Clamp(settings.TextSize + delta, MinTextSize, MaxTextSize);
        settings.Save();
        ApplyTextSize();
        textView.ScrollToCaret();
        Announcer.Say(textView, $"גודל טקסט {settings.TextSize}");
    }

    void ToggleSound()
    {
        settings.ProgressBeeps = !settings.ProgressBeeps;
        settings.Save();
        UpdateMuteButton();
        Announcer.Say(muteButton, settings.ProgressBeeps ? "צלילי ההתקדמות פועלים" : "צלילי ההתקדמות מושתקים", important: true);
    }

    void UpdateMuteButton() => muteButton.Text = settings.ProgressBeeps ? "הש&תק צליל" : "הפעל &צליל";

    bool ShowSettings()
    {
        using var f = new SettingsForm(settings);
        return f.ShowDialog(this) == DialogResult.OK;
    }

    void ChooseFiles()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "בחירת קובץ להמרה",
            Filter = "PDF או תמונות|*.pdf;*.jpg;*.jpeg;*.png;*.webp;*.bmp|כל הקבצים|*.*",
            Multiselect = true,
        };
        if (dlg.ShowDialog(this) == DialogResult.OK) _ = OpenAsync(dlg.FileNames);
    }

    async Task OpenAsync(string[] files)
    {
        if (Busy)
        {
            if (Ask("ההמרה הנוכחית עדיין רצה. לעצור אותה ולפתוח קובץ חדש?") != DialogResult.Yes) return;
            cts?.Cancel();
            while (Busy) await Task.Delay(100);
        }
        if (string.IsNullOrWhiteSpace(settings.ActiveKey) && !ShowSettings()) return;

        try
        {
            SetStatus("פותח את הקובץ...");
            source = await Task.Run(() => new PageSource(files));
        }
        catch (Exception ex)
        {
            ShowError("לא הצלחתי לפתוח את הקובץ. " + ex.Message);
            return;
        }
        if (source.Count == 0) { ShowError("לא נמצאו עמודים בקובץ."); return; }
        pages = new string?[source.Count];
        Text = $"{AppName} {VersionText} - {source.DisplayName}";
        textView.Text = "";
        savedLink.Visible = false;
        savedPath = null;
        await RunAsync();
    }

    async Task RunAsync()
    {
        if (source == null || Busy) return;
        var engine = CreateEngine();
        if (engine == null) return;

        cts = new CancellationTokenSource();
        var ct = cts.Token;
        UpdateButtons();
        bool focusedText = pages.Any(p => p != null);
        int total = pages.Length;
        string? stopReason = null;
        var lastCall = DateTime.MinValue;
        var minGap = settings.ActiveEngine == EngineKind.Gemini ? TimeSpan.FromSeconds(4) : TimeSpan.Zero;
        progress.Maximum = total;
        progress.Value = pages.Count(p => p != null);
        progress.Visible = true;
        var beeper = new ProgressBeeper(() => settings.ProgressBeeps);
        if (beeper != null) beeper.Fraction = (double)progress.Value / total;

        try
        {
            for (int i = 0; i < total; i++)
            {
                if (pages[i] != null) continue;
                SetStatus($"ממיר עמוד {i + 1} מתוך {total}", speak: i == 0 || (i + 1) % 5 == 0 || !focusedText);
                byte[] jpeg = await Task.Run(() => source.GetPageJpeg(i), ct);

                for (int attempt = 1; ; attempt++)
                {
                    var wait = minGap - (DateTime.Now - lastCall);
                    if (wait > TimeSpan.Zero) await Task.Delay(wait, ct);
                    lastCall = DateTime.Now;
                    try
                    {
                        pages[i] = await engine.ReadPageAsync(jpeg, ct);
                        break;
                    }
                    catch (RetryLaterException ex) when (attempt < 20)
                    {
                        var delay = ex.Delay ?? TimeSpan.FromSeconds(Math.Min(10 * Math.Pow(2, attempt - 1), 120));
                        SetStatus($"{ex.Message} ממתין {Math.Ceiling(delay.TotalSeconds)} שניות ומנסה שוב את עמוד {i + 1}.", speak: attempt == 1);
                        await Task.Delay(delay, ct);
                    }
                    catch (RetryLaterException ex)
                    {
                        throw new StopException(ex.Message + " ניסיתי הרבה פעמים בלי הצלחה. אפשר להמשיך מאוחר יותר עם F5.");
                    }
                }

                RefreshText();
                progress.Value = pages.Count(p => p != null);
                if (beeper != null) beeper.Fraction = (double)progress.Value / total;
                if (!focusedText)
                {
                    focusedText = true;
                    textView.Focus();
                    textView.Select(0, 0);
                    Announcer.Say(textView, $"עמוד {i + 1} מוכן. אפשר להתחיל לקרוא בזמן שהשאר ממשיך.");
                }
            }
        }
        catch (OperationCanceledException) { stopReason = "ההמרה נעצרה."; }
        catch (StopException ex) { stopReason = ex.Message; }
        catch (Exception ex) { stopReason = "קרתה שגיאה: " + ex.Message; }
        finally
        {
            beeper?.Dispose();
            cts.Dispose();
            cts = null;
            UpdateButtons();
        }

        int done = pages.Count(p => p != null);
        if (stopReason != null)
        {
            SetStatus($"{stopReason} הומרו {done} מתוך {total} עמודים. להמשך: F5.", speak: false);
            ShowError($"{stopReason}\n\nהומרו {done} מתוך {total} עמודים. הטקסט שכבר הומר נשאר. כדי להמשיך מאותו מקום לוחצים F5.");
            return;
        }

        string msg = $"ההמרה הסתיימה. {total} עמודים.";
        if (settings.AutoSaveWord)
        {
            var saved = AutoSave();
            if (saved != null)
            {
                ShowSavedLink(saved);
                msg += $" {savedLink.Text.Replace("לחצו כאן", "אפשר ללחוץ על הקישור מתחת לפס ההתקדמות, או על Control+Enter,")}.";
            }
            else msg += " לא הצלחתי לשמור אוטומטית, אפשר לשמור עם Control+S.";
        }
        SetStatus(msg, speak: false);
        Announcer.Say(textView, msg, important: true);
    }

    IOcrEngine? CreateEngine()
    {
        string key = settings.ActiveKey;
        if (string.IsNullOrWhiteSpace(key)) { if (!ShowSettings()) return null; key = settings.ActiveKey; }
        return settings.ActiveEngine == EngineKind.Gemini
            ? new GeminiEngine(key, settings.GeminiModel)
            : new ClaudeEngine(key, settings.ClaudeModel);
    }

    void RefreshText()
    {
        var sb = new StringBuilder();
        string? lastFile = null;
        int i = -1;
        foreach (var (_, heading, text) in Export.Blocks(pages, source?.Labels))
        {
            i++;
            if (pages[i] == null) continue;
            string? file = source?.Labels[i].Group;
            if (file != null && file != lastFile) sb.Append("קובץ: ").Append(file).Append("\r\n\r\n");
            lastFile = file;
            sb.Append(heading).Append("\r\n");
            sb.Append(Bidi.MarkLines(text).Replace("\n", "\r\n")).Append("\r\n\r\n");
        }
        // Keep the reader's place: text is only added at the end, so the caret position stays valid.
        int start = textView.SelectionStart, length = textView.SelectionLength;
        textView.Text = sb.ToString();
        textView.Select(Math.Min(start, textView.TextLength), length);
        textView.ScrollToCaret();
        UpdateButtons();
    }

    void UpdateButtons()
    {
        bool any = pages.Any(p => p != null);
        saveButton.Enabled = any;
        copyButton.Enabled = any;
        stopButton.Enabled = Busy;
        resumeButton.Enabled = !Busy && source != null && pages.Any(p => p == null);
    }

    /// <summary>Friendly name like "המרת טקסט 15.12.26".</summary>
    static string FriendlyName() => "המרת טקסט " + DateTime.Now.ToString("dd.MM.yy");

    /// <summary>The user's Downloads folder (where Windows really keeps it, even if it was moved).</summary>
    static string DownloadsFolder()
    {
        try
        {
            var id = new Guid("374DE290-123F-4565-9164-39C4925E467B");
            if (SHGetKnownFolderPath(ref id, 0, IntPtr.Zero, out var p) == 0)
            {
                string path = System.Runtime.InteropServices.Marshal.PtrToStringUni(p)!;
                System.Runtime.InteropServices.Marshal.FreeCoTaskMem(p);
                return path;
            }
        }
        catch { }
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
    }

    [System.Runtime.InteropServices.DllImport("shell32.dll")]
    static extern int SHGetKnownFolderPath(ref Guid rfid, uint flags, IntPtr token, out IntPtr path);

    string? AutoSave()
    {
        string name = FriendlyName();
        foreach (var dir in new[] { DownloadsFolder(), Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) })
        {
            if (string.IsNullOrEmpty(dir)) continue;
            try
            {
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, name + ".docx");
                for (int n = 2; File.Exists(path); n++) path = Path.Combine(dir, $"{name} ({n}).docx");
                Export.SaveWord(path, pages, source?.Labels);
                return path;
            }
            catch { }
        }
        return null;
    }

    void ShowSavedLink(string path)
    {
        savedPath = path;
        string folder = string.Equals(Path.GetDirectoryName(path), DownloadsFolder(), StringComparison.OrdinalIgnoreCase) ? "בתיקיית ההורדות" : "בתיקיית המסמכים";
        string name = Path.GetFileNameWithoutExtension(path);
        savedLink.Text = $"הקובץ \"{name}\" נשמר {folder}. לחצו כאן כדי לפתוח אותו בוורד";
        savedLink.LinkArea = new LinkArea(0, savedLink.Text.Length);
        savedLink.Visible = true;
    }

    void OpenSaved()
    {
        if (savedPath == null || !File.Exists(savedPath)) { ShowError("הקובץ כבר לא נמצא במקום שבו נשמר."); return; }
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(savedPath) { UseShellExecute = true }); }
        catch (Exception ex) { ShowError("לא הצלחתי לפתוח את הקובץ. " + ex.Message); }
    }

    void SaveAs()
    {
        using var dlg = new SaveFileDialog
        {
            Title = "שמירת הטקסט",
            Filter = "מסמך Word|*.docx|קובץ טקסט|*.txt",
            FileName = FriendlyName(),
            InitialDirectory = DownloadsFolder(),
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            if (dlg.FilterIndex == 2) Export.SaveText(dlg.FileName, pages, source?.Labels);
            else Export.SaveWord(dlg.FileName, pages, source?.Labels);
            Announcer.Say(textView, "הקובץ נשמר.", important: true);
        }
        catch (Exception ex) { ShowError("השמירה נכשלה. " + ex.Message); }
    }

    void CopyAll()
    {
        if (textView.TextLength == 0) return;
        Clipboard.SetText(textView.Text);
        Announcer.Say(textView, "כל הטקסט הועתק.", important: true);
    }

    void ShowHelp() => MessageBox.Show(this,
        "Control+O פתיחת קובץ. אפשר לבחור PDF סרוק או כמה צילומים ביחד.\n" +
        "התוכנה ממירה עמוד אחרי עמוד. אפשר להתחיל לקרוא כשהעמוד הראשון מוכן.\n" +
        "בתחילת כל עמוד יש שורה \"עמוד\" עם מספר העמוד בספר, ובסוגריים מספר העמוד בקובץ. כשממירים כמה קבצים ביחד, לפני כל קובץ יש כותרת עם שמו, והמספור מתחיל מחדש. בוורד אפשר לקפוץ בין קבצים עם המקש 1.\n" +
        "בסוף ההמרה נשמר קובץ וורד בשם \"המרת טקסט\" ותאריך בתיקיית ההורדות. Control+Enter פותח אותו.\n" +
        "Control+S שמירה כקובץ וורד או טקסט. בוורד כל עמוד הוא כותרת, ואפשר לעבור בין עמודים עם המקש H.\n" +
        "Control+M משתיק את צלילי ההתקדמות או מפעיל אותם שוב.\n" +
        "Escape עצירה. F5 המשך מהעמוד שבו נעצרה ההמרה.\n" +
        "Control ופלוס מגדיל את הטקסט, Control ומינוס מקטין, Control ואפס מחזיר לגודל הרגיל.\n" +
        "F2 הגדרות, שם מכניסים מפתח, בודקים צליל ואפשר לכבות את הצפצופים.",
        $"{AppName} {VersionText}. {Tagline}", MessageBoxButtons.OK, MessageBoxIcon.Information, MessageBoxDefaultButton.Button1, Rtl);

    void SetStatus(string text, bool speak = true)
    {
        status.Text = text;
        if (speak) Announcer.Say(status, text);
    }

    void ShowError(string text) =>
        MessageBox.Show(this, text, AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button1, Rtl);

    DialogResult Ask(string text) =>
        MessageBox.Show(this, text, AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2, Rtl);
}
