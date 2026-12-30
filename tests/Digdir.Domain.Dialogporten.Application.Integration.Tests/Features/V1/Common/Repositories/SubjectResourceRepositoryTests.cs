using Digdir.Domain.Dialogporten.Application.Externals;
using Digdir.Domain.Dialogporten.Application.Integration.Tests.Common;
using Digdir.Domain.Dialogporten.Application.Integration.Tests.Common.ApplicationFlow;
using Digdir.Domain.Dialogporten.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace Digdir.Domain.Dialogporten.Application.Integration.Tests.Features.V1.Common.Repositories;

[Collection(nameof(DialogCqrsCollectionFixture))]
public class SubjectResourceRepositoryTests(DialogApplication application) : ApplicationCollectionFixture(application)
{
    [Fact]
    public async Task GetSubjectsForReferencedPartyResources_ShouldReturnOnlySubjectsForPartyResourceSchemaResources()
    {
        var suffix = Guid.NewGuid().ToString("N");
        var referencedResourceForRoleSubject = $"urn:altinn:resource:referenced-{suffix}";
        var referencedResourceForAccessPackageSubject = $"urn:altinn:resource:referenced-2-{suffix}";
        var unreferencedResource = $"urn:altinn:resource:unreferenced-{suffix}";
        const string roleSubject = "urn:altinn:rolecode:DIALOG_READ";
        const string accessPackageSubject = "urn:altinn:accesspackage:post";

        await FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) => x.Dto.ServiceResource = referencedResourceForRoleSubject)
            .CreateSimpleDialog((x, _) => x.Dto.ServiceResource = referencedResourceForAccessPackageSubject)
            .ExecuteAsync();

        using (var scope = Application.GetServiceProvider().CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<DialogDbContext>();
            db.SubjectResources.AddRange(
                new()
                {
                    Id = Guid.NewGuid(),
                    Resource = referencedResourceForRoleSubject,
                    Subject = roleSubject,
                    CreatedAt = DateTimeOffset.UtcNow,
                    UpdatedAt = DateTimeOffset.UtcNow
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    Resource = referencedResourceForAccessPackageSubject,
                    Subject = accessPackageSubject,
                    CreatedAt = DateTimeOffset.UtcNow,
                    UpdatedAt = DateTimeOffset.UtcNow
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    Resource = unreferencedResource,
                    Subject = roleSubject,
                    CreatedAt = DateTimeOffset.UtcNow,
                    UpdatedAt = DateTimeOffset.UtcNow
                });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        using var queryScope = Application.GetServiceProvider().CreateScope();
        var sut = queryScope.ServiceProvider.GetRequiredService<ISubjectResourceRepository>();

        var result = await sut.GetSubjectsForReferencedPartyResources(TestContext.Current.CancellationToken);
        var roles = result.RoleSubjectsByResource;
        var accessPackages = result.AccessPackageSubjectsByResource;

        Assert.True(roles.TryGetValue(referencedResourceForRoleSubject, out var roleSubjects));
        Assert.False(accessPackages.ContainsKey(referencedResourceForRoleSubject));
        Assert.Equal([roleSubject], roleSubjects);

        Assert.False(roles.ContainsKey(referencedResourceForAccessPackageSubject));
        Assert.True(accessPackages.TryGetValue(referencedResourceForAccessPackageSubject, out var packageSubjects));
        Assert.Equal([accessPackageSubject], packageSubjects);

        Assert.False(roles.ContainsKey(unreferencedResource));
        Assert.False(accessPackages.ContainsKey(unreferencedResource));
    }
}
