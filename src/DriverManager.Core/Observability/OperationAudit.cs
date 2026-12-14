using System.Reflection;

namespace DriverManager.Core.Observability;

/// <summary>
/// Ponto de acesso ambiente à trilha de auditoria de operações de escrita.
/// Antes da configuração do host todas as chamadas são no-op.
/// </summary>
public static class OperationAudit
{
    private static readonly AsyncLocal<string?> CurrentCorrelation = new();
    private static IOperationAuditLogger _current = NullOperationAuditLogger.Instance;
    private static string? _version;

    public static IOperationAuditLogger Current
    {
        get => _current;
        set => _current = value ?? NullOperationAuditLogger.Instance;
    }

    public static string? CorrelationId => CurrentCorrelation.Value;

    public static string BeginCorrelation(string? correlationId = null)
    {
        string id = string.IsNullOrWhiteSpace(correlationId)
            ? Guid.NewGuid().ToString("N")
            : correlationId.Trim();
        CurrentCorrelation.Value = id;
        return id;
    }

    public static void ClearCorrelation() => CurrentCorrelation.Value = null;

    public static void Record(
        string operation,
        string result,
        IReadOnlyDictionary<string, object?>? data = null,
        string? correlationId = null)
    {
        string id = !string.IsNullOrWhiteSpace(correlationId)
            ? correlationId
            : CurrentCorrelation.Value ?? Guid.NewGuid().ToString("N");

        _current.Record(new OperationAuditEntry(
            Timestamp: DateTimeOffset.UtcNow,
            CorrelationId: id,
            Operation: operation,
            Result: result,
            Version: GetVersion(),
            Data: OperationAuditSanitizer.Sanitize(data)));
    }

    public static string GetVersion()
    {
        if (_version is not null)
        {
            return _version;
        }

        Assembly assembly = typeof(OperationAudit).Assembly;
        string? informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        string version = !string.IsNullOrWhiteSpace(informational)
            ? informational.Split('+', 2)[0]
            : assembly.GetName().Version?.ToString() ?? "unknown";

        _version = version;
        return version;
    }
}
