using System.Collections.Concurrent;
using System.Text.Json;
using ResearchAgent.Ai.Abstractions.Common;
using ResearchAgent.Ai.Abstractions.TextGeneration;
using ResearchAgent.SharedKernel;

namespace AgentExecution.Tests.Fakes;

/// <summary>Answers each purpose with a scripted function, as a given provider.</summary>
internal sealed class ScriptedModels : ITextGenerator
{
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);

    public ConcurrentBag<TextGenerationRequest> Requests { get; } = [];
    public Dictionary<string, Func<TextGenerationRequest, object>> Answers { get; } = [];
    public Func<TextGenerationRequest, string> ProviderFor { get; set; } = r => r.Purpose == Purposes.Judge
        ? (r.AvoidProvider == "openai" ? "anthropic" : "openai")
        : "anthropic";

    public Task<Result<TextGenerationResult>> GenerateAsync(TextGenerationRequest request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        if (!Answers.TryGetValue(request.Purpose, out var answer))
        {
            return Task.FromResult(Result.Failure<TextGenerationResult>(AiErrors.UnknownPurpose));
        }

        var value = answer(request);
        if (value is AppError error)
        {
            return Task.FromResult(Result.Failure<TextGenerationResult>(error));
        }

        var text = value as string ?? JsonSerializer.Serialize(value, _json);
        return Task.FromResult(Result.Success(new TextGenerationResult(text, ProviderFor(request), "model", 10, 10, Money.FromUsd(0.001m), false)));
    }
}
