using System.Text.Json;
using Anthropic;
using Anthropic.Models.Messages;
using Microsoft.Extensions.Options;
using ResearchAgent.Ai.Abstractions.Shared;
using ResearchAgent.Ai.Abstractions.TextGeneration;
using ResearchAgent.Ai.Shared;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Ai.Providers;

/// <summary>Claude through the official Anthropic SDK. The system prompt is cached, output is JSON when a schema is given.</summary>
public sealed class AnthropicProvider(IOptions<AiOptions> options) : IModelProvider
{
    private readonly Lazy<AnthropicClient> _client = new(() => new AnthropicClient
    {
        ApiKey = options.Value.Anthropic.ApiKey
            ?? throw new InvalidOperationException("Ai:Anthropic:ApiKey is not set."),
        Timeout = TimeSpan.FromSeconds(options.Value.Anthropic.TimeoutSeconds),
    });

    public string Name => ProviderNames.Anthropic;

    public async Task<Result<ProviderResponse>> CompleteAsync(ProviderRequest request, CancellationToken cancellationToken)
    {
        var input = request.Request;
        var parameters = new MessageCreateParams
        {
            Model = request.Model,
            MaxTokens = input.MaxOutputTokens,
            System = new List<TextBlockParam>
            {
                new() { Text = input.SystemPrompt, CacheControl = new CacheControlEphemeral() },
            },
            Messages = input.Messages
                .Select(m => m.Role == ChatRole.User
                    ? (MessageParam)new UserMessageParam { Content = m.Content }
                    : new AssistantMessageParam { Content = m.Content })
                .ToList(),
            OutputConfig = BuildOutputConfig(request.Effort, input.JsonSchema),
        };

        var message = await _client.Value.Messages.Create(parameters, cancellationToken: cancellationToken);

        var stopReason = message.StopReason?.Raw();
        if (string.Equals(stopReason, "refusal", StringComparison.OrdinalIgnoreCase))
        {
            return AiErrors.Refused;
        }

        if (string.Equals(stopReason, "max_tokens", StringComparison.OrdinalIgnoreCase))
        {
            return AiErrors.Truncated;
        }

        var text = string.Concat(message.Content.Select(b => b.Value).OfType<TextBlock>().Select(t => t.Text));
        if (string.IsNullOrWhiteSpace(text))
        {
            return AiErrors.EmptyResponse;
        }

        var usage = message.Usage;
        var inputTokens = usage.InputTokens + (usage.CacheCreationInputTokens ?? 0) + (usage.CacheReadInputTokens ?? 0);
        return new ProviderResponse(text, inputTokens, usage.OutputTokens);
    }

    private static OutputConfig? BuildOutputConfig(string? effort, string? jsonSchema)
    {
        if (effort is null && jsonSchema is null)
        {
            return null;
        }

        var config = new OutputConfig();
        if (effort is not null)
        {
            config = config with
            {
                Effort = effort switch
                {
                    "low" => Effort.Low,
                    "medium" => Effort.Medium,
                    "high" => Effort.High,
                    _ => Effort.Max,
                },
            };
        }

        if (jsonSchema is not null)
        {
            config = config with
            {
                Format = new JsonOutputFormat
                {
                    Schema = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(jsonSchema)!,
                },
            };
        }

        return config;
    }
}
