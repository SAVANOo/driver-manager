namespace DriverManager.Core.Results;

/// <summary>
/// Resultado tipado de uma operação: sucesso carrega um valor e falha carrega um
/// <see cref="ErrorCode"/> enumerado. A mensagem textual é apenas detalhe para
/// log/CLI; fluxo de controle e UI devem usar o código.
/// </summary>
public sealed record OperationResult<T>(
    bool Succeeded,
    ErrorCode ErrorCode,
    T? Value,
    string Message);

public sealed record OperationResult(
    bool Succeeded,
    ErrorCode ErrorCode,
    string Message)
{
    public static OperationResult Success(string message = "") =>
        new(true, ErrorCode.None, message);

    public static OperationResult Failure(ErrorCode errorCode, string message) =>
        new(false, errorCode, message);

    public static OperationResult<T> Success<T>(T value, string message = "") =>
        new(true, ErrorCode.None, value, message);

    public static OperationResult<T> Failure<T>(ErrorCode errorCode, string message) =>
        new(false, errorCode, default, message);
}

/// <summary>
/// Exceção de operação com código enumerado, para APIs que ainda propagam falha
/// via exceção em vez de <see cref="OperationResult{T}"/>.
/// </summary>
public sealed class OperationException : InvalidOperationException
{
    public OperationException(ErrorCode errorCode, string message)
        : base(message)
    {
        ErrorCode = errorCode;
    }

    public ErrorCode ErrorCode { get; }
}
