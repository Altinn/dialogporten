using AwesomeAssertions;
using Digdir.Domain.Dialogporten.Application.Common.ReturnTypes;
using Digdir.Domain.Dialogporten.Application.Features.V1.ServiceOwner.Dialogs.Commands.Create;
using Digdir.Domain.Dialogporten.Application.Features.V1.ServiceOwner.Dialogs.Commands.Update;
using Digdir.Domain.Dialogporten.Application.Features.V1.ServiceOwner.Dialogs.Queries.Get;
using Digdir.Domain.Dialogporten.Application.Integration.Tests.Common;
using Digdir.Domain.Dialogporten.Application.Integration.Tests.Common.ApplicationFlow;
using Digdir.Domain.Dialogporten.Application.Integration.Tests.Features.V1.Common.Extensions;
using Digdir.Domain.Dialogporten.Domain.Dialogs.Entities.Transmissions;
using Digdir.Tool.Dialogporten.GenerateFakeData;
using Mediator;
using Microsoft.Extensions.DependencyInjection;
using static Digdir.Domain.Dialogporten.Application.Integration.Tests.Common.Common;

namespace Digdir.Domain.Dialogporten.Application.Integration.Tests.Features.V1.ServiceOwner.Dialogs.Queries.Get;

[Collection(nameof(DialogCqrsCollectionFixture))]
public class GetDialogTransmissionLimitTests(DialogApplication application) : ApplicationCollectionFixture(application)
{
    private const int MaxTransmissions = 3;

