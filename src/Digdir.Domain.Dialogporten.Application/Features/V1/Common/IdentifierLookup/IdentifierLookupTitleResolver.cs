using Digdir.Domain.Dialogporten.Application.Features.V1.Common.Localizations;
using Digdir.Domain.Dialogporten.Application.Features.V1.Common.ServiceResourceMetadata;

namespace Digdir.Domain.Dialogporten.Application.Features.V1.Common.IdentifierLookup;

internal static class IdentifierLookupTitleResolver
{
    public static List<LocalizationDto> ResolveEndUserTitle(
        IdentifierLookupDialogData dialogData,
        IReadOnlyList<string>? acceptedLanguages,
        int currentAuthenticationLevel,
        int minimumAuthenticationLevel)
    {
        var title = currentAuthenticationLevel < minimumAuthenticationLevel && dialogData.NonSensitiveTitle is not null
            ? dialogData.NonSensitiveTitle
            : dialogData.Title;
        return ResourceLocalizationMapper.ToLocalizationDtos(title, acceptedLanguages);
    }
}
