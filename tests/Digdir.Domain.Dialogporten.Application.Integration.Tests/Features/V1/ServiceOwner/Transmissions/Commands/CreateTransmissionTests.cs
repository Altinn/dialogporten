using AwesomeAssertions;
using Digdir.Domain.Dialogporten.Application.Common.ReturnTypes;
using Digdir.Domain.Dialogporten.Application.Common.ReturnTypes.Conflicts;
using Digdir.Domain.Dialogporten.Application.Features.V1.Common.Content;
using Digdir.Domain.Dialogporten.Application.Features.V1.Common.Localizations;
using Digdir.Domain.Dialogporten.Application.Features.V1.ServiceOwner.Dialogs.Commands.Create;
using Digdir.Domain.Dialogporten.Application.Features.V1.ServiceOwner.Dialogs.Commands.CreateTransmission;
using Digdir.Domain.Dialogporten.Application.Features.V1.ServiceOwner.Dialogs.Queries.Get;
using Digdir.Domain.Dialogporten.Domain.DialogEndUserContexts.Entities;
using Digdir.Domain.Dialogporten.Application.Integration.Tests.Common;
using Digdir.Domain.Dialogporten.Application.Integration.Tests.Common.ApplicationFlow;
using Digdir.Domain.Dialogporten.Application.Integration.Tests.Features.V1.Common.Extensions;
using Digdir.Domain.Dialogporten.Domain.Actors;
using Digdir.Domain.Dialogporten.Domain.Dialogs.Entities;
using Digdir.Domain.Dialogporten.Domain.Dialogs.Entities.Transmissions;
using Digdir.Domain.Dialogporten.Infrastructure.Persistence;
using Digdir.Library.Entity.Abstractions.Features.Identifiable;
using Digdir.Tool.Dialogporten.GenerateFakeData;
using Microsoft.Extensions.DependencyInjection;
using TransmissionAttachmentDto = Digdir.Domain.Dialogporten.Application.Features.V1.ServiceOwner.Dialogs.Commands.CreateTransmission.TransmissionAttachmentDto;
using GetTransmissionDto = Digdir.Domain.Dialogporten.Application.Features.V1.ServiceOwner.Dialogs.Queries.GetTransmission.TransmissionDto;
using Constants = Digdir.Domain.Dialogporten.Domain.Common.Constants;
using static Digdir.Domain.Dialogporten.Application.Integration.Tests.Common.Common;

namespace Digdir.Domain.Dialogporten.Application.Integration.Tests.Features.V1.ServiceOwner.Transmissions.Commands;

[Collection(nameof(DialogCqrsCollectionFixture))]
public class CreateTransmissionTests : ApplicationCollectionFixture
{
    public CreateTransmissionTests(DialogApplication application) : base(application) { }

    private const string ParentTransmissionIdKey = nameof(ParentTransmissionIdKey);
    private const string DeepChainTailTransmissionIdKey = nameof(DeepChainTailTransmissionIdKey);

    [Fact]
    public Task Can_Create_Transmission_Related_To_Existing_Transmission() =>
        FlowBuilder.For(Application)
            .CreateSimpleDialog((command, ctx) =>
            {
                var parentTransmission = DialogGenerator.GenerateFakeDialogTransmissions(1)[0];
                parentTransmission.Id = parentTransmission.Id.CreateVersion7IfDefault();
                var parentId = parentTransmission.Id!.Value;
                ctx.Bag[ParentTransmissionIdKey] = parentId;
                command.Dto.Transmissions = [parentTransmission];
            })
            .AssertResult<CreateDialogSuccess>()
            .CreateTransmission((transmission, ctx) =>
            {
                var parentId = (Guid)ctx.Bag[ParentTransmissionIdKey]!;
                transmission.RelatedTransmissionId = parentId;
            })
            .AssertResult<CreateTransmissionSuccess>()
            .GetServiceOwnerDialog()
            .ExecuteAndAssert<DialogDto>(result =>
            {
                result.Transmissions.Should().HaveCount(2);
                result.Transmissions.Last().RelatedTransmissionId.Should()
                    .Be(result.Transmissions.First().Id);
            });



