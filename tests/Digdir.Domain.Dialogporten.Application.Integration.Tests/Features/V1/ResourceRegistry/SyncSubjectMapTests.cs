using AwesomeAssertions;
using Digdir.Domain.Dialogporten.Application.Externals;
using Digdir.Domain.Dialogporten.Application.Features.V1.ResourceRegistry.Commands.SyncSubjectMap;
using Digdir.Domain.Dialogporten.Application.Integration.Tests.Common;
using Digdir.Domain.Dialogporten.Application.Integration.Tests.Common.ApplicationFlow;
using Digdir.Domain.Dialogporten.Domain.SubjectResources;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;
using OneOf.Types;

#pragma warning disable CA1305

namespace Digdir.Domain.Dialogporten.Application.Integration.Tests.Features.V1.ResourceRegistry;

[Collection(nameof(DialogCqrsCollectionFixture))]
public class SyncSubjectMapTests(DialogApplication application) : ApplicationCollectionFixture(application)
{
    private const string Subject = "urn:altinn:accesspackage:some-package";
    private const string SubjectWithWhitespace = "urn:altinn:accesspackage:\n              some-package";
    private const string Resource = "urn:altinn:resource:some_app";

    private static readonly DateTimeOffset UpdatedAt = DateTimeOffset.Parse("2025-07-25T09:48:10.010819+00:00");

    [Fact]
    public Task SyncSubjectMapCommand_Should_Execute_Successfully_With_Whitespace_URIs() =>
        FlowBuilder
            .For(Application, ConfigureResourceRegistry(GetTestValues()))
            .SendCommand(_ => new SyncSubjectMapCommand { Since = DateTimeOffset.MinValue })
            .ExecuteAndAssert<Success>();

    [Theory]
    [InlineData(false, 0)]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    [InlineData(true, 1)]
    public async Task Should_Keep_Live_Mapping_When_Whitespace_Variant_Is_Deleted(bool mappingExists, int deletedHoursLater)
    {
        await FlowBuilder
            .For(Application, ConfigureResourceRegistry(InRegistryOrder(
                CreateUpdate(SubjectWithWhitespace, UpdatedAt.AddHours(deletedHoursLater), deleted: true),
                CreateUpdate(Subject, UpdatedAt, deleted: false))))
            .SeedSubjectResources(Resource, mappingExists ? [Subject] : [])
            .SendCommand(_ => new SyncSubjectMapCommand { Since = DateTimeOffset.MinValue })
            .ExecuteAndAssert<Success>();

        var mappings = await Application.GetDbEntities<SubjectResource>();
        mappings.Should().ContainSingle(x => x.Subject == Subject && x.Resource == Resource);
    }

    [Fact]
    public async Task Should_Delete_Mapping_When_All_Variants_Are_Deleted()
    {
        await FlowBuilder
            .For(Application, ConfigureResourceRegistry(InRegistryOrder(
                CreateUpdate(SubjectWithWhitespace, UpdatedAt, deleted: true),
                CreateUpdate(Subject, UpdatedAt, deleted: true))))
            .SeedSubjectResources(Resource, [Subject])
            .SendCommand(_ => new SyncSubjectMapCommand { Since = DateTimeOffset.MinValue })
            .ExecuteAndAssert<Success>();

        var mappings = await Application.GetDbEntities<SubjectResource>();
        mappings.Should().NotContain(x => x.Subject == Subject && x.Resource == Resource);
    }

    private static UpdatedSubjectResource CreateUpdate(string subject, DateTimeOffset updatedAt, bool deleted) =>
        new(new Uri(subject), new Uri(Resource), updatedAt, deleted);

    private static async IAsyncEnumerable<List<UpdatedSubjectResource>> InRegistryOrder(params UpdatedSubjectResource[] updates)
    {
        yield return [.. updates.OrderBy(x => x.UpdatedAt)];

        await Task.CompletedTask;
    }

    private static async IAsyncEnumerable<List<UpdatedSubjectResource>> GetTestValues()
    {
        yield return
        [
            new UpdatedSubjectResource(new Uri("urn:altinn:rolecode:priv"),
                new Uri("urn:altinn:resource:some_app"),
                DateTimeOffset.Parse("2025-07-25T09:48:10.010819+00:00"),
                true),
            new UpdatedSubjectResource(new Uri("urn:altinn:rolecode:priv\n                        "),
                new Uri("urn:altinn:resource:some_app"),
                DateTimeOffset.Parse("2025-07-25T09:48:10.010819+00:00"),
                false),

            new UpdatedSubjectResource(new Uri("urn:altinn:rolecode:dagl"),
                new Uri("urn:altinn:resource:another_app"),
                DateTimeOffset.Parse("2025-07-25T10:32:37.827098+00:00"),
                false),

            new UpdatedSubjectResource(new Uri("urn:altinn:rolecode:priv"),
                new Uri("urn:altinn:resource:another_app"),
                DateTimeOffset.Parse("2025-07-25T10:32:37.827098+00:00"),
                false),

            new UpdatedSubjectResource(new Uri("urn:altinn:resource:delegation:\n                            app_din_innsending\n                        "),
                new Uri("urn:altinn:resource:app_din_innsending"),
                DateTimeOffset.Parse("2025-07-29T08:02:39.661376+00:00"),
                true),
            new UpdatedSubjectResource(new Uri("urn:altinn:resource:delegation:\n              app_din_innsending\n            "),
                new Uri("urn:altinn:resource:app_din_innsending"),
                DateTimeOffset.Parse("2025-07-29T08:02:39.661376+00:00"),
                false)
        ];

        await Task.CompletedTask;
    }

    private static Action<IServiceCollection> ConfigureResourceRegistry(IAsyncEnumerable<List<UpdatedSubjectResource>> updates) =>
        x =>
        {
            x.RemoveAll<IResourceRegistry>();

            var resourceRegistry = Substitute.For<IResourceRegistry>();

            resourceRegistry.GetUpdatedSubjectResources(
                Arg.Any<DateTimeOffset>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            ).Returns(updates);

            x.AddSingleton(resourceRegistry);
        };
}
