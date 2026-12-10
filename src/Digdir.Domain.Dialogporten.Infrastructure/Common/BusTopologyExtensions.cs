using MassTransit;

namespace Digdir.Domain.Dialogporten.Infrastructure.Common;

internal static class BusTopologyExtensions
{
    extension(IBusFactoryConfigurator configurator)
    {
        /// <summary>
        /// Keeps Mediator's marker interfaces out of the publish topology. With them included, the fault of an event
        /// deriving from DomainEvent is forwarded five times, and Service Bus dead-letters a message that is forwarded
        /// more than four times. Excluding a type also excludes its faults.
        /// </summary>
        public void ExcludeMediatorInterfacesFromTopology()
        {
            configurator.Publish<Mediator.INotification>(x => x.Exclude = true);
            configurator.Publish<Mediator.IMessage>(x => x.Exclude = true);
        }
    }
}
