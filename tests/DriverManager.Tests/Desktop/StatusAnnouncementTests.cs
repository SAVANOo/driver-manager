using System.Windows.Automation;
using System.Windows.Automation.Peers;
using DriverManager.Core.Composition;
using DriverManager.Core.Hardware;
using DriverManager.Core.Models;
using DriverManager.Core.Settings;
using DriverManager.Core.System;
using DriverManager.Desktop.Accessibility;
using DriverManager.Desktop.ViewModels;

namespace DriverManager.Tests.Desktop;

public sealed class StatusAnnouncementTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"dm-a11y-{Guid.NewGuid():N}");

    public StatusAnnouncementTests() => Directory.CreateDirectory(_tempDir);

    [Fact]
    public async Task RunScanAsync_WhenCompletes_RaisesCompletedAndProgressAnnouncements()
    {
        using AppServiceGraph services = AppServiceGraph.Create(new StaticScanner(Inventory));
        MainViewModel vm = CreateViewModel(services);
        var announcements = new List<StatusAnnouncement>();
        vm.StatusAnnouncementRequested += (_, announcement) => announcements.Add(announcement);

        await vm.RunScanAsync("StabilityFirst");

        StatusAnnouncement completed = Assert.Single(
            announcements,
            a => a.Kind == StatusAnnouncementKind.Completed);
        Assert.Equal("scan.completed", completed.ActivityId);
        Assert.Equal(vm.StatusText, completed.Message);
        Assert.Contains(
            announcements,
            a => a.Kind == StatusAnnouncementKind.Progress && a.ActivityId == "scan.progress");
    }

    [Fact]
    public async Task RunScanAsync_WhenFails_RaisesErrorAnnouncement()
    {
        using AppServiceGraph services = AppServiceGraph.Create(new ThrowingScanner());
        MainViewModel vm = CreateViewModel(services);
        var announcements = new List<StatusAnnouncement>();
        vm.StatusAnnouncementRequested += (_, announcement) => announcements.Add(announcement);

        await vm.RunScanAsync("StabilityFirst");

        StatusAnnouncement error = Assert.Single(
            announcements,
            a => a.Kind == StatusAnnouncementKind.Error);
        Assert.Equal("scan.failed", error.ActivityId);
        Assert.Equal(vm.StatusText, error.Message);
        Assert.False(string.IsNullOrWhiteSpace(error.Message));
    }

    [Theory]
    [InlineData(StatusAnnouncementKind.Completed, AutomationNotificationKind.ActionCompleted, AutomationNotificationProcessing.ImportantMostRecent)]
    [InlineData(StatusAnnouncementKind.Error, AutomationNotificationKind.ActionAborted, AutomationNotificationProcessing.ImportantMostRecent)]
    [InlineData(StatusAnnouncementKind.Cancelled, AutomationNotificationKind.ActionAborted, AutomationNotificationProcessing.MostRecent)]
    [InlineData(StatusAnnouncementKind.Progress, AutomationNotificationKind.Other, AutomationNotificationProcessing.MostRecent)]
    public void MapNotification_MapsKindsToUiaNotificationContract(
        StatusAnnouncementKind kind,
        AutomationNotificationKind expectedKind,
        AutomationNotificationProcessing expectedProcessing)
    {
        (AutomationNotificationKind actualKind, AutomationNotificationProcessing actualProcessing) =
            StatusAnnouncementAutomationPeer.MapNotification(kind);

        Assert.Equal(expectedKind, actualKind);
        Assert.Equal(expectedProcessing, actualProcessing);
    }

    private MainViewModel CreateViewModel(AppServiceGraph services) =>
        new(
            services,
            new JsonSettingsStore(Path.Combine(_tempDir, "settings.json")),
            new FakeStartupManager(),
            new AppSettings(),
            action => action());

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    private static readonly DeviceInventoryItem[] Inventory =
    [
        new(
            new Device("DEV1", "GPU", "NVIDIA", "Display", ["PCI\\DEV1"], [], DeviceStatus.Ok, 0),
            null)
    ];

    private sealed class StaticScanner(DeviceInventoryItem[] inventory) : IHardwareScanner
    {
        public Task<IReadOnlyList<DeviceInventoryItem>> ScanAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DeviceInventoryItem>>(inventory);
    }

    private sealed class ThrowingScanner : IHardwareScanner
    {
        public Task<IReadOnlyList<DeviceInventoryItem>> ScanAsync(CancellationToken cancellationToken = default) =>
            Task.FromException<IReadOnlyList<DeviceInventoryItem>>(new InvalidOperationException("hardware failure"));
    }

    private sealed class FakeStartupManager : IStartupManager
    {
        public bool IsEnabled() => false;

        public void SetEnabled(bool enabled, string? executablePath = null)
        {
        }
    }
}
