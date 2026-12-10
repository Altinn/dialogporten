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

    public static void FilterTransmissionLocalizations(this DialogTransmission transmission, List<AcceptedLanguage>? acceptedLanguages)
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

    public static void FilterActivityLocalizations(this DialogActivity activity, List<AcceptedLanguage>? acceptedLanguages) =>
            activity.Description?.Localizations.PruneLocalizations(acceptedLanguages);

    public static void PruneLocalizations(this List<Localization>? localizations, List<AcceptedLanguage>? acceptedLanguages)
    {
        if (localizations is null or [] || acceptedLanguages is null or []) return;

        var danishOrSwedish = acceptedLanguages
            .Select(x => x.LanguageCode)
            .Any(x => x is "sv" or "da");

        var preferredLanguage = acceptedLanguages
            .OrderByDescending(l => l.Weight)
            .Select(x => x.LanguageCode)
            .Concat(danishOrSwedish ? ["nb", "en"] : ["en", "nb"])
            .Distinct() // order is preserved, keep first occurrence
            .Join(localizations, x => x, x => x.LanguageCode, (_, y) => y) // Order is preserved from outer side
            .FirstOrDefault();

        if (preferredLanguage is null) return;

        localizations.Clear();
        localizations.Add(preferredLanguage);
    }

    public static List<LocalizationDto> Pruned(
        this IReadOnlyList<LocalizationDto> localizations,
        IReadOnlyList<string>? acceptedLanguages)
    {
        var copy = localizations.ToList();
        copy.PruneLocalizations(acceptedLanguages);
        return copy.Select(x => new LocalizationDto
        {
            Value = x.Value,
            LanguageCode = x.LanguageCode
        })
        .ToList();
    }

    public static void PruneLocalizations(this List<LocalizationDto>? localizations, IReadOnlyList<string>? acceptedLanguages)
    {
        if (localizations is null or []) return;

        var preferredLanguage = FindPreferred(localizations, acceptedLanguages);

        if (preferredLanguage is null) return;

        localizations.Clear();
        localizations.Add(preferredLanguage);
    }

    private static LocalizationDto? FindPreferred(
        IReadOnlyList<LocalizationDto> localizations,
        IReadOnlyList<string>? languageChoices)
    {
        if (languageChoices is null) return null;

        foreach (var language in languageChoices)
        {
            foreach (var localization in localizations)
            {
                if (!string.Equals(localization.LanguageCode, language, StringComparison.OrdinalIgnoreCase)) continue;

                return localization;
            }
        }

        return null;
    }

    public static List<string> GetPrioritizedLanguages(this IReadOnlyList<AcceptedLanguage> acceptedLanguages)
    {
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
