using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;

namespace Digdir.Domain.Dialogporten.Infrastructure.Altinn.Authorization;

internal interface IAltinnAuthorizationTransport
{
    Task<T?> SendRequest<T>(string url, object request, CancellationToken cancellationToken);
}

internal sealed partial class AltinnAuthorizationTransport : IAltinnAuthorizationTransport
{
    private readonly ILogger _logger;
    private readonly HttpClient _httpClient;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault
    };

    public AltinnAuthorizationTransport(
        ILogger<AltinnAuthorizationTransport> logger,
        HttpClient httpClient
    )
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(httpClient);

        _logger = logger;
        _httpClient = httpClient;
    }

    public async Task<T?> SendRequest<T>(string url, object request, CancellationToken cancellationToken)
    {
        if (_logger.IsEnabled(LogLevel.Debug))
        {
            var requestJson = JsonSerializer.Serialize(request, SerializerOptions);
            LogAuthorizationRequest(url, requestJson);
        }

        return await _httpClient.PostAsJsonEnsuredAsync<T>(url, request, serializerOptions: SerializerOptions, cancellationToken: cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Authorization request to {Url}: {RequestJson}")]
    private partial void LogAuthorizationRequest(string url, string requestJson);
}
