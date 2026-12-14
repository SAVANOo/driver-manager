namespace DriverManager.Core.Results;

/// <summary>
/// Resultado tipado de uma operação: sucesso carrega um valor e falha carrega um
/// <see cref="ErrorCode"/> enumerado. A mensagem textual é apenas detalhe para
/// log/CLI; fluxo de controle e UI devem usar o código.
/// </summary>
/// <param name="Succeeded">The succeeded value.</param>
/// <param name="ErrorCode">The error code value.</param>
/// <param name="Value">The value value.</param>
/// <param name="Message">The message value.</param>
public sealed record OperationResult<T>(
    bool Succeeded,
    ErrorCode ErrorCode,
    T? Value,
    string Message);

/// <summary>
/// Represents the operation result record.
/// </summary>
/// <param name="Succeeded">The succeeded value.</param>
/// <param name="ErrorCode">The error code value.</param>
/// <param name="Message">The message value.</param>
/// <summary>
/// Represents the operation result record.
/// </summary>
public sealed record OperationResult(
    bool Succeeded,
    ErrorCode ErrorCode,
    string Message)
{
    /// <summary>
    /// Executes the success operation.
    /// </summary>
    public static OperationResult Success(string message = "") =>
        new(true, ErrorCode.None, message);

    /// <summary>
    /// Executes the failure operation.
    /// </summary>
    public static OperationResult Failure(ErrorCode errorCode, string message) =>
        new(false, errorCode, message);

    /// <summary>
    /// Executes the success operation.
    /// </summary>
    public static OperationResult<T> Success<T>(T value, string message = "") =>
        new(true, ErrorCode.None, value, message);

    /// <summary>
    /// Executes the failure operation.
    /// </summary>
    public static OperationResult<T> Failure<T>(ErrorCode errorCode, string message) =>
        new(false, errorCode, default, message);
}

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
