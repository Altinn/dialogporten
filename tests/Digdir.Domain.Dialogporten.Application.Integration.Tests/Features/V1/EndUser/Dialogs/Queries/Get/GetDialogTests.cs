using System.Diagnostics;
using AwesomeAssertions;
using Digdir.Domain.Dialogporten.Application.Common.Authorization;
using Digdir.Domain.Dialogporten.Application.Common.ReturnTypes;
using Digdir.Domain.Dialogporten.Application.Externals;
using Digdir.Domain.Dialogporten.Application.Externals.AltinnAuthorization;
using Digdir.Domain.Dialogporten.Application.Features.V1.Common.Content;
using Digdir.Domain.Dialogporten.Application.Features.V1.Common.Localizations;
using Digdir.Domain.Dialogporten.Application.Features.V1.EndUser.Dialogs.Queries.Get;
using Digdir.Domain.Dialogporten.Application.Features.V1.EndUser.EndUserContext.Queries.SearchLabelAssignmentLog;
using Digdir.Domain.Dialogporten.Application.Integration.Tests.Common;
using Digdir.Domain.Dialogporten.Application.Integration.Tests.Common.ApplicationFlow;
using Digdir.Domain.Dialogporten.Application.Integration.Tests.Features.V1.Common.Extensions;
using Digdir.Domain.Dialogporten.Domain;
using Digdir.Domain.Dialogporten.Domain.Actors;
using Digdir.Domain.Dialogporten.Domain.DialogEndUserContexts.Entities;
using Digdir.Domain.Dialogporten.Domain.Dialogs.Entities;
using Digdir.Domain.Dialogporten.Domain.Dialogs.Entities.Actions;
using Digdir.Domain.Dialogporten.Domain.Dialogs.Entities.Activities;
using Digdir.Domain.Dialogporten.Infrastructure.Altinn.ResourceRegistry;
using Digdir.Domain.Dialogporten.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using static Digdir.Domain.Dialogporten.Application.Common.ResourceRegistry.Constants;
using static Digdir.Domain.Dialogporten.Application.Integration.Tests.Common.Common;
using static Digdir.Domain.Dialogporten.Infrastructure.Altinn.NameRegistry.IPartyNameRegistryTransport;
using Constants = Digdir.Domain.Dialogporten.Application.Common.Authorization.Constants;
using DialogDtoSo = Digdir.Domain.Dialogporten.Application.Features.V1.ServiceOwner.Dialogs.Queries.Get.DialogDto;

namespace Digdir.Domain.Dialogporten.Application.Integration.Tests.Features.V1.EndUser.Dialogs.Queries.Get;

[Collection(nameof(DialogCqrsCollectionFixture))]
public class GetDialogTests(DialogApplication application) : ApplicationCollectionFixture(application)
{
    [Fact]
    public Task Get_Should_Return_Dialog_With_Correct_Id()
    {
        const string externalReference = "Bare for å være sikker...";
        var id = NewUuidV7();
        return FlowBuilder.For(Application)
            .CreateSimpleDialog()
            .CreateSimpleDialog()
            .CreateSimpleDialog()
            .CreateSimpleDialog((x, _) => (x.Dto.Id, x.Dto.ExternalReference) = (id, externalReference))
            .CreateSimpleDialog()
            .CreateSimpleDialog()
            .CreateSimpleDialog()
            .CreateSimpleDialog()
            .SendCommand(_ => new GetDialogQuery { DialogId = id })
            .ExecuteAndAssert<DialogDto>(x =>
            {
                x.Id.Should().Be(id);
                x.ExternalReference.Should().Be(externalReference);
            });
    }

