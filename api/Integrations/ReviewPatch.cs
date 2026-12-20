using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ReviewHub.Integrations;

internal sealed record CodeLocation(string Path, int Line);

/// <summary>
/// O modelo recebe identificadores de linhas adicionadas. Arquivo e linha
/// vêm do próprio diff, nunca de caminhos arbitrários sugeridos pelo modelo.
/// </summary>
internal sealed class ReviewPatch
{
    private const int MaximumBytes = 64 * 1024;
    internal const int MaximumFiles = 100;
    private const string NewFileHeader = "+++ b/";
    private const string InvalidPatch = "O diff está incompleto ou contém um formato não suportado.";
    private static readonly Regex HunkHeader = new(
        @"^@@ -[0-9]+(?:,(?<oldCount>[0-9]+))? \+(?<start>[0-9]+)(?:,(?<newCount>[0-9]+))? @@",
        RegexOptions.NonBacktracking);

    private readonly List<CodeLocation> locations = [];
    private readonly StringBuilder annotated = new();
    private string? path;
    private int fileCount;
    private int oldRemaining;
    private int newRemaining;
    private int nextLine;
    private bool hasHunk;

    internal ReviewPatch(string diff)
    {
        using StringReader reader = new(ValidateSize(diff));
        while (reader.ReadLine() is string line)
        {
            if (line.StartsWith(@"\ No newline", StringComparison.Ordinal)) continue;
            if (oldRemaining > 0 || newRemaining > 0)
            {
                ReadChange(line);
            }
            else
            {
                ReadHeader(line);
            }
            annotated.Append(line).Append('\n');
        }

        if (oldRemaining != 0 || newRemaining != 0 || !hasHunk || locations.Count == 0)
        {
            throw new ProviderException("Diff incompleto ou sem linhas adicionadas para revisão.");
        }
    }

    public string Text => annotated.ToString();

    public CodeLocation Locate(int anchor)
    {
        if (anchor <= 0 || anchor > locations.Count)
        {
            throw new ProviderException("A revisão indicou uma linha inexistente no diff.");
        }
        return locations[anchor - 1];
    }

    internal static string ValidateSize(string diff)
    {
        if (Encoding.UTF8.GetByteCount(diff) > MaximumBytes || string.IsNullOrWhiteSpace(diff) || diff.Contains('\0'))
        {
            throw new ProviderException("O diff está vazio, é binário ou excede o limite de revisão.");
        }
        return diff;
    }

    private void ReadHeader(string line)
    {
        if (line.StartsWith("diff --git ", StringComparison.Ordinal))
        {
            if ((fileCount > 0 && !hasHunk) || fileCount >= MaximumFiles)
            {
                throw new ProviderException("Há arquivos sem diff de texto ou o PR excede o limite de arquivos.");
            }
            fileCount++;
            path = null;
            hasHunk = false;
        }
        else if (line.StartsWith(NewFileHeader, StringComparison.Ordinal))
        {
            path = line[NewFileHeader.Length..].TrimEnd('\t');
            if (string.IsNullOrWhiteSpace(path) || path.Any(char.IsControl))
            {
                throw new ProviderException(InvalidPatch);
            }
        }
        else if (line.StartsWith("@@", StringComparison.Ordinal))
        {
            Match header = HunkHeader.Match(line);
            if (!header.Success || fileCount == 0)
            {
                throw new ProviderException(InvalidPatch);
            }
            oldRemaining = ReadNumber(header.Groups["oldCount"]);
            newRemaining = ReadNumber(header.Groups["newCount"]);
            nextLine = ReadNumber(header.Groups["start"]);
            if (newRemaining > 0 && (path is null || nextLine <= 0 || nextLine > int.MaxValue - newRemaining))
            {
                throw new ProviderException(InvalidPatch);
            }
            hasHunk = true;
        }
        else if (hasHunk || line.StartsWith("Binary files ", StringComparison.Ordinal))
        {
            throw new ProviderException(InvalidPatch);
        }
    }

    private static int ReadNumber(Group number)
    {
        // Na notação unificada, a contagem omitida representa uma linha.
        if (!number.Success) return 1;
        if (int.TryParse(number.Value, CultureInfo.InvariantCulture, out int value)) return value;
        throw new ProviderException(InvalidPatch);
    }

    private void ReadChange(string line)
    {
        if (line.StartsWith('+'))
        {
            if (path is null || newRemaining == 0) throw new ProviderException(InvalidPatch);
            locations.Add(new CodeLocation(path, nextLine));
            annotated.Append("[A").Append(locations.Count).Append("] ");
        }
        else if (!line.StartsWith('-') && !line.StartsWith(' '))
        {
            throw new ProviderException(InvalidPatch);
        }

        if (!line.StartsWith('+')) oldRemaining--;
        if (!line.StartsWith('-'))
        {
            newRemaining--;
            nextLine++;
        }
        if (oldRemaining < 0 || newRemaining < 0)
        {
            throw new ProviderException(InvalidPatch);
        }
    }
}
