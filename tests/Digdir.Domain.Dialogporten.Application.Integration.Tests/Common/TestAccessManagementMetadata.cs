using Digdir.Domain.Dialogporten.Application.Externals;
using Digdir.Domain.Dialogporten.Application.Features.V1.Common.Localizations;
using Digdir.Domain.Dialogporten.Application.Integration.Tests.Common.ApplicationFlow;
using Digdir.Domain.Dialogporten.Domain.SubjectResources;
using Digdir.Domain.Dialogporten.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace Digdir.Domain.Dialogporten.Application.Integration.Tests.Common;

/// <summary>
/// Serves a fixed set of roles and access packages, unless a test overrides it with <see cref="Configure"/>.
/// The override is cleared between tests by <see cref="DialogApplication.ResetState"/>.
/// </summary>
internal sealed class TestAccessManagementMetadata : IAccessManagementMetadata
{
    private static readonly AccessManagementMetadata Default = new(
        new Dictionary<string, AccessManagementRoleMetadata>(StringComparer.OrdinalIgnoreCase)
        {
            ["urn:altinn:rolecode:DIALOG_READ"] = new(
                Guid.Parse("11111111-1111-1111-1111-111111111111"),
                "urn:altinn:rolecode:DIALOG_READ",
                [new LocalizationDto { LanguageCode = "nb", Value = "Dialogleser" }],
                "https://platform.example/accessmanagement/api/v1/meta/info/roles/11111111-1111-1111-1111-111111111111"
            )
        },
        new Dictionary<string, AccessManagementAccessPackageMetadata>(StringComparer.OrdinalIgnoreCase)
        {
            ["urn:altinn:accesspackage:dialog_lookup_package"] = new(
                "urn:altinn:accesspackage:dialog_lookup_package",
                [new LocalizationDto { LanguageCode = "nb", Value = "Dialogoppslagspakke" }],
                "https://platform.example/accessmanagement/api/v1/meta/info/accesspackages/package/urn/urn:altinn:accesspackage:dialog_lookup_package"
            )
        });

    internal AccessManagementMetadata? Override { get; private set; }

    internal void Configure(AccessManagementMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        Override = metadata;
    }

    public void Reset() => Override = null;

    public Task<AccessManagementMetadata> GetMetadata(CancellationToken cancellationToken) =>
        Task.FromResult(Override ?? Default);
}

internal sealed record AccessManagementSubjectMetadata(string Subject, List<(string LanguageCode, string Value)> Names);

internal static class TestAccessManagementMetadataExtensions
{
    extension<TFlowStep>(TFlowStep flowStep) where TFlowStep : IFlowStep
    {
        public TFlowStep ConfigureAccessManagementMetadata(AccessManagementMetadata metadata)
        {
            ArgumentNullException.ThrowIfNull(metadata);

            return flowStep.Do(_ => DialogApplication.AccessManagement.Configure(metadata));
        }

        public TFlowStep ConfigureAccessManagementMetadata(
            List<AccessManagementSubjectMetadata> roles,
            List<AccessManagementSubjectMetadata> accessPackages
        )
        {
            return flowStep.ConfigureAccessManagementMetadata(
                    new AccessManagementMetadata(
                        RolesBySubject: roles.ToDictionary(
                            x => x.Subject,
                            x => new AccessManagementRoleMetadata(
                                Guid.NewGuid(),
                                x.Subject,
                                [
                                    .. x.Names.Select(n => new LocalizationDto
                                        { LanguageCode = n.LanguageCode, Value = n.Value })
                                ],
                                $"https://platform.example/roles/{x.Subject}"),
                            StringComparer.OrdinalIgnoreCase),
                        AccessPackagesBySubject: accessPackages.ToDictionary(
                            x => x.Subject,
                            x => new AccessManagementAccessPackageMetadata(
                                x.Subject,
                                [
                                    .. x.Names.Select(n => new LocalizationDto
                                        { LanguageCode = n.LanguageCode, Value = n.Value })
                                ],
                                $"https://platform.example/accesspackages/{x.Subject}"),
                            StringComparer.OrdinalIgnoreCase))
                );
        }
    }
}
