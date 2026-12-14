using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;

namespace DriverManager.Desktop.Accessibility;

internal sealed class StatusAnnouncementAutomationPeer : FrameworkElementAutomationPeer
{
    public StatusAnnouncementAutomationPeer(StatusAnnouncementRegion owner) : base(owner)
    {
    }

    public void Raise(StatusAnnouncement announcement)
    {
        (AutomationNotificationKind kind, AutomationNotificationProcessing processing) =
            MapNotification(announcement.Kind);
        RaiseNotificationEvent(kind, processing, announcement.Message, announcement.ActivityId);
    }

    internal static (AutomationNotificationKind Kind, AutomationNotificationProcessing Processing) MapNotification(
        StatusAnnouncementKind kind) => kind switch
    {
        StatusAnnouncementKind.Completed =>
            (AutomationNotificationKind.ActionCompleted, AutomationNotificationProcessing.ImportantMostRecent),
        StatusAnnouncementKind.Error =>
            (AutomationNotificationKind.ActionAborted, AutomationNotificationProcessing.ImportantMostRecent),
        StatusAnnouncementKind.Cancelled =>
            (AutomationNotificationKind.ActionAborted, AutomationNotificationProcessing.MostRecent),
        _ =>
            (AutomationNotificationKind.Other, AutomationNotificationProcessing.MostRecent)
    };

    protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Text;

    protected override string GetClassNameCore() => nameof(StatusAnnouncementRegion);

    protected override bool IsContentElementCore() => false;

    protected override bool IsControlElementCore() => false;
}
