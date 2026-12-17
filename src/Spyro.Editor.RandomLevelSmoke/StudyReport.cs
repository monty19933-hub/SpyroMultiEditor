// Command-line study destinations must never open an input disc, save or project for writing.
internal static class StudyReport
{
    public static void RequirePath(string path)
    {
        if (Path.GetExtension(path).ToLowerInvariant() is not (".csv" or ".tsv" or ".txt" or ".json" or ".jsonl" or ".md"))
            throw new ArgumentException("Choose a new .tsv, .txt, .csv or .json report path. The input discs go in the RANDOM_*_DISC settings.");
        if (File.Exists(path) || Directory.Exists(path))
            throw new IOException("Choose an unused report name. The existing file was left alone.");
    }

    public static int Run(string path, Func<int> study)
    {
        try
        {
            RequirePath(path);
            return study();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or FormatException)
        {
            Console.Error.WriteLine($"Could not generate the report. {e.Message}");
            return 2;
        }
    }

    public static StreamWriter Open(string path)
    {
        RequirePath(path);
        return new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None));
    }

    public static void Write(string path, IEnumerable<string> rows)
    {
        using var writer = Open(path);
        foreach (var row in rows) writer.WriteLine(row);
    }
}
