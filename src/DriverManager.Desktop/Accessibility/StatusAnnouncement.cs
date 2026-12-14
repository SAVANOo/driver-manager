namespace DriverManager.Desktop.Accessibility;

public enum StatusAnnouncementKind
{
    Progress,
    Completed,
    Error,
    Cancelled
}

public sealed record StatusAnnouncement(
    string Message,
    StatusAnnouncementKind Kind,
    string ActivityId);
