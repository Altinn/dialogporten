using Digdir.Domain.Dialogporten.Application.Externals;
using Digdir.Domain.Dialogporten.Application.Integration.Tests.Common.ApplicationFlow;

namespace Digdir.Domain.Dialogporten.Application.Integration.Tests.Common;

/// <summary>
/// Serves a single default service owner (digdir), unless a test overrides it with <see cref="Configure"/>.
/// The override is cleared between tests by <see cref="DialogApplication.ResetState"/>.
/// </summary>
internal sealed class TestServiceOwnerNameRegistry : IServiceOwnerNameRegistry
{
    private static readonly ServiceOwnerInfo DefaultServiceOwner = new()
    {
        OrgNumber = "991825827",
        ShortName = "digdir"
    };

    private static readonly IReadOnlyDictionary<string, ServiceOwnerInfo> Default =
        new Dictionary<string, ServiceOwnerInfo>
        {
            [DefaultServiceOwner.OrgNumber] = DefaultServiceOwner
        };

    internal IReadOnlyDictionary<string, ServiceOwnerInfo>? Override { get; private set; }

    internal void Configure(IReadOnlyDictionary<string, ServiceOwnerInfo> serviceOwners)
    {
        ArgumentNullException.ThrowIfNull(serviceOwners);
        Override = serviceOwners;
    }

    public void Reset() => Override = null;

    // Without an override, every org number resolves to the default service owner.
    public Task<ServiceOwnerInfo?> GetServiceOwnerInfo(string orgNumber, CancellationToken cancellationToken) =>
        Task.FromResult(Override is null ? DefaultServiceOwner : Override.GetValueOrDefault(orgNumber));

    public Task<IReadOnlyDictionary<string, ServiceOwnerInfo>> GetServiceOwnerInfo(CancellationToken cancellationToken) =>
        Task.FromResult(Override ?? Default);
}

internal static class TestServiceOwnerNameRegistryExtensions
{
    extension<TFlowStep>(TFlowStep flowStep) where TFlowStep : IFlowStep
    {
        public TFlowStep ConfigureServiceOwnerNameRegistry(IReadOnlyDictionary<string, ServiceOwnerInfo> serviceOwners)
        {
            ArgumentNullException.ThrowIfNull(serviceOwners);

            return flowStep.Do(_ => DialogApplication.ServiceOwnerNameRegistry.Configure(serviceOwners));
        }
    }
}
