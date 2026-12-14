using DriverManager.Core.Results;

namespace DriverManager.Core.Catalog;

/// <summary>
/// Falha tipada da camada COM do Windows Update Agent (indisponível, exceção COM
/// ou timeout). Permite que o scan trate a origem como indisponível sem propagar
/// detalhes de interop nem derrubar os demais provedores.
/// </summary>
public sealed class WuaComException : InvalidOperationException
{
    /// <summary>
    /// Initializes a new instance of <see cref="WuaComException"/>.
    /// </summary>
    public WuaComException(ErrorCode errorCode, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        if (errorCode is not (ErrorCode.WuaComUnavailable or ErrorCode.WuaComFailure or ErrorCode.WuaComTimeout))
        {
            throw new ArgumentOutOfRangeException(nameof(errorCode), "Código de erro não pertence à camada WUA COM.");
        }

        ErrorCode = errorCode;
    }

    /// <summary>
    /// Gets or sets the error code.
    /// </summary>
    public ErrorCode ErrorCode { get; }
}
