namespace DriverManager.Core.Results;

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
