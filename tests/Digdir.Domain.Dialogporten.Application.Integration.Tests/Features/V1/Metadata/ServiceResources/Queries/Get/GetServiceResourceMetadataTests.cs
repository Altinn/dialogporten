using AwesomeAssertions;
using Digdir.Domain.Dialogporten.Application.Externals;
using Digdir.Domain.Dialogporten.Application.Features.V1.Common.Localizations;
using Digdir.Domain.Dialogporten.Application.Features.V1.EndUser.Common;
using Digdir.Domain.Dialogporten.Application.Features.V1.Metadata.ServiceResources.Queries.Get;
using Digdir.Domain.Dialogporten.Application.Features.V1.ServiceOwner.Dialogs.Commands.Create;
using Digdir.Domain.Dialogporten.Application.Integration.Tests.Common;
using Digdir.Domain.Dialogporten.Application.Integration.Tests.Common.ApplicationFlow;
using Digdir.Domain.Dialogporten.Infrastructure.Persistence;
using Mediator;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Digdir.Domain.Dialogporten.Application.Integration.Tests.Features.V1.Metadata.ServiceResources.Queries.Get;

[Collection(nameof(DialogCqrsCollectionFixture))]
public class GetServiceResourceMetadataTests(DialogApplication application) : ApplicationCollectionFixture(application)
{
    private const string OwnerOrgNumber = "991825827";

