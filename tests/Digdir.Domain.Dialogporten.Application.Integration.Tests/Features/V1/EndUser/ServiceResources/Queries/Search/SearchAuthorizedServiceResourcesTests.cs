using AwesomeAssertions;
using Digdir.Domain.Dialogporten.Application.Externals.AltinnAuthorization;
using Digdir.Domain.Dialogporten.Application.Features.V1.ServiceOwner.Dialogs.Commands.Create;
using Digdir.Domain.Dialogporten.Application.Integration.Tests.Common;
using Digdir.Domain.Dialogporten.Application.Integration.Tests.Common.ApplicationFlow;

namespace Digdir.Domain.Dialogporten.Application.Integration.Tests.Features.V1.EndUser.ServiceResources.Queries.Search;

[Collection(nameof(DialogCqrsCollectionFixture))]
public class SearchAuthorizedServiceResourcesTests(DialogApplication application) : ApplicationCollectionFixture(application)
{
    private const string PartyA = "urn:altinn:organization:identifier-no:111111111";
    private const string PartyB = "urn:altinn:organization:identifier-no:222222222";
    private const string ResourceA = "urn:altinn:resource:authsr-a";
    private const string ResourceB = "urn:altinn:resource:authsr-b";

    [Fact]
    public async Task Search_Without_Authorizations_Should_Return_Empty()
    {
        var result = await FlowBuilder.For(Application)
            .ConfigureAltinnAuthorization(x => x.ConfigureGetAuthorizedResourcesForSearch(Authorization(new())))
            .SearchAuthorizedServiceResources((_, _) => { })
            .ExecuteAsync();

        result.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Search_Should_Return_Union_Of_Authorized_Resources_Across_Parties()
    {
        var result = await FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) =>
            {
                x.Dto.Party = PartyA;
                x.Dto.ServiceResource = ResourceA;
            }, seed: 1)
            .AssertResult<CreateDialogSuccess>()
            .CreateSimpleDialog((x, _) =>
            {
                x.Dto.Party = PartyB;
                x.Dto.ServiceResource = ResourceB;
            }, seed: 2)
            .AssertResult<CreateDialogSuccess>()
            .ConfigureAltinnAuthorization(x => x.ConfigureGetAuthorizedResourcesForSearch(Authorization(new()
            {
                [PartyA] = [ResourceA],
                [PartyB] = [ResourceB]
            })))
            .SearchAuthorizedServiceResources((_, _) => { })
            .ExecuteAsync();

