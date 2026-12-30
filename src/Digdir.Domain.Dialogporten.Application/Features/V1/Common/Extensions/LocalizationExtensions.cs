using Digdir.Domain.Dialogporten.Application.Features.V1.Common.Localizations;
using Digdir.Domain.Dialogporten.Application.Features.V1.EndUser.Common;
using Digdir.Domain.Dialogporten.Domain.Dialogs.Entities;
using Digdir.Domain.Dialogporten.Domain.Dialogs.Entities.Activities;
using Digdir.Domain.Dialogporten.Domain.Dialogs.Entities.Transmissions;
using Digdir.Domain.Dialogporten.Domain.Localizations;

namespace Digdir.Domain.Dialogporten.Application.Features.V1.Common.Extensions;

internal static class LocalizationExtensions
{
    public static void FilterDialogLocalizations(this DialogEntity dialog, IReadOnlyList<string>? acceptedLanguages)
    {
        if (acceptedLanguages is null or [])
        {
            return;
        }

        foreach (var dialogContent in dialog.Content)
        {
            dialogContent.Value.Localizations.PruneLocalizations(acceptedLanguages);
        }

        foreach (var attachment in dialog.Attachments)
        {
            attachment.DisplayName?.Localizations.PruneLocalizations(acceptedLanguages);
        }

        foreach (var guiAction in dialog.GuiActions)
        {
            guiAction.Title?.Localizations.PruneLocalizations(acceptedLanguages);
            guiAction.Prompt?.Localizations.PruneLocalizations(acceptedLanguages);
        }

        foreach (var transmission in dialog.Transmissions)
        {
            transmission.FilterTransmissionLocalizations(acceptedLanguages);
        }

        foreach (var activity in dialog.Activities)
        {
            activity.FilterActivityLocalizations(acceptedLanguages);
        }
    }

    public static void FilterTransmissionLocalizations(
        this DialogTransmission transmission,
        IReadOnlyList<string>? acceptedLanguages
    )
    {
        if (acceptedLanguages is null or [])
        {
            return;
        }

        foreach (var dialogTransmissionContent in transmission.Content)
        {
            dialogTransmissionContent.Value.Localizations.PruneLocalizations(acceptedLanguages);
        }

        foreach (var attachment in transmission.Attachments)
        {
            attachment.DisplayName?.Localizations.PruneLocalizations(acceptedLanguages);
        }

        foreach (var navigationalAction in transmission.NavigationalActions)
        {
            navigationalAction.Title.Localizations.PruneLocalizations(acceptedLanguages);
        }
    }

    public static void FilterActivityLocalizations(
        this DialogActivity activity,
        IReadOnlyList<string>? acceptedLanguages
    ) => activity.Description?.Localizations.PruneLocalizations(acceptedLanguages);

    public static void PruneLocalizations(this List<Localization>? localizations, IReadOnlyList<string>? acceptedLanguages)
    {
        if (localizations is null or [] || acceptedLanguages is null or []) return;

        var preferredLanguage = FindPreferredLocalization(localizations, acceptedLanguages, x => x.LanguageCode);

        if (preferredLanguage is null) return;

        localizations.Clear();
        localizations.Add(preferredLanguage);
    }

    public static void PruneLocalizations(
        this List<LocalizationDto>? localizations,
        IReadOnlyList<string>? acceptedLanguages
    )
    {
        if (localizations is null or []) return;

        var preferredLanguage = FindPreferredLocalization(localizations, acceptedLanguages, x => x.LanguageCode);

        if (preferredLanguage is null) return;

        localizations.Clear();
        localizations.Add(preferredLanguage);
    }

    public static List<LocalizationDto> PrunedCopy(
        this IReadOnlyList<LocalizationDto> localizations,
        IReadOnlyList<string>? acceptedLanguages)
    {
        if (localizations.Count == 0) return [];
        var preferredLanguage = FindPreferredLocalization(localizations, acceptedLanguages, x => x.LanguageCode);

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
        IReadOnlyList<string>? acceptedLanguages,
        Func<T, string> getLanguage
    ) where T : class
    {
        if (acceptedLanguages is null || localizations.Count == 0) return null;

        foreach (var language in acceptedLanguages)
        {
            foreach (var localization in localizations)
            {
                if (!string.Equals(getLanguage(localization), language, StringComparison.OrdinalIgnoreCase)) continue;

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