    [Fact]
    public Task Get_Should_Return_Latest_Transmissions_Oldest_First_When_Over_Limit()
    {
        SetMaxTransmissions(MaxTransmissions);
        var transmissions = CreateTransmissionTimes(count: 5);

        return FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) => AddTransmissions(x, transmissions))
            .GetServiceOwnerDialog()
            .ExecuteAndAssert<DialogDto>(x =>
            {
                x.HasMoreTransmissions.Should().BeTrue();
                x.Transmissions.Select(t => t.Id).Should().Equal(
                    transmissions.OrderBy(t => t.CreatedAt).TakeLast(MaxTransmissions).Select(t => t.Id));
            });
    }

    [Fact]
    public Task Get_Should_Return_All_Transmissions_When_At_Limit()
    {
        SetMaxTransmissions(MaxTransmissions);
        var transmissions = CreateTransmissionTimes(count: MaxTransmissions);

        return FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) => AddTransmissions(x, transmissions))
            .GetServiceOwnerDialog()
            .ExecuteAndAssert<DialogDto>(x =>
            {
                x.HasMoreTransmissions.Should().BeFalse();
                x.Transmissions.Select(t => t.Id).Should().Equal(
                    transmissions.OrderBy(t => t.CreatedAt).Select(t => t.Id));
            });
    }

    [Fact]
    public Task Get_As_End_User_Should_Return_Latest_Transmissions_When_Over_Limit()
    {
        SetMaxTransmissions(MaxTransmissions);
        var transmissions = CreateTransmissionTimes(count: 5);

        return FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) => AddTransmissions(x, transmissions))
            .GetServiceOwnerDialogAsEndUser()
            .ExecuteAndAssert<DialogDto>(x =>
            {
                x.HasMoreTransmissions.Should().BeTrue();
                x.Transmissions.Should().HaveCount(MaxTransmissions)
                    .And.OnlyContain(t => t.IsAuthorized == true);
            });
    }

    [Fact]
    public Task Update_Should_Still_Validate_Against_Transmissions_Outside_The_Limit()
    {
        SetMaxTransmissions(1);
        var transmissions = CreateTransmissionTimes(count: 3);
        const string idempotentKey = "outside-the-limit";

        return FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) =>
            {
                AddTransmissions(x, transmissions);
                x.Dto.Transmissions.MinBy(t => t.CreatedAt)!.IdempotentKey = idempotentKey;
            })
            .UpdateDialog(x => x.AddTransmission(t => t.IdempotentKey = idempotentKey))
            .ExecuteAndAssert<Conflict>();
    }

    [Fact]
    public async Task Get_And_Update_In_One_Scope_Should_Keep_Transmissions_Outside_The_Limit()
    {
        // PATCH runs the GET and the update in one scope, and FullDialogAggregateDataLoader is scoped and
        // caches the dialogs it loads. The GET loads only the latest transmissions, so if it shared a cache
        // with the update, the update would validate against that trimmed aggregate. Application.Send makes a
        // new scope per request, so this test opens one scope itself and sends both requests through it.
        SetMaxTransmissions(1);
        var transmissions = CreateTransmissionTimes(count: 3);
        const string idempotentKey = "outside-the-limit";
        var createCommand = CreateDialogCommandWith(transmissions);
        createCommand.Dto.Transmissions.MinBy(t => t.CreatedAt)!.IdempotentKey = idempotentKey;
        var createResult = await Application.Send(createCommand, TestContext.Current.CancellationToken);
        var dialogId = createResult.AsT0.DialogId;

        // The key belongs to the oldest transmission, which the GET leaves out. The update only answers
        // Conflict if it checks the key against every transmission; against the GET's trimmed aggregate it
        // misses the duplicate, and the unique index rejects the save as a DomainError instead.
        await using (var scope = Application.GetServiceProvider().CreateAsyncScope())
        {
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            var dialog = (await sender.Send(new GetDialogQuery { DialogId = dialogId },
                TestContext.Current.CancellationToken)).AsT0;
            dialog.Transmissions.Should().ContainSingle();

            var duplicateKey = CreateUpdateCommand(dialog, dialogId);
            duplicateKey.AddTransmission(t => t.IdempotentKey = idempotentKey);
            var duplicateKeyResult = await sender.Send(duplicateKey, TestContext.Current.CancellationToken);
            duplicateKeyResult.Value.Should().BeOfType<Conflict>();
        }

        // An update built from the trimmed GET must still succeed and keep the transmissions it did not see.
        await using (var scope = Application.GetServiceProvider().CreateAsyncScope())
        {
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            var dialog = (await sender.Send(new GetDialogQuery { DialogId = dialogId },
                TestContext.Current.CancellationToken)).AsT0;

            var update = CreateUpdateCommand(dialog, dialogId);
            update.AddTransmission();
            var updateResult = await sender.Send(update, TestContext.Current.CancellationToken);
            updateResult.Value.Should().BeOfType<UpdateDialogSuccess>();
        }

        var storedTransmissions = await Application.GetDbEntities<DialogTransmission>();
        storedTransmissions.Should().HaveCount(transmissions.Count + 1);
    }

    private static UpdateDialogCommand CreateUpdateCommand(DialogDto dialog, Guid dialogId) => new()
    {
        Id = dialogId,
        IfMatchDialogRevision = dialog.Revision,
        Dto = dialog.ToUpdateDialogDto()
    };

    private static CreateDialogCommand CreateDialogCommandWith(
        IEnumerable<(Guid Id, DateTimeOffset CreatedAt)> transmissions)
    {
        var command = new CreateDialogCommand
        {
            Dto = DialogGenerator.CreateSimpleDialogFaker.Clone().Generate()
        };
        AddTransmissions(command, transmissions);
        return command;
    }

    internal static void SetMaxTransmissions(int maxTransmissions) =>
        DialogApplication.Settings.Set(TestApplicationSettings.CreateDefault(
            limits: new LimitsSettings
            {
                DialogAggregate = new DialogAggregateLimits { MaxTransmissions = maxTransmissions }
            }));

    // CreatedAt runs opposite to the UUIDv7 ids, so the tests show that the order follows CreatedAt.
    internal static List<(Guid Id, DateTimeOffset CreatedAt)> CreateTransmissionTimes(int count)
    {
        var now = DateTimeOffset.UtcNow;
        return Enumerable.Range(0, count)
            .Select(i => (NewUuidV7(), now.AddMinutes(-10 - i)))
            .ToList();
    }

    internal static void AddTransmissions(
        CreateDialogCommand command,
        IEnumerable<(Guid Id, DateTimeOffset CreatedAt)> transmissions)
    {
        foreach (var (id, createdAt) in transmissions)
        {
            command.AddTransmission(t => (t.Id, t.CreatedAt) = (id, createdAt));
        }
    }
}
