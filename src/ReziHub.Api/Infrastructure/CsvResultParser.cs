using System.Globalization;
using System.Text;

namespace ReziHub.Api.Infrastructure;

public sealed record ParsedExamResultRow(
    int Position,
    int CompetitionNumber,
    string CountyCode,
    string CandidateName,
    bool IsAnonymous,
    int SimpleScore,
    double WeightedScore);

public sealed record CsvParseResult(
    IReadOnlyList<ParsedExamResultRow> Rows,
    int SkippedLines,
    bool HasValidHeader = true);

public static class CsvResultParser
{
    private const char Delimiter = ',';
    private const int MaxCountyCodeLength = 16;
    private const int MaxCandidateNameLength = 200;

    private static readonly string[] RequiredColumns =
    [
        "Pozitie",
        "Nr_Concurs",
        "Judet",
        "Nume_Prenume",
        "Scor_Simplu",
        "Scor_Ponderat"
    ];

    public static async Task<CsvParseResult> ParseAsync(Stream stream, CancellationToken ct = default)
    {
        using var reader = new StreamReader(
            stream,
            Encoding.UTF8,
            detectEncodingFromByteOrderMarks: true,
            leaveOpen: true);

        string? headerLine;
        do
        {
            ct.ThrowIfCancellationRequested();
            headerLine = await reader.ReadLineAsync(ct);
        } while (headerLine is not null && string.IsNullOrWhiteSpace(headerLine));

        if (headerLine is null)
        {
            return new CsvParseResult([], 0, HasValidHeader: false);
        }

        var headerFields = SplitCsvLine(headerLine);
        if (headerFields is null || !TryBuildColumnMap(headerFields, out var colMap))
        {
            return new CsvParseResult([], 0, HasValidHeader: false);
        }

        var rows = new List<ParsedExamResultRow>();
        var skippedLines = 0;

        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var line = await reader.ReadLineAsync(ct);
            if (line is null)
            {
                break;
            }

            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            if (!TryParseDataLine(line, colMap, out var parsedRow))
            {
                skippedLines++;
                continue;
            }

            rows.Add(parsedRow);
        }

        return new CsvParseResult(rows, skippedLines);
    }

    private static bool TryBuildColumnMap(List<string> headers, out ColumnMap colMap)
    {
        var indices = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < headers.Count; i++)
        {
            indices[headers[i]] = i;
        }

        foreach (var required in RequiredColumns)
        {
            if (!indices.ContainsKey(required))
            {
                colMap = default;
                return false;
            }
        }

        // source_file column is intentionally ignored (not stored in DB).
        colMap = new ColumnMap(
            indices["Pozitie"],
            indices["Nr_Concurs"],
            indices["Judet"],
            indices["Nume_Prenume"],
            indices["Scor_Simplu"],
            indices["Scor_Ponderat"]);
        return true;
    }

    private static bool TryParseDataLine(string line, ColumnMap colMap, out ParsedExamResultRow row)
    {
        row = null!;

        var fields = SplitCsvLine(line);
        if (fields is null || fields.Count <= colMap.MaxIndex)
        {
            return false;
        }

        if (!int.TryParse(fields[colMap.Position], NumberStyles.Integer, CultureInfo.InvariantCulture, out var position) ||
            !int.TryParse(fields[colMap.CompetitionNumber], NumberStyles.Integer, CultureInfo.InvariantCulture, out var competitionNumber) ||
            !int.TryParse(fields[colMap.SimpleScore], NumberStyles.Integer, CultureInfo.InvariantCulture, out var simpleScore) ||
            !double.TryParse(fields[colMap.WeightedScore], NumberStyles.Float, CultureInfo.InvariantCulture, out var weightedScore) ||
            !double.IsFinite(weightedScore))
        {
            return false;
        }

        var countyCode = fields[colMap.County].ToUpperInvariant();
        var candidateName = fields[colMap.CandidateName];

        if (string.IsNullOrEmpty(countyCode) || countyCode.Length > MaxCountyCodeLength ||
            string.IsNullOrEmpty(candidateName) || candidateName.Length > MaxCandidateNameLength)
        {
            return false;
        }

        var isAnonymous = candidateName.Contains("cerere anonimat", StringComparison.OrdinalIgnoreCase);

        row = new ParsedExamResultRow(
            position,
            competitionNumber,
            countyCode,
            candidateName,
            isAnonymous,
            simpleScore,
            weightedScore);
        return true;
    }

    private static List<string>? SplitCsvLine(string line)
    {
        var fields = new List<string>(7);
        var current = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < line.Length; i++)
        {
            var ch = line[i];

            if (ch == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                {
                    current.Append('"');
                    i++;
                }
                else
                {
                    inQuotes = !inQuotes;
                }
            }
            else if (ch == Delimiter && !inQuotes)
            {
                fields.Add(CleanField(current.ToString()));
                current.Clear();
            }
            else
            {
                current.Append(ch);
            }
        }

        if (inQuotes)
        {
            return null;
        }

        fields.Add(CleanField(current.ToString()));
        return fields;
    }

    private static string CleanField(string raw)
    {
        var trimmed = raw.Trim();
        if (trimmed.Length >= 2 && trimmed[0] == '"' && trimmed[^1] == '"')
        {
            trimmed = trimmed[1..^1].Trim();
        }

        return trimmed;
    }

    private readonly record struct ColumnMap(
        int Position,
        int CompetitionNumber,
        int County,
        int CandidateName,
        int SimpleScore,
        int WeightedScore)
    {
        public int MaxIndex => Math.Max(
            Math.Max(Math.Max(Position, CompetitionNumber), Math.Max(County, CandidateName)),
            Math.Max(SimpleScore, WeightedScore));
    }
}
