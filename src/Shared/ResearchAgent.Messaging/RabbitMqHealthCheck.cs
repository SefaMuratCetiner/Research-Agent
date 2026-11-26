using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace ResearchAgent.Messaging;

/// <summary>Readiness: the shared AMQP connection is open, or can be opened within the check's timeout.</summary>
public sealed class RabbitMqHealthCheck(RabbitConnection rabbit) : IHealthCheck
{
    public const string Name = "rabbitmq";

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            var connection = await rabbit.GetAsync(cancellationToken);
            return connection.IsOpen
                ? HealthCheckResult.Healthy()
                : new HealthCheckResult(context.Registration.FailureStatus, "RabbitMQ connection is closed.");
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return new HealthCheckResult(context.Registration.FailureStatus, "RabbitMQ did not answer.");
        }
    }
}
