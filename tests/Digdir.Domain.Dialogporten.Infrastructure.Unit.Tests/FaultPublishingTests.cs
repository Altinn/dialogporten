using AwesomeAssertions;
using Digdir.Domain.Dialogporten.Domain.Actors.Events;
using Digdir.Domain.Dialogporten.Infrastructure.Common;
using MassTransit;
using MassTransit.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Digdir.Domain.Dialogporten.Infrastructure.Unit.Tests;

public class FaultPublishingTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Failing_Consumer_Should_Publish_Fault_Only_When_Fault_Publishing_Is_Enabled(bool disableFaultPublishing)
    {
        var log = new StringWriter();
        await using var provider = new ServiceCollection()
            .AddMassTransitTestHarness(TextWriter.Synchronized(log), x =>
            {
                x.SetTestTimeouts(testInactivityTimeout: TimeSpan.FromSeconds(2));
                x.AddConsumer<ThrowingResyncActorNameConsumer>();
                if (disableFaultPublishing)
                {
                    x.DisableFaultPublishing();
                }
            })
            .BuildServiceProvider(validateScopes: true);

        var cancellationToken = TestContext.Current.CancellationToken;
        var harness = provider.GetRequiredService<ITestHarness>();
        await harness.Start();

        await harness.Bus.Publish(new ResyncActorNameEvent(Guid.NewGuid(), "test"), cancellationToken);

        (await harness.Consumed.Any<ResyncActorNameEvent>(x => x.Exception is not null, cancellationToken)).Should().BeTrue();
        (await harness.Published.Any<Fault<ResyncActorNameEvent>>(cancellationToken)).Should().Be(!disableFaultPublishing);
        await harness.InactivityTask;
        log.ToString().Should().Contain("R-FAULT");
    }
}

internal sealed class ThrowingResyncActorNameConsumer : IConsumer<ResyncActorNameEvent>
{
    public Task Consume(ConsumeContext<ResyncActorNameEvent> context) =>
        throw new InvalidOperationException("Simulated consumer failure");
}
