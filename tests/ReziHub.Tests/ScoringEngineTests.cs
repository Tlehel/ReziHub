using ReziHub.Analytics.FSharp;

namespace ReziHub.Tests;

public class ScoringEngineTests
{
    [Theory]
    [InlineData(936, 561.6)]
    [InlineData(937, 562.2)]
    [InlineData(944, 566.4)]
    public void PassingThreshold_Computes60PercentOfMaxScore(int maxScore, double expected)
    {
        var result = ScoringEngine.PassingThreshold(maxScore);

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData(1000, 850, 599, "Failed")]
    [InlineData(1000, 850, 600, "Passed")]
    [InlineData(1000, 850, 849, "Passed")]
    [InlineData(1000, 850, 850, "Top10Percent")]
    public void ClassifyScore_ReturnsExpectedScoreBand(
        int maxScore,
        int top10Cutoff,
        int simpleScore,
        string expectedBand)
    {
        var band = ScoringEngine.ClassifyScore(maxScore, top10Cutoff, simpleScore);

        Assert.Equal(expectedBand, ScoringEngine.BandToString(band));
    }

    [Fact]
    public void CalculatePercentile_EmptyArray_ReturnsZero()
    {
        var percentile = ScoringEngine.CalculatePercentile([], 700);

        Assert.Equal(0.0, percentile);
    }

    [Fact]
    public void ComputeStatistics_ValidSamples_ComputesCountsAveragesAndCountyGrouping()
    {
        ResultSample[] samples =
        [
            new("B", 800, 80.5),
            new("B", 700, 70.5),
            new("B", 500, 50.1),
            new("CJ", 900, 90.25),
            new("TM", 400, 40.0)
        ];

        var stats = ScoringEngine.ComputeStatistics(2025, 1000, samples);

        Assert.Equal(2025, stats.Year);
        Assert.Equal(1000, stats.MaxScore);
        Assert.Equal(600.0, stats.PassingThreshold);
        Assert.Equal(5, stats.TotalCandidates);
        Assert.Equal(3, stats.PassedCount);
        Assert.Equal(2, stats.FailedCount);
        Assert.Equal(60.0, stats.PassRatePercent);
        Assert.Equal(660.0, stats.AverageSimpleScore);
        Assert.Equal(66.27, stats.AverageWeightedScore);
        Assert.Equal(700.0, stats.MedianSimpleScore);
        Assert.Equal(900, stats.Top10Cutoff);

        Assert.Equal(3, stats.ByCounty.Length);
        Assert.Equal("CJ", stats.ByCounty[0].CountyCode);
        Assert.Equal(900.0, stats.ByCounty[0].AverageSimpleScore);

        Assert.Equal("B", stats.ByCounty[1].CountyCode);
        Assert.Equal(3, stats.ByCounty[1].CandidateCount);
        Assert.Equal(2, stats.ByCounty[1].PassedCount);
        Assert.Equal(66.67, stats.ByCounty[1].PassRatePercent);
        Assert.Equal(666.67, stats.ByCounty[1].AverageSimpleScore);
        Assert.Equal(67.03, stats.ByCounty[1].AverageWeightedScore);

        Assert.Equal("TM", stats.ByCounty[2].CountyCode);
        Assert.Equal(0, stats.ByCounty[2].PassedCount);
        Assert.Equal(0.0, stats.ByCounty[2].PassRatePercent);
    }

    [Fact]
    public void EvaluateChances_CoversAllGuardBranches()
    {
        const int maxScore = 1000;
        int[] allScores = [500, 600, 650, 700, 800];
        OpeningSample[] openings =
        [
            new(1, "Cardiology", "Cluj-Napoca", "Loc", 2),
            new(2, "Radiology", "Bucuresti", "Post", 0)
        ];

        var ineligible = ScoringEngine.EvaluateChances(maxScore, openings, 550, allScores);
        var lowAndFull = ScoringEngine.EvaluateChances(maxScore, openings, 600, allScores);
        var borderline = ScoringEngine.EvaluateChances(maxScore, openings, 650, allScores);
        var high = ScoringEngine.EvaluateChances(maxScore, openings, 700, allScores);

        Assert.Equal("Ineligible", ineligible[0].ChanceLevel);
        Assert.Equal("Ineligible", ineligible[1].ChanceLevel);

        Assert.Equal("Low", lowAndFull[0].ChanceLevel);
        Assert.Equal(40.0, lowAndFull[0].CandidatePercentile);
        Assert.Equal("Full", lowAndFull[1].ChanceLevel);

        Assert.Equal("Borderline", borderline[0].ChanceLevel);
        Assert.Equal(60.0, borderline[0].CandidatePercentile);

        Assert.Equal("High", high[0].ChanceLevel);
        Assert.Equal(80.0, high[0].CandidatePercentile);
    }
}
