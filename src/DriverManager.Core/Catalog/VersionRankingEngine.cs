using DriverManager.Core.Models;

namespace DriverManager.Core.Catalog;

/// <summary>
/// Default implementation of <see cref="IVersionRankingEngine"/> supporting StabilityFirst and LatestFirst policies.
/// </summary>
public sealed class VersionRankingEngine : IVersionRankingEngine
{
    private static readonly IReadOnlyDictionary<UpdateClassification, int> BaseScores =
        new Dictionary<UpdateClassification, int>
        {
            [UpdateClassification.Missing] = 400,
            [UpdateClassification.Faulty] = 350,
            [UpdateClassification.Outdated] = 200,
            [UpdateClassification.GameRuntime] = 150,
        };

    private static readonly IReadOnlyDictionary<DeviceStatus, UpdateClassification> DirectStatusClassifications =
        new Dictionary<DeviceStatus, UpdateClassification>
        {
            [DeviceStatus.MissingDriver] = UpdateClassification.Missing,
            [DeviceStatus.Faulty] = UpdateClassification.Faulty,
        };

    private static readonly IReadOnlyDictionary<ProviderSource, int> StabilitySourceBonuses =
        new Dictionary<ProviderSource, int>
        {
            [ProviderSource.WindowsUpdate] = 120,
        };

    private static readonly IReadOnlyDictionary<SignatureStatus, int> StabilitySignatureBonuses =
        new Dictionary<SignatureStatus, int>
        {
            [SignatureStatus.Valid] = 60,
        };

    private static readonly IReadOnlyDictionary<SignatureStatus, int> LatestSignatureBonuses =
        new Dictionary<SignatureStatus, int>
        {
            [SignatureStatus.Valid] = 5,
        };

    private static readonly IReadOnlyDictionary<RankingPolicy, Func<DriverPackage, int>> PolicyBonuses =
        new Dictionary<RankingPolicy, Func<DriverPackage, int>>
        {
            [RankingPolicy.StabilityFirst] = ComputeStabilityBonus,
            [RankingPolicy.LatestFirst] = ComputeLatestBonus,
        };

    /// <summary>
    /// Executes the evaluate operation.
    /// </summary>
    public IReadOnlyList<DriverCandidate> Evaluate(
        IReadOnlyList<DeviceInventoryItem> inventory,
        IReadOnlyList<DriverPackage> packages,
        IReadOnlySet<string> ignoredKeys,
        RankingPolicy policy)
    {
        var candidates = new List<DriverCandidate>();
        var seenPairs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (DriverPackage package in packages)
        {
            if (ignoredKeys.Contains(package.PackageId))
            {
                continue;
            }

            if (package.Source == ProviderSource.GameRuntime)
            {
                candidates.Add(CreateCandidate(
                    item: null,
                    package,
                    UpdateClassification.GameRuntime,
                    policy,
                    matchReason: "Runtime de jogo recomendado"));
                continue;
            }

            foreach (DeviceInventoryItem item in inventory)
            {
                if (IsDeviceIgnored(item.Device, ignoredKeys))
                {
                    continue;
                }

                string? matchedHwId = FindMatch(item.Device, package.MatchingHardwareIds);
                if (matchedHwId is null)
                {
                    continue;
                }

                UpdateClassification? classification = Classify(item, package);
                if (classification is null)
                {
                    continue;
                }

                string dedupeKey = $"{item.Device.DeviceId}|{package.PackageId}";
                if (!seenPairs.Add(dedupeKey))
                {
                    continue;
                }

                candidates.Add(CreateCandidate(
                    item,
                    package,
                    classification.Value,
                    policy,
                    matchReason: $"Hardware ID: {matchedHwId}"));
            }
        }

        candidates.Sort((left, right) =>
        {
            int scoreCmp = right.RankScore.CompareTo(left.RankScore);
            if (scoreCmp != 0)
            {
                return scoreCmp;
            }

            int verCmp = VersionComparer.CompareVersions(right.Package.Version, left.Package.Version);
            if (verCmp != 0)
            {
                return verCmp;
            }

            return Nullable.Compare(right.Package.ReleaseDate, left.Package.ReleaseDate);
        });

        return candidates;
    }

    private static DriverCandidate CreateCandidate(
        DeviceInventoryItem? item,
        DriverPackage package,
        UpdateClassification classification,
        RankingPolicy policy,
        string matchReason)
    {
        int score = ComputeScore(package, classification, policy);
        return new DriverCandidate(
            InventoryItem: item,
            Package: package,
            Classification: classification,
            RankScore: score,
            MatchReason: matchReason);
    }

    private static bool IsDeviceIgnored(Device device, IReadOnlySet<string> ignoredKeys)
    {
        return ignoredKeys.Contains(device.DeviceId)
            || device.HardwareIds.Any(ignoredKeys.Contains);
    }

    private static string? FindMatch(Device device, IReadOnlyList<string> packageHardwareIds)
    {
        if (packageHardwareIds.Count == 0)
        {
            return null;
        }

        var packageSet = new HashSet<string>(packageHardwareIds, StringComparer.OrdinalIgnoreCase);
        return device.HardwareIds.Concat(device.CompatibleIds).FirstOrDefault(packageSet.Contains);
    }

    private static UpdateClassification? Classify(DeviceInventoryItem item, DriverPackage package)
    {
        if (DirectStatusClassifications.TryGetValue(item.Device.Status, out UpdateClassification direct))
        {
            return direct;
        }

        if (package.Source == ProviderSource.WindowsUpdate)
        {
            // Windows Update only returns updates applicable & not yet installed for this machine.
            return UpdateClassification.Outdated;
        }

        bool isNewer = VersionComparer.IsNewer(
            package.Version,
            package.ReleaseDate,
            item.InstalledDriver?.DriverVersion,
            item.InstalledDriver?.DriverDate);

        return isNewer ? UpdateClassification.Outdated : null;
    }

    private static int ComputeScore(
        DriverPackage package,
        UpdateClassification classification,
        RankingPolicy policy)
    {
        int score = BaseScores.TryGetValue(classification, out int baseScore) ? baseScore : 100;
        return score + PolicyBonuses[policy](package);
    }

    private static int ComputeStabilityBonus(DriverPackage package)
    {
        int bonus = Lookup(StabilitySourceBonuses, package.Source)
            + Lookup(StabilitySignatureBonuses, package.SignatureStatus);

        if (package.IsWhql)
        {
            bonus += 100;
        }

        return bonus;
    }

    private static int ComputeLatestBonus(DriverPackage package)
    {
        int bonus = package.ReleaseDate.HasValue
            ? Math.Clamp(package.ReleaseDate.Value.Year - 2015, 0, 30) * 30
                + package.ReleaseDate.Value.Month * 2
            : 0;

        if (package.IsWhql)
        {
            bonus += 10;
        }

        return bonus + Lookup(LatestSignatureBonuses, package.SignatureStatus);
    }

    private static int Lookup<TKey>(IReadOnlyDictionary<TKey, int> table, TKey key)
        where TKey : notnull
    {
        return table.TryGetValue(key, out int value) ? value : 0;
    }
}
