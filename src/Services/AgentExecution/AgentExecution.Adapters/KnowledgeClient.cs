using System.Net.Http.Json;
using AgentExecution.Application.Common;
using ResearchAgent.Contracts.Knowledge;
using ResearchAgent.SharedKernel;

namespace AgentExecution.Adapters;

/// <summary>HTTP client of the Knowledge service.</summary>
public sealed class KnowledgeClient(HttpClient http) : IKnowledgeGateway
{
    public async Task<Result<IReadOnlyList<KnowledgeHit>>> SearchAsync(string query, int top, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await http.PostAsJsonAsync("/knowledge/search", new KnowledgeSearchRequest(query, top), cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return AgentErrors.KnowledgeUnavailable.WithMessage($"Knowledge answered {(int)response.StatusCode}.");
            }

            var body = await response.Content.ReadFromJsonAsync<KnowledgeSearchResponse>(cancellationToken);
            return Result.Success<IReadOnlyList<KnowledgeHit>>(body?.Hits ?? []);
        }
        catch (HttpRequestException ex)
        {
            return AgentErrors.KnowledgeUnavailable.WithMessage(ex.Message);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return AgentErrors.KnowledgeUnavailable.WithMessage("The Knowledge service timed out.");
        }
    }
}
