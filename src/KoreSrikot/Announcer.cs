using System.Windows.Forms.Automation;

namespace KoreSrikot;

/// <summary>Speaks short messages through the running screen reader (NVDA, JAWS, Narrator) using UI Automation notifications.</summary>
public static class Announcer
{
    public static void Say(Control source, string text, bool important = false)
    {
        try
        {
            source.AccessibilityObject.RaiseAutomationNotification(
                AutomationNotificationKind.Other,
                important ? AutomationNotificationProcessing.ImportantMostRecent : AutomationNotificationProcessing.MostRecent,
                text);
        }
        catch { /* older Windows without UIA notifications: the status line still shows the text */ }
    }
}
