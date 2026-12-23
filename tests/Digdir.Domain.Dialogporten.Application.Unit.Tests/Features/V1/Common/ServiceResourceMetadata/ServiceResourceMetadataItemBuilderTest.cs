using AwesomeAssertions;
using Digdir.Domain.Dialogporten.Application.Externals;
using Digdir.Domain.Dialogporten.Application.Externals.AltinnAuthorization;
using Digdir.Domain.Dialogporten.Application.Features.V1.Common.Localizations;
using Digdir.Domain.Dialogporten.Application.Features.V1.Common.ServiceResourceMetadata;
using NSubstitute;

namespace Digdir.Domain.Dialogporten.Application.Unit.Tests.Features.V1.Common.ServiceResourceMetadata;

/// <summary>
/// The builder's inputs (access management metadata, resource registry, service owner registry, ...) are served
/// from in-memory caches, so every request receives the same instances. These tests simulate that by returning
/// the same instances on every call, and verify that the built items never reuse (and therefore can never
/// mutate) any of the cached references.
/// </summary>
public class ServiceResourceMetadataItemBuilderTest
{
    private const string Resource = "urn:altinn:resource:some-service";
    private const string RoleSubject = "urn:altinn:rolecode:dagl";
    private const string AccessPackageSubject = "urn:altinn:accesspackage:some-package";
    private const string OwnerOrgNumber = "991825827";

    [Theory]
    [InlineData(null)]
    [InlineData("nb")]
    [InlineData("en")]
    [InlineData("se")]
    public async Task Built_Items_Do_Not_Reuse_Cached_References(string? language)
    {
        var sources = new CachedSources();
        var cachedReferences = sources.GetReferences();

        var items = await sources.CreateBuilder().BuildCatalogueItems(
            new AuthorizedServiceResources(IncludeFullCatalogue: false, [Resource]),
            ToLanguages(language),
            TestContext.Current.CancellationToken);

        var item = items.Should().ContainSingle().Subject;
        GetReferences(item)
            .Where(cachedReferences.Contains)
            .Should()
            .BeEmpty("cached instances must never be handed out as part of a response");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("nb")]
    [InlineData("en")]
    [InlineData("se")]
    public async Task Building_Items_Does_Not_Mutate_Cached_Inputs(string? language)
    {
        var sources = new CachedSources();

        await sources.CreateBuilder().BuildCatalogueItems(
            new AuthorizedServiceResources(IncludeFullCatalogue: false, [Resource]),
            ToLanguages(language),
            TestContext.Current.CancellationToken);

        var expected = new CachedSources();
        sources.Metadata.Should().BeEquivalentTo(expected.Metadata);
        sources.ResourceInformation.Should().BeEquivalentTo(expected.ResourceInformation);
        sources.ServiceOwners.Should().BeEquivalentTo(expected.ServiceOwners);
        sources.Subjects.Should().BeEquivalentTo(expected.Subjects);
        sources.MinimumAuthenticationLevelsByResource.Should().BeEquivalentTo(expected.MinimumAuthenticationLevelsByResource);
    }

    [Fact]
    public async Task Pruned_Build_Does_Not_Remove_Languages_From_Subsequent_Unpruned_Build()
    {
        var sources = new CachedSources();
        var builder = sources.CreateBuilder();
        var resources = new AuthorizedServiceResources(IncludeFullCatalogue: false, [Resource]);

        var pruned = await builder.BuildCatalogueItems(resources, ["en"], TestContext.Current.CancellationToken);
        var unpruned = await builder.BuildCatalogueItems(resources, null, TestContext.Current.CancellationToken);

        var prunedItem = pruned.Should().ContainSingle().Subject;
        prunedItem.ServiceResource.Name.Should().ContainSingle().Which.LanguageCode.Should().Be("en");
        prunedItem.ServiceOwner.Name.Should().ContainSingle().Which.LanguageCode.Should().Be("en");
        prunedItem.Roles.Should().ContainSingle().Which.Name.Should().ContainSingle().Which.LanguageCode.Should().Be("en");
        prunedItem.AccessPackages.Should().ContainSingle().Which.Name.Should().ContainSingle().Which.LanguageCode.Should().Be("en");

        var unprunedItem = unpruned.Should().ContainSingle().Subject;
        unprunedItem.ServiceResource.Name.Should().HaveCount(2);
        unprunedItem.ServiceOwner.Name.Should().HaveCount(2);
        unprunedItem.Roles.Should().ContainSingle().Which.Name.Should().HaveCount(2);
        unprunedItem.AccessPackages.Should().ContainSingle().Which.Name.Should().HaveCount(2);
    }

