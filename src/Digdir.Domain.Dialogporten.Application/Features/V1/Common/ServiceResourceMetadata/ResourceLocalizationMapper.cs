using Digdir.Domain.Dialogporten.Application.Externals;
using Digdir.Domain.Dialogporten.Application.Features.V1.Common.Localizations;

namespace Digdir.Domain.Dialogporten.Application.Features.V1.Common.ServiceResourceMetadata;

public static class ResourceLocalizationMapper
{
    public static List<LocalizationDto> ToLocalizationDtos(
        IReadOnlyList<ResourceLocalization>? localizations,
        IReadOnlyList<string>? languages,
        string fallback
    )
    {
        var dtos = ToLocalizationDtos(localizations, languages);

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
        IReadOnlyList<string>? languages
    )
    {
        if (localizations is null) return [];
        var preferred = FindPreferred(localizations, languages);

        return preferred is not null
            ? [ToLocalizationDto(preferred)]
            : localizations
                .Where(IsValid)
                .Select(ToLocalizationDto)
                .ToList();
    }

    private static ResourceLocalization? FindPreferred(
        IReadOnlyList<ResourceLocalization> localizations,
        IReadOnlyList<string>? languageChoices)
    {
        if (languageChoices is null) return null;

        foreach (var language in languageChoices)
        {
            foreach (var localization in localizations)
            {
                if (!IsValid(localization)) continue;
                if (!string.Equals(localization.LanguageCode, language, StringComparison.OrdinalIgnoreCase)) continue;

                return localization;
            }
        }

        return null;
    }

    private static bool IsValid(ResourceLocalization x) =>
        !string.IsNullOrWhiteSpace(x.LanguageCode) && !string.IsNullOrWhiteSpace(x.Value);

    private static LocalizationDto ToLocalizationDto(ResourceLocalization x) =>
        new() { LanguageCode = x.LanguageCode, Value = x.Value };
}
