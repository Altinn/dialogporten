using Digdir.Domain.Dialogporten.Application.Externals;
using Digdir.Domain.Dialogporten.Domain.Localizations;

namespace Digdir.Domain.Dialogporten.Infrastructure.Altinn;

internal static class LocalizationExtensions
{
    public static IReadOnlyList<ResourceLocalization> ToLocalizations(this IDictionary<string, string>? values) =>
        values is null || values.Count == 0
            ? []
            : (IReadOnlyList<ResourceLocalization>)values
                .Where(x => !string.IsNullOrWhiteSpace(x.Key) && !string.IsNullOrWhiteSpace(x.Value))
                .Select(x => new ResourceLocalization(Localization.NormalizeCultureCode(x.Key), x.Value))
                .DistinctBy(x => x.LanguageCode, StringComparer.Ordinal)
                .ToArray();
}
