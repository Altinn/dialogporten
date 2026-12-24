namespace Digdir.Domain.Dialogporten.Domain.SyncCursors;

/// <summary>
/// Tracks how far an external change feed has been consumed.
/// </summary>
public sealed class SyncCursor
{
    public const int NameMaxLength = 255;

    public string Name { get; set; } = null!;
    /// <summary>
    /// Opaque to the table. Each feed decides its own format (timestamp, page token, sequence number, ...).
    /// </summary>
    public string Value { get; set; } = null!;
    public DateTimeOffset UpdatedAt { get; set; }
}
