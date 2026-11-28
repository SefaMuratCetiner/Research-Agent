using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using ResearchAgent.Ai.Abstractions.Budget;
using ResearchAgent.Ai.Abstractions.Embeddings;
using ResearchAgent.Ai.Abstractions.ModelCalls;
using ResearchAgent.Ai.Abstractions.TextGeneration;
using ResearchAgent.Ai.Abstractions.Usage;
using ResearchAgent.Ai.Common;
using ResearchAgent.Ai.Embeddings;
using ResearchAgent.Ai.Prices;
using ResearchAgent.Ai.Providers;
using ResearchAgent.Ai.TextGeneration;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Ai;

public static class ServiceCollectionExtensions
{
    /// <summary>Binds and validates <c>Ai</c> options at startup and registers prices and routing.</summary>
    public static IServiceCollection AddAiCore(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<AiOptions>().Bind(configuration.GetSection(AiOptions.SectionName)).ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<AiOptions>, AiOptionsValidator>());
        services.TryAddSingleton<PriceCalculator>();
        services.TryAddSingleton<RouteResolver>();
        services.TryAddSingleton<ICallPricing, ConfiguredCallPricing>();
        return services;
    }

    /// <summary>
    /// Registers <see cref="ITextGenerator"/> as cache, then budget, then routing to the providers. The host must
    /// register scoped <see cref="IBudgetMeter"/>, <see cref="IUsageRecorder"/> and <see cref="IModelCallStore"/>.
    /// </summary>
    public static IServiceCollection AddAiTextGeneration(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddAiCore(configuration);
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IModelProvider, AnthropicProvider>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IModelProvider, OpenAIProvider>());
        services.AddScoped<RoutingTextGenerator>();
        services.AddScoped<ITextGenerator>(sp => new CachingTextGenerator(
            new BudgetingTextGenerator(
                sp.GetRequiredService<RoutingTextGenerator>(),
                sp.GetRequiredService<IBudgetMeter>(),
                sp.GetRequiredService<ICallPricing>(),
                sp.GetRequiredService<IUsageRecorder>()),
            sp.GetRequiredService<IModelCallStore>(),
            sp.GetRequiredService<IUsageRecorder>(),
            sp.GetRequiredService<IClock>()));
        return services;
    }

    public static IServiceCollection AddAiEmbeddings(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddAiCore(configuration);
        services.TryAddSingleton<ITextEmbedder, OpenAIEmbedder>();
        return services;
    }
}
