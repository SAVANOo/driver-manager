using System.Text.Json.Serialization;
using DriverManager.Core.Backup;
using DriverManager.Core.Catalog;
using DriverManager.Core.Hardware;
using DriverManager.Core.Installation;
using DriverManager.Core.Models;
using DriverManager.Core.Persistence;
using DriverManager.Core.Security;
using DriverManager.Core.System;

WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory
});

string? configuredUrls = Environment.GetEnvironmentVariable("ASPNETCORE_URLS");
if (string.IsNullOrWhiteSpace(configuredUrls))
{
    string port = Environment.GetEnvironmentVariable("DRIVER_MANAGER_PORT") ?? "4320";
    builder.WebHost.UseUrls($"http://127.0.0.1:{port}");
}

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.AddSingleton<IStateRepository, SqliteStateRepository>();
builder.Services.AddSingleton<IHardwareScanner, WmiHardwareScanner>();
builder.Services.AddSingleton<IVersionRankingEngine, VersionRankingEngine>();
builder.Services.AddSingleton<IProcessRunner, SystemProcessRunner>();
builder.Services.AddSingleton<IPrivilegeChecker, WindowsPrivilegeChecker>();
builder.Services.AddSingleton<ISignatureValidator, AuthenticodeSignatureValidator>();
builder.Services.AddSingleton<IRestorePointService, WmiRestorePointService>();
builder.Services.AddSingleton<IBackupService, PnpUtilBackupService>();
builder.Services.AddSingleton<IPackageExtractor, WindowsPackageExtractor>();
builder.Services.AddSingleton<IDriverInstaller, PnpUtilDriverInstaller>();
builder.Services.AddSingleton<IWuaInstaller, ComWuaInstaller>();
builder.Services.AddSingleton(_ => new HttpClient { Timeout = TimeSpan.FromMinutes(5) });
builder.Services.AddSingleton<IResumableDownloader, ResumableHttpDownloader>();
builder.Services.AddSingleton<DriverUpdateOrchestrator>();

WebApplication app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/api/health", (IPrivilegeChecker privilegeChecker) =>
    Results.Ok(new
    {
        status = "ok",
        app = "driver-manager",
        version = "0.3.0",
        isAdministrator = privilegeChecker.IsAdministrator(),
        timestamp = DateTimeOffset.UtcNow
    }));

app.MapGet("/api/inventory", async (
    bool? faultyOnly,
    string? deviceClass,
    string? search,
    IHardwareScanner scanner,
    CancellationToken ct) =>
{
    IReadOnlyList<DeviceInventoryItem> all = await scanner.ScanAsync(ct);
    IEnumerable<DeviceInventoryItem> query = all;

    if (faultyOnly == true)
    {
        query = query.Where(static i => i.Device.Status is DeviceStatus.MissingDriver or DeviceStatus.Faulty);
    }

    if (!string.IsNullOrWhiteSpace(deviceClass))
    {
        query = query.Where(i =>
            !string.IsNullOrWhiteSpace(i.Device.DeviceClass) &&
            i.Device.DeviceClass.Contains(deviceClass, StringComparison.OrdinalIgnoreCase));
    }

    if (!string.IsNullOrWhiteSpace(search))
    {
        query = query.Where(i =>
            i.Device.Name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
            i.Device.DeviceId.Contains(search, StringComparison.OrdinalIgnoreCase) ||
            (!string.IsNullOrWhiteSpace(i.Device.Manufacturer) &&
             i.Device.Manufacturer.Contains(search, StringComparison.OrdinalIgnoreCase)) ||
            i.Device.HardwareIds.Any(id => id.Contains(search, StringComparison.OrdinalIgnoreCase)));
    }

    List<DeviceInventoryItem> items = query.ToList();
    return Results.Ok(new
    {
        summary = new
        {
            total = all.Count,
            ok = all.Count(static i => i.Device.Status == DeviceStatus.Ok),
            missing = all.Count(static i => i.Device.Status == DeviceStatus.MissingDriver),
            faulty = all.Count(static i => i.Device.Status == DeviceStatus.Faulty),
            other = all.Count(static i => i.Device.Status is DeviceStatus.Disabled or DeviceStatus.Disconnected),
            filtered = items.Count
        },
        items
    });
});

