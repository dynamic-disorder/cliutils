using CliUtils;

using Shouldly;

using Spectre.Console;
using Spectre.Console.Testing;

using Xunit;

namespace CliUtils.Tests;

/// <summary>
/// Pins the rendering contract in the console helpers: a translation row is one coloured line with
/// no literal tags, a plain write keeps its brackets, and a table lookup that misses a property
/// yields an empty cell rather than an exception.
/// </summary>
public sealed class ConsoleRenderingTests : IDisposable
{
    private readonly IAnsiConsole _original;
    private readonly TestConsole _console = new();

    /// <summary>
    /// Redirects the static console to a test console for the duration of one test.
    /// </summary>
    public ConsoleRenderingTests()
    {
        _original = AnsiConsole.Console;
        AnsiConsole.Console = _console;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        AnsiConsole.Console = _original;
        _console.Dispose();
    }

    /// <summary>
    /// Verifies the translation row is built from markup, so no tag text reaches the output.
    /// </summary>
    [Fact]
    public void WriteTranslation_RendersOneRowWithoutLiteralTags()
    {
        // When: a translation pair is written
        RichConsole.WriteTranslation("source [x]", "target [y]", 1, 2);

        // Then: the text survives with its brackets and no tag is printed literally
        string output = _console.Output;
        output.ShouldContain("source [x]");
        output.ShouldContain("target [y]");
        output.ShouldNotContain("[yellow]");
        output.ShouldNotContain("[green]");
    }

    /// <summary>
    /// Verifies that the plain write path does not parse markup, which is what the old docs claimed.
    /// </summary>
    [Fact]
    public void WriteLine_WritesBracketsLiterally()
    {
        // When: a bracketed message is written through the plain helper
        ConsoleHelper.WriteLine("[red]markup[/]", ConsoleColor.Red);

        // Then: the brackets are still there
        _console.Output.ShouldContain("[red]markup[/]");
    }

    /// <summary>
    /// Verifies a table column naming a property the type does not have yields an empty cell.
    /// </summary>
    [Fact]
    public void WriteTable_UnknownProperty_RendersAnEmptyCellInsteadOfThrowing()
    {
        // Given: one row with a Name property
        var rows = new[] { new Row("Ada") };

        // When/Then: the missing column does not throw, and the known value is shown
        Should.NotThrow(() => RichConsole.WriteTable(rows, "Name", "Missing"));
        _console.Output.ShouldContain("Ada");
    }

    private sealed class Row
    {
        public Row(string name)
        {
            Name = name;
        }

        public string Name { get; }
    }
}