        result.Items.Select(x => x.ServiceResource.Id)
            .Should().BeEquivalentTo("authsr-a", "authsr-b");
    }

    [Fact]
    public async Task Search_With_Party_Filter_Should_Narrow_Result()
    {
        var result = await FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) =>
            {
                x.Dto.Party = PartyA;
                x.Dto.ServiceResource = ResourceA;
            }, seed: 1)
            .AssertResult<CreateDialogSuccess>()
            .CreateSimpleDialog((x, _) =>
            {
                x.Dto.Party = PartyB;
                x.Dto.ServiceResource = ResourceB;
            }, seed: 2)
            .AssertResult<CreateDialogSuccess>()
            .ConfigureAltinnAuthorization(x => x.ConfigureGetAuthorizedResourcesForSearch(Authorization(new()
            {
                [PartyA] = [ResourceA],
                [PartyB] = [ResourceB]
            })))
            .SearchAuthorizedServiceResources((x, _) => x.Parties = [PartyA])
            .ExecuteAsync();

        result.Items.Should().ContainSingle()
            .Which.ServiceResource.Id.Should().Be("authsr-a");
    }

    [Fact]
    public async Task Search_With_Unknown_Party_Filter_Should_Return_Empty()
    {
        var result = await FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) =>
            {
                x.Dto.Party = PartyA;
                x.Dto.ServiceResource = ResourceA;
            }, seed: 1)
            .AssertResult<CreateDialogSuccess>()
            .ConfigureAltinnAuthorization(x => x.ConfigureGetAuthorizedResourcesForSearch(Authorization(new()
            {
                [PartyA] = [ResourceA]
            })))
            .SearchAuthorizedServiceResources((x, _) => x.Parties = ["urn:altinn:organization:identifier-no:999999999"])
            .ExecuteAsync();

        result.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Search_Should_Not_Return_Resources_Not_Referenced_By_Dialogporten()
    {
        // No dialog is created for ResourceA, so it is not in the referenced catalogue. Even though the caller is
        // authorized for a single resource (well below the pruning threshold), it must be pruned away.
        var result = await FlowBuilder.For(Application)
            .ConfigureAltinnAuthorization(x => x.ConfigureGetAuthorizedResourcesForSearch(Authorization(new()
            {
                [PartyA] = [ResourceA]
            })))
            .SearchAuthorizedServiceResources((_, _) => { })
            .ExecuteAsync();

        result.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Search_Should_Enrich_Authorized_Resource_With_Roles_And_AccessPackages()
    {
        const string serviceResource = "urn:altinn:resource:authsr-enriched";
        const string roleSubject = "urn:altinn:rolecode:DIALOG_READ";
        const string accessPackageSubject = "urn:altinn:accesspackage:dialog_lookup_package";

        var result = await FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) =>
            {
                x.Dto.Party = PartyA;
                x.Dto.ServiceResource = serviceResource;
            }, seed: 1)
            .AssertResult<CreateDialogSuccess>()
            .SeedSubjectResources(serviceResource, [roleSubject, accessPackageSubject])
            .ConfigureAltinnAuthorization(x => x.ConfigureGetAuthorizedResourcesForSearch(Authorization(new()
            {
                [PartyA] = [serviceResource]
            })))
            .SearchAuthorizedServiceResources((_, _) => { })
            .ExecuteAsync();

        var item = result.Items.Should().ContainSingle(x => x.ServiceResource.Id == "authsr-enriched").Subject;
        item.ServiceResource.Status.Should().Be("active");
        item.Roles.Should().ContainSingle(x => x.Urn == roleSubject);
        item.AccessPackages.Should().ContainSingle(x => x.Urn == accessPackageSubject);
    }

    [Fact]
    public async Task Search_Should_Not_Return_Referenced_Resources_The_Caller_Is_Not_Authorized_For()
    {
        var result = await FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) =>
            {
                x.Dto.Party = PartyA;
                x.Dto.ServiceResource = ResourceA;
            }, seed: 1)
            .AssertResult<CreateDialogSuccess>()
            .CreateSimpleDialog((x, _) =>
            {
                x.Dto.Party = PartyB;
                x.Dto.ServiceResource = ResourceB;
            }, seed: 2)
            .AssertResult<CreateDialogSuccess>()
            .ConfigureAltinnAuthorization(x => x.ConfigureGetAuthorizedResourcesForSearch(Authorization(new()
            {
                [PartyA] = [ResourceA]
            })))
            .SearchAuthorizedServiceResources((_, _) => { })
            .ExecuteAsync();

        result.Items.Should().ContainSingle()
            .Which.ServiceResource.Id.Should().Be("authsr-a");
        result.IsFullCatalogueFallback.Should().BeNull();
    }

    [Fact]
    public async Task Search_Should_Match_Authorized_Resources_Ignoring_Case()
    {
        var result = await FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) =>
            {
                x.Dto.Party = PartyA;
                x.Dto.ServiceResource = ResourceA;
            }, seed: 1)
            .AssertResult<CreateDialogSuccess>()
            .ConfigureAltinnAuthorization(x => x.ConfigureGetAuthorizedResourcesForSearch(Authorization(new()
            {
                [PartyA] = ["urn:altinn:resource:AUTHSR-A"]
            })))
            .SearchAuthorizedServiceResources((_, _) => { })
            .ExecuteAsync();

        result.Items.Should().ContainSingle()
            .Which.ServiceResource.Id.Should().Be("authsr-a");
    }

    [Fact]
    public async Task Search_Should_Return_Full_Catalogue_When_Caller_Has_More_Parties_Than_The_Limit()
    {
        // Two authorized parties exceed the limit of one. Neither party is authorized for ResourceB, but it is
        // referenced by Dialogporten, so it is part of the full catalogue.
        var result = await FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) =>
            {
                x.Dto.Party = PartyA;
                x.Dto.ServiceResource = ResourceA;
            }, seed: 1)
            .AssertResult<CreateDialogSuccess>()
            .CreateSimpleDialog((x, _) =>
            {
                x.Dto.Party = PartyB;
                x.Dto.ServiceResource = ResourceB;
            }, seed: 2)
            .AssertResult<CreateDialogSuccess>()
            .Do(_ => DialogApplication.Settings.Set(TestApplicationSettings.CreateDefault(
                limits: new LimitsSettings
                {
                    AuthorizedServiceResources = new AuthorizedServiceResourceLimits
                    {
                        MaxAuthorizedPartiesBeforeFullCatalogue = 1
                    }
                })))
            .ConfigureAltinnAuthorization(x => x.ConfigureGetAuthorizedResourcesForSearch(Authorization(new()
            {
                [PartyA] = [ResourceA],
                [PartyB] = [ResourceA]
            })))
            .SearchAuthorizedServiceResources((_, _) => { })
            .ExecuteAsync();

        result.IsFullCatalogueFallback.Should().BeTrue();
        result.Items.Select(x => x.ServiceResource.Id)
            .Should().BeEquivalentTo("authsr-a", "authsr-b");
    }

    private static DialogSearchAuthorizationResult Authorization(Dictionary<string, HashSet<string>> resourcesByParties) =>
        new()
        {
            ResourcesByParties = resourcesByParties
                .ToDictionary(kv => kv.Key, kv => (IReadOnlySet<string>)kv.Value)
        };
}
