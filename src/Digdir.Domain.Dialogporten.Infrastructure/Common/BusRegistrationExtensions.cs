using MassTransit;

namespace Digdir.Domain.Dialogporten.Infrastructure.Common;

internal static class BusRegistrationExtensions
{
    extension(IBusRegistrationConfigurator configurator)
    {
        /// <summary>
        /// Stops receive endpoints from publishing <see cref="Fault{T}"/> when a consumer fails, so a consumer of
        /// <see cref="Fault{T}"/> gets nothing from them. A published fault is forwarded through a topic for every type
        /// its message implements, and Service Bus dead-letters a message forwarded more than four times. Each
        /// endpoint's error transport still handles the failed message.
        /// </summary>
        public void DisableFaultPublishing() =>
            configurator.AddConfigureEndpointsCallback((_, endpoint) => endpoint.PublishFaults = false);
    }
}
