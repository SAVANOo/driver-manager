using DriverManager.Cli;

namespace DriverManager.Tests.Cli;

public sealed class ArgParserTests
{
    [Theory]
    [InlineData("-h")]
    [InlineData("--help")]
    [InlineData("help")]
    public void Parse_HelpForms_ReturnShowHelp(string helpToken)
    {
        ParsedArgs parsed = ArgParser.Parse([helpToken, "--unknown"], [], []);

        Assert.True(parsed.ShowHelp);
        Assert.True(parsed.Succeeded);
    }

    [Fact]
    public void Parse_UnknownOption_ReturnsError()
    {
        ParsedArgs parsed = ArgParser.Parse(["--nope"], ["--json"], []);

        Assert.False(parsed.Succeeded);
        Assert.Contains("Opção desconhecida", parsed.Error, StringComparison.Ordinal);
        Assert.Contains("--nope", parsed.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void Parse_MissingValue_ReturnsError()
    {
        ParsedArgs parsed = ArgParser.Parse(["--limit"], ["--json"], ["--limit"]);

        Assert.False(parsed.Succeeded);
        Assert.Contains("exige um valor", parsed.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void Parse_FlagsAndValues_AreCaptured()
    {
        ParsedArgs parsed = ArgParser.Parse(
            ["--json", "--faulty-only", "--class", "Display", "--search", "NVIDIA"],
            ["--json", "--faulty-only"],
            ["--class", "--search"]);

        Assert.True(parsed.Succeeded);
        Assert.True(parsed.HasFlag("--json"));
        Assert.True(parsed.HasFlag("--faulty-only"));
        Assert.Equal("Display", parsed.GetValue("--class"));
        Assert.Equal("NVIDIA", parsed.GetValue("--search"));
    }

    [Fact]
    public void Parse_InlineValueWithEquals_IsAccepted()
    {
        ParsedArgs parsed = ArgParser.Parse(["--policy=latest"], [], ["--policy"]);

        Assert.True(parsed.Succeeded);
        Assert.Equal("latest", parsed.GetValue("--policy"));
    }

    [Fact]
    public void Parse_Positionals_ArePreservedInOrder()
    {
        ParsedArgs parsed = ArgParser.Parse(
            ["add", "PCI\\VEN_10DE", "--reason", "teste"],
            [],
            ["--reason"]);

        Assert.True(parsed.Succeeded);
        Assert.Equal(["add", "PCI\\VEN_10DE"], parsed.Positionals);
        Assert.Equal("teste", parsed.GetValue("--reason"));
    }

    [Fact]
    public void Parse_IsCaseInsensitiveForOptionNames()
    {
        ParsedArgs parsed = ArgParser.Parse(["--JSON"], ["--json"], []);

        Assert.True(parsed.HasFlag("--json"));
    }

    [Fact]
    public void Parse_DuplicateFlags_DoNotFail()
    {
        ParsedArgs parsed = ArgParser.Parse(["--json", "--json"], ["--json"], []);

        Assert.True(parsed.Succeeded);
        Assert.True(parsed.HasFlag("--json"));
    }

    [Fact]
    public void Parse_LastValueWins()
    {
        ParsedArgs parsed = ArgParser.Parse(
            ["--device", "Display", "--device", "Net"],
            [],
            ["--device"]);

        Assert.Equal("Net", parsed.GetValue("--device"));
    }

    [Fact]
    public void TryGetPositiveInt_RejectsZeroNegativeAndText()
    {
        ParsedArgs zero = ArgParser.Parse(["--limit", "0"], [], ["--limit"]);
        ParsedArgs negative = ArgParser.Parse(["--limit", "-5"], [], ["--limit"]);
        ParsedArgs text = ArgParser.Parse(["--limit", "abc"], [], ["--limit"]);

        Assert.False(zero.TryGetPositiveInt("--limit", out _));
        Assert.False(negative.TryGetPositiveInt("--limit", out _));
        Assert.False(text.TryGetPositiveInt("--limit", out _));
    }

    [Fact]
    public void Parse_CommandOptionSets_AcceptDocumentedOptions()
    {
        // Cada entrada replica o conjunto declarado por um comando da CLI.
        (string[] Args, string[] Flags, string[] Valued)[] commandCases =
        [
            (["--json", "--faulty-only", "--class", "Display", "--search", "x", "--limit", "5"],
                ["--json", "--faulty-only"], ["--class", "--search", "--limit"]),
            (["--all", "--dry-run", "--no-restore-point", "--device", "Net", "--out", "C:\\tmp"],
                ["--all", "--dry-run", "--no-restore-point"], ["--device", "--out"]),
            (["--all", "--dry-run", "--no-restore-point", "--include-games", "--online", "--include-catalog", "--device", "Net", "--policy", "latest"],
                ["--all", "--dry-run", "--no-restore-point", "--include-games", "--online", "--include-catalog"], ["--device", "--policy"]),
            (["--json", "--include-games", "--online", "--include-catalog", "--policy", "stability"],
                ["--json", "--include-games", "--online", "--include-catalog"], ["--policy"]),
            (["--json", "--limit", "10"], ["--json"], ["--limit"]),
            (["C:\\pkg\\driver.inf", "--dry-run", "--no-restore-point"],
                ["--dry-run", "--no-restore-point"], []),
            (["42", "--dry-run"], ["--dry-run"], []),
            (["--json"], ["--json"], [])
        ];

        foreach ((string[] commandArgs, string[] flags, string[] valued) in commandCases)
        {
            ParsedArgs parsed = ArgParser.Parse(commandArgs, flags, valued);
            Assert.True(parsed.Succeeded, parsed.Error);
        }

        ParsedArgs ignoreAdd = ArgParser.Parse(["PCI\\VEN", "--reason", "motivo"], [], ["--reason"]);
        Assert.True(ignoreAdd.Succeeded, ignoreAdd.Error);
        Assert.Equal("motivo", ignoreAdd.GetValue("--reason"));
    }
}
