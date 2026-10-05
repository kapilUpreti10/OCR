using System.Globalization;

namespace ScreenRegionOcr.Services.Ocr;

/// <summary>
/// Locates the folder that holds the pretrained <c>*.traineddata</c> model files.
/// <para>
/// Resolution order:
/// <list type="number">
///   <item><c>TESSDATA_PREFIX</c> / <c>TESSDATA_PATH</c> environment variable</item>
///   <item><c>tessdata</c> next to the executable</item>
///   <item><c>tessdata</c> in the repository's <c>src\ScreenRegionOcr</c> folder (dev runs)</item>
///   <item>A standard Tesseract-OCR installation under <c>Program Files</c></item>
/// </list>
/// </para>
/// </summary>
public static class TessDataLocator
{
    private const string TrainedDataExtension = ".traineddata";

    public static string Resolve()
    {
        foreach (var candidate in EnumerateCandidates())
        {
            if (Directory.Exists(candidate) &&
                Directory.EnumerateFiles(candidate, "*" + TrainedDataExtension).Any())
            {
                return candidate;
            }
        }

        // Nothing found: return the conventional location so the error message is actionable.
        return Path.Combine(AppContext.BaseDirectory, "tessdata");
    }

    /// <summary>
    /// Lists language codes present in the folder, sorted alphabetically.
    /// </summary>
    public static IReadOnlyCollection<string> DiscoverLanguages(string directory)
    {
        if (!Directory.Exists(directory)) return Array.Empty<string>();

        return Directory
            .EnumerateFiles(directory, "*" + TrainedDataExtension, SearchOption.TopDirectoryOnly)
            .Select(path => Path.GetFileName(path))
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name[..^TrainedDataExtension.Length].ToLowerInvariant())
            .Where(code => code.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(code => code, StringComparer.Ordinal)
            .ToArray();
    }

    private static IEnumerable<string> EnumerateCandidates()
    {
        foreach (var variable in new[] { "TESSDATA_PREFIX", "TESSDATA_PATH" })
        {
            var value = Environment.GetEnvironmentVariable(variable);
            if (!string.IsNullOrWhiteSpace(value)) yield return value;
        }

        var baseDirectory = AppContext.BaseDirectory;
        yield return Path.Combine(baseDirectory, "tessdata");

        var projectDirectory = FindProjectDirectory(baseDirectory);
        if (projectDirectory is not null)
            yield return Path.Combine(projectDirectory, "tessdata");

        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        if (!string.IsNullOrWhiteSpace(programFiles))
        {
            yield return Path.Combine(programFiles, "Tesseract-OCR", "tessdata");
            yield return Path.Combine(programFiles, "Tesseract-OCR", "tessdata", "best");
        }
    }

    /// <summary>
    /// Walks up from the binary location looking for the project folder, so running
    /// straight from <c>bin\Debug\net9.0-windows</c> still resolves the source tessdata.
    /// </summary>
    private static string? FindProjectDirectory(string startDirectory)
    {
        var directory = new DirectoryInfo(startDirectory);

        for (var depth = 0; depth < 8 && directory is not null; depth++, directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "ScreenRegionOcr.csproj");
            if (File.Exists(candidate)) return directory.FullName;
        }

        return null;
    }

    public static string Describe() =>
        string.Create(CultureInfo.InvariantCulture, $"Resolved tessdata directory: {Resolve()}");
}