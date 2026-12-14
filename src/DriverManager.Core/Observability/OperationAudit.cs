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

    /// <summary>
    /// Gets or sets the current.
    /// </summary>
    public static IOperationAuditLogger Current
    {
        get => _current;
        set => _current = value ?? NullOperationAuditLogger.Instance;
    }

    /// <summary>
    /// Gets or sets the correlation id.
    /// </summary>
    public static string? CorrelationId => CurrentCorrelation.Value;

    /// <summary>
    /// Executes the begin correlation operation.
    /// </summary>
    public static string BeginCorrelation(string? correlationId = null)
    {
        string id = string.IsNullOrWhiteSpace(correlationId)
            ? Guid.NewGuid().ToString("N")
            : correlationId.Trim();
        CurrentCorrelation.Value = id;
        return id;
    }

    /// <summary>
    /// Executes the clear correlation operation.
    /// </summary>
    public static void ClearCorrelation() => CurrentCorrelation.Value = null;

    /// <summary>
    /// Executes the record operation.
    /// </summary>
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

    /// <summary>
    /// Executes the get version operation.
    /// </summary>
    public static string GetVersion()
    {
        if (_version is not null)
        {
            return _version;
        }

        string version = AppVersion.Value;
        _version = version;
        return version;
    }
}
