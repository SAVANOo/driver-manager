namespace DriverManager.Desktop.Accessibility;

public sealed record StatusAnnouncement(
    string Message,
    StatusAnnouncementKind Kind,
    string ActivityId);
