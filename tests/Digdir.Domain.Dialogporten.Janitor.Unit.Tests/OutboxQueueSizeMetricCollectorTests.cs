using System.Diagnostics.Metrics;
using AwesomeAssertions;
using Digdir.Domain.Dialogporten.Janitor.CustomMetrics;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Xunit;
using CustomMetricsMeter = Digdir.Domain.Dialogporten.Janitor.CustomMetrics.CustomMetrics;

namespace Digdir.Domain.Dialogporten.Janitor.Unit.Tests;

public sealed class OutboxQueueSizeMetricCollectorTests
{
    [Fact]
    public async Task Should_Report_No_Outbox_Size_When_Collection_Fails()
    {
        // Nothing listens on port 1, so opening a connection fails at once.
        await using var dataSource = NpgsqlDataSource.Create("Host=127.0.0.1;Port=1;Timeout=2");
        var collector = new OutboxQueueSizeMetricCollector(
            dataSource,
            NullLogger<OutboxQueueSizeMetricCollector>.Instance);
        var metricsService = new CustomMetricsService([collector], NullLogger<CustomMetricsService>.Instance);

        var publishedInstruments = 0;
        List<long> measurements = [];
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (instrument.Meter.Name != CustomMetricsMeter.MeterName || instrument.Name != collector.MetricName)
            {
                return;
            }

            publishedInstruments++;
            meterListener.EnableMeasurementEvents(instrument);
        };
        listener.SetMeasurementEventCallback<long>((_, value, _, _) => measurements.Add(value));
        listener.Start();

        await metricsService.CollectAllMetricsAsync(TestContext.Current.CancellationToken);
        listener.RecordObservableInstruments();

        publishedInstruments.Should().BePositive();
        measurements.Should().BeEmpty();
    }
}