    [Fact]
    public async Task Get_Should_Read_ServiceResources_From_PartyResource_Schema()
    {
        const string serviceResource = "urn:altinn:resource:test-service-metadata";
        const string unprefixedServiceResource = "test-service-metadata";
        const string roleSubject = "urn:altinn:rolecode:DIALOG_READ";
        const string accessPackageSubject = "urn:altinn:accesspackage:dialog_lookup_package";

        await FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) => x.Dto.ServiceResource = serviceResource)
            .ExecuteAndAssert<CreateDialogSuccess>();

        using (var scope = Application.GetServiceProvider().CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<DialogDbContext>();
            db.SubjectResources.AddRange(
                new()
                {
                    Id = Guid.NewGuid(),
                    Resource = serviceResource,
                    Subject = roleSubject,
                    CreatedAt = DateTimeOffset.UtcNow,
                    UpdatedAt = DateTimeOffset.UtcNow
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    Resource = serviceResource,
                    Subject = accessPackageSubject,
                    CreatedAt = DateTimeOffset.UtcNow,
                    UpdatedAt = DateTimeOffset.UtcNow
                });
            db.ResourcePolicyInformation.Add(new()
            {
                Id = Guid.NewGuid(),
                Resource = serviceResource,
                MinimumAuthenticationLevel = 4,
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        using var queryScope = Application.GetServiceProvider().CreateScope();
        var sender = queryScope.ServiceProvider.GetRequiredService<ISender>();

        var result = await sender.Send(new GetServiceResourceMetadataQuery(), TestContext.Current.CancellationToken);

        var item = result.Items.Should().ContainSingle(x => x.ServiceResource.Id == unprefixedServiceResource).Subject;
        item.ServiceResource.MinimumAuthenticationLevel.Should().Be(4);
        item.ServiceResource.Links.Should().NotBeNull();
        item.ServiceResource.Links.Metadata.Should().Be("https://platform.example/resourceregistry/api/v1/resource/test-service-metadata");
        item.Roles.Should().ContainSingle(x => x.Urn == roleSubject);
        item.AccessPackages.Should().ContainSingle(x => x.Urn == accessPackageSubject);
    }

    [Fact]
    public async Task Get_Without_AcceptedLanguages_Should_Sort_Items_By_Nb_Then_En_Then_First_Name()
    {
        const string prefersNb = "urn:altinn:resource:test-service-metadata-unpruned-prefers-nb";
        const string prefersEn = "urn:altinn:resource:test-service-metadata-unpruned-prefers-en";
        const string first = "urn:altinn:resource:test-service-metadata-unpruned-first";
        const string empty = "urn:altinn:resource:test-service-metadata-unpruned-empty";
        string[] expectedOrder =
        [
            "test-service-metadata-unpruned-first", // Name = Beta
            "test-service-metadata-unpruned-prefers-en", // Name = Mid
            "test-service-metadata-unpruned-empty", // Name = test-service-metadata-unpruned-empty
            "test-service-metadata-unpruned-prefers-nb" // Name = Zeta
        ];

        var result = await FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) => x.Dto.ServiceResource = prefersNb)
            .AssertResult<CreateDialogSuccess>()
            .CreateSimpleDialog((x, _) => x.Dto.ServiceResource = prefersEn)
            .AssertResult<CreateDialogSuccess>()
            .CreateSimpleDialog((x, _) => x.Dto.ServiceResource = first)
            .AssertResult<CreateDialogSuccess>()
            .CreateSimpleDialog((x, _) => x.Dto.ServiceResource = empty)
            .AssertResult<CreateDialogSuccess>()
            .ConfigureResourceRegistry(x => x
                .GetResourceInformation(Arg.Any<CancellationToken>())
                .Returns(new Dictionary<string, ServiceResourceInformation>
                {
                    [prefersNb] = CreateResourceInformation(
                        serviceResource: prefersNb,
                        displayName: [new("en", "Aaa"), new("nb", "Zeta")]
                    ),
                    [prefersEn] = CreateResourceInformation(
                        serviceResource: prefersEn,
                        displayName: [new("se", "Aaa"), new("en", "Mid")]
                    ),
                    [first] = CreateResourceInformation(
                        serviceResource: first,
                        displayName: [new("se", "Beta")]
                    ),
                    [empty] = CreateResourceInformation(
                        serviceResource: empty,
                        displayName: []
                    )
                }))
            .GetServiceResourceMetadata((x, _) => x.AcceptedLanguages = null)
            .ExecuteAsync();

        result.Items
            .Select(x => x.ServiceResource.Id)
            .Where(expectedOrder.Contains)
            .Should()
            .Equal(expectedOrder);

        // The empty display name falls back to the resource id as nb, which is what it is sorted by.
        result.Items
            .Should()
            .ContainSingle(x => x.ServiceResource.Id == "test-service-metadata-unpruned-empty")
            .Which.ServiceResource.Name
            .Should()
            .ContainSingle()
            .Which.Should()
            .BeEquivalentTo(new { LanguageCode = "nb", Value = "test-service-metadata-unpruned-empty" });
    }

    [Theory]
    [InlineData("nb", new[] { "test-service-metadata-sort-y", "test-service-metadata-sort-x" })]
    [InlineData("en", new[] { "test-service-metadata-sort-x", "test-service-metadata-sort-y" })]
    public async Task Get_Should_Sort_Items_By_The_Requested_Language(string language, string[] expectedOrder)
    {
        const string resourceX = "urn:altinn:resource:test-service-metadata-sort-x";
        const string resourceY = "urn:altinn:resource:test-service-metadata-sort-y";

        var result = await FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) => x.Dto.ServiceResource = resourceX)
            .AssertResult<CreateDialogSuccess>()
            .CreateSimpleDialog((x, _) => x.Dto.ServiceResource = resourceY)
            .AssertResult<CreateDialogSuccess>()
            .ConfigureResourceRegistry(x => x
                .GetResourceInformation(Arg.Any<CancellationToken>())
                .Returns(new Dictionary<string, ServiceResourceInformation>
                {
                    [resourceX] = CreateResourceInformation(
                        serviceResource: resourceX,
                        displayName: [new("nb", "Beta"), new("en", "Alpha")]
                    ),
                    [resourceY] = CreateResourceInformation(
                        serviceResource: resourceY,
                        displayName: [new("nb", "Alpha"), new("en", "Beta")]
                    )
                }))
            .GetServiceResourceMetadata((x, _) => x.AcceptedLanguages = [new AcceptedLanguage(language, 100)])
            .ExecuteAsync();

        result.Items
            .Select(x => x.ServiceResource.Id)
            .Where(expectedOrder.Contains)
            .Should()
            .Equal(expectedOrder);
    }

    [Theory]
    [InlineData("nb", new[] { "urn:altinn:rolecode:role_y", "urn:altinn:rolecode:role_x" })]
    [InlineData("en", new[] { "urn:altinn:rolecode:role_x", "urn:altinn:rolecode:role_y" })]
    public async Task Get_Should_Sort_Roles_By_The_Requested_Language(string language, string[] expectedOrder)
    {
        const string serviceResource = "urn:altinn:resource:test-service-metadata-role-sort";

        List<AccessManagementSubjectMetadata> subjects = [
            new(Subject: "urn:altinn:rolecode:role_x", Names: [("nb", "Beta"), ("en", "Alpha")]),
            new(Subject: "urn:altinn:rolecode:role_y", Names: [("nb", "Alpha"), ("en", "Beta")])
        ];
        var result = await FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) => x.Dto.ServiceResource = serviceResource)
            .AssertResult<CreateDialogSuccess>()
            .ConfigureAccessManagementMetadata(
                roles: subjects,
                accessPackages: []
            )
            .SeedSubjectResources(serviceResource, [.. subjects.Select(x => x.Subject)])
            .GetServiceResourceMetadata((x, _) => x.AcceptedLanguages = [new AcceptedLanguage(language, 100)])
            .ExecuteAsync();

        var item = result.Items
            .Should()
            .ContainSingle(x => x.ServiceResource.Id == "test-service-metadata-role-sort")
            .Subject;
        item.Roles.Select(x => x.Urn).Should().Equal(expectedOrder);
        item.Roles.Should().AllSatisfy(x => x.Name.Should().ContainSingle().Which.LanguageCode.Should().Be(language));
    }

    [Fact]
    public async Task Get_Without_AcceptedLanguages_Should_Sort_Roles_By_Nb_Then_En_Then_First_Name()
    {
        const string serviceResource = "urn:altinn:resource:test-service-metadata-sort-name";

        List<AccessManagementSubjectMetadata> subjects =
        [
            new(Subject: "urn:altinn:rolecode:prefers_nb", Names: [("en", "Aaa"), ("nb", "Zeta")]),
            new(Subject: "urn:altinn:rolecode:prefers_en", Names: [("se", "Aaa"), ("en", "Mid")]),
            new(Subject: "urn:altinn:rolecode:first", Names: [("se", "Beta")]),
            new(Subject: "urn:altinn:rolecode:empty", Names: [])
        ];
        var result = await FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) => x.Dto.ServiceResource = serviceResource)
            .AssertResult<CreateDialogSuccess>()
            .ConfigureAccessManagementMetadata(
                roles: subjects,
                accessPackages: []
            )
            .SeedSubjectResources(serviceResource, [.. subjects.Select(x => x.Subject)])
            .GetServiceResourceMetadata((x, _) => x.AcceptedLanguages = null)
            .ExecuteAsync();

        var item = result.Items
            .Should()
            .ContainSingle(x => x.ServiceResource.Id == "test-service-metadata-sort-name")
            .Subject;

        item.Roles.Select(x => x.Urn).Should().Equal(
            "urn:altinn:rolecode:empty", // Name = ""
            "urn:altinn:rolecode:first", // Name = Beta
            "urn:altinn:rolecode:prefers_en", // Name = Mid
            "urn:altinn:rolecode:prefers_nb"); // Name = Zeta

        // Roles have no fallback name, so the empty role keeps an empty name list (and sorts as "").
        item.Roles.Should().ContainSingle(x => x.Urn == "urn:altinn:rolecode:empty").Which.Name.Should().BeEmpty();
    }

    [Theory]
    [InlineData("nb", new[] { "urn:altinn:accesspackage:package_y", "urn:altinn:accesspackage:package_x" })]
    [InlineData("en", new[] { "urn:altinn:accesspackage:package_x", "urn:altinn:accesspackage:package_y" })]
    public async Task Get_Should_Sort_AccessPackages_By_The_Requested_Language(string language, string[] expectedOrder)
    {
        const string serviceResource = "urn:altinn:resource:test-service-metadata-access-package-sort";

        List<AccessManagementSubjectMetadata> subjects =
        [
            new(Subject: "urn:altinn:accesspackage:package_x", Names: [("nb", "Beta"), ("en", "Alpha")]),
            new(Subject: "urn:altinn:accesspackage:package_y", Names: [("nb", "Alpha"), ("en", "Beta")])
        ];
        var result = await FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) => x.Dto.ServiceResource = serviceResource)
            .AssertResult<CreateDialogSuccess>()
            .ConfigureAccessManagementMetadata(
                roles: [],
                accessPackages: subjects
            )
            .SeedSubjectResources(serviceResource, [.. subjects.Select(x => x.Subject)])
            .GetServiceResourceMetadata((x, _) => x.AcceptedLanguages = [new AcceptedLanguage(language, 100)])
            .ExecuteAsync();

        var item = result.Items
            .Should()
            .ContainSingle(x => x.ServiceResource.Id == "test-service-metadata-access-package-sort")
            .Subject;
        item.AccessPackages.Select(x => x.Urn).Should().Equal(expectedOrder);
        item.AccessPackages.Should().AllSatisfy(x => x.Name.Should().ContainSingle().Which.LanguageCode.Should().Be(language));
    }

    [Fact]
    public async Task Get_Without_AcceptedLanguages_Should_Sort_AccessPackages_By_Nb_Then_En_Then_First_Name()
    {
        // Same cases as for roles:
        // - prefers_nb: sorts as "Zeta" (nb), not "Aaa" (en)
        // - prefers_en: sorts as "Mid" (en), not "Aaa" (first)
        // - first:      sorts as "Beta" (only entry)
        // - empty:      sorts as "" (no entries)
        const string serviceResource = "urn:altinn:resource:test-service-metadata-access-package-sort-name";

        List<AccessManagementSubjectMetadata> subjects =
        [
            new(Subject: "urn:altinn:accesspackage:prefers_nb", Names: [("en", "Aaa"), ("nb", "Zeta")]),
            new(Subject: "urn:altinn:accesspackage:prefers_en", Names: [("se", "Aaa"), ("en", "Mid")]),
            new(Subject: "urn:altinn:accesspackage:first", Names: [("se", "Beta")]),
            new(Subject: "urn:altinn:accesspackage:empty", Names: [])
        ];
        var result = await FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) => x.Dto.ServiceResource = serviceResource)
            .AssertResult<CreateDialogSuccess>()
            .ConfigureAccessManagementMetadata(
                roles: [],
                accessPackages: subjects
            )
            .SeedSubjectResources(serviceResource, [.. subjects.Select(x => x.Subject)])
            .GetServiceResourceMetadata((x, _) => x.AcceptedLanguages = null)
            .ExecuteAsync();

        var item = result.Items
            .Should()
            .ContainSingle(x => x.ServiceResource.Id == "test-service-metadata-access-package-sort-name")
            .Subject;
        item.AccessPackages.Select(x => x.Urn).Should().Equal(
            "urn:altinn:accesspackage:empty", // Name = ""
            "urn:altinn:accesspackage:first", // Name = Beta
            "urn:altinn:accesspackage:prefers_en", // Name = Mid
            "urn:altinn:accesspackage:prefers_nb"); // Name = Zeta

        // Access packages have no fallback name, so the empty package keeps an empty name list (and sorts as "").
        item.AccessPackages
            .Should()
            .ContainSingle(x => x.Urn == "urn:altinn:accesspackage:empty")
            .Which.Name.Should().BeEmpty();
    }

    [Fact]
    public async Task Get_Should_Use_Defaults_When_Resource_Is_Missing_From_Registry()
    {
        const string serviceResource = "urn:altinn:resource:test-service-metadata-missing";
        const string resourceId = "test-service-metadata-missing";

        var result = await FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) => x.Dto.ServiceResource = serviceResource)
            .AssertResult<CreateDialogSuccess>()
            .ConfigureResourceRegistry(x => x
                .GetResourceInformation(Arg.Any<CancellationToken>())
                .Returns(new Dictionary<string, ServiceResourceInformation>()))
            .GetServiceResourceMetadata((x, _) => x.AcceptedLanguages = null)
            .ExecuteAsync();

        var item = result.Items.Should().ContainSingle(x => x.ServiceResource.Id == resourceId).Subject;
        item.ServiceResource.ResourceType.Should().BeEmpty();
        item.ServiceResource.Status.Should().BeEmpty();
        item.ServiceResource.IsDelegable.Should().BeFalse();
        item.ServiceResource.Name
            .Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new { LanguageCode = "nb", Value = resourceId });
        item.ServiceOwner.OrgNumber.Should().BeEmpty();
        item.ServiceOwner.Code.Should().BeEmpty();
        item.ServiceOwner.Name
            .Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new { LanguageCode = "nb", Value = string.Empty });
    }

    [Fact]
    public async Task Get_Should_Use_Default_Minimum_Authentication_Level_Without_Policy()
    {
        const string serviceResource = "urn:altinn:resource:test-service-metadata-no-policy";

        var result = await FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) => x.Dto.ServiceResource = serviceResource)
            .AssertResult<CreateDialogSuccess>()
            .GetServiceResourceMetadata((x, _) => x.AcceptedLanguages = null)
            .ExecuteAsync();

        result.Items
            .Should().ContainSingle(x => x.ServiceResource.Id == "test-service-metadata-no-policy")
            .Which.ServiceResource.MinimumAuthenticationLevel.Should().Be(3);
    }

    [Fact]
    public async Task Get_Should_Map_Resource_Registry_Fields()
    {
        const string serviceResource = "urn:altinn:resource:test-service-metadata-registry-fields";

        var result = await FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) => x.Dto.ServiceResource = serviceResource)
            .AssertResult<CreateDialogSuccess>()
            .ConfigureResourceRegistry(x => x
                .GetResourceInformation(Arg.Any<CancellationToken>())
                .Returns(new Dictionary<string, ServiceResourceInformation>
                {
                    [serviceResource] = CreateResourceInformation(
                        serviceResource: serviceResource,
                        displayName: [new("nb", "Registerfelter")],
                        resourceType: "CorrespondenceService",
                        status: "Completed",
                        delegable: true
                    )
                }))
            .GetServiceResourceMetadata((x, _) => x.AcceptedLanguages = null)
            .ExecuteAsync();

        var item = result.Items
            .Should().ContainSingle(x => x.ServiceResource.Id == "test-service-metadata-registry-fields")
            .Subject;
        item.ServiceResource.ResourceType.Should().Be("correspondenceservice");
        item.ServiceResource.Status.Should().Be("completed");
        item.ServiceResource.IsDelegable.Should().BeTrue();
        item.ServiceOwner.OrgNumber.Should().Be(OwnerOrgNumber);
    }

    [Fact]
    public async Task Get_Should_Use_ServiceOwner_Registry_ShortName_And_DisplayName()
    {
        const string serviceResource = "urn:altinn:resource:test-service-metadata-owner-registry";

        var result = await FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) => x.Dto.ServiceResource = serviceResource)
            .AssertResult<CreateDialogSuccess>()
            .ConfigureResourceRegistry(x => x
                .GetResourceInformation(Arg.Any<CancellationToken>())
                .Returns(new Dictionary<string, ServiceResourceInformation>
                {
                    [serviceResource] = CreateResourceInformation(
                        serviceResource: serviceResource,
                        displayName: [],
                        ownOrgShortName: "own-org"
                    )
                }))
            .ConfigureServiceOwnerNameRegistry(new Dictionary<string, ServiceOwnerInfo>
            {
                [OwnerOrgNumber] = new()
                {
                    OrgNumber = OwnerOrgNumber,
                    ShortName = "registry-org",
                    DisplayName = [new("nb", "Registernavn"), new("en", "Registry name")]
                }
            })
            .GetServiceResourceMetadata((x, _) => x.AcceptedLanguages = [new AcceptedLanguage("en", 100)])
            .ExecuteAsync();

        var owner = result.Items
            .Should().ContainSingle(x => x.ServiceResource.Id == "test-service-metadata-owner-registry")
            .Which.ServiceOwner;
        owner.OrgNumber.Should().Be(OwnerOrgNumber);
        owner.Code.Should().Be("registry-org");
        owner.Name
            .Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new { LanguageCode = "en", Value = "Registry name" });
    }

    [Theory]
    [InlineData(" ")] // The owner is in the registry, but has a blank short name and no display name
    [InlineData(null)] // The owner is not in the registry
    public async Task Get_Should_Fall_Back_To_OwnOrgShortName_When_Registry_ShortName_Is_Blank_Or_Missing(
        string? registryShortName)
    {
        const string serviceResource = "urn:altinn:resource:test-service-metadata-owner-fallback";

        var owners = registryShortName is null
            ? new Dictionary<string, ServiceOwnerInfo>()
            : new Dictionary<string, ServiceOwnerInfo>
            {
                [OwnerOrgNumber] = new() { OrgNumber = OwnerOrgNumber, ShortName = registryShortName }
            };

        var result = await FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) => x.Dto.ServiceResource = serviceResource)
            .AssertResult<CreateDialogSuccess>()
            .ConfigureResourceRegistry(x => x
                .GetResourceInformation(Arg.Any<CancellationToken>())
                .Returns(new Dictionary<string, ServiceResourceInformation>
                {
                    [serviceResource] = CreateResourceInformation(
                        serviceResource: serviceResource,
                        displayName: [],
                        ownOrgShortName: "own-org"
                    )
                }))
            .ConfigureServiceOwnerNameRegistry(owners)
            .GetServiceResourceMetadata((x, _) => x.AcceptedLanguages = null)
            .ExecuteAsync();

        var owner = result.Items
            .Should().ContainSingle(x => x.ServiceResource.Id == "test-service-metadata-owner-fallback")
            .Which.ServiceOwner;
        owner.OrgNumber.Should().Be(OwnerOrgNumber);
        owner.Code.Should().Be("own-org");

        // Without a display name, the owner name falls back to the code as nb.
        owner.Name
            .Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new { LanguageCode = "nb", Value = "own-org" });
    }

    [Fact]
    public async Task Get_Should_Drop_Subjects_Without_Metadata()
    {
        const string serviceResource = "urn:altinn:resource:test-service-metadata-unknown-subjects";
        const string knownRole = "urn:altinn:rolecode:known_role";
        const string unknownRole = "urn:altinn:rolecode:unknown_role";
        const string knownAccessPackage = "urn:altinn:accesspackage:known_package";
        const string unknownAccessPackage = "urn:altinn:accesspackage:unknown_package";

        var result = await FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) => x.Dto.ServiceResource = serviceResource)
            .AssertResult<CreateDialogSuccess>()
            .ConfigureAccessManagementMetadata(
                roles: [new(Subject: knownRole, Names: [("nb", "Kjent rolle")])],
                accessPackages: [new(Subject: knownAccessPackage, Names: [("nb", "Kjent pakke")])]
            )
            .SeedSubjectResources(serviceResource, [knownRole, unknownRole, knownAccessPackage, unknownAccessPackage])
            .GetServiceResourceMetadata((x, _) => x.AcceptedLanguages = null)
            .ExecuteAsync();

        var item = result.Items
            .Should().ContainSingle(x => x.ServiceResource.Id == "test-service-metadata-unknown-subjects")
            .Subject;
        item.Roles.Select(x => x.Urn).Should().Equal(knownRole);
        item.AccessPackages.Select(x => x.Urn).Should().Equal(knownAccessPackage);
    }

    [Fact]
    public async Task Get_Should_Deduplicate_Roles_And_AccessPackages_With_Same_Urn_Ignoring_Case()
    {
        const string serviceResource = "urn:altinn:resource:test-service-metadata-duplicate-urns";
        const string roleSubjectA = "urn:altinn:rolecode:duplicate_a";
        const string roleSubjectB = "urn:altinn:rolecode:duplicate_b";
        const string accessPackageSubjectA = "urn:altinn:accesspackage:duplicate_a";
        const string accessPackageSubjectB = "urn:altinn:accesspackage:duplicate_b";

        // Two different subjects resolve to metadata with the same URN, differing only in casing.
        var metadata = new AccessManagementMetadata(
            new Dictionary<string, AccessManagementRoleMetadata>(StringComparer.OrdinalIgnoreCase)
            {
                [roleSubjectA] = new(
                    Guid.NewGuid(),
                    "urn:altinn:rolecode:DUPLICATE",
                    [new LocalizationDto { LanguageCode = "nb", Value = "Duplikat" }],
                    "https://platform.example/roles/duplicate"),
                [roleSubjectB] = new(
                    Guid.NewGuid(),
                    "urn:altinn:rolecode:duplicate",
                    [new LocalizationDto { LanguageCode = "nb", Value = "Duplikat" }],
                    "https://platform.example/roles/duplicate")
            },
            new Dictionary<string, AccessManagementAccessPackageMetadata>(StringComparer.OrdinalIgnoreCase)
            {
                [accessPackageSubjectA] = new(
                    "urn:altinn:accesspackage:DUPLICATE",
                    [new LocalizationDto { LanguageCode = "nb", Value = "Duplikat" }],
                    "https://platform.example/accesspackages/duplicate"),
                [accessPackageSubjectB] = new(
                    "urn:altinn:accesspackage:duplicate",
                    [new LocalizationDto { LanguageCode = "nb", Value = "Duplikat" }],
                    "https://platform.example/accesspackages/duplicate")
            });

        var result = await FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) => x.Dto.ServiceResource = serviceResource)
            .AssertResult<CreateDialogSuccess>()
            .ConfigureAccessManagementMetadata(metadata)
            .SeedSubjectResources(serviceResource, [roleSubjectA, roleSubjectB, accessPackageSubjectA, accessPackageSubjectB])
            .GetServiceResourceMetadata((x, _) => x.AcceptedLanguages = null)
            .ExecuteAsync();

        var item = result.Items
            .Should().ContainSingle(x => x.ServiceResource.Id == "test-service-metadata-duplicate-urns")
            .Subject;
        item.Roles.Should().ContainSingle()
            .Which.Urn.Should().BeEquivalentTo("urn:altinn:rolecode:duplicate");
        item.AccessPackages.Should().ContainSingle()
            .Which.Urn.Should().BeEquivalentTo("urn:altinn:accesspackage:duplicate");
    }

    [Fact]
    public async Task Get_Should_Map_Role_And_AccessPackage_Links()
    {
        const string serviceResource = "urn:altinn:resource:test-service-metadata-links";
        const string roleSubject = "urn:altinn:rolecode:linked_role";
        const string accessPackageSubject = "urn:altinn:accesspackage:linked_package";

        var result = await FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) => x.Dto.ServiceResource = serviceResource)
            .AssertResult<CreateDialogSuccess>()
            .ConfigureAccessManagementMetadata(
                roles: [new(Subject: roleSubject, Names: [("nb", "Rolle")])],
                accessPackages: [new(Subject: accessPackageSubject, Names: [("nb", "Pakke")])]
            )
            .SeedSubjectResources(serviceResource, [roleSubject, accessPackageSubject])
            .GetServiceResourceMetadata((x, _) => x.AcceptedLanguages = null)
            .ExecuteAsync();

        var item = result.Items
            .Should().ContainSingle(x => x.ServiceResource.Id == "test-service-metadata-links")
            .Subject;
        item.Roles.Should().ContainSingle()
            .Which.Links.Metadata.Should().Be($"https://platform.example/roles/{roleSubject}");
        item.AccessPackages.Should().ContainSingle()
            .Which.Links.Metadata.Should().Be($"https://platform.example/accesspackages/{accessPackageSubject}");
    }

    [Fact]
    public async Task Get_Should_Ignore_Blank_Resource_Names_And_Fall_Back_To_Id_When_All_Are_Blank()
    {
        const string allBlank = "urn:altinn:resource:test-service-metadata-all-blank-names";
        const string partlyBlank = "urn:altinn:resource:test-service-metadata-partly-blank-names";

        var result = await FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) => x.Dto.ServiceResource = allBlank)
            .AssertResult<CreateDialogSuccess>()
            .CreateSimpleDialog((x, _) => x.Dto.ServiceResource = partlyBlank)
            .AssertResult<CreateDialogSuccess>()
            .ConfigureResourceRegistry(x => x
                .GetResourceInformation(Arg.Any<CancellationToken>())
                .Returns(new Dictionary<string, ServiceResourceInformation>
                {
                    [allBlank] = CreateResourceInformation(
                        serviceResource: allBlank,
                        displayName: [new("", "Uten språk"), new("nb", " ")]
                    ),
                    [partlyBlank] = CreateResourceInformation(
                        serviceResource: partlyBlank,
                        displayName: [new("", "Uten språk"), new("nb", " "), new("en", "Valid")]
                    )
                }))
            .GetServiceResourceMetadata((x, _) => x.AcceptedLanguages = null)
            .ExecuteAsync();

        result.Items
            .Should().ContainSingle(x => x.ServiceResource.Id == "test-service-metadata-all-blank-names")
            .Which.ServiceResource.Name
            .Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new { LanguageCode = "nb", Value = "test-service-metadata-all-blank-names" });

        result.Items
            .Should().ContainSingle(x => x.ServiceResource.Id == "test-service-metadata-partly-blank-names")
            .Which.ServiceResource.Name
            .Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new { LanguageCode = "en", Value = "Valid" });
    }

    [Fact]
    public async Task Get_Should_Return_All_Names_When_No_Accepted_Language_Matches()
    {
        const string serviceResource = "urn:altinn:resource:test-service-metadata-no-language-match";

        // "de" is expanded to [de, en, nb], none of which the resource has a name in.
        var result = await FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) => x.Dto.ServiceResource = serviceResource)
            .AssertResult<CreateDialogSuccess>()
            .ConfigureResourceRegistry(x => x
                .GetResourceInformation(Arg.Any<CancellationToken>())
                .Returns(new Dictionary<string, ServiceResourceInformation>
                {
                    [serviceResource] = CreateResourceInformation(
                        serviceResource: serviceResource,
                        displayName: [new("se", "Sámegiella"), new("fi", "Suomi")]
                    )
                }))
            .GetServiceResourceMetadata((x, _) => x.AcceptedLanguages = [new AcceptedLanguage("de", 100)])
            .ExecuteAsync();

        result.Items
            .Should().ContainSingle(x => x.ServiceResource.Id == "test-service-metadata-no-language-match")
            .Which.ServiceResource.Name.Select(x => x.LanguageCode)
            .Should().Equal("se", "fi");
    }

    [Theory]
    [InlineData("sv", "nb")]
    [InlineData("da", "nb")]
    [InlineData("de", "en")]
    public async Task Get_Should_Fall_Back_To_Nb_Or_En_Depending_On_Requested_Language(
        string requestedLanguage,
        string expectedLanguage)
    {
        const string serviceResource = "urn:altinn:resource:test-service-metadata-language-fallback";

        var result = await FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) => x.Dto.ServiceResource = serviceResource)
            .AssertResult<CreateDialogSuccess>()
            .ConfigureResourceRegistry(x => x
                .GetResourceInformation(Arg.Any<CancellationToken>())
                .Returns(new Dictionary<string, ServiceResourceInformation>
                {
                    [serviceResource] = CreateResourceInformation(
                        serviceResource: serviceResource,
                        displayName: [new("fi", "Finnish"), new("en", "English"), new("nb", "Norsk")]
                    )
                }))
            .GetServiceResourceMetadata((x, _) => x.AcceptedLanguages = [new AcceptedLanguage(requestedLanguage, 100)])
            .ExecuteAsync();

        result.Items
            .Should().ContainSingle(x => x.ServiceResource.Id == "test-service-metadata-language-fallback")
            .Which.ServiceResource.Name
            .Should().ContainSingle()
            .Which.LanguageCode.Should().Be(expectedLanguage);
    }

    [Fact]
    public async Task Get_Should_Keep_Blank_Role_And_AccessPackage_Names()
    {
        // Unlike service resource and service owner names, role and access package names are not filtered for
        // blank values. This test pins down the current behavior.
        const string serviceResource = "urn:altinn:resource:test-service-metadata-blank-subject-names";
        const string roleSubject = "urn:altinn:rolecode:blank_name";
        const string accessPackageSubject = "urn:altinn:accesspackage:blank_name";

        var result = await FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) => x.Dto.ServiceResource = serviceResource)
            .AssertResult<CreateDialogSuccess>()
            .ConfigureAccessManagementMetadata(
                roles: [new(Subject: roleSubject, Names: [("nb", " "), ("en", "Role")])],
                accessPackages: [new(Subject: accessPackageSubject, Names: [("nb", " "), ("en", "Package")])]
            )
            .SeedSubjectResources(serviceResource, [roleSubject, accessPackageSubject])
            .GetServiceResourceMetadata((x, _) => x.AcceptedLanguages = null)
            .ExecuteAsync();

        var item = result.Items
            .Should().ContainSingle(x => x.ServiceResource.Id == "test-service-metadata-blank-subject-names")
            .Subject;
        item.Roles.Should().ContainSingle()
            .Which.Name.Should().BeEquivalentTo(
                new[] { new { LanguageCode = "nb", Value = " " }, new { LanguageCode = "en", Value = "Role" } },
                options => options.WithStrictOrdering());
        item.AccessPackages.Should().ContainSingle()
            .Which.Name.Should().BeEquivalentTo(
                new[] { new { LanguageCode = "nb", Value = " " }, new { LanguageCode = "en", Value = "Package" } },
                options => options.WithStrictOrdering());
    }

    private static ServiceResourceInformation CreateResourceInformation(
        string serviceResource,
        IReadOnlyList<ResourceLocalization> displayName,
        string resourceType = "GenericAccessResource",
        string status = "Active",
        bool delegable = false,
        string ownOrgShortName = "digdir") =>
        new(
            ResourceId: serviceResource,
            ResourceType: resourceType,
            OwnerOrgNumber: OwnerOrgNumber,
            OwnOrgShortName: ownOrgShortName,
            DisplayName: displayName,
            Description: [],
            Delegable: delegable,
            Status: status);
}
