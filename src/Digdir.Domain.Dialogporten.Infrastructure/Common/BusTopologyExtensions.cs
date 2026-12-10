using MassTransit;

namespace Digdir.Domain.Dialogporten.Infrastructure.Common;

internal static class BusTopologyExtensions
{
    extension(IBusFactoryConfigurator configurator)
    {
        /// <summary>
        /// Keeps Mediator's marker interfaces out of the broker topology. MassTransit creates a topic for every
        /// type a published message implements, with forwards from each topic to the topics of the types it
        /// implements, and builds the same hierarchy for <see cref="Fault{T}"/>. Azure Service Bus dead-letters
        /// a message that is forwarded more than four times, and with <see cref="Mediator.INotification"/> and
        /// <see cref="Mediator.IMessage"/> included, the fault chain of an event deriving from DomainEvent would
        /// be five forwards long. Excluding a type also excludes faults of that type.
        /// </summary>
        public void ExcludeMediatorInterfacesFromTopology()
        {
            configurator.Publish<Mediator.INotification>(x => x.Exclude = true);
            configurator.Publish<Mediator.IMessage>(x => x.Exclude = true);
        }
    }
}
