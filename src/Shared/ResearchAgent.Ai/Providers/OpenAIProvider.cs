using Microsoft.Extensions.Options;
using OpenAI.Chat;
using ResearchAgent.Ai.Abstractions.Shared;
using ResearchAgent.Ai.Abstractions.TextGeneration;
using ResearchAgent.Ai.Shared;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Ai.Providers;

/// <summary>OpenAI chat models through the official OpenAI SDK, with strict JSON schema output when a schema is given.</summary>
public sealed class OpenAIProvider(IOptions<AiOptions> options) : IModelProvider
{
    public string Name => ProviderNames.OpenAI;

    public async Task<Result<ProviderResponse>> CompleteAsync(ProviderRequest request, CancellationToken cancellationToken)
    {
        var apiKey = options.Value.OpenAI.ApiKey ?? throw new InvalidOperationException("Ai:OpenAI:ApiKey is not set.");
        var client = new ChatClient(request.Model, apiKey);
        var input = request.Request;

        var messages = new List<OpenAI.Chat.ChatMessage> { new SystemChatMessage(input.SystemPrompt) };
        messages.AddRange(input.Messages.Select(m => m.Role == ChatRole.User
            ? (OpenAI.Chat.ChatMessage)new UserChatMessage(m.Content)
            : new AssistantChatMessage(m.Content)));

        var completionOptions = new ChatCompletionOptions { MaxOutputTokenCount = input.MaxOutputTokens };
        if (input.JsonSchema is not null)
        {
            completionOptions.ResponseFormat = ChatResponseFormat.CreateJsonSchemaFormat(
                input.JsonSchemaName, BinaryData.FromString(input.JsonSchema), jsonSchemaIsStrict: true);
        }

#pragma warning disable OPENAI001 // Reasoning effort is marked experimental in the OpenAI SDK.
        if (request.Effort is { } effort)
        {
            completionOptions.ReasoningEffortLevel = effort switch
            {
                "low" => ChatReasoningEffortLevel.Low,
                "medium" => ChatReasoningEffortLevel.Medium,
                _ => ChatReasoningEffortLevel.High,
            };
        }
#pragma warning restore OPENAI001

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(options.Value.OpenAI.TimeoutSeconds));
        ChatCompletion completion = await client.CompleteChatAsync(messages, completionOptions, timeout.Token);

        if (completion.FinishReason == ChatFinishReason.ContentFilter || completion.Refusal is { Length: > 0 })
        {
            return AiErrors.Refused;
        }

        if (completion.FinishReason == ChatFinishReason.Length)
        {
            return AiErrors.Truncated;
        }

        var text = string.Concat(completion.Content.Select(c => c.Text));
        if (string.IsNullOrWhiteSpace(text))
        {
            return AiErrors.EmptyResponse;
        }

        return new ProviderResponse(text, completion.Usage.InputTokenCount, completion.Usage.OutputTokenCount);
    }
}
