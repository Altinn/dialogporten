using AwesomeAssertions;
using Digdir.Domain.Dialogporten.Application.Externals;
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
            .ConfigureResourceRegistry(x =>
                {
                    var info = new ServiceResourceInformation(
                        ResourceId: serviceResource,
                        ResourceType: "type",
                        OwnerOrgNumber: "123456789",
                        OwnOrgShortName: "Name",
                        DisplayName: [],
                        Description: [],
                        Delegable: false,
                        Status: "active"
                    );
                    x.GetResourceInformation(serviceResource, Arg.Any<CancellationToken>()).Returns(info);
                    x
                        .GetResourceInformation(Arg.Any<CancellationToken>())
                        .Returns(new Dictionary<string, ServiceResourceInformation>
                        {
                            [serviceResource] = info
                        });
                }
            )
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
}
