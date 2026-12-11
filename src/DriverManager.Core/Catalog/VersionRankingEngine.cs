using DriverManager.Core.Models;

namespace DriverManager.Core.Catalog;

/// <summary>
/// Default implementation of <see cref="IVersionRankingEngine"/> supporting StabilityFirst and LatestFirst policies.
/// </summary>
public sealed class VersionRankingEngine : IVersionRankingEngine
{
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
                int score = ComputeScore(package, UpdateClassification.GameRuntime, policy);
                candidates.Add(new DriverCandidate(
                    InventoryItem: null,
                    Package: package,
                    Classification: UpdateClassification.GameRuntime,
                    RankScore: score,
                    MatchReason: "Runtime de jogo recomendado"));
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

                int score = ComputeScore(package, classification.Value, policy);
                candidates.Add(new DriverCandidate(
                    InventoryItem: item,
                    Package: package,
                    Classification: classification.Value,
                    RankScore: score,
                    MatchReason: $"Hardware ID: {matchedHwId}"));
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

    private static bool IsDeviceIgnored(Device device, IReadOnlySet<string> ignoredKeys)
    {
        if (ignoredKeys.Contains(device.DeviceId))
        {
            return true;
        }

        return device.HardwareIds.Any(ignoredKeys.Contains);
    }

    private static string? FindMatch(Device device, IReadOnlyList<string> packageHardwareIds)
    {
        if (packageHardwareIds.Count == 0)
        {
            return null;
        }

        var packageSet = new HashSet<string>(packageHardwareIds, StringComparer.OrdinalIgnoreCase);

        foreach (string hwId in device.HardwareIds)
        {
            if (packageSet.Contains(hwId))
            {
                return hwId;
            }
        }

        foreach (string compatId in device.CompatibleIds)
        {
            if (packageSet.Contains(compatId))
            {
                return compatId;
            }
        }

        return null;
    }

    private static UpdateClassification? Classify(DeviceInventoryItem item, DriverPackage package)
    {
        if (item.Device.Status == DeviceStatus.MissingDriver)
        {
            return UpdateClassification.Missing;
        }

        if (item.Device.Status == DeviceStatus.Faulty)
        {
            return UpdateClassification.Faulty;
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
        int score = classification switch
        {
            UpdateClassification.Missing => 400,
            UpdateClassification.Faulty => 350,
            UpdateClassification.Outdated => 200,
            UpdateClassification.GameRuntime => 150,
            _ => 100
        };

        if (policy == RankingPolicy.StabilityFirst)
        {
            if (package.Source == ProviderSource.WindowsUpdate)
            {
                score += 120;
            }

            if (package.IsWhql)
            {
                score += 100;
            }

            if (package.SignatureStatus == SignatureStatus.Valid)
            {
                score += 60;
            }
        }
        else
        {
            if (package.ReleaseDate.HasValue)
            {
                score += Math.Clamp(package.ReleaseDate.Value.Year - 2015, 0, 30) * 30
                    + package.ReleaseDate.Value.Month * 2;
            }

            if (package.IsWhql)
            {
                score += 10;
            }

            if (package.SignatureStatus == SignatureStatus.Valid)
            {
                score += 5;
            }
        }

        return score;
    }
}
