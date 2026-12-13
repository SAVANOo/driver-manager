using DriverManager.Desktop.Infrastructure;

namespace DriverManager.Tests.Desktop;

public sealed class SingleInstanceTests
{
    [Fact]
    public void TryAcquire_IsExclusiveUntilDisposed()
    {
        using var first = new SingleInstance();
        Assert.True(first.TryAcquire());

        using var second = new SingleInstance();
        Assert.False(second.TryAcquire());

        first.Dispose();

        using var third = new SingleInstance();
        Assert.True(third.TryAcquire());
    }
}
