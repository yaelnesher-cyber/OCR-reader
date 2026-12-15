using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta.Messages;

namespace Textify;

/// <summary>A temporary failure (busy server, per-minute limit). The caller waits and tries again.</summary>
public class RetryLaterException(string message, TimeSpan? delay) : Exception(message)
{
    public TimeSpan? Delay { get; } = delay;
}

/// <summary>A failure that waiting will not fix today (wrong key, daily quota used up, no credit).</summary>
public class StopException(string message) : Exception(message);

public interface IOcrEngine
{
    Task<string> ReadPageAsync(byte[] jpeg, CancellationToken ct);
}

public static class Prompt
{
    public const string Instructions = """
        You transcribe one scanned or photographed page for a blind reader who uses a screen reader.
        The very first line of your answer must be the page number printed on the page (in a header or footer), in the form PRINTED_PAGE: 187, or PRINTED_PAGE: none if no page number is printed. Do not repeat that page number anywhere else.
        Output only the text of the main page, exactly as printed, in natural reading order. The page may be in Hebrew, in English, in another language, or mixed. Keep every word in the language it is printed in.
        Do not translate, summarize, correct, shorten or reword anything. Keep every word, including spelling mistakes in the source.
        Ignore cut off fragments of a neighbouring or facing page at the edges of the photo, and ignore fingers, shadows and page curl.
        Put each heading and each paragraph on its own line. Join lines that were broken only because the printed line ended.
        Write math in a linear form that reads well aloud, for example f(x) = x^2 + 3 or a/b ≤ c. Keep every inequality sign pointing the same way as in the source.
        Write a table one row per line, cells separated by " | ".
        For a figure, photo, diagram, chart, slide or drawing, first write one line in Hebrew: [איור: short description of what it shows]. Then transcribe, in full and word for word, every piece of readable text inside it: labels, captions, paragraphs, and tables inside the image (one row per line, cells separated by " | "). Never write that the figure contains text or details without writing that text out.
        Put footnotes at the end of the page, each on its own line.
        Do not use Markdown, bullets or any formatting symbols, and add no comments of your own.
        If the page has no text write: [עמוד ריק]
        """;
}

/// <summary>Google Gemini through the Generative Language REST API. The free tier needs only a key from AI Studio.</summary>
public class GeminiEngine(string apiKey, string model) : IOcrEngine
{
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(3) };

    public async Task<string> ReadPageAsync(byte[] jpeg, CancellationToken ct)
    {
        var body = new JsonObject
        {
            ["systemInstruction"] = new JsonObject { ["parts"] = new JsonArray(new JsonObject { ["text"] = Prompt.Instructions }) },
            ["contents"] = new JsonArray(new JsonObject
            {
                ["role"] = "user",
                ["parts"] = new JsonArray(
                    new JsonObject { ["inline_data"] = new JsonObject { ["mime_type"] = "image/jpeg", ["data"] = Convert.ToBase64String(jpeg) } },
                    new JsonObject { ["text"] = "Transcribe this page." })
            }),
            ["generationConfig"] = new JsonObject { ["temperature"] = 0, ["maxOutputTokens"] = 8192 }
        };
        using var req = new HttpRequestMessage(HttpMethod.Post,
            $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(model)}:generateContent");
        req.Headers.Add("x-goog-api-key", apiKey);
        req.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");

        HttpResponseMessage resp;
        try { resp = await Http.SendAsync(req, ct); }
        catch (HttpRequestException) { throw new RetryLaterException("אין חיבור לאינטרנט או שהשרת לא עונה.", null); }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested) { throw new RetryLaterException("השרת לא ענה בזמן.", null); }

        using (resp)
        {
            string text = await resp.Content.ReadAsStringAsync(ct);
            if (!resp.IsSuccessStatusCode) throw Classify(resp.StatusCode, text);

            var root = JsonNode.Parse(text);
            var cand = root?["candidates"]?[0];
            var parts = cand?["content"]?["parts"]?.AsArray();
            if (parts == null || parts.Count == 0)
            {
                string reason = cand?["finishReason"]?.GetValue<string>() ?? root?["promptFeedback"]?["blockReason"]?.GetValue<string>() ?? "";
                if (reason is "RECITATION" or "SAFETY" or "PROHIBITED_CONTENT" or "BLOCKLIST" or "OTHER")
                    return "[גוגל סירבה להמיר את העמוד הזה. אפשר לנסות אותו שוב עם Claude.]";
                throw new RetryLaterException("התקבלה תשובה ריקה.", null);
            }
            var sb = new StringBuilder();
            foreach (var p in parts)
                if (p?["thought"]?.GetValue<bool>() != true) sb.Append(p?["text"]?.GetValue<string>());
            return sb.ToString().Trim();
        }
    }

    static Exception Classify(HttpStatusCode code, string body)
    {
        TimeSpan? delay = null;
        bool daily = false;
        try
        {
            var details = JsonNode.Parse(body)?["error"]?["details"]?.AsArray();
            if (details != null)
                foreach (var d in details)
                {
                    var rd = d?["retryDelay"]?.GetValue<string>();
                    if (rd != null && double.TryParse(rd.TrimEnd('s'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var s))
                        delay = TimeSpan.FromSeconds(Math.Ceiling(s) + 1);
                    if (d?["violations"] is JsonArray v && v.ToJsonString().Contains("PerDay", StringComparison.OrdinalIgnoreCase))
                        daily = true;
                }
        }
        catch (JsonException) { }

        return (int)code switch
        {
            400 when body.Contains("API_KEY_INVALID") || body.Contains("API key not valid") => new StopException("מפתח Gemini לא תקין. בדקו אותו בהגדרות."),
            400 => new StopException("גוגל דחתה את הבקשה. אולי שם המודל בהגדרות כבר לא קיים."),
            401 or 403 => new StopException("מפתח Gemini לא תקין או שאין לו הרשאה. בדקו אותו בהגדרות."),
            404 => new StopException("המודל שבהגדרות לא נמצא אצל גוגל. צריך לעדכן את שם המודל."),
            429 when daily => new StopException("נגמרה המכסה החינמית של היום אצל גוגל. אפשר להמשיך מחר מאותו עמוד, או לעבור ל-Claude בהגדרות."),
            429 => new RetryLaterException("גוגל מגבילה את הקצב בחינם.", delay),
            _ => new RetryLaterException("השרת של גוגל עמוס.", delay),
        };
    }
}

