using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using DriverManager.Core.Installation;
using DriverManager.Core.Results;

namespace DriverManager.Core.Elevation;

/// <summary>
/// Interpreta os argumentos do processo elevado: <c>--elevated-run &lt;request&gt; &lt;result&gt;</c>.
/// </summary>
public static class ElevationArguments
{
    /// <summary>
    /// Holds the switch value.
    /// </summary>
    public const string Switch = "--elevated-run";

    /// <summary>
    /// Executes the try parse operation.
    /// </summary>
    public static bool TryParse(IReadOnlyList<string> args, out string requestPath, out string resultPath)
    {
        requestPath = string.Empty;
        resultPath = string.Empty;

        int index = -1;
        for (int i = 0; i < args.Count; i++)
        {
            if (args[i].Equals(Switch, StringComparison.OrdinalIgnoreCase))
            {
                index = i;
                break;
            }
        }

        if (index < 0 || index + 2 >= args.Count)
        {
            return false;
        }

        requestPath = args[index + 1];
        resultPath = args[index + 2];
        return !string.IsNullOrWhiteSpace(requestPath) && !string.IsNullOrWhiteSpace(resultPath);
    }
}
