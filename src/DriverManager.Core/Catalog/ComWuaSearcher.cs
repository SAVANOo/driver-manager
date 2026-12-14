namespace DriverManager.Core.Catalog;

/// <summary>
/// Queries the local Windows Update Agent (WUA) COM API for pending driver updates.
/// </summary>
public sealed class ComWuaSearcher : IWuaSearcher
{
    /// <summary>
    /// Executes the search pending drivers operation.
    /// </summary>
    public IReadOnlyList<RawWuaDriverUpdate> SearchPendingDrivers(bool online)
    {
        Type? sessionType = Type.GetTypeFromProgID("Microsoft.Update.Session");
        if (sessionType is null)
        {
            return Array.Empty<RawWuaDriverUpdate>();
        }

        dynamic session = Activator.CreateInstance(sessionType)!;
        dynamic searcher = session.CreateUpdateSearcher();
        searcher.Online = online;

        dynamic result = searcher.Search("IsInstalled=0 and Type='Driver'");
        dynamic updates = result.Updates;
        int count = (int)updates.Count;

        var list = new List<RawWuaDriverUpdate>(count);
        for (int i = 0; i < count; i++)
        {
            dynamic update = updates.Item(i);
            string updateId = SafeGet(() => (string?)update.Identity?.UpdateID) ?? Guid.NewGuid().ToString("N");
            string title = SafeGet(() => (string?)update.Title) ?? "Windows Update Driver";
            string? manufacturer = SafeGet(() => (string?)update.DriverManufacturer);
            string? hardwareId = SafeGet(() => (string?)update.DriverHardwareID);
            DateTime? verDate = SafeGet<DateTime?>(() => (DateTime?)update.DriverVerDate);
            string? model = SafeGet(() => (string?)update.DriverModel);
            string? driverClass = SafeGet(() => (string?)update.DriverClass);

            list.Add(new RawWuaDriverUpdate(
                UpdateId: updateId,
                Title: title,
                DriverManufacturer: manufacturer,
                DriverHardwareId: hardwareId,
                DriverVerDate: verDate,
                DriverModel: model,
                DriverClass: driverClass));
        }

        return list;
    }

    private static T? SafeGet<T>(Func<T?> getter)
    {
        try
        {
            return getter();
        }
        catch
        {
            return default;
        }
    }
}
