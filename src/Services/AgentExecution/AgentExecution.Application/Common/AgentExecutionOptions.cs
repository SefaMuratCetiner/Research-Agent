namespace AgentExecution.Application.Common;

/// <summary>Tuning for the agent roles. Bound from <c>AgentExecution</c> and checked at startup.</summary>
public sealed class AgentExecutionOptions
{
    public const string SectionName = "AgentExecution";

    /// <summary>Price of one billed web search, charged to the step's budget.</summary>
    public decimal SearchCostUsd { get; set; } = 0.008m;

    public int MaxResultsPerQuery { get; set; } = 5;
    public int MaxQueriesPerSubQuestion { get; set; } = 3;
    public int MaxSourcesPerSubQuestion { get; set; } = 4;
    public int MaxSourceCharacters { get; set; } = 30_000;
    public int MaxFindingsPerSource { get; set; } = 5;
    public int MaxSubQuestions { get; set; } = 6;
    public int KnowledgeRecallTop { get; set; } = 15;
    public int JudgeBatchSize { get; set; } = 8;
    public int MaxParallelism { get; set; } = 4;

    public int PlanMaxOutputTokens { get; set; } = 2_000;
    public int ExtractMaxOutputTokens { get; set; } = 1_500;
    public int JudgeMaxOutputTokens { get; set; } = 1_000;
    public int SynthesizeMaxOutputTokens { get; set; } = 4_000;

    public IEnumerable<string> Validate()
    {
        if (SearchCostUsd is < 0 or > 1)
        {
            yield return "AgentExecution:SearchCostUsd must be between 0 and 1.";
        }

        foreach (var (name, value, min, max) in new[]
        {
            (nameof(MaxResultsPerQuery), MaxResultsPerQuery, 1, 20),
            (nameof(MaxQueriesPerSubQuestion), MaxQueriesPerSubQuestion, 1, 5),
            (nameof(MaxSourcesPerSubQuestion), MaxSourcesPerSubQuestion, 1, 10),
            (nameof(MaxSourceCharacters), MaxSourceCharacters, 1_000, 200_000),
            (nameof(MaxFindingsPerSource), MaxFindingsPerSource, 1, 20),
            (nameof(MaxSubQuestions), MaxSubQuestions, 1, 10),
            (nameof(KnowledgeRecallTop), KnowledgeRecallTop, 0, 50),
            (nameof(JudgeBatchSize), JudgeBatchSize, 1, 30),
            (nameof(MaxParallelism), MaxParallelism, 1, 16),
            (nameof(PlanMaxOutputTokens), PlanMaxOutputTokens, 256, 32_000),
            (nameof(ExtractMaxOutputTokens), ExtractMaxOutputTokens, 256, 32_000),
            (nameof(JudgeMaxOutputTokens), JudgeMaxOutputTokens, 256, 32_000),
            (nameof(SynthesizeMaxOutputTokens), SynthesizeMaxOutputTokens, 256, 64_000),
        })
        {
            if (value < min || value > max)
            {
                yield return $"AgentExecution:{name} must be between {min} and {max}.";
            }
        }
    }
}
