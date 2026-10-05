using ScreenRegionOcr.Services.Text;
using Xunit;

namespace ScreenRegionOcr.Tests;

public class TextPostProcessorTests
{
    private readonly TextPostProcessor _processor = new();

    [Fact]
    public void Empty_input_stays_empty()
    {
        Assert.Equal(string.Empty, _processor.Process(string.Empty));
        Assert.Equal(string.Empty, _processor.Process(null!));
    }

    [Theory]
    [InlineData("Hello  World", "Hello World")]
    [InlineData("a     b", "a b")]
    [InlineData("  leading and trailing  ", "leading and trailing")]
    public void Collapses_runs_of_spaces_and_trims(string input, string expected)
    {
        Assert.Equal(expected, _processor.Process(input));
    }

    [Fact]
    public void Normalises_crlf_to_environment_newlines()
    {
        var result = _processor.Process("line1\r\nline2\r\nline3");

        Assert.Equal($"line1{Environment.NewLine}line2{Environment.NewLine}line3", result);
    }

    [Fact]
    public void Strips_control_characters_but_keeps_tab_and_newline()
    {
        var result = _processor.Process("a\0b\fc\nd\te");

        Assert.Equal($"abc{Environment.NewLine}d\te", result);
    }

    [Fact]
    public void Replaces_non_breaking_space_with_regular_space()
    {
        var result = _processor.Process("Hello\u00A0World");

        Assert.Equal("Hello World", result);
    }

    [Fact]
    public void Drops_blank_lines_between_content()
    {
        var result = _processor.Process("a\n\n\n\nb");

        Assert.Equal($"a{Environment.NewLine}b", result);
    }

    [Fact]
    public void Preserves_interior_single_spaces()
    {
        Assert.Equal("The quick brown fox", _processor.Process("The quick brown fox"));
    }
}