    [Fact]
    public Task CreateTransmission_Moves_Archived_Dialog_To_Default() =>
        // Adding a transmission is always a content change, so a non-silent create
        // must move an archived dialog back to Default.
        FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) => x.Dto.SystemLabel = SystemLabel.Values.Archive)
            .AssertResult<CreateDialogSuccess>()
            .CreateTransmission()
            .AssertResult<CreateTransmissionSuccess>()
            .GetServiceOwnerDialog()
            .ExecuteAndAssert<DialogDto>(x =>
            {
                x.EndUserContext.SystemLabels.Should().Contain(SystemLabel.Values.Default);
                x.EndUserContext.SystemLabels.Should().NotContain(SystemLabel.Values.Archive);
            });

    [Fact]
    public Task CreateTransmission_Keeps_SystemLabel_When_Silent() =>
        FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) => x.Dto.SystemLabel = SystemLabel.Values.Archive)
            .AssertResult<CreateDialogSuccess>()
            .SendCommand(ctx => new CreateTransmissionCommand
            {
                DialogId = ctx.GetDialogId(),
                IsSilentUpdate = true,
                Transmissions =
                [
                    new CreateTransmissionDto
                    {
                        Type = DialogTransmissionType.Values.Information,
                        Sender = new() { ActorType = ActorType.Values.ServiceOwner },
                        Content = new()
                        {
                            Title = new ContentValueDto
                            {
                                Value = [new LocalizationDto { LanguageCode = "nb", Value = "Ny melding" }]
                            }
                        }
                    }
                ]
            })
            .AssertResult<CreateTransmissionSuccess>()
            .GetServiceOwnerDialog()
            .ExecuteAndAssert<DialogDto>(x =>
            {
                x.EndUserContext.SystemLabels.Should().Contain(SystemLabel.Values.Archive);
                x.EndUserContext.SystemLabels.Should().NotContain(SystemLabel.Values.Default);
            });

    [Fact]
    public async Task Cannot_Use_Existing_Transmission_IdempotentKey_When_Updating_Dialog()
    {
        var idempotentKey1 = NewUuidV7().ToString();

        await FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) => x
                .AddTransmission(x =>
                    x.IdempotentKey = idempotentKey1)
                .AddTransmission(x =>
                    x.IdempotentKey = idempotentKey1))
            .ExecuteAndAssert<Conflict>(x =>
            {
                x.ErrorMessage.Should().Contain(idempotentKey1);
                x.Reason.Should().BeOfType<IdempotentKeysExist>();
                var attempt = x.Reason.As<IdempotentKeysExist>();
                attempt.IdempotentKeys.Single().Should().Be(idempotentKey1);
            });
    }

    [Fact]
    public Task Can_Create_100_Linked_Transmissions() =>
        FlowBuilder.For(Application)
            .CreateSimpleDialog()
            .AssertResult<CreateDialogSuccess>()
            .SendCommand((_, ctx) => new CreateTransmissionCommand
            {
                DialogId = ctx.GetDialogId(),
                Transmissions = CreateLinkedTransmissions(100)
            })
            .AssertResult<CreateTransmissionSuccess>()
            .GetServiceOwnerDialog()
            .ExecuteAndAssert<DialogDto>(result =>
                result.Transmissions.Should().HaveCount(100));

    [Fact]
    public Task Cannot_Create_101_Linked_Transmissions() =>
        FlowBuilder.For(Application)
            .CreateSimpleDialog()
            .AssertResult<CreateDialogSuccess>()
            .SendCommand((_, ctx) => new CreateTransmissionCommand
            {
                DialogId = ctx.GetDialogId(),
                Transmissions = CreateLinkedTransmissions(101)
            })
            .ExecuteAndAssert<DomainError>(result =>
                result.ShouldHaveErrorWithText("depth violation"));

    [Fact]
    public Task Cannot_Create_Transmission_That_Extends_Existing_100_Linked_Chain() =>
        FlowBuilder.For(Application)
            .CreateSimpleDialog()
            .AssertResult<CreateDialogSuccess>()
            .SendCommand((_, ctx) =>
            {
                var transmissions = CreateLinkedTransmissions(100);
                ctx.Bag[DeepChainTailTransmissionIdKey] = transmissions.Last().Id!.Value;

                return new CreateTransmissionCommand
                {
                    DialogId = ctx.GetDialogId(),
                    Transmissions = transmissions
                };
            })
            .AssertResult<CreateTransmissionSuccess>()
            .CreateTransmission((transmission, ctx) =>
                transmission.RelatedTransmissionId = ctx.GetGuidByKey(DeepChainTailTransmissionIdKey))
            .ExecuteAndAssert<DomainError>(result =>
                result.ShouldHaveErrorWithText("depth violation"));

    [Fact]
    public Task Cannot_Create_Transmissions_With_Same_Id_In_One_Request()
    {
        var transmissionId = NewUuidV7();

        return FlowBuilder.For(Application)
            .CreateSimpleDialog()
            .AssertResult<CreateDialogSuccess>()
            .SendCommand((_, ctx) => new CreateTransmissionCommand
            {
                DialogId = ctx.GetDialogId(),
                Transmissions =
                [
                    CreateInformationTransmission(transmissionId),
                    CreateInformationTransmission(transmissionId)
                ]
            })
            .ExecuteAndAssert<ValidationError>(result =>
                result.ShouldHaveErrorWithText(transmissionId.ToString()));
    }

    [Fact]
    public Task Can_Create_Transmissions_Without_Ids_In_One_Request() =>
        FlowBuilder.For(Application)
            .CreateSimpleDialog()
            .AssertResult<CreateDialogSuccess>()
            .SendCommand((_, ctx) => new CreateTransmissionCommand
            {
                DialogId = ctx.GetDialogId(),
                Transmissions =
                [
                    CreateInformationTransmission(id: null),
                    CreateInformationTransmission(id: null)
                ]
            })
            .ExecuteAndAssert<CreateTransmissionSuccess>(result =>
                result.TransmissionIds.Should().HaveCount(2).And.OnlyHaveUniqueItems());

    [Fact]
    public Task Cannot_Create_Transmission_With_Id_Of_Existing_Transmission_With_Same_Parent()
    {
        var parentId = NewUuidV7();
        var transmissionId = NewUuidV7();

        return FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) => x.AddTransmission(transmission => transmission.Id = parentId))
            .AssertResult<CreateDialogSuccess>()
            .CreateTransmission((transmission, _) =>
            {
                transmission.Id = transmissionId;
                transmission.RelatedTransmissionId = parentId;
            })
            .AssertResult<CreateTransmissionSuccess>()
            .CreateTransmission((transmission, _) =>
            {
                transmission.Id = transmissionId;
                transmission.RelatedTransmissionId = parentId;
            })
            .ExecuteAndAssert<DomainError>(result =>
                result.ShouldHaveErrorWithText($"already exists: ({transmissionId})"));
    }

    [Fact]
    public Task Cannot_Create_Transmission_With_Id_Of_Existing_Ancestor_Of_Parent()
    {
        var rootId = NewUuidV7();
        var parentId = NewUuidV7();

        return FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) => x
                .AddTransmission(transmission => transmission.Id = rootId)
                .AddTransmission(transmission =>
                {
                    transmission.Id = parentId;
                    transmission.RelatedTransmissionId = rootId;
                }))
            .AssertResult<CreateDialogSuccess>()
            .CreateTransmission((transmission, _) =>
            {
                transmission.Id = rootId;
                transmission.RelatedTransmissionId = parentId;
            })
            .ExecuteAndAssert<DomainError>(result =>
                result.ShouldHaveErrorWithText($"already exists: ({rootId})"));
    }

    [Fact]
    public Task Cannot_Create_Transmission_With_Id_Of_Existing_Transmission_Without_Parent()
    {
        var transmissionId = NewUuidV7();

        return FlowBuilder.For(Application)
            .CreateSimpleDialog()
            .AssertResult<CreateDialogSuccess>()
            .CreateTransmission((transmission, _) => transmission.Id = transmissionId)
            .AssertResult<CreateTransmissionSuccess>()
            .CreateTransmission((transmission, _) => transmission.Id = transmissionId)
            .ExecuteAndAssert<DomainError>(result =>
            {
                result.ShouldHaveErrorWithText(transmissionId.ToString());
                result.ShouldHaveErrorWithText("already exists");
            });
    }

    private const string TransmissionAttachmentName = "transmission-attachment";

    [Fact]
    public Task Can_Create_Transmission_With_Attachment_Name() =>
        FlowBuilder.For(Application)
            .CreateSimpleDialog()
            .CreateTransmission((x, _) => x.AddAttachment(x => x.Name = TransmissionAttachmentName))
            .GetServiceOwnerDialog()
            .ExecuteAndAssert<DialogDto>(result =>
                result.Transmissions.Last()
                    .Attachments.Should()
                    .ContainSingle(attachment =>
                        attachment.Name == TransmissionAttachmentName));

    [Fact]
    public Task Cannot_Create_Transmission_With_Name_Longer_Than_DefaultMaxLength() =>
        FlowBuilder.For(Application)
            .CreateSimpleDialog()
            .CreateTransmission((x, _) =>
                x.AddAttachment(attachment =>
                    attachment.Name = new string('a', Constants.DefaultMaxStringLength + 1)))
            .ExecuteAndAssert<ValidationError>(result =>
                result.ShouldHaveErrorWithText(nameof(TransmissionAttachmentDto.Name)));

    [Fact]
    public Task VisibleFrom_Should_Control_Timestamps_On_Create()
    {
        var visibleFrom = DateTimeOffset.UtcNow.AddDays(3);
        var transmissionId = NewUuidV7();

        return FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) => x.Dto.VisibleFrom = visibleFrom)
            .CreateTransmission((x, _) => x.Id = transmissionId)
            .GetServiceOwnerTransmission(transmissionId)
            .ExecuteAndAssert<GetTransmissionDto>(transmission =>
                transmission.CreatedAt
                    .Should()
                    .BeCloseTo(visibleFrom, TimeSpan.FromSeconds(1)));
    }

    [Fact]
    public Task Can_Not_Create_Transmission_On_Deleted_Dialog() =>
        FlowBuilder.For(Application)
            .CreateSimpleDialog()
            .DeleteDialog()
            .CreateTransmission((_, _) => { })
            .ExecuteAndAssert<EntityDeleted<DialogEntity>>((x, ctx) =>
            {
                x.Name.Should().Be("DialogEntity");
                var id = ctx.GetDialogId();
                x.Message.Should().Be($"Entity 'DialogEntity' with the following key(s) is removed: ({id}).");
            });

    [Fact]
    public Task Cannot_Create_More_Than_ShortMaxValue_Transmissions() =>
        FlowBuilder.For(Application)
            .CreateSimpleDialog()
            .AssertResult<CreateDialogSuccess>()
            .Modify((_, ctx) =>
            {
                using var scope = Application.GetServiceProvider().CreateScope();
                var dbContext = scope.ServiceProvider.GetRequiredService<DialogDbContext>();
                var dialogEntity = dbContext.Dialogs
                    .Single(x => x.Id == ctx.GetDialogId());
                dialogEntity.FromServiceOwnerTransmissionsCount = short.MaxValue - 1;
                dbContext.SaveChanges();
            })
            .CreateTransmission((_, _) => { })
            .AssertResult<CreateTransmissionSuccess>()
            .CreateTransmission((_, _) => { })
            .ExecuteAndAssert<DomainError>(x =>
                x.ShouldHaveErrorWithText($"cannot exceed {short.MaxValue}"));

    [Fact]
    public Task Cannot_Create_Transmission_Url_With_Media_Type_Exceeding_Max_Length() =>
        FlowBuilder.For(Application)
            .CreateSimpleDialog()
            .CreateTransmission((x, _) =>
                x.AddAttachment(x =>
                    x.Urls.First().MediaType = new string('a', TestConstants.DefaultMaxStringLength + 1)))
            .ExecuteAndAssert<ValidationError>();

    private static CreateTransmissionDto CreateInformationTransmission(Guid? id) => new()
    {
        Id = id,
        Type = DialogTransmissionType.Values.Information,
        Sender = new() { ActorType = ActorType.Values.ServiceOwner },
        Content = new()
        {
            Title = new() { Value = DialogGenerator.GenerateFakeLocalizations(1) },
            Summary = new() { Value = DialogGenerator.GenerateFakeLocalizations(1) }
        }
    };

    private static List<CreateTransmissionDto> CreateLinkedTransmissions(int count)
    {
        var ids = Enumerable
            .Range(0, count)
            .Select(_ => IdentifiableExtensions.CreateVersion7())
            .ToArray();

        return ids
            .Select((id, index) => new CreateTransmissionDto
            {
                Id = id,
                RelatedTransmissionId = index == 0 ? null : ids[index - 1],
                Type = DialogTransmissionType.Values.Information,
                Sender = new()
                {
                    ActorType = ActorType.Values.ServiceOwner
                },
                Content = new()
                {
                    Title = new() { Value = DialogGenerator.GenerateFakeLocalizations(1) },
                    Summary = new() { Value = DialogGenerator.GenerateFakeLocalizations(1) }
                }
            })
            .ToList();
    }
}