    private static List<string>? ToLanguages(string? language) => language is null ? null : [language];

    private static IEnumerable<object> GetReferences(ServiceResourceMetadataItemDto item) =>
    [
        item,
        item.ServiceResource,
        item.ServiceResource.Links,
        .. LocalizationReferences(item.ServiceResource.Name),
        item.Roles,
        .. item.Roles.SelectMany(RoleReferences),
        item.AccessPackages,
        .. item.AccessPackages.SelectMany(AccessPackageReferences),
        item.ServiceOwner,
        .. LocalizationReferences(item.ServiceOwner.Name)
    ];

    private static IEnumerable<object> RoleReferences(ServiceResourceMetadataRoleDto role) =>
        [role, role.Links, .. LocalizationReferences(role.Name)];

    private static IEnumerable<object> AccessPackageReferences(ServiceResourceMetadataAccessPackageDto accessPackage) =>
        [accessPackage, accessPackage.Links, .. LocalizationReferences(accessPackage.Name)];

    private static IEnumerable<object> LocalizationReferences<T>(IReadOnlyList<T> localizations) where T : class =>
        [localizations, .. localizations];

    private sealed class CachedSources
    {
        public AccessManagementMetadata Metadata { get; } = new(
            new Dictionary<string, AccessManagementRoleMetadata>
            {
                [RoleSubject] = new(Guid.Parse("8d2bfd8a-5e6a-4e0c-9a55-7f1b1d6b0d11"), RoleSubject, LocalizationDtos("Rolle", "Role"), "https://example/role")
            },
            new Dictionary<string, AccessManagementAccessPackageMetadata>
            {
                [AccessPackageSubject] = new(AccessPackageSubject, LocalizationDtos("Tilgangspakke", "Access package"), "https://example/access-package")
            });

        public IReadOnlyDictionary<string, ServiceResourceInformation> ResourceInformation { get; } =
            new Dictionary<string, ServiceResourceInformation>
            {
                [Resource] = new(
                    ResourceId: Resource,
                    ResourceType: "GenericAccessResource",
                    OwnerOrgNumber: OwnerOrgNumber,
                    OwnOrgShortName: "ttd",
                    DisplayName: ResourceLocalizations("Tjeneste", "Service"),
                    Description: ResourceLocalizations("Beskrivelse", "Description"),
                    Delegable: true,
                    Status: "Active")
            };

        public IReadOnlyDictionary<string, ServiceOwnerInfo> ServiceOwners { get; } =
            new Dictionary<string, ServiceOwnerInfo>
            {
                [OwnerOrgNumber] = new()
                {
                    OrgNumber = OwnerOrgNumber,
                    ShortName = "ttd",
                    DisplayName = ResourceLocalizations("Tjenesteeier", "Service owner")
                }
            };

        public SubjectsForReferencedPartyResources Subjects { get; } = new(
            new Dictionary<string, IReadOnlyList<string>> { [Resource] = [RoleSubject] },
            new Dictionary<string, IReadOnlyList<string>> { [Resource] = [AccessPackageSubject] });

        public IReadOnlyDictionary<string, MinimumAuthenticationLevel> MinimumAuthenticationLevelsByResource { get; } =
            new Dictionary<string, MinimumAuthenticationLevel> { [Resource] = new(4, null) };

        public IReadOnlyCollection<string> ReferencedResources { get; } = [Resource];

