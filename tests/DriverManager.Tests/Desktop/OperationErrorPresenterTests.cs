using DriverManager.Core.Elevation;
using DriverManager.Core.Results;
using DriverManager.Desktop;

namespace DriverManager.Tests.Desktop;

public sealed class OperationErrorPresenterTests
{
    [Fact]
    public void ToMessage_WhenFailed_MapsErrorCodeInsteadOfRawMessage()
    {
        var result = new ElevationResult(
            Succeeded: false,
            RebootRequired: false,
            HistoryId: null,
            Message: "raw-internal-message",
            ErrorCode: ErrorCode.NotAdministrator);

        string message = OperationErrorPresenter.ToMessage(result);

        Assert.Equal(Strings.Get("ErrorNotAdministrator"), message);
        Assert.DoesNotContain("raw-internal-message", message, StringComparison.Ordinal);
    }

    [Fact]
    public void ToMessage_WhenSucceeded_KeepsSuccessDetail()
    {
        var result = new ElevationResult(true, false, null, "Driver atualizado.");

        Assert.Equal("Driver atualizado.", OperationErrorPresenter.ToMessage(result));
    }

    [Theory]
    [InlineData(ErrorCode.ElevationCancelled, "ErrorElevationCancelled")]
    [InlineData(ErrorCode.BackupExportFailed, "ErrorBackupFailed")]
    [InlineData(ErrorCode.DownloadHostNotAllowed, "ErrorDownloadFailed")]
    [InlineData(ErrorCode.DatabaseNewerVersion, "ErrorDatabaseNewerVersion")]
    public void Map_UsesDedicatedUiStringKey(ErrorCode code, string expectedKey)
    {
        Assert.Equal(Strings.Get(expectedKey), OperationErrorPresenter.Map(code));
    }
}
