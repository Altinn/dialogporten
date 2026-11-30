using AwesomeAssertions;
using Digdir.Domain.Dialogporten.Application.Common;
using Digdir.Domain.Dialogporten.Application.Externals;
using Digdir.Domain.Dialogporten.Application.Features.V1.Common.Localizations;
using Digdir.Domain.Dialogporten.Application.Features.V1.Common.ServiceResourceMetadata;
using Digdir.Domain.Dialogporten.Application.Features.V1.EndUser.Common;
using Digdir.Domain.Dialogporten.Infrastructure.ServiceResourceMetadata;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Xunit;

namespace Digdir.Domain.Dialogporten.Infrastructure.Unit.Tests;

public class ServiceResourceMetadataCatalogueTests
{
    private const string ResourceUrn = "urn:altinn:resource:some-service";

    [Fact]
    public async Task Builds_Once_And_Caches_All_Language_Items_Keyed_By_Full_Urn()
    {
        var builder = new BlockingItemBuilder();
        builder.Release();
        var catalogue = CreateCatalogue(builder);

        var first = await catalogue.GetEntries(TestContext.Current.CancellationToken);
        var second = await catalogue.GetEntries(TestContext.Current.CancellationToken);

        // The expensive build runs once regardless of how many times the catalogue is requested (churn removed).
        builder.CallCount.Should().Be(1);
        // The catalogue is built all-language (acceptedLanguages == null), so per-request pruning can happen later.
        builder.LastAcceptedLanguages.Should().BeNull();
        // Entries are keyed by full URN (matching the authorized-set comparison in the handler).
        first.Should().ContainSingle().Which.ResourceUrn.Should().Be(ResourceUrn);
        second.Should().BeSameAs(first);
    }

    [Fact]
    public async Task Cancelled_Caller_Should_Not_Cancel_Catalogue_Build_Or_Cache_Write()
    {
        var builder = new BlockingItemBuilder();
        var catalogue = CreateCatalogue(builder);

        using var requestCts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var cancelledRequest = catalogue.GetEntries(requestCts.Token);
        await builder.Started.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        // Cancel the caller while the build is in flight, then let the build finish. If the caller's token reached
        // the factory, the build would be cancelled here, nothing would be cached and the next call would rebuild.
        await requestCts.CancelAsync();
        builder.Release();

        // Whether the cancelled caller gets the result or an OperationCanceledException is not under test here,
        // only that cancelling it leaves the shared build alone. Task.WhenAny waits for completion without rethrowing.
        await Task.WhenAny(cancelledRequest);

        var entries = await catalogue.GetEntries(TestContext.Current.CancellationToken);

        builder.CallCount.Should().Be(1);
        builder.FactoryTokenWasCancelled.Should().BeFalse();
        entries.Should().ContainSingle().Which.ResourceUrn.Should().Be(ResourceUrn);
    }

    private static ServiceResourceMetadataCatalogue CreateCatalogue(IServiceResourceMetadataItemBuilder builder)
    {
        // The catalogue resolves its build dependencies from a fresh DI scope (so a background/eager refresh does
        // not reuse a disposed request-scoped DbContext), so register the stubs in a real provider and hand it the
        // scope factory.
        var serviceProvider = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IHostApplicationLifetime, ApplicationLifetime>()
            .AddSingleton(builder)
            .AddSingleton<IPartyResourceReferenceRepository>(new StubReferencedResourcesRepository([ResourceUrn]))
            .BuildServiceProvider();

        return new(
            TestFusionCache.CreateProvider(ServiceResourceMetadataCatalogue.CacheName),
            serviceProvider.GetRequiredService<IServiceScopeFactory>(),
            serviceProvider.GetRequiredService<IHostApplicationLifetime>()
        );
    }

    /// <summary>
    /// Records how it was called. The build blocks until <see cref="Release"/> is called, so a test can act while
    /// the factory is in flight.
    /// </summary>
    private sealed class BlockingItemBuilder : IServiceResourceMetadataItemBuilder
    {
        private readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _callCount;

        public int CallCount => Volatile.Read(ref _callCount);
        public List<AcceptedLanguage>? LastAcceptedLanguages { get; private set; }
        public bool FactoryTokenWasCancelled { get; private set; }
        public Task Started => _started.Task;

        public void Release() => _release.TrySetResult();

        public async Task<List<ServiceResourceMetadataItemDto>> BuildItems(
            IReadOnlyCollection<string> serviceResources,
            List<AcceptedLanguage>? acceptedLanguages,
            CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _callCount);
            LastAcceptedLanguages = acceptedLanguages;
            _started.TrySetResult();
            try
            {
                await _release.Task.WaitAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                FactoryTokenWasCancelled = true;
                throw;
            }

            return [.. serviceResources.Select(CreateItem)];
        }

        private static ServiceResourceMetadataItemDto CreateItem(string urn) => new()
        {
            ServiceResource = new ServiceResourceMetadataServiceResourceDto
            {
                // The builder returns the stripped id; the catalogue re-prefixes to the full URN.
                Id = urn["urn:altinn:resource:".Length..],
                ResourceType = "GenericAccessResource",
                Status = "Active",
                IsDelegable = true,
                MinimumAuthenticationLevel = 3,
                Name = [new LocalizationDto { LanguageCode = "nb", Value = "Tjeneste" }],
                Links = new LinkDto { Metadata = "https://example/meta" }
            },
            ServiceOwner = new ServiceResourceMetadataServiceOwnerDto
            {
                OrgNumber = "111111111",
                Code = "ORG",
                Name = [new LocalizationDto { LanguageCode = "nb", Value = "Etat" }]
            }
        };
    }

    private sealed class StubReferencedResourcesRepository(IReadOnlyCollection<string> referenced)
        : IPartyResourceReferenceRepository
    {
        public Task<IReadOnlyCollection<string>> GetReferencedResources(CancellationToken cancellationToken) =>
            Task.FromResult(referenced);

        public Task<Dictionary<string, HashSet<string>>> GetReferencedResourcesByParty(
            IReadOnlyCollection<string> parties,
            IReadOnlyCollection<string> resources,
            CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task InvalidateCachedReferencesForParty(string party, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
