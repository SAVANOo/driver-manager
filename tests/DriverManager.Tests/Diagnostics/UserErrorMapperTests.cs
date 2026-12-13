using DriverManager.Core.Diagnostics;

namespace DriverManager.Tests.Diagnostics;

public sealed class UserErrorMapperTests
{
    [Theory]
    [InlineData(typeof(UnauthorizedAccessException), "acesso negado")]
    [InlineData(typeof(TimeoutException), "tempo limite")]
    [InlineData(typeof(OperationCanceledException), "cancelada")]
    [InlineData(typeof(FileNotFoundException), "não foi encontrado")]
    [InlineData(typeof(IOException), "leitura/escrita")]
    [InlineData(typeof(InvalidOperationException), "não permitiu concluir")]
    [InlineData(typeof(ArgumentException), "erro inesperado")]
    public void ToUserMessage_MapsExceptionTypesToFriendlyReason(Type exceptionType, string expectedFragment)
    {
        var exception = (Exception)Activator.CreateInstance(exceptionType)!;

        string message = UserErrorMapper.ToUserMessage(exception, "Instalar driver");

        Assert.StartsWith("Instalar driver:", message, StringComparison.Ordinal);
        Assert.Contains(expectedFragment, message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(UserErrorMapper.LogHint, message, StringComparison.Ordinal);
    }

    [Fact]
    public void ToUserMessage_NeverLeaksRawExceptionMessageOrPaths()
    {
        var exception = new InvalidOperationException(
            @"Falha em C:\Users\savio\AppData\Local\DriverManager\state.db com stack trace interno");

        string message = UserErrorMapper.ToUserMessage(exception, "Backup");

        Assert.DoesNotContain("C:\\Users", message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("stack trace", message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("state.db", message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ToUserMessage_UacCancelled_IsExplained()
    {
        var exception = new System.ComponentModel.Win32Exception(1223);

        string message = UserErrorMapper.ToUserMessage(exception, "Atualizar");

        Assert.Contains("UAC", message, StringComparison.Ordinal);
    }
}
