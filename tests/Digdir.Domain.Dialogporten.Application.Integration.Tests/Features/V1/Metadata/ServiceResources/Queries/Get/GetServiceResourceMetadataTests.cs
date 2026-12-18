using AwesomeAssertions;
using Digdir.Domain.Dialogporten.Application.Externals;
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
        // Without accepted languages every language is kept, so the sort name is picked from the list:
        // - prefers-nb: sorts as "Zeta" (nb), not "Aaa" (en)
        // - prefers-en: sorts as "Mid" (en), not "Aaa" (first)
        // - first:      sorts as "Beta" (only entry)
        // - empty:      no display name, so the name falls back to the resource id (as nb), and sorts as
        //               "test-service-metadata-unpruned-empty"
        const string prefersNb = "urn:altinn:resource:test-service-metadata-unpruned-prefers-nb";
        const string prefersEn = "urn:altinn:resource:test-service-metadata-unpruned-prefers-en";
        const string first = "urn:altinn:resource:test-service-metadata-unpruned-first";
        const string empty = "urn:altinn:resource:test-service-metadata-unpruned-empty";
        string[] expectedOrder =
        [
            "test-service-metadata-unpruned-first",
            "test-service-metadata-unpruned-prefers-en",
            "test-service-metadata-unpruned-empty",
            "test-service-metadata-unpruned-prefers-nb"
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
        // Without accepted languages every language is kept, so the sort name is picked from the list:
        // - prefers_nb: sorts as "Zeta" (nb), not "Aaa" (en)
        // - prefers_en: sorts as "Mid" (en), not "Aaa" (first)
        // - first:      sorts as "Beta" (only entry)
        // - empty:      sorts as "" (no entries)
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

        var item = result.Items.Should().ContainSingle(x => x.ServiceResource.Id == "test-service-metadata-sort-name").Subject;
        item.Roles.Select(x => x.Urn).Should().Equal(
            "urn:altinn:rolecode:empty",
            "urn:altinn:rolecode:first",
            "urn:altinn:rolecode:prefers_en",
            "urn:altinn:rolecode:prefers_nb");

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
            "urn:altinn:accesspackage:empty",
            "urn:altinn:accesspackage:first",
            "urn:altinn:accesspackage:prefers_en",
            "urn:altinn:accesspackage:prefers_nb");

        // Access packages have no fallback name, so the empty package keeps an empty name list (and sorts as "").
        item.AccessPackages
            .Should()
            .ContainSingle(x => x.Urn == "urn:altinn:accesspackage:empty")
            .Which.Name.Should().BeEmpty();
    }

    private static ServiceResourceInformation CreateResourceInformation(
        string serviceResource,
        IReadOnlyList<ResourceLocalization> displayName) =>
        new(
            ResourceId: serviceResource,
            ResourceType: "GenericAccessResource",
            OwnerOrgNumber: "991825827",
            OwnOrgShortName: "digdir",
            DisplayName: displayName,
            Description: [],
            Delegable: false,
            Status: "Active");
}