        public ServiceResourceMetadataItemBuilder CreateBuilder()
        {
            var subjectResourceRepository = Substitute.For<ISubjectResourceRepository>();
            subjectResourceRepository
                .GetSubjectsForReferencedPartyResources(Arg.Any<CancellationToken>())
                .Returns(Subjects);

            var resourceRegistry = Substitute.For<IResourceRegistry>();
            resourceRegistry
                .GetResourceInformation(Arg.Any<CancellationToken>())
                .Returns(ResourceInformation);

            var serviceOwnerNameRegistry = Substitute.For<IServiceOwnerNameRegistry>();
            serviceOwnerNameRegistry
                .GetServiceOwnerInfo(Arg.Any<CancellationToken>())
                .Returns(ServiceOwners);

            var resourcePolicyInformationRepository = Substitute.For<IResourcePolicyInformationRepository>();
            resourcePolicyInformationRepository
                .GetMinimumAuthenticationLevels(Arg.Any<CancellationToken>())
                .Returns(new MinimumAuthenticationLevels(MinimumAuthenticationLevelsByResource));

            var accessManagementMetadata = Substitute.For<IAccessManagementMetadata>();
            accessManagementMetadata
                .GetMetadata(Arg.Any<CancellationToken>())
                .Returns(Metadata);

            var metadataLinkProvider = Substitute.For<IMetadataLinkProvider>();
            metadataLinkProvider
                .GetServiceResourceMetadataLink(Arg.Any<string>())
                .Returns(x => $"https://example/resource/{x.Arg<string>()}");

            var partyResourceReferenceRepository = Substitute.For<IPartyResourceReferenceRepository>();
            partyResourceReferenceRepository
                .GetReferencedResources(Arg.Any<CancellationToken>())
                .Returns(ReferencedResources);

            return new ServiceResourceMetadataItemBuilder(
                subjectResourceRepository,
                resourceRegistry,
                serviceOwnerNameRegistry,
                resourcePolicyInformationRepository,
                accessManagementMetadata,
                metadataLinkProvider,
                partyResourceReferenceRepository);
        }

        public HashSet<object> GetReferences() =>
            new(
                [
                    Metadata,
                    Metadata.RolesBySubject,
                    .. Metadata.RolesBySubject.Values.SelectMany(RoleMetadataReferences),
                    Metadata.AccessPackagesBySubject,
                    .. Metadata.AccessPackagesBySubject.Values.SelectMany(AccessPackageMetadataReferences),
                    ResourceInformation,
                    .. ResourceInformation.Values.SelectMany(ResourceInformationReferences),
                    ServiceOwners,
                    .. ServiceOwners.Values.SelectMany(ServiceOwnerReferences),
                    Subjects,
                    Subjects.RoleSubjectsByResource,
                    .. Subjects.RoleSubjectsByResource.Values,
                    Subjects.AccessPackageSubjectsByResource,
                    .. Subjects.AccessPackageSubjectsByResource.Values,
                    MinimumAuthenticationLevelsByResource,
                    .. MinimumAuthenticationLevelsByResource.Values,
                    ReferencedResources
                ],
                ReferenceEqualityComparer.Instance);

        private static IEnumerable<object> RoleMetadataReferences(AccessManagementRoleMetadata role) =>
            [role, .. LocalizationReferences(role.Name)];

        private static IEnumerable<object> AccessPackageMetadataReferences(AccessManagementAccessPackageMetadata accessPackage) =>
            [accessPackage, .. LocalizationReferences(accessPackage.Name)];

        private static IEnumerable<object> ResourceInformationReferences(ServiceResourceInformation information) =>
            [information, .. LocalizationReferences(information.DisplayName), .. LocalizationReferences(information.Description)];

        private static IEnumerable<object> ServiceOwnerReferences(ServiceOwnerInfo serviceOwner) =>
            [serviceOwner, .. LocalizationReferences(serviceOwner.DisplayName)];

        private static List<LocalizationDto> LocalizationDtos(string nb, string en) =>
        [
            new() { LanguageCode = "nb", Value = nb },
            new() { LanguageCode = "en", Value = en }
        ];

        private static List<ResourceLocalization> ResourceLocalizations(string nb, string en) =>
        [
            new("nb", nb),
            new("en", en)
        ];
    }
}
