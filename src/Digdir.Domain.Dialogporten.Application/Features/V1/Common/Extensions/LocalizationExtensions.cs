using Digdir.Domain.Dialogporten.Application.Features.V1.Common.Localizations;
using Digdir.Domain.Dialogporten.Application.Features.V1.EndUser.Common;
using Digdir.Domain.Dialogporten.Domain.Dialogs.Entities;
using Digdir.Domain.Dialogporten.Domain.Dialogs.Entities.Activities;
using Digdir.Domain.Dialogporten.Domain.Dialogs.Entities.Transmissions;
using Digdir.Domain.Dialogporten.Domain.Localizations;

namespace Digdir.Domain.Dialogporten.Application.Features.V1.Common.Extensions;

internal static class LocalizationExtensions
{
    public static void FilterDialogLocalizations(this DialogEntity dialog, List<AcceptedLanguage>? acceptedLanguages)
    {
        if (acceptedLanguages is null or [])
        {
            return;
        }

        var languages = acceptedLanguages.GetPrioritizedLanguages();

        foreach (var dialogContent in dialog.Content)
        {
            dialogContent.Value.Localizations.PruneLocalizations(languages);
        }

        foreach (var attachment in dialog.Attachments)
        {
            attachment.DisplayName?.Localizations.PruneLocalizations(languages);
        }

        foreach (var guiAction in dialog.GuiActions)
        {
            guiAction.Title?.Localizations.PruneLocalizations(languages);
            guiAction.Prompt?.Localizations.PruneLocalizations(languages);
        }

        foreach (var transmission in dialog.Transmissions)
        {
            transmission.FilterTransmissionLocalizations(languages);
        }

        foreach (var activity in dialog.Activities)
        {
            activity.FilterActivityLocalizations(languages);
        }
    }

    public static void FilterTransmissionLocalizations(
        this DialogTransmission transmission,
        IReadOnlyList<string>? languages
    )
    {
        if (languages is null or [])
        {
            return;
        }

        foreach (var dialogTransmissionContent in transmission.Content)
        {
            dialogTransmissionContent.Value.Localizations.PruneLocalizations(languages);
        }

        foreach (var attachment in transmission.Attachments)
        {
            attachment.DisplayName?.Localizations.PruneLocalizations(languages);
        }

        foreach (var navigationalAction in transmission.NavigationalActions)
        {
            navigationalAction.Title.Localizations.PruneLocalizations(languages);
        }
    }

    public static void FilterActivityLocalizations(this DialogActivity activity, IReadOnlyList<string>? languages) =>
            activity.Description?.Localizations.PruneLocalizations(languages);

    public static void PruneLocalizations(this List<Localization>? localizations, IReadOnlyList<string>? languages)
    {
        if (localizations is null or [] || languages is null or []) return;

        var preferredLanguage = FindPreferredLocalization(localizations, languages, x => x.LanguageCode);

        if (preferredLanguage is null) return;

        localizations.Clear();
        localizations.Add(preferredLanguage);
    }

    public static void PruneLocalizations(this List<LocalizationDto>? localizations, IReadOnlyList<string>? languages)
    {
        if (localizations is null or []) return;

        var preferredLanguage = FindPreferredLocalization(localizations, languages, x => x.LanguageCode);

        if (preferredLanguage is null) return;

        localizations.Clear();
        localizations.Add(preferredLanguage);
    }
    public static List<LocalizationDto> PrunedCopy(
        this IReadOnlyList<LocalizationDto> localizations,
        IReadOnlyList<string>? languages)
    {
        if (localizations.Count == 0) return [];
        var preferredLanguage = FindPreferredLocalization(localizations, languages, x => x.LanguageCode);

        if (preferredLanguage is not null)
        {
            return
            [
                new LocalizationDto
                {
                    Value = preferredLanguage.Value,
                    LanguageCode = preferredLanguage.LanguageCode
                }
            ];
        }

        return
        [
            .. localizations.Select(x => new LocalizationDto
            {
                Value = x.Value,
                LanguageCode = x.LanguageCode
            })
        ];
    }

    public static T? FindPreferredLocalization<T>(
        IReadOnlyList<T> localizations,
        IReadOnlyList<string>? languageChoices,
        Func<T, string> getLanguage
    ) where T : class
    {
        if (languageChoices is null || localizations.Count == 0) return null;

        foreach (var language in languageChoices)
        {
            foreach (var localization in localizations)
            {
                if (!string.Equals(getLanguage(localization), language, StringComparison.Ordinal)) continue;

                return localization;
            }
        }

        return null;
    }

    public static IReadOnlyList<string> GetPrioritizedLanguages(this IReadOnlyList<AcceptedLanguage> acceptedLanguages)
    {
        if (acceptedLanguages.Count == 0) return [];

        var danishOrSwedish = acceptedLanguages
            .Select(x => x.LanguageCode)
            .Any(x => x is "sv" or "da");

        return acceptedLanguages
            .OrderByDescending(l => l.Weight)
            .Select(x => x.LanguageCode)
            .Concat(danishOrSwedish ? ["nb", "en"] : ["en", "nb"])
            .Distinct()
            .ToList();
    }
}
