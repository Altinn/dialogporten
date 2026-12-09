using Digdir.Domain.Dialogporten.Application.Externals;

namespace Digdir.Domain.Dialogporten.Application.Common.Authorization;

public interface IServiceResourceMinimumAuthenticationLevelResolver
{
    Task<MinimumAuthenticationLevels> GetMinimumAuthenticationLevel(
        string serviceResource,
        CancellationToken cancellationToken
    );
}

internal sealed class ServiceResourceMinimumAuthenticationLevelResolver : IServiceResourceMinimumAuthenticationLevelResolver
{
    /// <summary>
    /// The default minimum authentication level applied when no resource policy information is found for a given
    /// service resource. Level 3 corresponds to "idporten-loa-substantial" and is the baseline required by most
    /// Norwegian public-sector services. Falling back to this value rather than denying access outright avoids
    /// incorrect authorization failures when the resource policy sync has not yet run (e.g., on first deploy or
    /// during transient sync delays), while still ensuring that low-assurance users (level &lt; 3) are rejected.
    /// </summary>
    internal static readonly MinimumAuthenticationLevels DefaultMinimumAuthenticationLevel = new(3, null);

    private readonly IResourcePolicyInformationRepository _resourcePolicyInformationRepository;

    public ServiceResourceMinimumAuthenticationLevelResolver(
        IResourcePolicyInformationRepository resourcePolicyInformationRepository)
    {
        ArgumentNullException.ThrowIfNull(resourcePolicyInformationRepository);

        _resourcePolicyInformationRepository = resourcePolicyInformationRepository;
    }

    public async Task<MinimumAuthenticationLevels> GetMinimumAuthenticationLevel(string serviceResource, CancellationToken cancellationToken)
    {
        var levels = await _resourcePolicyInformationRepository.GetMinimumAuthenticationLevels(cancellationToken);
        return levels.GetValueOrDefault(serviceResource, DefaultMinimumAuthenticationLevel);
    }
}
