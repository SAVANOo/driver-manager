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
