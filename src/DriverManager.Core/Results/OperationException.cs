namespace DriverManager.Core.Results;

/// <summary>
/// Exceção de operação com código enumerado, para APIs que ainda propagam falha
/// via exceção em vez de <see cref="OperationResult{T}"/>.
/// </summary>
public sealed class OperationException : InvalidOperationException
{
    /// <summary>
    /// Initializes a new instance of <see cref="OperationException"/>.
    /// </summary>
    public OperationException(ErrorCode errorCode, string message)
        : base(message)
    {
        ErrorCode = errorCode;
    }

    /// <summary>
    /// Gets or sets the error code.
    /// </summary>
    public ErrorCode ErrorCode { get; }
}
