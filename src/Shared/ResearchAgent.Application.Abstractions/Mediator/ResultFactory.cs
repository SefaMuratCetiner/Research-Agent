using ResearchAgent.SharedKernel;

namespace ResearchAgent.Application.Abstractions.Mediator;

/// <summary>Builds a failed <c>Result</c> or <c>Result&lt;T&gt;</c> when only the response type is known.</summary>
public static class ResultFactory
{
    public static TResponse Failure<TResponse>(AppError error)
        where TResponse : Result
    {
        if (typeof(TResponse) == typeof(Result))
        {
            return (TResponse)Result.Failure(error);
        }

        var valueType = typeof(TResponse).GetGenericArguments()[0];
        var failure = typeof(Result).GetMethod(nameof(Result.Failure), 1, [typeof(AppError)])!.MakeGenericMethod(valueType);
        return (TResponse)failure.Invoke(null, [error])!;
    }
}