app.MapGet("/api/scan", async (
    string? policy,
    bool? includeGames,
    bool? online,
    bool? includeCatalog,
    IHardwareScanner scanner,
    IStateRepository repository,
    IVersionRankingEngine rankingEngine,
    HttpClient httpClient,
    CancellationToken ct) =>
{
    RankingPolicy parsedPolicy = string.Equals(policy, "latest", StringComparison.OrdinalIgnoreCase)
        ? RankingPolicy.LatestFirst
        : RankingPolicy.StabilityFirst;

    IReadOnlyList<DriverCandidate> candidates = await RunScanAsync(
        parsedPolicy,
        includeGames ?? true,
        online ?? false,
        includeCatalog ?? false,
        scanner,
        repository,
        rankingEngine,
        httpClient,
        ct);

    return Results.Ok(new
    {
        policy = parsedPolicy,
        summary = new
        {
            total = candidates.Count,
            outdated = candidates.Count(static c => c.Classification == UpdateClassification.Outdated),
            missing = candidates.Count(static c => c.Classification == UpdateClassification.Missing),
            faulty = candidates.Count(static c => c.Classification == UpdateClassification.Faulty),
            gameRuntime = candidates.Count(static c => c.Classification == UpdateClassification.GameRuntime)
        },
        candidates
    });
});

app.MapGet("/api/history", async (int? limit, IStateRepository repository, CancellationToken ct) =>
{
    IReadOnlyList<UpdateHistoryEntry> entries = await repository.GetHistoryAsync(limit ?? 50, ct);
    return Results.Ok(entries);
});

app.MapGet("/api/ignore", async (IStateRepository repository, CancellationToken ct) =>
{
    IReadOnlyList<IgnoredUpdate> items = await repository.GetIgnoredAsync(ct);
    return Results.Ok(items);
});

app.MapPost("/api/ignore", async (IgnoreRequest request, IStateRepository repository, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.TargetKey))
    {
        return Results.BadRequest(new { error = "TargetKey é obrigatório." });
    }

    await repository.AddIgnoreAsync(request.TargetKey, request.Reason, ct);
    return Results.Ok(new { added = request.TargetKey });
});

app.MapDelete("/api/ignore/{*targetKey}", async (string targetKey, IStateRepository repository, CancellationToken ct) =>
{
    bool removed = await repository.RemoveIgnoreAsync(Uri.UnescapeDataString(targetKey), ct);
    return removed ? Results.Ok(new { removed = targetKey }) : Results.NotFound();
});

app.MapPost("/api/backup", async (
    BackupRequest request,
    IHardwareScanner scanner,
    IBackupService backupService,
    IPrivilegeChecker privilegeChecker,
    CancellationToken ct) =>
{
    bool dryRun = request.DryRun ?? true;
    bool createRp = request.CreateRestorePoint ?? true;

    if (!dryRun && !privilegeChecker.IsAdministrator())
    {
        return Results.Json(
            new { error = "Backup real exige privilégios de Administrador. Use dryRun=true ou execute como Administrador." },
            statusCode: StatusCodes.Status403Forbidden);
    }

    if (request.All == true)
    {
        if (dryRun)
        {
            return Results.Ok(new
            {
                succeeded = true,
                message = $"[DRY-RUN] Backup completo via pnputil /export-driver * (RestorePoint={createRp})."
            });
        }

        BackupExecutionResult allRes = await backupService.BackupAllAsync(null, createRp, ct);
        return Results.Ok(allRes);
    }

    if (string.IsNullOrWhiteSpace(request.DeviceFilter))
    {
        return Results.BadRequest(new { error = "Informe deviceFilter ou all=true." });
    }

    IReadOnlyList<DeviceInventoryItem> inventory = await scanner.ScanAsync(ct);
    List<DeviceInventoryItem> matches = inventory
        .Where(i => i.InstalledDriver?.InfName is not null &&
                    (i.Device.DeviceId.Contains(request.DeviceFilter, StringComparison.OrdinalIgnoreCase) ||
                     i.Device.Name.Contains(request.DeviceFilter, StringComparison.OrdinalIgnoreCase) ||
                     (!string.IsNullOrWhiteSpace(i.Device.DeviceClass) &&
                      i.Device.DeviceClass.Contains(request.DeviceFilter, StringComparison.OrdinalIgnoreCase))))
        .ToList();

    if (matches.Count == 0)
    {
        return Results.NotFound(new { error = $"Nenhum dispositivo com .inf encontrado para '{request.DeviceFilter}'." });
    }

    if (dryRun)
    {
        return Results.Ok(new
        {
            succeeded = true,
            message = $"[DRY-RUN] {matches.Count} dispositivo(s) selecionado(s) para backup (RestorePoint={createRp}).",
            devices = matches.Select(static m => new { m.Device.Name, m.InstalledDriver!.InfName })
        });
    }

    var results = new List<BackupExecutionResult>();
    bool rpFlag = createRp;
    foreach (DeviceInventoryItem match in matches)
    {
        results.Add(await backupService.BackupDeviceAsync(match, null, rpFlag, ct));
        rpFlag = false;
    }

    return Results.Ok(new { succeeded = results.All(static r => r.Succeeded), results });
});

