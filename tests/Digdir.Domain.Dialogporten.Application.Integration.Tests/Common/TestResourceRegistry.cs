using Digdir.Domain.Dialogporten.Application.Externals;
using Digdir.Domain.Dialogporten.Application.Integration.Tests.Common.ApplicationFlow;
using Digdir.Domain.Dialogporten.Infrastructure.Altinn.ResourceRegistry;
using NSubstitute;

namespace Digdir.Domain.Dialogporten.Application.Integration.Tests.Common;

internal sealed class TestResourceRegistry
{
    internal IResourceRegistry? Override { get; private set; }

    internal void Configure(Action<IResourceRegistry> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);

        var substitute = Substitute.For<IResourceRegistry>();
        configure(substitute);
        Override = substitute;
    }

    public void Reset() => Override = null;
}

internal sealed class RoutedResourceRegistry : IResourceRegistry
{
    private readonly TestResourceRegistry _testResourceRegistry;
    private readonly LocalDevelopmentResourceRegistry _fallbackResourceRegistry;

    public RoutedResourceRegistry(
        TestResourceRegistry testResourceRegistry,
        LocalDevelopmentResourceRegistry fallbackResourceRegistry)
    {
        ArgumentNullException.ThrowIfNull(testResourceRegistry);
        ArgumentNullException.ThrowIfNull(fallbackResourceRegistry);

        _testResourceRegistry = testResourceRegistry;
        _fallbackResourceRegistry = fallbackResourceRegistry;
    }

    private IResourceRegistry Current =>
        _testResourceRegistry.Override ?? _fallbackResourceRegistry;

    public Task<IReadOnlyCollection<ServiceResourceInformation>> GetResourceInformationForOrg(
        string orgNumber,
        CancellationToken cancellationToken) =>
        Current.GetResourceInformationForOrg(orgNumber, cancellationToken);

    public Task<ServiceResourceInformation?> GetResourceInformation(
        string serviceResourceId,
        CancellationToken cancellationToken) =>
        Current.GetResourceInformation(serviceResourceId, cancellationToken);

    public Task<IReadOnlyDictionary<string, ServiceResourceInformation>> GetResourceInformation(
        CancellationToken cancellationToken) =>
        Current.GetResourceInformation(cancellationToken);

    public IAsyncEnumerable<List<UpdatedSubjectResource>> GetUpdatedSubjectResources(
        DateTimeOffset since,
        int batchSize,
        CancellationToken cancellationToken) =>
        Current.GetUpdatedSubjectResources(since, batchSize, cancellationToken);

    public Task<IReadOnlyCollection<UpdatedResourcePolicyInformation>> GetUpdatedResourcePolicyInformation(
        DateTimeOffset since,
        int numberOfConcurrentRequests,
        CancellationToken cancellationToken) =>
        Current.GetUpdatedResourcePolicyInformation(since, numberOfConcurrentRequests, cancellationToken);
}

internal static class TestResourceRegistryExtensions
{
    extension<TFlowStep>(TFlowStep flowStep) where TFlowStep : IFlowStep
    {
        public TFlowStep ConfigureResourceRegistry(Action<IResourceRegistry> configure)
        {
            ArgumentNullException.ThrowIfNull(configure);

            return flowStep.Do(_ => DialogApplication.ResourceRegistry.Configure(configure));
        }

        public TFlowStep ResetResourceRegistry()
        {
            return flowStep.Do(_ => DialogApplication.ResourceRegistry.Reset());
        }
    }
}
