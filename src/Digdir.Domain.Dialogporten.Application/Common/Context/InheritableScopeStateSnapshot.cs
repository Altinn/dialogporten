using System.Security.Claims;

namespace Digdir.Domain.Dialogporten.Application.Common.Context;

public sealed record InheritableScopeStateSnapshot(
    DateTimeOffset TransactionTime,
    IReadOnlyDictionary<string, string> Metadata,
    ClaimsPrincipal Principal
);
