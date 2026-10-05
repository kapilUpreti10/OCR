using System.Text;
using ScreenRegionOcr.Services.Abstractions;

namespace ScreenRegionOcr.Services.Text;

/// <summary>
/// Cleans raw OCR output so the clipboard receives something usable rather than the
/// engine's raw guess: normalises line endings, strips control characters, removes
/// repeated whitespace and trims trailing blanks.
/// </summary>
public sealed class TextPostProcessor : ITextPostProcessor
{
    private readonly bool _preserveLineBreaks;
    private readonly bool _collapseWhitespace;

    public TextPostProcessor(bool preserveLineBreaks = true, bool collapseWhitespace = true)
    {
        _preserveLineBreaks = preserveLineBreaks;
        _collapseWhitespace = collapseWhitespace;
    }

    public string Process(string rawText)
    {
        if (string.IsNullOrEmpty(rawText)) return string.Empty;

        var text = NormalizeLineEndings(rawText);
        text = RemoveControlCharacters(text);
        text = NormalizeNonBreakingSpaces(text);

        text = _preserveLineBreaks
            ? ProcessLines(text)
            : ProcessSingleLine(text);

        return text.Trim();
    }

    private static string NormalizeLineEndings(string text) =>
        text.Replace("\r\n", "\n").Replace('\r', '\n');

    /// <summary>
    /// Drops C0 control characters (Tesseract sometimes emits stray form feeds) while
    /// keeping tab and newline.
    /// </summary>
    private static string RemoveControlCharacters(string text)
    {
        var builder = new StringBuilder(text.Length);

        foreach (var ch in text)
        {
            if (ch == '\n' || ch == '\t')
                builder.Append(ch);
            else if (!char.IsControl(ch))
                builder.Append(ch);
        }

        return builder.ToString();
    }

    private static string NormalizeNonBreakingSpaces(string text) =>
        text.Replace('\u00A0', ' ')
            .Replace('\u2007', ' ')
            .Replace('\u202F', ' ');

    private string ProcessLines(string text)
    {
        var lines = text.Split('\n');
        var builder = new StringBuilder(text.Length);

        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i].Trim();

            if (_collapseWhitespace)
                line = CollapseInnerWhitespace(line);

            if (line.Length == 0)
                continue;

            if (builder.Length > 0)
                builder.Append(Environment.NewLine);

            builder.Append(line);
        }

        return builder.ToString();
    }

    private string ProcessSingleLine(string text)
    {
        var lines = text.Split('\n');
        var joined = string.Join(" ", lines.Where(l => !string.IsNullOrWhiteSpace(l)).Select(l => l.Trim()));

        return _collapseWhitespace ? CollapseInnerWhitespace(joined) : joined;
    }

    /// <summary>
    /// Collapses runs of spaces to a single space. Screen text is single-spaced in
    /// practice, so this removes most OCR word-splitting artefacts.
    /// </summary>
    private static string CollapseInnerWhitespace(string text)
    {
        if (!text.Contains("  ", StringComparison.Ordinal)) return text;

        var builder = new StringBuilder(text.Length);
        var previousWasSpace = false;

        foreach (var ch in text)
        {
            if (ch == ' ')
            {
                if (previousWasSpace) continue;
                previousWasSpace = true;
            }
            else
            {
                previousWasSpace = false;
            }

            builder.Append(ch);
        }

        return builder.ToString();
    }
}