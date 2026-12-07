using AwesomeAssertions;
using Digdir.Domain.Dialogporten.Domain.Common.EventPublisher;
using Digdir.Domain.Dialogporten.Domain.Dialogs.Events;
using MassTransit;
using MassTransit.AzureServiceBusTransport.Topology;
using Xunit;

namespace Digdir.Domain.Dialogporten.Infrastructure.Unit.Tests;

public sealed class PublishTopologyTests
{
    // Never connected to: the bus is created but not started.
    private const string DummyConnectionString =
        "Endpoint=sb://dummy.servicebus.windows.net/;SharedAccessKeyName=dummy;SharedAccessKey=ZHVtbXk=";

    [Fact]
    public void Domain_Event_Publish_Topology_Should_Not_Include_Mediator_Marker_Interfaces()
    {
        var bus = Bus.Factory.CreateUsingAzureServiceBus(cfg =>
        {
            cfg.Host(DummyConnectionString);
            InfrastructureExtensions.ExcludeMediatorMarkersFromPublishTopology(cfg);
        });

        var publishTopology = bus.Topology.PublishTopology
            .Should().BeAssignableTo<IServiceBusPublishTopology>()
            .Subject;
        var builder = new PublishEndpointBrokerTopologyBuilder(publishTopology,
            PublishEndpointBrokerTopologyBuilder.Options.MaintainHierarchy);
        publishTopology
            .GetMessageTopology<DialogCreatedDomainEvent>()
            .Should().BeAssignableTo<IServiceBusMessagePublishTopology<DialogCreatedDomainEvent>>()
            .Subject
            .Apply(builder);
        var topology = builder.BuildBrokerTopology();

        var topicNames = topology.Topics
            .Select(x => x.CreateTopicOptions.Name)
            .ToList();

        topicNames.Should().Contain(x => x.EndsWith(nameof(DialogCreatedDomainEvent), StringComparison.OrdinalIgnoreCase));
        topicNames.Should().Contain(x => x.EndsWith(nameof(IDomainEvent), StringComparison.OrdinalIgnoreCase));
        topicNames.Should().NotContain(x => x.StartsWith("mediator", StringComparison.OrdinalIgnoreCase));
    }
}