/// <summary>Claude through the official Anthropic SDK. Paid per page, from the user's own account.</summary>
public class ClaudeEngine(string apiKey, string model) : IOcrEngine
{
    readonly AnthropicClient client = new() { ApiKey = apiKey, MaxRetries = 0 };

    public async Task<string> ReadPageAsync(byte[] jpeg, CancellationToken ct)
    {
        try
        {
            var response = await client.Beta.Messages.Create(new MessageCreateParams
            {
                Model = model,
                MaxTokens = 16000,
                Betas = ["server-side-fallback-2026-07-01"],
                Fallbacks = new Default(),
                System = Prompt.Instructions,
                Messages =
                [
                    new BetaUserMessageParam
                    {
                        Content = new List<BetaContentBlockParam>
                        {
                            new BetaImageBlockParam { Source = new BetaBase64ImageSource { Data = Convert.ToBase64String(jpeg), MediaType = MediaType.ImageJpeg } },
                            new BetaTextBlockParam { Text = "Transcribe this page." },
                        },
                    },
                ],
            }, ct);

            var text = string.Concat(response.Content.Select(b => b.Value).OfType<BetaTextBlock>().Select(t => t.Text)).Trim();
            if (text.Length == 0 && response.StopReason?.ToString()?.Contains("refusal", StringComparison.OrdinalIgnoreCase) == true)
                return "[Claude סירב להמיר את העמוד הזה.]";
            return text;
        }
        catch (AnthropicUnauthorizedException) { throw new StopException("מפתח Claude לא תקין. בדקו אותו בהגדרות."); }
        catch (AnthropicPaymentRequiredException) { throw new StopException("נגמר הקרדיט בחשבון Claude. אפשר להוסיף קרדיט ב-platform.claude.com."); }
        catch (Anthropic.Models.AnthropicEnforcedSpendLimitReachedException) { throw new StopException("הגעתם לתקרת ההוצאה שהגדרתם בחשבון Claude."); }
        catch (AnthropicNotFoundException) { throw new StopException("המודל שבהגדרות לא נמצא. צריך לעדכן את שם המודל."); }
        catch (AnthropicBadRequestException e) when (e.Message.Contains("credit", StringComparison.OrdinalIgnoreCase))
        { throw new StopException("נגמר הקרדיט בחשבון Claude. אפשר להוסיף קרדיט ב-platform.claude.com."); }
        catch (AnthropicRateLimitException) { throw new RetryLaterException("Claude מגביל את הקצב.", null); }
        catch (Anthropic5xxException) { throw new RetryLaterException("השרת של Claude עמוס.", null); }
        catch (AnthropicIOException) { throw new RetryLaterException("אין חיבור לאינטרנט או שהשרת לא עונה.", null); }
    }
}
