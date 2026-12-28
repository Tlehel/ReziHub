using System.Text;
using ReziHub.Api.Infrastructure;

namespace ReziHub.Tests;

public class CsvResultParserTests
{
    [Fact]
    public async Task Parse_ValidRows_MapsScoresAndInvariantCultureDecimal()
    {
        const string csv = """
            Pozitie,Nr_Concurs,Judet,Nume_Prenume,Scor_Simplu,Scor_Ponderat,source_file
            1,2495,b,TRIFU M. ANDREI,944,699.850281,3
            2,1012,cj,"POPESCU, ION",812,610.25,3
            """;

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(csv));

        var result = await CsvResultParser.ParseAsync(stream);

        Assert.True(result.HasValidHeader);
        Assert.Equal(0, result.SkippedLines);
        Assert.Equal(2, result.Rows.Count);

        var first = result.Rows[0];
        Assert.Equal(1, first.Position);
        Assert.Equal(2495, first.CompetitionNumber);
        Assert.Equal("B", first.CountyCode);
        Assert.Equal("TRIFU M. ANDREI", first.CandidateName);
        Assert.False(first.IsAnonymous);
        Assert.Equal(944, first.SimpleScore);
        Assert.Equal(699.850281, first.WeightedScore, precision: 6);

        var second = result.Rows[1];
        Assert.Equal("CJ", second.CountyCode);
        Assert.Equal("POPESCU, ION", second.CandidateName);
        Assert.Equal(610.25, second.WeightedScore, precision: 6);
    }

    [Fact]
    public async Task Parse_AnonymousMarkerAndMalformedLines_SetsIsAnonymousAndCountsSkipped()
    {
        const string csv = """
            Pozitie,Nr_Concurs,Judet,Nume_Prenume,Scor_Simplu,Scor_Ponderat,source_file
            1,100,TM,Cerere anonimat #1,750,555.5,1

            2,101,IS,BAD SCORE,not_an_int,400.0,1
            3,102,BV
            4,103,CJ,"UNCLOSED QUOTE,700,500.0,1
            """;

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(csv));

        var result = await CsvResultParser.ParseAsync(stream);

        Assert.True(result.HasValidHeader);
        Assert.Single(result.Rows);
        Assert.True(result.Rows[0].IsAnonymous);
        Assert.Equal("TM", result.Rows[0].CountyCode);
        Assert.Equal(3, result.SkippedLines);
    }
}
