using AwesomeAssertions;
using Digdir.Domain.Dialogporten.Domain.Common.EventPublisher;
using Digdir.Domain.Dialogporten.Infrastructure.Common;
using MassTransit;
using MassTransit.AzureServiceBusTransport.Topology;
using Xunit;

namespace Digdir.Domain.Dialogporten.Infrastructure.Unit.Tests;

public class ServiceBusPublishTopologyTests
{
    // Azure Service Bus dead-letters a message that is auto-forwarded more than four times
    // (DeadLetterReason MaxTransferHopCountExceeded).
    private const int MaxForwardHops = 4;

    private static readonly IServiceBusPublishTopology PublishTopology = CreatePublishTopology();

    public static TheoryData<Type> PublishedMessageTypes() =>
    [
        .. typeof(IDomainEvent).Assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false } && type.IsAssignableTo(typeof(IDomainEvent)))
            .SelectMany(type => new[] { type, typeof(Fault<>).MakeGenericType(type) })
    ];

    [Theory]
    [MemberData(nameof(PublishedMessageTypes))]
    public void Publish_Topology_Should_Stay_Within_Service_Bus_Forward_Limit(Type messageType)
    {
        var brokerTopology = BuildBrokerTopology(messageType);

        LongestForwardChain(brokerTopology).Should().BeLessThanOrEqualTo(MaxForwardHops);
    }

    [Theory]
    [MemberData(nameof(PublishedMessageTypes))]
    public void Publish_Topology_Should_Not_Include_Mediator_Interfaces(Type messageType)
    {
        var brokerTopology = BuildBrokerTopology(messageType);

        brokerTopology.Topics
            .Select(topic => topic.CreateTopicOptions.Name)
            .Should().NotContain(name => name.Contains("Mediator/", StringComparison.Ordinal));
    }

    private static IServiceBusPublishTopology CreatePublishTopology()
    {
        var bus = Bus.Factory.CreateUsingAzureServiceBus(cfg =>
        {
            cfg.Host("Endpoint=sb://topology-test.servicebus.windows.net/;SharedAccessKeyName=test;SharedAccessKey=dGVzdA==");
            cfg.ExcludeMediatorInterfacesFromTopology();
        });

        return bus.Topology.Should().BeAssignableTo<IServiceBusBusTopology>().Subject.PublishTopology;
    }

    private static BrokerTopology BuildBrokerTopology(Type messageType)
    {
        var messageTopology = PublishTopology.GetMessageTopology(messageType)
            .Should().BeAssignableTo<IServiceBusMessagePublishTopology>().Subject;

        var builder = new PublishEndpointBrokerTopologyBuilder(PublishTopology);
        messageTopology.Apply(builder);
        return builder.BuildBrokerTopology();
    }

    private static int LongestForwardChain(BrokerTopology brokerTopology)
    {
        var forwards = brokerTopology.TopicSubscriptions.ToLookup(
            forward => forward.Source.CreateTopicOptions.Name,
            forward => forward.Destination.CreateTopicOptions.Name);

        return brokerTopology.Topics
            .Select(topic => topic.CreateTopicOptions.Name)
            .Max(ChainLength);

        int ChainLength(string topic)
        {
            return forwards[topic].Select(next => ChainLength(next) + 1).DefaultIfEmpty(0).Max();
        }
    }
}
