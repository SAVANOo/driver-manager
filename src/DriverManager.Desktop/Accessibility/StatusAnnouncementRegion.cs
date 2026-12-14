using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;

namespace DriverManager.Desktop.Accessibility;

/// <summary>
/// Região não visual usada para anunciar mudanças de status a leitores de tela
/// (Narrator/NVDA) via <see cref="AutomationPeer.RaiseNotificationEvent"/>.
/// </summary>
public sealed class StatusAnnouncementRegion : FrameworkElement
{
    private StatusAnnouncementAutomationPeer? _peer;

    public StatusAnnouncementRegion()
    {
        IsHitTestVisible = false;
        Focusable = false;
        AutomationProperties.SetLiveSetting(this, AutomationLiveSetting.Polite);
        AutomationProperties.SetName(this, "Anúncios de status");
    }

    protected override AutomationPeer OnCreateAutomationPeer() =>
        _peer ??= new StatusAnnouncementAutomationPeer(this);

    public void Announce(StatusAnnouncement announcement)
    {
        ArgumentNullException.ThrowIfNull(announcement);
        if (string.IsNullOrWhiteSpace(announcement.Message))
        {
            return;
        }

        AutomationPeer peer = UIElementAutomationPeer.FromElement(this)
            ?? UIElementAutomationPeer.CreatePeerForElement(this)
            ?? OnCreateAutomationPeer();
        if (peer is not StatusAnnouncementAutomationPeer announcementPeer)
        {
            _peer ??= new StatusAnnouncementAutomationPeer(this);
            announcementPeer = _peer;
        }

        announcementPeer.Raise(announcement);
    }
}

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
