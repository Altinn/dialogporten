using System.Security.Claims;
using Digdir.Domain.Dialogporten.Application.Externals.Presentation;

namespace Digdir.Domain.Dialogporten.GraphQL.Common;

internal sealed class ApplicationUser : IUser
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private ClaimsPrincipal? _inheritedClaimsPrincipal;

    public ApplicationUser(IHttpContextAccessor httpContextAccessor)
    {
        ArgumentNullException.ThrowIfNull(httpContextAccessor);

        _httpContextAccessor = httpContextAccessor;
    }

    public ClaimsPrincipal GetPrincipal()
        => _inheritedClaimsPrincipal ??
            _httpContextAccessor.HttpContext?.User ??
            throw new InvalidOperationException("No user principal found");

    public void Inherit(ClaimsPrincipal value)
    {
        _inheritedClaimsPrincipal = value;
    }
}