    [Fact]
    public Task Get_Dialog_Should_Include_MainContentReference_When_Read_Access_To_Main_Resource() =>
        FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) => x.AddMainContentReference())
            .GetEndUserDialog()
            .ExecuteAndAssert<DialogDto>(x =>
            {
                x.Content.Should().NotBeNull();
                x.Content.MainContentReference.Should().BeEquivalentTo(
                    new ContentValueDto
                    {
                        MediaType = MediaTypes.EmbeddableMarkdown,
                        IsAuthorized = true,
                        Value =
                        [
                            new LocalizationDto
                            {
                                LanguageCode = "nb",
                                Value = "https://localhost/nb"
                            },
                            new LocalizationDto
                            {
                                LanguageCode = "nn",
                                Value = "https://localhost/nn"
                            },
                            new LocalizationDto
                            {
                                LanguageCode = "en",
                                Value = "https://localhost/en"
                            }
                        ],
                    }
                );
            });

    [Fact]
    public Task Get_Should_Return_ApiOnly_Dialog_Without_Content() =>
        // API-only dialogs are not required to have content. The handler must not throw
        // when content is missing for such a dialog. Regression test for NullReferenceException.
        FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) =>
            {
                x.Dto.IsApiOnly = true;
                x.Dto.Content = null;
            })
            .GetEndUserDialog()
            .ExecuteAndAssert<DialogDto>(x =>
            {
                x.IsApiOnly.Should().BeTrue();
                x.Content.Should().BeNull();
            });

    [Fact]
    public Task Get_Should_Return_ApiOnly_Dialog_With_Transmission_Without_Content() =>
        // API-only transmissions are not required to have content. The read path must not throw
        // when a transmission has no content. Regression test for #4516.
        FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) =>
            {
                x.Dto.IsApiOnly = true;
                x.Dto.Content = null;
                x.AddTransmission(transmission => transmission.Content = null);
            })
            .GetEndUserDialog()
            .ExecuteAndAssert<DialogDto>(x =>
            {
                x.IsApiOnly.Should().BeTrue();
                var transmission = x.Transmissions.Should().ContainSingle().Subject;
                transmission.Content.Should().BeNull();
            });

    [Fact]
    public Task Get_Dialog_Should_Mask_Unauthorized_MainContentReference_When_No_Read_Access_To_Main_Resource() =>
        FlowBuilder.For(Application, ConfigureWriteOnlyAuthorization)
            .CreateSimpleDialog((x, _) => x.AddMainContentReference())
            .GetEndUserDialog()
            .ExecuteAndAssert<DialogDto>(x =>
            {
                x.Content!.MainContentReference!.IsAuthorized.Should().BeFalse();
                x.Content.MainContentReference!.Value.Should().AllSatisfy(x =>
                    x.Value.Should().Be(Constants.UnauthorizedUri.ToString()));
            });

    [Fact]
    public Task Get_Dialog_Should_Return_Forbidden_When_No_Access_To_Main_Resource_And_No_List_Authorization() =>
        FlowBuilder.For(Application)
            .CreateSimpleDialog()
            .ConfigureAltinnAuthorization(altinnAuthorization =>
            {
                // No authorized actions => no access to the main resource
                altinnAuthorization
                    .GetDialogDetailsAuthorization(Arg.Any<DialogEntity>(), Arg.Any<CancellationToken>())
                    .Returns(new DialogDetailsAuthorizationResult { AuthorizedChecks = [] });
                // And no access via the list authorization either
                altinnAuthorization
                    .HasListAuthorizationForDialog(Arg.Any<DialogEntity>(), Arg.Any<CancellationToken>())
                    .Returns(false);
            })
            .GetEndUserDialog()
            .ExecuteAndAssert<Forbidden>();

    [Fact]
    public Task Get_Dialog_Should_Include_GuiAction_Url_When_Read_Access_To_Main_Resource() =>
        FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) => x.AddGuiAction(guiAction => guiAction.Url = new Uri("https://localhost")))
            .GetEndUserDialog()
            .ExecuteAndAssert<DialogDto>(x =>
            {
                var guiAction = x.GuiActions.Single();
                guiAction.IsAuthorized.Should().BeTrue();
                guiAction.Url.Should().Be(new Uri("https://localhost"));
            });

    [Fact]
    public Task Get_Dialog_Should_Include_GuiAction_Url_When_Specific_Access_To_Resource() =>
        FlowBuilder.For(Application, services =>
            {
                var authorizationResult = new DialogDetailsAuthorizationResult
                {
                    AuthorizedChecks = [
                        TestAuthorizedChecks.Authorized("read", "urn:altinn:resource:gui-action-0"),
                        TestAuthorizedChecks.Authorized("read", "urn:altinn:resource:gui-action-1"),
                    ]
                };
                services.ConfigureDialogDetailsAuthorizationResult(authorizationResult);
            })
            .CreateSimpleDialog((x, _) => x.AddGuiAction(guiAction =>
            {
                guiAction.Action = "read";
                guiAction.AuthorizationAttribute = "urn:altinn:resource:gui-action-1";
                guiAction.Url = new Uri("https://localhost");
            }))
            .GetEndUserDialog()
            .ExecuteAndAssert<DialogDto>(x =>
            {
                var guiAction = x.GuiActions.Single();
                guiAction.IsAuthorized.Should().BeTrue();
                guiAction.Url.Should().Be(new Uri("https://localhost"));
            });

    [Fact]
    public Task Get_Dialog_Should_Mask_GuiAction_Urls_When_Missing_Specific_Read_Access_Even_With_Access_To_Main_Resource() =>
        FlowBuilder.For(Application, services =>
            {
                var authorizationResult = new DialogDetailsAuthorizationResult
                {
                    AuthorizedChecks = [
                        TestAuthorizedChecks.Authorized("read", Constants.MainResource),
                    ]
                };
                services.ConfigureDialogDetailsAuthorizationResult(authorizationResult);
            })
            .CreateSimpleDialog((x, _) =>
            {
                x.AddGuiAction(g =>
                {
                    g.Action = "GuiAction1";
                    g.AuthorizationAttribute = "urn:altinn:resource:unauthorized";
                });
                x.AddGuiAction(g =>
                {
                    g.Priority = DialogGuiActionPriority.Values.Secondary;
                    g.Action = "GuiAction2";
                    g.AuthorizationAttribute = "urn:altinn:resource:unauthorized";
                });
            })
            .GetEndUserDialog()
            .ExecuteAndAssert<DialogDto>(x =>
            {
                x.GuiActions.Count.Should().Be(2);
                x.GuiActions.Should().AllSatisfy(guiAction =>
                {
                    guiAction.IsAuthorized.Should().BeFalse();
                    guiAction.Url.Should().Be(Constants.UnauthorizedUri);
                });
            });

    [Fact]
    public Task Get_Dialog_Should_Mask_GuiAction_Urls_When_Action_Is_Missing() =>
        FlowBuilder.For(Application, services =>
            {
                var authorizationResult = new DialogDetailsAuthorizationResult
                {
                    AuthorizedChecks = [
                        TestAuthorizedChecks.Authorized("write", Constants.MainResource),
                    ]
                };
                services.ConfigureDialogDetailsAuthorizationResult(authorizationResult);
            })
            .CreateSimpleDialog((x, _) =>
            {
                x.AddGuiAction(g =>
                {
                    g.Action = "read";
                    g.AuthorizationAttribute = null;
                });
            })
            .GetEndUserDialog()
            .ExecuteAndAssert<DialogDto>(x =>
            {
                var guiAction = x.GuiActions.Single();
                guiAction.IsAuthorized.Should().BeFalse();
                guiAction.Url.Should().Be(Constants.UnauthorizedUri);
            });

    [Fact]
    public Task Get_Dialog_Should_Mask_GuiAction_Url_When_Action_Only_Permitted_On_Subresource() =>
        FlowBuilder.For(Application)
            .ConfigureAltinnAuthorization(altinnAuthorization =>
            {
                // "write" is permitted on the draft subresource only — not on the main resource
                altinnAuthorization
                    .GetDialogDetailsAuthorization(Arg.Any<DialogEntity>(), Arg.Any<CancellationToken>())
                    .Returns(new DialogDetailsAuthorizationResult
                    {
                        AuthorizedChecks = [
                            TestAuthorizedChecks.Authorized("read", Constants.MainResource),
                            TestAuthorizedChecks.Authorized("write", "urn:altinn:subresource:draft"),
                        ]
                    });
                altinnAuthorization
                    .UserHasRequiredAuthLevel(Arg.Any<string>(), Arg.Any<CancellationToken>())
                    .Returns(true);
            })
            .CreateSimpleDialog((x, _) =>
            {
                x.AddApiAction(a =>
                {
                    a.Action = "write";
                    a.AuthorizationAttribute = "urn:altinn:subresource:draft";
                });
                x.AddGuiAction(g =>
                {
                    g.Action = "write";
                    g.AuthorizationAttribute = null;
                });
            })
            .GetEndUserDialog()
            .ExecuteAndAssert<DialogDto>(x =>
            {
                // The subresource permit must not leak onto the unattributed gui action sharing the verb
                x.ApiActions.Single().IsAuthorized.Should().BeTrue();
                var guiAction = x.GuiActions.Single();
                guiAction.IsAuthorized.Should().BeFalse();
                guiAction.Url.Should().Be(Constants.UnauthorizedUri);
            });

    [Fact]
    public Task Get_Dialog_Should_Include_ApiAction_Url_When_Read_Access_To_Main_Resource() =>
        FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) =>
            {
                x.AddApiAction();
            })
            .GetEndUserDialog()
            .ExecuteAndAssert<DialogDto>(x =>
            {
                var apiAction = x.ApiActions.Single();
                apiAction.IsAuthorized.Should().BeTrue();
                apiAction.Endpoints.Single().Url.Should().Be(new Uri("https://example.com"));
            });

    [Fact]
    public Task Get_Dialog_Should_Include_ApiAction_Url_When_Specific_Access_To_Resource() =>
        FlowBuilder.For(Application, services =>
            {
                var authorizationResult = new DialogDetailsAuthorizationResult
                {
                    AuthorizedChecks = [
                        TestAuthorizedChecks.Authorized("read", "urn:altinn:resource:api-action-0"),
                        TestAuthorizedChecks.Authorized("read", "urn:altinn:resource:api-action-1"),
                    ]
                };
                services.ConfigureDialogDetailsAuthorizationResult(authorizationResult);
            })
            .CreateSimpleDialog((x, _) => x.AddApiAction(apiAction =>
            {
                apiAction.Action = "read";
                apiAction.AuthorizationAttribute = "urn:altinn:resource:api-action-1";
            }))
            .GetEndUserDialog()
            .ExecuteAndAssert<DialogDto>(x =>
            {
                var apiAction = x.ApiActions.Single();
                apiAction.IsAuthorized.Should().BeTrue();
                apiAction.Endpoints.Single().Url.Should().Be(new Uri("https://example.com"));
            });

    [Fact]
    public Task Get_Dialog_Should_Mask_ApiAction_Urls_When_Missing_Specific_Read_Access_Even_With_Access_To_Main_Resource() =>
        FlowBuilder.For(Application, services =>
            {
                var authorizationResult = new DialogDetailsAuthorizationResult
                {
                    AuthorizedChecks = [
                        TestAuthorizedChecks.Authorized("write", Constants.MainResource),
                    ]
                };
                services.ConfigureDialogDetailsAuthorizationResult(authorizationResult);
            })
            .CreateSimpleDialog((x, _) =>
            {
                x.AddApiAction(g =>
                {
                    g.Action = "read";
                    g.AuthorizationAttribute = "urn:altinn:resource:unauthorized";
                });
                x.AddApiAction(g =>
                {
                    g.Action = "read-2";
                    g.AuthorizationAttribute = "urn:altinn:resource:unauthorized";
                });
            })
            .GetEndUserDialog()
            .ExecuteAndAssert<DialogDto>(x =>
            {
                x.ApiActions.Count.Should().Be(2);
                x.ApiActions.Should().AllSatisfy(guiAction =>
                {
                    guiAction.IsAuthorized.Should().BeFalse();
                    guiAction.Endpoints.Single().Url.Should().Be(Constants.UnauthorizedUri);
                });
            });

    [Fact]
    public Task Get_Dialog_Should_Mask_ApiAction_Urls_When_Action_Is_Missing() =>
        FlowBuilder.For(Application, services =>
            {
                var authorizationResult = new DialogDetailsAuthorizationResult
                {
                    AuthorizedChecks = [
                        TestAuthorizedChecks.Authorized("write", Constants.MainResource),
                    ]
                };
                services.ConfigureDialogDetailsAuthorizationResult(authorizationResult);
            })
            .CreateSimpleDialog((x, _) =>
            {
                x.AddApiAction(g =>
                {
                    g.Action = "read";
                });
            })
            .GetEndUserDialog()
            .ExecuteAndAssert<DialogDto>(x =>
            {
                var apiAction = x.ApiActions.Single();
                apiAction.IsAuthorized.Should().BeFalse();
                apiAction.Endpoints.Single().Url.Should().Be(Constants.UnauthorizedUri);
            });

    [Fact]
    public Task Get_Dialog_Should_Include_Transmission_ExternalReference() =>
        FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) =>
                x.AddTransmission(x =>
                    x.ExternalReference = "ext"))
            .GetEndUserDialog()
            .ExecuteAndAssert<DialogDto>(x =>
                x.Transmissions.Should().ContainSingle()
                    .Which.ExternalReference.Should().Be("ext"));

    [Fact]
    public Task Get_Dialog_Should_Return_Transmission_ContentReference_When_Specific_Access() =>
        FlowBuilder.For(Application, services =>
            {
                var authorizationResult = new DialogDetailsAuthorizationResult
                {
                    AuthorizedChecks = [
                        TestAuthorizedChecks.Authorized(Constants.ReadAction, "urn:altinn:resource:transmission-1"),
                        TestAuthorizedChecks.Authorized(Constants.ReadAction, "urn:altinn:resource:transmission-2"),
                    ]
                };
                services.ConfigureDialogDetailsAuthorizationResult(authorizationResult);
            })
            .CreateSimpleDialog((x, _) =>
            {
                x.AddTransmission(transmission =>
                {
                    transmission.AuthorizationAttribute = "urn:altinn:resource:transmission-1";
                    transmission.Content!.ContentReference = new ContentValueDto
                    {
                        MediaType = MediaTypes.EmbeddableMarkdown,
                        Value =
                        [
                            new LocalizationDto
                            {
                                LanguageCode = "nb",
                                Value = "https://example.com/secret1"
                            }
                        ]
                    };
                });
                x.AddTransmission(transmission =>
                {
                    transmission.AuthorizationAttribute = "urn:altinn:resource:transmission-2";
                    transmission.Content!.ContentReference = new ContentValueDto
                    {
                        MediaType = MediaTypes.EmbeddableMarkdown,
                        Value =
                        [
                            new LocalizationDto
                            {
                                LanguageCode = "nb",
                                Value = "https://example.com/secret2"
                            }
                        ]
                    };
                });
            })
            .GetEndUserDialog()
            .ExecuteAndAssert<DialogDto>(x =>
            {
                x.Transmissions.Count.Should().Be(2);
                x.Transmissions.Should().AllSatisfy(x =>
                {
                    x.IsAuthorized.Should().BeTrue();
                    x.Content!.ContentReference.Should().NotBeNull();
                    x.Content.ContentReference.Value.Should().NotBeEmpty();
                    x.Content.ContentReference.Value.Should().AllSatisfy(v =>
                    {
                        v.Value.Should().StartWith("https://example.com/secret");
                    });
                });
            });

    [Fact]
    public Task Get_Dialog_Should_Mask_Unauthorized_Transmission_ContentReference() =>
        FlowBuilder.For(Application, ConfigureReadOnlyAuthorization)
            .CreateSimpleDialog((x, _) =>
                x.AddTransmission(transmission =>
                {
                    transmission.AuthorizationAttribute = "urn:altinn:resource:restricted";
                    transmission.Content!.ContentReference = new ContentValueDto
                    {
                        MediaType = MediaTypes.EmbeddableMarkdown,
                        Value =
                        [
                            new LocalizationDto
                            {
                                LanguageCode = "nb",
                                Value = "https://example.com/secret"
                            }
                        ]
                    };
                }))
            .GetEndUserDialog()
            .ExecuteAndAssert<DialogDto>(x =>
            {
                var transmission = x.Transmissions.Single();
                transmission.IsAuthorized.Should().BeFalse();
                transmission.Content!.ContentReference.Should().NotBeNull();
                transmission.Content.ContentReference!.Value.Should().NotBeEmpty()
                    .And.AllSatisfy(localization =>
                        localization.Value.Should().Be(Constants.UnauthorizedUri.ToString()));
            });

    [Fact]
    public Task Get_Should_Populate_EnduserContextRevision() =>
        FlowBuilder.For(Application)
            .CreateSimpleDialog()
            .GetEndUserDialog()
            .ExecuteAndAssert<DialogDto>(x =>
                x.EndUserContext.Revision.Should().NotBeEmpty());

    [Fact]
    public Task Get_Dialog_Should_Mask_Expired_Attachment_Urls() =>
        FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) =>
            {
                x.AddAttachment(x => x.ExpiresAt = DateTimeOffset.Now.AddDays(1));
                x.AddAttachment(x => x.ExpiresAt = DateTimeOffset.Now.AddDays(1));

                x.AddTransmission(x => x.AddAttachment(x => x.ExpiresAt = DateTimeOffset.UtcNow.AddDays(1)));
                x.AddTransmission(x => x.AddAttachment(x => x.ExpiresAt = DateTimeOffset.UtcNow.AddDays(1)));
            })
            .OverrideUtc(TimeSpan.FromDays(2))
            .GetEndUserDialog()
            .ExecuteAndAssert<DialogDto>(x =>
            {
                x.Transmissions.Should().NotBeEmpty()
                    .And.AllSatisfy(x => x.Attachments.Should().NotBeEmpty()
                        .And.AllSatisfy(x => x.Urls.Should().NotBeEmpty()
                            .And.AllSatisfy(url => url.Url.Should().NotBeNull()
                                .And.Be(Constants.ExpiredUri))));

                x.Attachments.Should().NotBeEmpty()
                    .And.AllSatisfy(a => a.Urls.Should().NotBeEmpty()
                        .And.AllSatisfy(url => url.Url.Should().NotBeNull()
                            .And.Be(Constants.ExpiredUri)));
            });

    private const string DialogAttachmentName = "dialog-attachment";
    private const string TransmissionAttachmentName = "transmission-attachment";

    [Fact]
    public Task Get_Dialog_Should_Return_Attachment_Names() =>
        FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) =>
            {
                x.AddAttachment(attachment =>
                    attachment.Name = DialogAttachmentName);
                x.AddTransmission(transmission =>
                    transmission.AddAttachment(attachment =>
                        attachment.Name = TransmissionAttachmentName));
            })
            .GetEndUserDialog()
            .ExecuteAndAssert<DialogDto>(x =>
            {
                x.Attachments.Should()
                    .ContainSingle(attachment =>
                        attachment.Name == DialogAttachmentName);
                x.Transmissions.Should().ContainSingle()
                    .Which.Attachments.Should()
                    .ContainSingle(attachment =>
                        attachment.Name == TransmissionAttachmentName);
            });

    [Fact]
    public Task Get_Should_Remove_MarkedAsUnopened_SystemLabel_And_Create_A_LabelLog() =>
        FlowBuilder.For(Application)
            .CreateSimpleDialog()
            .SetSystemLabelsEndUser(x => x.AddLabels = [SystemLabel.Values.MarkedAsUnopened])
            .GetServiceOwnerDialog()
            .AssertResult<DialogDtoSo>(x =>
            {
                x.EndUserContext.SystemLabels.Should().Contain(SystemLabel.Values.MarkedAsUnopened);
            })
            .GetEndUserDialog()
            .AssertResult<DialogDto>(x =>
                {
                    x.EndUserContext.SystemLabels.Should().NotContain(SystemLabel.Values.MarkedAsUnopened);
                }
            )
            .GetLabelAssignmentLogs()
            .ExecuteAndAssert<List<LabelAssignmentLogDto>>(x =>
            {
                x.Count.Should().Be(2);
                x[0].CreatedAt.Should().BeBefore(DateTimeOffset.Now);
                x[0].Name.Should().Be($"systemlabel:{SystemLabel.Values.MarkedAsUnopened}");
                x[0].Action.Should().Be("set");
                x[0].PerformedBy.ActorId.Should().StartWith("urn:altinn:person:identifier-ephemeral:");
                x[0].PerformedBy.ActorName.Should().Be("Brando Sando");
                x[0].PerformedBy.ActorType.Should().Be(ActorType.Values.PartyRepresentative);

                x[1].CreatedAt.Should().BeBefore(DateTimeOffset.Now).And.BeAfter(x[0].CreatedAt);
                x[1].Name.Should().Be($"systemlabel:{SystemLabel.Values.MarkedAsUnopened}");
                x[1].Action.Should().Be("remove");
                x[1].PerformedBy.ActorId.Should().StartWith("urn:altinn:person:identifier-ephemeral:");
                x[1].PerformedBy.ActorName.Should().Be("Brando Sando");
                x[1].PerformedBy.ActorType.Should().Be(ActorType.Values.PartyRepresentative);
            });

    [Theory]
    [InlineData("InternalServerError")]
    [InlineData("HttpRequestException")]
    [InlineData("NoMatch")]
    public Task Get_Should_Remove_MarkedAsUnopened_SystemLabel_And_Create_A_LabelLog_When_PartyNameRegistry_Fails_Or_Returns_No_Match(
        string failHow
    ) => FlowBuilder.For(Application)
        .CreateSimpleDialog()
        .ConfigurePartyNameRegistry(p =>
        {
            switch (failHow)
            {
                case "InternalServerError":
                    p.QueryPartyNameResponse(Arg.Any<NameLookup>(), Arg.Any<CancellationToken>())
                        .Returns(TestPartyNameRegistry.InternalServerError);
                    break;
                case "HttpRequestException":
                    p.QueryPartyNameResponse(Arg.Any<NameLookup>(), Arg.Any<CancellationToken>())
                        .Throws(new HttpRequestException());
                    break;
                case "NoMatch":
                    p.QueryPartyNameResponse(Arg.Any<NameLookup>(), Arg.Any<CancellationToken>())
                        .Returns(TestPartyNameRegistry.OkNoMatch());
                    break;
                default: throw new UnreachableException($"Uknown failhow {failHow}");
            }
        })
        .SetSystemLabelsEndUser(x => x.AddLabels = [SystemLabel.Values.MarkedAsUnopened])
        .GetServiceOwnerDialog()
        .AssertResult<DialogDtoSo>(x =>
        {
            x.EndUserContext.SystemLabels.Should().Contain(SystemLabel.Values.MarkedAsUnopened);
        })
        .GetEndUserDialog()
        .AssertResult<DialogDto>(x =>
            {
                x.EndUserContext.SystemLabels.Should().NotContain(SystemLabel.Values.MarkedAsUnopened);
            }
        )
        .GetLabelAssignmentLogs()
        .AssertResult<List<LabelAssignmentLogDto>>(x =>
        {
            x.Count.Should().Be(2);
            x[0].CreatedAt.Should().BeBefore(DateTimeOffset.Now);
            x[0].Name.Should().Be($"systemlabel:{SystemLabel.Values.MarkedAsUnopened}");
            x[0].Action.Should().Be("set");
            x[0].PerformedBy.ActorId.Should().StartWith("urn:altinn:person:identifier-ephemeral:");
            x[0].PerformedBy.ActorName.Should().BeNull();
            x[0].PerformedBy.ActorType.Should().Be(ActorType.Values.PartyRepresentative);

            x[1].CreatedAt.Should().BeBefore(DateTimeOffset.Now).And.BeAfter(x[0].CreatedAt);
            x[1].Name.Should().Be($"systemlabel:{SystemLabel.Values.MarkedAsUnopened}");
            x[1].Action.Should().Be("remove");
            x[1].PerformedBy.ActorId.Should().StartWith("urn:altinn:person:identifier-ephemeral:");
            x[1].PerformedBy.ActorName.Should().BeNull();
            x[1].PerformedBy.ActorType.Should().Be(ActorType.Values.PartyRepresentative);
        })
        .ResetPartyNameRegistry()
        .ConsumeEvents()
        .GetLabelAssignmentLogs()
        .ExecuteAndAssert<List<LabelAssignmentLogDto>>(x =>
        {
            x.Count.Should().Be(2);
            x[0].CreatedAt.Should().BeBefore(DateTimeOffset.Now);
            x[0].Name.Should().Be($"systemlabel:{SystemLabel.Values.MarkedAsUnopened}");
            x[0].Action.Should().Be("set");
            x[0].PerformedBy.ActorId.Should().StartWith("urn:altinn:person:identifier-ephemeral:");
            x[0].PerformedBy.ActorName.Should().Be("Brando Sando");
            x[0].PerformedBy.ActorType.Should().Be(ActorType.Values.PartyRepresentative);

            x[1].CreatedAt.Should().BeBefore(DateTimeOffset.Now).And.BeAfter(x[0].CreatedAt);
            x[1].Name.Should().Be($"systemlabel:{SystemLabel.Values.MarkedAsUnopened}");
            x[1].Action.Should().Be("remove");
            x[1].PerformedBy.ActorId.Should().StartWith("urn:altinn:person:identifier-ephemeral:");
            x[1].PerformedBy.ActorName.Should().Be("Brando Sando");
            x[1].PerformedBy.ActorType.Should().Be(ActorType.Values.PartyRepresentative);
        });

    [Fact]
    public Task Get_Should_Resync_LabelLog_ActorName_When_SeenLog_Already_Exists_And_PartyNameRegistry_Fails() =>
        FlowBuilder.For(Application)
            .CreateSimpleDialog()
            .GetEndUserDialog() // Make the first SeenLog (IsSeenSinceLastContentUpdate=false)
            .AssertSuccess()
            .SetSystemLabelsEndUser(x => x.AddLabels = [SystemLabel.Values.MarkedAsUnopened])
            .GetEndUserDialog() // Make a second seen-log, (IsSeenSinceLastContentUpdate=true)
            .AssertSuccess()
            .SetSystemLabelsEndUser(x => x.AddLabels = [SystemLabel.Values.MarkedAsUnopened])
            .ConsumeEvents()
            .ConfigurePartyNameRegistry(p =>
                p.QueryPartyNameResponse(Arg.Any<NameLookup>(), Arg.Any<CancellationToken>())
                    .Returns(TestPartyNameRegistry.InternalServerError))
            .GetEndUserDialog() // Seen-log already exists, skip (IsSeenSinceLastContentUpdate=true)
            .AssertResult<DialogDto>(x =>
                x.EndUserContext.SystemLabels.Should().NotContain(SystemLabel.Values.MarkedAsUnopened))
            .GetLabelAssignmentLogs()
            .AssertResult<List<LabelAssignmentLogDto>>(x =>
            {
                x.Count.Should().Be(4);
                x[3].Name.Should().Be($"systemlabel:{SystemLabel.Values.MarkedAsUnopened}");
                x[3].Action.Should().Be("remove");
                x[3].PerformedBy.ActorName.Should().BeNull();
            })
            .ResetPartyNameRegistry()
            .ConsumeEvents()
            .GetLabelAssignmentLogs()
            .ExecuteAndAssert<List<LabelAssignmentLogDto>>(x =>
            {
                x.Count.Should().Be(4);
                x[3].Name.Should().Be($"systemlabel:{SystemLabel.Values.MarkedAsUnopened}");
                x[3].Action.Should().Be("remove");
                x[3].PerformedBy.ActorId.Should().StartWith("urn:altinn:person:identifier-ephemeral:");
                x[3].PerformedBy.ActorName.Should().Be("Brando Sando");
                x[3].PerformedBy.ActorType.Should().Be(ActorType.Values.PartyRepresentative);
            });

    [Fact]
    public Task Get_Should_Set_IsContentSeen_To_True() =>
        FlowBuilder.For(Application)
            .CreateSimpleDialog()
            .GetServiceOwnerDialog()
            .AssertResult<DialogDtoSo>(x => x.IsContentSeen.Should().BeFalse())
            .GetEndUserDialog()
            .ExecuteAndAssert<DialogDto>(x => x.IsContentSeen.Should().BeTrue());

    [Fact]
    [Obsolete("Testing obsolete SystemLabel, will be removed in future versions.")]
    public Task Get_Should_Populate_Obsolete_SystemLabel() =>
        FlowBuilder.For(Application)
            .CreateSimpleDialog()
            .GetEndUserDialog()
            .ExecuteAndAssert<DialogDto>(x =>
                x.SystemLabel.Should()
                    .Be(SystemLabel.Values.Default));

    private static GetDialogQuery GetDialog(Guid? id) => new() { DialogId = id!.Value };

    private static void ConfigureReadOnlyAuthorization(IServiceCollection services)
    {
        var authorizationResult = new DialogDetailsAuthorizationResult
        {
            AuthorizedChecks = [TestAuthorizedChecks.Authorized(Constants.ReadAction)]
        };
        services.ConfigureDialogDetailsAuthorizationResult(authorizationResult);
    }

    private static void ConfigureWriteOnlyAuthorization(IServiceCollection services)
    {
        var authorizationResult = new DialogDetailsAuthorizationResult
        {
            AuthorizedChecks = [TestAuthorizedChecks.Authorized("write")]
        };
        services.ConfigureDialogDetailsAuthorizationResult(authorizationResult);
    }

    [Theory]
    [InlineData(DialogActivityType.Values.CorrespondenceOpened, false)]
    [InlineData(DialogActivityType.Values.Information, true)]
    public Task Get_Correspondence_Sets_HasUnopenedContent_Correctly_Based_On_Activities(
        DialogActivityType.Values activityType, bool expectedHasUnOpenedContent)
    {
        var serviceResource = $"urn:altinn:resource:{Guid.NewGuid()}";
        return FlowBuilder.For(Application)
            .ConfigureResourceRegistry(x =>
            {
                x
                    .GetResourceInformation(Arg.Any<string>(), Arg.Any<CancellationToken>())
                    .Returns(new ServiceResourceInformation(
                            serviceResource,
                            CorrespondenceService,
                            "SomeOrg",
                            "org",
                            [],
                            [],
                            false,
                            "active"
                        )
                    );
            })
            .AsIntegrationTestUser(x => x.WithScope(AuthorizationScope.CorrespondenceScope))
            .CreateSimpleDialog((x, _) =>
            {
                x.Dto.ServiceResource = serviceResource;
                x.AddActivity(activityType);
            })
            .GetEndUserDialog()
            .ExecuteAndAssert<DialogDto>(x => x.HasUnopenedContent.Should().Be(expectedHasUnOpenedContent));
    }
}
