using DriverManager.Core.Results;

namespace DriverManager.Tests.Results;

public sealed class OperationResultTests
{
    [Fact]
    public void Success_CarriesValueAndNoErrorCode()
    {
        OperationResult<string> result = OperationResult.Success<string>("ok");

        Assert.True(result.Succeeded);
        Assert.Equal(ErrorCode.None, result.ErrorCode);
        Assert.Equal("ok", result.Value);
    }

    [Fact]
    public void Failure_CarriesEnumeratedCodeWithoutValue()
    {
        OperationResult<string> result = OperationResult.Failure<string>(ErrorCode.NotAdministrator, "negado");

        Assert.False(result.Succeeded);
        Assert.Equal(ErrorCode.NotAdministrator, result.ErrorCode);
        Assert.Null(result.Value);
    }

    [Fact]
    public void OperationException_ExposesErrorCode()
    {
        var exception = new OperationException(ErrorCode.DownloadHttpsRequired, "HTTPS obrigatório");

        Assert.Equal(ErrorCode.DownloadHttpsRequired, exception.ErrorCode);
    }
}
