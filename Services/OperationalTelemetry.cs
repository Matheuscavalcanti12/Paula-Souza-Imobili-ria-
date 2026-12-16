using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace PaulaSouza.Services;

// Coleta local, opt-in e sanitizada. Não exporta dados para fora do processo.
public sealed class OperationalTelemetry : IDisposable
{
    public const string MeterName = "PaulaSouza.Operational";
    private readonly ConcurrentQueue<TelemetryTrace> traces = new();
    private readonly ConcurrentDictionary<string, double> metrics = new(StringComparer.Ordinal);
    private readonly MeterListener? meterListener;
    private readonly ActivityListener? activityListener;
    private readonly Meter meter = new(MeterName);
    private readonly Counter<long>? smtpAttempts;
    private readonly Counter<long>? smtpFailures;
    private readonly Counter<long>? workerCompleted;
    private readonly Counter<long>? workerRetries;
    private readonly Counter<long>? storageOperations;

    public OperationalTelemetry(IConfiguration configuration)
    {
        if (!configuration.GetValue("Telemetry:DiagnosticsEndpointEnabled", false)) return;
        smtpAttempts = meter.CreateCounter<long>("paulasouza.smtp.attempts");
        smtpFailures = meter.CreateCounter<long>("paulasouza.smtp.failures");
        workerCompleted = meter.CreateCounter<long>("paulasouza.worker.completed");
        workerRetries = meter.CreateCounter<long>("paulasouza.worker.retries");
        storageOperations = meter.CreateCounter<long>("paulasouza.storage.operations");
        meterListener = new MeterListener();
        meterListener.InstrumentPublished = (instrument, listener) => listener.EnableMeasurementEvents(instrument);
        meterListener.SetMeasurementEventCallback<long>((instrument, value, _, _) => RecordMetric(instrument.Name, value));
        meterListener.SetMeasurementEventCallback<double>((instrument, value, _, _) => RecordMetric(instrument.Name, value));
        meterListener.Start();
        activityListener = new ActivityListener
        {
            ShouldListenTo = _ => true,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = RecordTrace
        };
        ActivitySource.AddActivityListener(activityListener);
    }

    public void CountSmtpAttempt() => smtpAttempts?.Add(1);
    public void CountSmtpFailure() => smtpFailures?.Add(1);
    public void CountWorkerCompleted() => workerCompleted?.Add(1);
    public void CountWorkerRetry() => workerRetries?.Add(1);
    public void CountStorageOperation(string operation) => storageOperations?.Add(1, new KeyValuePair<string, object?>("operation", operation));

    public object Snapshot(string instanceId) => new
    {
        capturedAtUtc = DateTimeOffset.UtcNow,
        instanceId,
        metrics = metrics.OrderBy(x => x.Key).ToDictionary(x => x.Key, x => x.Value),
        traces = traces.ToArray()
    };

    private void RecordMetric(string name, double value) => metrics.AddOrUpdate(name, value, (_, previous) => previous + value);

    private void RecordTrace(Activity activity)
    {
        var tags = activity.Tags
            .Where(x => x.Key is "http.request.method" or "http.response.status_code" or "server.address" or "db.system" or "messaging.system")
            .ToDictionary(x => x.Key, x => x.Value);
        traces.Enqueue(new TelemetryTrace(activity.TraceId.ToString(), activity.SpanId.ToString(), activity.Source.Name,
            activity.DisplayName, activity.Duration.TotalMilliseconds, activity.Status.ToString(), tags));
        while (traces.Count > 200 && traces.TryDequeue(out _)) { }
    }

    public void Dispose()
    {
        meterListener?.Dispose();
        activityListener?.Dispose();
        meter.Dispose();
    }

    public sealed record TelemetryTrace(string TraceId, string SpanId, string Source, string Name, double DurationMs, string Status, IReadOnlyDictionary<string, string?> Tags);
}
