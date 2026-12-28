namespace ReziHub.Analytics.FSharp

open System

/// Performance tier for a residency exam candidate relative to the session.
type ScoreBand =
    | Top10Percent
    | Passed
    | Failed

/// Minimal exam result projection passed from C# into the analytics engine.
type ResultSample =
    { CountyCode: string
      SimpleScore: int
      WeightedScore: float }

/// Minimal residency opening projection passed from C# for chance evaluation.
type OpeningSample =
    { OpeningId: int
      SpecialtyName: string
      TrainingCenter: string
      OpeningType: string
      RemainingSlots: int }

/// Aggregated statistics for a single county within an exam session.
type CountySummary =
    { CountyCode: string
      CandidateCount: int
      PassedCount: int
      PassRatePercent: float
      AverageSimpleScore: float
      AverageWeightedScore: float }

/// Complete session-level analytics summary computed from exam results.
type SessionStatistics =
    { Year: int
      MaxScore: int
      PassingThreshold: float
      TotalCandidates: int
      PassedCount: int
      FailedCount: int
      PassRatePercent: float
      AverageSimpleScore: float
      AverageWeightedScore: float
      MedianSimpleScore: float
      Top10Cutoff: int
      ByCounty: CountySummary[] }

/// Estimated admission chance for a single residency opening.
type ChanceAssessment =
    { OpeningId: int
      SpecialtyName: string
      TrainingCenter: string
      OpeningType: string
      RemainingSlots: int
      CandidatePercentile: float
      ChanceLevel: string }

/// Pure functional scoring and statistics engine designed for C# interoperability.
[<AbstractClass; Sealed>]
type ScoringEngine =
    static member private Round2(value: float) = Math.Round(value, 2)

    /// Computes the Romanian residency exam passing threshold (60% of max score).
    static member PassingThreshold(maxScore: int) : float =
        ScoringEngine.Round2(float maxScore * 0.6)

    /// Computes the 90th-percentile cutoff score from all session simple scores.
    static member Top10Cutoff(allSimpleScores: int[]) : int =
        if allSimpleScores.Length = 0 then
            0
        else
            let sorted = allSimpleScores |> Array.sort
            let index = Math.Clamp(int (Math.Ceiling(0.9 * float sorted.Length)) - 1, 0, sorted.Length - 1)
            sorted.[index]

    /// Classifies a candidate's simple score into Failed, Passed, or Top10Percent.
    static member ClassifyScore(maxScore: int, top10Cutoff: int, simpleScore: int) : ScoreBand =
        let threshold = ScoringEngine.PassingThreshold maxScore

        match float simpleScore with
        | s when s < threshold -> Failed
        | _ when simpleScore >= top10Cutoff -> Top10Percent
        | _ -> Passed

    /// Converts a ScoreBand discriminated union value into its string representation.
    static member BandToString(band: ScoreBand) : string =
        match band with
        | Top10Percent -> "Top10Percent"
        | Passed -> "Passed"
        | Failed -> "Failed"

    /// Calculates the percentage of candidates scoring less than or equal to candidateScore.
    static member CalculatePercentile(allSimpleScores: int[], candidateScore: int) : float =
        if allSimpleScores.Length = 0 then
            0.0
        else
            let atOrBelow =
                allSimpleScores
                |> Array.filter (fun score -> score <= candidateScore)
                |> Array.length

            ScoringEngine.Round2(float atOrBelow * 100.0 / float allSimpleScores.Length)

    /// Computes overall and per-county statistics (sorted by average simple score descending).
    static member ComputeStatistics(year: int, maxScore: int, samples: ResultSample[]) : SessionStatistics =
        let threshold = ScoringEngine.PassingThreshold maxScore

        if samples.Length = 0 then
            { Year = year
              MaxScore = maxScore
              PassingThreshold = threshold
              TotalCandidates = 0
              PassedCount = 0
              FailedCount = 0
              PassRatePercent = 0.0
              AverageSimpleScore = 0.0
              AverageWeightedScore = 0.0
              MedianSimpleScore = 0.0
              Top10Cutoff = 0
              ByCounty = [||] }
        else
            let total = samples.Length
            let scores = samples |> Array.map (fun s -> s.SimpleScore) |> Array.sort
            let mid = total / 2

            let median =
                if total % 2 = 0 then
                    ScoringEngine.Round2(float (scores.[mid - 1] + scores.[mid]) / 2.0)
                else
                    float scores.[mid]

            let passedCount =
                samples
                |> Array.filter (fun s -> float s.SimpleScore >= threshold)
                |> Array.length

            let byCounty =
                samples
                |> Seq.groupBy (fun s -> s.CountyCode)
                |> Seq.map (fun (county, items) ->
                    let group = items |> Seq.toArray
                    let count = group.Length
                    let countyPassed =
                        group
                        |> Array.filter (fun s -> float s.SimpleScore >= threshold)
                        |> Array.length

                    { CountyCode = county
                      CandidateCount = count
                      PassedCount = countyPassed
                      PassRatePercent = ScoringEngine.Round2(float countyPassed * 100.0 / float count)
                      AverageSimpleScore = group |> Array.averageBy (fun s -> float s.SimpleScore) |> ScoringEngine.Round2
                      AverageWeightedScore = group |> Array.averageBy (fun s -> s.WeightedScore) |> ScoringEngine.Round2 })
                |> Seq.toArray
                |> Array.sortByDescending (fun c -> c.AverageSimpleScore)

            { Year = year
              MaxScore = maxScore
              PassingThreshold = threshold
              TotalCandidates = total
              PassedCount = passedCount
              FailedCount = total - passedCount
              PassRatePercent = ScoringEngine.Round2(float passedCount * 100.0 / float total)
              AverageSimpleScore = samples |> Array.averageBy (fun s -> float s.SimpleScore) |> ScoringEngine.Round2
              AverageWeightedScore = samples |> Array.averageBy (fun s -> s.WeightedScore) |> ScoringEngine.Round2
              MedianSimpleScore = median
              Top10Cutoff = ScoringEngine.Top10Cutoff scores
              ByCounty = byCounty }

    /// Evaluates a candidate's admission chance level for each provided residency opening.
    static member EvaluateChances
        (maxScore: int, openings: OpeningSample[], candidateScore: int, allSimpleScores: int[])
        : ChanceAssessment[] =
        let threshold = ScoringEngine.PassingThreshold maxScore
        let percentile = ScoringEngine.CalculatePercentile(allSimpleScores, candidateScore)

        openings
        |> Array.map (fun opening ->
            let chanceLevel =
                match float candidateScore, opening.RemainingSlots, percentile with
                | s, _, _ when s < threshold -> "Ineligible"
                | _, slots, _ when slots <= 0 -> "Full"
                | _, _, p when p >= 75.0 -> "High"
                | _, _, p when p >= 50.0 -> "Borderline"
                | _ -> "Low"

            { OpeningId = opening.OpeningId
              SpecialtyName = opening.SpecialtyName
              TrainingCenter = opening.TrainingCenter
              OpeningType = opening.OpeningType
              RemainingSlots = opening.RemainingSlots
              CandidatePercentile = percentile
              ChanceLevel = chanceLevel })
