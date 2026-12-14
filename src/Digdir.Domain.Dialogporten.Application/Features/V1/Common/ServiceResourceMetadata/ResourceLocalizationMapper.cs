using Digdir.Domain.Dialogporten.Application.Externals;
using Digdir.Domain.Dialogporten.Application.Features.V1.Common.Extensions;
using Digdir.Domain.Dialogporten.Application.Features.V1.Common.Localizations;

namespace Digdir.Domain.Dialogporten.Application.Features.V1.Common.ServiceResourceMetadata;

public static class ResourceLocalizationMapper
{
    public static List<LocalizationDto> ToLocalizationDtos(
        IReadOnlyList<ResourceLocalization>? localizations,
        string fallback) => ToLocalizationDtos(localizations, null, fallback);

    public static List<LocalizationDto> ToLocalizationDtos(
        IReadOnlyList<ResourceLocalization>? localizations,
        IReadOnlyList<string>? acceptedLanguages,
        string fallback
    )
    {
        var dtos = ToLocalizationDtos(localizations, acceptedLanguages);

        return dtos.Count > 0
            ? dtos
            :
            [
                new LocalizationDto
                {
                    LanguageCode = "nb",
                    Value = fallback
                }
            ];
    }

    public static List<LocalizationDto> ToLocalizationDtos(
        IReadOnlyList<ResourceLocalization>? localizations,
        IReadOnlyList<string>? acceptedLanguages
    )
    {
        if (localizations is null) return [];
        var validLocalizations = localizations.Where(IsValid).ToList();
        var preferred = LocalizationExtensions.FindPreferredLocalization(
            validLocalizations,
            acceptedLanguages,
            x => x.LanguageCode
        );

        return preferred is not null
            ? [ToLocalizationDto(preferred)]
            : validLocalizations
                .Select(ToLocalizationDto)
                .ToList();
    }

    private static bool IsValid(ResourceLocalization x) =>
        !string.IsNullOrWhiteSpace(x.LanguageCode) && !string.IsNullOrWhiteSpace(x.Value);

    private static LocalizationDto ToLocalizationDto(ResourceLocalization x) =>
        new() { LanguageCode = x.LanguageCode, Value = x.Value };
}
