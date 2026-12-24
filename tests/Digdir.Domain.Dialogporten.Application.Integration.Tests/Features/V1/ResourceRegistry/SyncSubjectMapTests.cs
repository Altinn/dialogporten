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
    private const string SubjectUrn = "urn:altinn:rolecode:dagl";
    private const string ResourceUrn = "urn:altinn:resource:some_app";

    private static readonly DateTimeOffset SeedCreatedAt = DateTimeOffset.Parse("2025-01-01T00:00:00+00:00");
    private static readonly DateTimeOffset T1 = DateTimeOffset.Parse("2025-07-25T09:48:10.010819+00:00");
    private static readonly DateTimeOffset T2 = T1.AddHours(1);

    [Fact]
    public async Task SyncSubjectMapCommand_Should_Execute_Successfully_Even_Many_Times()
    {
        await FlowBuilder
            .For(Application, ConfigureResourceRegistry([GetWhitespaceTestValues()]))
            .SendCommand(_ => new SyncSubjectMapCommand { Since = DateTimeOffset.MinValue })
            .SendCommand(_ => new SyncSubjectMapCommand { Since = DateTimeOffset.MinValue })
            .ExecuteAndAssert<Success>();

        var subjectResources = await Application.GetDbEntities<SubjectResource>();

        subjectResources
            .Select(x => new { x.Subject, x.Resource, x.UpdatedAt })
            .Should()
            .BeEquivalentTo(new[]
            {
                new
                {
                    Subject = "urn:altinn:rolecode:priv\n                        ",
                    Resource = "urn:altinn:resource:some_app",
                    UpdatedAt = DateTimeOffset.Parse("2025-07-25T09:48:10.010819+00:00")
                },
                new
                {
                    Subject = "urn:altinn:rolecode:dagl",
                    Resource = "urn:altinn:resource:another_app",
                    UpdatedAt = DateTimeOffset.Parse("2025-07-25T10:32:37.827098+00:00")
                },
                new
                {
                    Subject = "urn:altinn:rolecode:priv",
                    Resource = "urn:altinn:resource:another_app",
                    UpdatedAt = DateTimeOffset.Parse("2025-07-25T10:32:37.827098+00:00")
                },
                new
                {
                    Subject = "urn:altinn:resource:delegation:\n              app_din_innsending\n            ",
                    Resource = "urn:altinn:resource:app_din_innsending",
                    UpdatedAt = DateTimeOffset.Parse("2025-07-29T08:02:39.661376+00:00")
                }
            });
    }

    [Fact]
    public async Task SyncSubjectMapCommand_Should_Update_UpdatedAt_When_Incoming_Is_Newer()
    {
        await SeedAsync(Upsert(T1));

        await FlowBuilder
            .For(Application, ConfigureResourceRegistry([[Upsert(T2)]]))
            .SendCommand(_ => new SyncSubjectMapCommand { Since = DateTimeOffset.MinValue })
            .ExecuteAndAssert<Success>();

        var subjectResources = await Application.GetDbEntities<SubjectResource>();

        subjectResources
            .Should()
            .ContainSingle()
            .Which
            .Should()
            .BeEquivalentTo(new
            {
                Subject = SubjectUrn,
                Resource = ResourceUrn,
                CreatedAt = SeedCreatedAt,
                UpdatedAt = T2
            });
    }

    [Fact]
    public async Task SyncSubjectMapCommand_Should_Ignore_Update_When_Incoming_Is_Older()
    {
        await SeedAsync(Upsert(T2));

        await FlowBuilder
            .For(Application, ConfigureResourceRegistry([[Upsert(T1)]]))
            .SendCommand(_ => new SyncSubjectMapCommand { Since = DateTimeOffset.MinValue })
            .ExecuteAndAssert<Success>();

        var subjectResources = await Application.GetDbEntities<SubjectResource>();

        subjectResources
            .Should()
            .ContainSingle()
            .Which.UpdatedAt
            .Should()
            .Be(T2);
    }

    [Fact]
    public async Task SyncSubjectMapCommand_Should_Delete_Existing_Row_When_Delete_Is_Newer()
    {
        await SeedAsync(Upsert(T1));

        await FlowBuilder
            .For(Application, ConfigureResourceRegistry([[Delete(T2)]]))
            .SendCommand(_ => new SyncSubjectMapCommand { Since = DateTimeOffset.MinValue })
            .ExecuteAndAssert<Success>();

        var subjectResources = await Application.GetDbEntities<SubjectResource>();

        subjectResources.Should().BeEmpty();
    }

    [Fact]
    public async Task SyncSubjectMapCommand_Should_Delete_Existing_Row_When_Delete_Has_Same_Timestamp()
    {
        await SeedAsync(Upsert(T1));

        await FlowBuilder
            .For(Application, ConfigureResourceRegistry([[Delete(T1)]]))
            .SendCommand(_ => new SyncSubjectMapCommand { Since = DateTimeOffset.MinValue })
            .ExecuteAndAssert<Success>();

        var subjectResources = await Application.GetDbEntities<SubjectResource>();

        subjectResources.Should().BeEmpty();
    }

    [Fact]
    public async Task SyncSubjectMapCommand_Should_Ignore_Delete_When_Delete_Is_Older()
    {
        await SeedAsync(Upsert(T2));

        await FlowBuilder
            .For(Application, ConfigureResourceRegistry([[Delete(T1)]]))
            .SendCommand(_ => new SyncSubjectMapCommand { Since = DateTimeOffset.MinValue })
            .ExecuteAndAssert<Success>();

        var subjectResources = await Application.GetDbEntities<SubjectResource>();

        subjectResources
            .Should()
            .ContainSingle()
            .Which.UpdatedAt
            .Should()
            .Be(T2);
    }

    [Fact]
    public async Task SyncSubjectMapCommand_Should_See_Earlier_Batches_When_Merging_Later_Batches()
    {
        await FlowBuilder
            .For(Application, ConfigureResourceRegistry([[Upsert(T1)], [Delete(T2)]]))
            .SendCommand(_ => new SyncSubjectMapCommand { Since = DateTimeOffset.MinValue })
            .ExecuteAndAssert<Success>();

        var subjectResources = await Application.GetDbEntities<SubjectResource>();

        subjectResources.Should().BeEmpty();
    }

    [Fact]
    public async Task SyncSubjectMapCommand_Should_Fetch_Since_Default_When_No_Since_And_Table_Is_Empty()
    {
        var resourceRegistry = CreateResourceRegistry([]);

        await FlowBuilder
            .For(Application, ConfigureResourceRegistry(resourceRegistry))
            .SendCommand(_ => new SyncSubjectMapCommand())
            .ExecuteAndAssert<Success>();

        resourceRegistry
            .Received(1)
            .GetUpdatedSubjectResources(Arg.Is(default(DateTimeOffset)), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SyncSubjectMapCommand_Should_Fetch_Since_Last_UpdatedAt_Minus_Overlap_When_No_Since()
    {
        await SeedAsync(Upsert(T1));
        var resourceRegistry = CreateResourceRegistry([]);

        await FlowBuilder
            .For(Application, ConfigureResourceRegistry(resourceRegistry))
            .SendCommand(_ => new SyncSubjectMapCommand())
            .ExecuteAndAssert<Success>();

        resourceRegistry
            .Received(1)
            .GetUpdatedSubjectResources(Arg.Is(T1.AddMinutes(-5)), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SyncSubjectMapCommand_Should_Advance_Cursor_Past_Deletes()
    {
        await SeedAsync(Upsert(T1));
        var resourceRegistry = CreateResourceRegistry([[Delete(T2)]]);

        await FlowBuilder
            .For(Application, ConfigureResourceRegistry(resourceRegistry))
            .SendCommand(_ => new SyncSubjectMapCommand())
            .SendCommand(_ => new SyncSubjectMapCommand())
            .ExecuteAndAssert<Success>();

        (await Application.GetDbEntities<SubjectResource>()).Should().BeEmpty();

        resourceRegistry
            .Received(1)
            .GetUpdatedSubjectResources(Arg.Is(T1.AddMinutes(-5)), Arg.Any<int>(), Arg.Any<CancellationToken>());
        resourceRegistry
            .Received(1)
            .GetUpdatedSubjectResources(Arg.Is(T2.AddMinutes(-5)), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SyncSubjectMapCommand_Should_Not_Rewind_Cursor_When_Synced_With_Older_Since()
    {
        var resourceRegistry = CreateResourceRegistry([[Upsert(T2)]]);

        await FlowBuilder
            .For(Application, ConfigureResourceRegistry(resourceRegistry))
            .SendCommand(_ => new SyncSubjectMapCommand { Since = DateTimeOffset.MinValue })
            .ExecuteAndAssert<Success>();

        await FlowBuilder
            .For(Application, ConfigureResourceRegistry(CreateResourceRegistry([[Upsert(T1)]])))
            .SendCommand(_ => new SyncSubjectMapCommand { Since = DateTimeOffset.MinValue })
            .ExecuteAndAssert<Success>();

        resourceRegistry.ClearReceivedCalls();

        await FlowBuilder
            .For(Application, ConfigureResourceRegistry(resourceRegistry))
            .SendCommand(_ => new SyncSubjectMapCommand())
            .ExecuteAndAssert<Success>();

        resourceRegistry
            .Received(1)
            .GetUpdatedSubjectResources(Arg.Is(T2.AddMinutes(-5)), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SyncSubjectMapCommand_Should_Roll_Back_All_Batches_When_Resource_Registry_Fails()
    {
        var resourceRegistry = Substitute.For<IResourceRegistry>();
        resourceRegistry
            .GetUpdatedSubjectResources(Arg.Any<DateTimeOffset>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(_ => ThrowAfterFirstBatch([Upsert(T1)]));

        var act = () => FlowBuilder
            .For(Application, ConfigureResourceRegistry(resourceRegistry))
            .SendCommand(_ => new SyncSubjectMapCommand { Since = DateTimeOffset.MinValue })
            .ExecuteAsync();

        await act.Should().ThrowAsync<InvalidOperationException>();

        var subjectResources = await Application.GetDbEntities<SubjectResource>();

        subjectResources.Should().BeEmpty();
    }

    private static UpdatedSubjectResource Upsert(DateTimeOffset updatedAt) =>
        new(SubjectUrn, ResourceUrn, updatedAt, Deleted: false);

    private static UpdatedSubjectResource Delete(DateTimeOffset updatedAt) =>
        new(SubjectUrn, ResourceUrn, updatedAt, Deleted: true);

    // Seeds through the raw-SQL merge so the audit handling in SaveChanges does not overwrite the timestamps.
    private async Task SeedAsync(params UpdatedSubjectResource[] subjectResources)
    {
        using var scope = Application.GetServiceProvider().CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<ISubjectResourceRepository>();
        await repository.Merge(
            subjectResources.Select(x => x.ToMergeableSubjectResource(SeedCreatedAt)).ToList(),
            TestContext.Current.CancellationToken);
    }

    private static List<UpdatedSubjectResource> GetWhitespaceTestValues() =>
    [
        new UpdatedSubjectResource(
            SubjectUrn: "urn:altinn:rolecode:priv",
            ResourceUrn: "urn:altinn:resource:some_app",
            UpdatedAt: DateTimeOffset.Parse("2025-07-25T09:48:10.010819+00:00"),
            Deleted: true
        ),
        new UpdatedSubjectResource(
            SubjectUrn: "urn:altinn:rolecode:priv\n                        ",
            ResourceUrn: "urn:altinn:resource:some_app",
            UpdatedAt: DateTimeOffset.Parse("2025-07-25T09:48:10.010819+00:00"),
            Deleted: false
        ),
        new UpdatedSubjectResource(
            SubjectUrn: "urn:altinn:rolecode:dagl",
            ResourceUrn: "urn:altinn:resource:another_app",
            UpdatedAt: DateTimeOffset.Parse("2025-07-25T10:32:37.827098+00:00"),
            Deleted: false
        ),
        new UpdatedSubjectResource(
            SubjectUrn: "urn:altinn:rolecode:priv",
            ResourceUrn: "urn:altinn:resource:another_app",
            UpdatedAt: DateTimeOffset.Parse("2025-07-25T10:32:37.827098+00:00"),
            Deleted: false
        ),
        new UpdatedSubjectResource(
            SubjectUrn: "urn:altinn:resource:delegation:\n                            app_din_innsending\n                    ",
            ResourceUrn: "urn:altinn:resource:app_din_innsending",
            UpdatedAt: DateTimeOffset.Parse("2025-07-29T08:02:39.661376+00:00"),
            Deleted: true
        ),
        new UpdatedSubjectResource(
            SubjectUrn: "urn:altinn:resource:delegation:\n              app_din_innsending\n            ",
            ResourceUrn: "urn:altinn:resource:app_din_innsending",
            UpdatedAt: DateTimeOffset.Parse("2025-07-29T08:02:39.661376+00:00"),
            Deleted: false
        )
    ];

    private static async IAsyncEnumerable<List<UpdatedSubjectResource>> ToAsyncEnumerable(
        IEnumerable<List<UpdatedSubjectResource>> batches)
    {
        foreach (var batch in batches)
        {
            yield return batch;
        }

        await Task.CompletedTask;
    }

    private static async IAsyncEnumerable<List<UpdatedSubjectResource>> ThrowAfterFirstBatch(
        List<UpdatedSubjectResource> firstBatch)
    {
        yield return firstBatch;
        await Task.CompletedTask;
        throw new InvalidOperationException("Resource registry failed after the first batch.");
    }

    private static IResourceRegistry CreateResourceRegistry(IEnumerable<List<UpdatedSubjectResource>> batches)
    {
        var resourceRegistry = Substitute.For<IResourceRegistry>();

        resourceRegistry
            .GetUpdatedSubjectResources(Arg.Any<DateTimeOffset>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(_ => ToAsyncEnumerable(batches));

        return resourceRegistry;
    }

    private static Action<IServiceCollection> ConfigureResourceRegistry(IEnumerable<List<UpdatedSubjectResource>> batches) =>
        ConfigureResourceRegistry(CreateResourceRegistry(batches));

    private static Action<IServiceCollection> ConfigureResourceRegistry(IResourceRegistry resourceRegistry) =>
        x =>
        {
            x.RemoveAll<IResourceRegistry>();
            x.AddSingleton(resourceRegistry);
        };
}
