using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Textify;

public enum EngineKind { Gemini, Claude }

/// <summary>Settings stored per Windows user in %APPDATA%\Textify. API keys are encrypted with DPAPI.</summary>
public class Settings
{
    public EngineKind Engine { get; set; } = EngineKind.Gemini;
    public string GeminiKeyProtected { get; set; } = "";
    public string ClaudeKeyProtected { get; set; } = "";
    public string GeminiModel { get; set; } = "gemini-3.5-flash-lite";
    public string ClaudeModel { get; set; } = "claude-opus-5-5";
    public bool AutoSaveWord { get; set; } = true;
    public int TextSize { get; set; } = 26;
    public bool ProgressBeeps { get; set; } = true;

    static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Textify");
    // Versions up to 0.6 were called KoreSrikot and kept settings there.
    static string OldDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "KoreSrikot");
    static string FilePath => Path.Combine(Dir, "settings.json");

    public static Settings Load()
    {
        try
        {
            string oldFile = Path.Combine(OldDir, "settings.json");
            if (!File.Exists(FilePath) && File.Exists(oldFile))
            {
                Directory.CreateDirectory(Dir);
                File.Copy(oldFile, FilePath);
            }
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new Settings();
        }
        catch { }
        return new Settings();
    }

    public void Save()
    {
        Directory.CreateDirectory(Dir);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }

    public string GeminiKey { get => Unprotect(GeminiKeyProtected); set => GeminiKeyProtected = Protect(value); }
    public string ClaudeKey { get => Unprotect(ClaudeKeyProtected); set => ClaudeKeyProtected = Protect(value); }

    public EngineKind ActiveEngine => SettingsForm.ShowClaude ? Engine : EngineKind.Gemini;
    public string ActiveKey => ActiveEngine == EngineKind.Gemini ? GeminiKey : ClaudeKey;

    static string Protect(string plain)
    {
        if (string.IsNullOrWhiteSpace(plain)) return "";
        var bytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(plain.Trim()), null, DataProtectionScope.CurrentUser);
        return Convert.ToBase64String(bytes);
    }

    static string Unprotect(string stored)
    {
        if (string.IsNullOrEmpty(stored)) return "";
        try
        {
            var bytes = ProtectedData.Unprotect(Convert.FromBase64String(stored), null, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(bytes);
        }
        catch { return ""; }
    }
}