app.MapPost("/api/update", async (
    UpdateRequest request,
    IHardwareScanner scanner,
    IStateRepository repository,
    IVersionRankingEngine rankingEngine,
    DriverUpdateOrchestrator orchestrator,
    HttpClient httpClient,
    CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.PackageId))
    {
        return Results.BadRequest(new { error = "packageId é obrigatório." });
    }

    RankingPolicy parsedPolicy = string.Equals(request.Policy, "latest", StringComparison.OrdinalIgnoreCase)
        ? RankingPolicy.LatestFirst
        : RankingPolicy.StabilityFirst;

    IReadOnlyList<DriverCandidate> candidates = await RunScanAsync(
        parsedPolicy,
        request.IncludeGames ?? true,
        request.Online ?? false,
        request.IncludeCatalog ?? false,
        scanner,
        repository,
        rankingEngine,
        httpClient,
        ct);

    DriverCandidate? target = candidates.FirstOrDefault(c =>
        c.Package.PackageId.Equals(request.PackageId, StringComparison.OrdinalIgnoreCase));

    if (target is null)
    {
        return Results.NotFound(new { error = $"Pacote '{request.PackageId}' não encontrado no scan atual." });
    }

    OrchestrationResult result = await orchestrator.ApplyCandidateAsync(
        target,
        dryRun: request.DryRun ?? true,
        createRestorePoint: request.CreateRestorePoint ?? true,
        cancellationToken: ct);

    return result.Succeeded
        ? Results.Ok(result)
        : Results.BadRequest(result);
});

app.MapPost("/api/rollback/{id:long}", async (
    long id,
    RollbackRequest? request,
    DriverUpdateOrchestrator orchestrator,
    CancellationToken ct) =>
{
    OrchestrationResult result = await orchestrator.RollbackAsync(
        id,
        dryRun: request?.DryRun ?? true,
        cancellationToken: ct);

    return result.Succeeded ? Results.Ok(result) : Results.BadRequest(result);
});

app.Run();

static async Task<IReadOnlyList<DriverCandidate>> RunScanAsync(
    RankingPolicy policy,
    bool includeGames,
    bool online,
    bool includeCatalog,
    IHardwareScanner scanner,
    IStateRepository repository,
    IVersionRankingEngine rankingEngine,
    HttpClient httpClient,
    CancellationToken ct)
{
    IReadOnlyList<DeviceInventoryItem> inventory = await scanner.ScanAsync(ct);
    IReadOnlyList<IgnoredUpdate> ignored = await repository.GetIgnoredAsync(ct);
    var ignoredKeys = ignored.Select(static i => i.TargetKey).ToHashSet(StringComparer.OrdinalIgnoreCase);

    var providers = new List<IDriverCatalogProvider>
    {
        new WuaCatalogProvider(online: online)
    };

    if (includeCatalog)
    {
        providers.Add(new MicrosoftUpdateCatalogProvider(httpClient, repository));
    }

    if (includeGames)
    {
        providers.Add(new WingetGameRuntimeProvider());
    }

    var allPackages = new List<DriverPackage>();
    foreach (IDriverCatalogProvider provider in providers)
    {
        allPackages.AddRange(await provider.SearchAsync(inventory, ct));
    }

    return rankingEngine.Evaluate(inventory, allPackages, ignoredKeys, policy);
}

internal sealed record IgnoreRequest(string TargetKey, string? Reason);
internal sealed record BackupRequest(string? DeviceFilter, bool? All, bool? CreateRestorePoint, bool? DryRun);
internal sealed record UpdateRequest(string PackageId, string? Policy, bool? IncludeGames, bool? Online, bool? IncludeCatalog, bool? CreateRestorePoint, bool? DryRun);
internal sealed record RollbackRequest(bool? DryRun);
