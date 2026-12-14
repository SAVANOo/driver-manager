using DriverManager.Core.Catalog;
using DriverManager.Core.Results;

namespace DriverManager.Tests.Catalog;

public sealed class WuaComRunnerTests
{
    [Fact]
    public async Task RunAsync_OnWindows_RunsOperationOnDedicatedStaThread()
    {
        (int managedId, ApartmentState apartment) = await WuaComRunner.RunAsync(() =>
            (Environment.CurrentManagedThreadId, Thread.CurrentThread.GetApartmentState()));

        Assert.NotEqual(Environment.CurrentManagedThreadId, managedId);
        if (OperatingSystem.IsWindows())
        {
            Assert.Equal(ApartmentState.STA, apartment);
        }
    }

    [Fact]
    public async Task RunAsync_WhenOperationThrows_ThrowsTypedWuaComException()
    {
        WuaComException error = await Assert.ThrowsAsync<WuaComException>(() =>
            WuaComRunner.RunAsync<int>(() => throw new InvalidOperationException("COM unavailable")));

        Assert.Equal(ErrorCode.WuaComFailure, error.ErrorCode);
        Assert.IsType<InvalidOperationException>(error.InnerException);
    }

    [Fact]
    public async Task RunAsync_WhenOperationExceedsTimeout_ThrowsTypedTimeout()
    {
        using var release = new ManualResetEventSlim(false);

        WuaComException error = await Assert.ThrowsAsync<WuaComException>(() =>
            WuaComRunner.RunAsync(
                () =>
                {
                    release.Wait(TimeSpan.FromSeconds(5));
                    return 0;
                },
                TimeSpan.FromMilliseconds(50)));

        Assert.Equal(ErrorCode.WuaComTimeout, error.ErrorCode);
        release.Set();
    }
}
