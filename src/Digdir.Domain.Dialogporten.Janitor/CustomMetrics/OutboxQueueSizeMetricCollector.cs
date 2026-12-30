using System.Diagnostics.Metrics;
using System.Globalization;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Digdir.Domain.Dialogporten.Janitor.CustomMetrics;

/// <summary>
/// Collects the estimated count of rows in the MassTransitOutboxState table.
/// Uses PostgreSQL statistics for fast estimation instead of COUNT(*).
/// A growing queue size may indicate issues with message delivery.
/// </summary>
public sealed partial class OutboxQueueSizeMetricCollector : IMetricCollector
{
    private readonly NpgsqlDataSource _dataSource;
    private readonly ILogger<OutboxQueueSizeMetricCollector> _logger;

    // Empty until a reading succeeds, so a run that cannot read the estimate exports no value instead of 0.
    private Measurement<long>[] _latestMeasurement = [];

    public OutboxQueueSizeMetricCollector(
        NpgsqlDataSource dataSource,
        ILogger<OutboxQueueSizeMetricCollector> logger)
    {
        ArgumentNullException.ThrowIfNull(dataSource);

        _dataSource = dataSource;
        _logger = logger;

        CustomMetrics.Meter.CreateObservableGauge<long>(
            MetricName,
            () => _latestMeasurement,
            unit: "items",
            description: "Estimated number of pending messages in the MassTransit outbox queue");
    }

    public string MetricName => "dialogporten.outbox.queue_size";

    public async Task CollectAndRecordAsync(CancellationToken cancellationToken)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);

        await using var command = new NpgsqlCommand(
            @"SELECT 
                (CASE 
                    WHEN relpages = 0 THEN 0 
                    ELSE (reltuples / relpages) * (pg_relation_size(oid) / (current_setting('block_size')::int)) 
                END)::bigint AS current_estimate
                FROM pg_class 
                WHERE oid = '""MassTransitOutboxState""'::regclass;",
            connection);

        var result = await command.ExecuteScalarAsync(cancellationToken);
        var value = result is long count ? count : Convert.ToInt64(result, CultureInfo.InvariantCulture);

        _latestMeasurement = [new(value)];

        LogOutboxQueueSizeEstimateValue(value);
    }

    [LoggerMessage(LogLevel.Debug, "Outbox queue size estimate: {Value}")]
    partial void LogOutboxQueueSizeEstimateValue(long Value);
}
