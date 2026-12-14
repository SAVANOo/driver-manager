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
