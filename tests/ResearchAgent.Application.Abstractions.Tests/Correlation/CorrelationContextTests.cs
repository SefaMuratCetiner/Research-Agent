using ResearchAgent.Application.Abstractions.Correlation;

namespace ResearchAgent.Application.Abstractions.Tests.Correlation;

public sealed class CorrelationContextTests
{
    [Fact]
    public void The_id_can_be_set_once_per_scope()
    {
        var context = new CorrelationContext();
        var id = Guid.NewGuid();
        context.Set(id);
        context.Set(id);

        Assert.Equal(id, context.CorrelationId);
        Assert.Throws<InvalidOperationException>(() => context.Set(Guid.NewGuid()));
    }
}
