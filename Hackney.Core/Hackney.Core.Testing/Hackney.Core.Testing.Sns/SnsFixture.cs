using Amazon.SimpleNotificationService;
using Amazon.SimpleNotificationService.Model;
using Amazon.SQS;

namespace Hackney.Core.Testing.Sns;

/// <summary>
/// Sns fixture class to be used to set up a local Sns instance for use in tests where a 
/// "real" instance is required.
/// </summary>
public sealed class SnsFixture(
    IAmazonSimpleNotificationService simpleNotificationService,
    IAmazonSQS? amazonSqs = null) : ISnsFixture
{
    /// <summary>
    /// An IAmazonSimpleNotificationService reference
    /// </summary>
    public IAmazonSimpleNotificationService SimpleNotificationService { get; } =
        simpleNotificationService ?? throw new ArgumentNullException(nameof(simpleNotificationService));

    /// <summary>
    /// An IAmazonSQS reference.
    /// When not supplied, created from the <c>Localstack_SnsServiceUrl</c> environment variable.
    /// </summary>
    public IAmazonSQS AmazonSQS { get; } = amazonSqs ?? CreateAmazonSqsClient();

    private readonly Dictionary<string, ISnsEventVerifier> _snsVerifiersByTopic = new(StringComparer.Ordinal);
    private bool _disposed;

    private static AmazonSQSClient CreateAmazonSqsClient()
    {
        var localstackUrl = Environment.GetEnvironmentVariable("Localstack_SnsServiceUrl");
        if (string.IsNullOrEmpty(localstackUrl))
        {
            throw new InvalidOperationException(
                "Environment variable Localstack_SnsServiceUrl must be set so the fixture can create an SQS client for event verification.");
        }

        return new AmazonSQSClient(new AmazonSQSConfig { ServiceURL = localstackUrl });
    }

    /// <summary>
    /// Disposes all registered <see cref="ISnsEventVerifier"/> instances.
    /// Prefer <see cref="DisposeAsync"/> when the caller can await; this sync path waits for the same cleanup.
    /// </summary>
    public void Dispose()
    {
        DisposeAsync().AsTask().GetAwaiter().GetResult();
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Disposes all registered <see cref="ISnsEventVerifier"/> instances and awaits teardown.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
            return;

        foreach (var verifier in _snsVerifiersByTopic.Values)
            await verifier.DisposeAsync().ConfigureAwait(false);

        _snsVerifiersByTopic.Clear();
        _disposed = true;
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Retrieves the only registered <see cref="ISnsEventVerifier"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// Thrown when more than one topic has been created — the verifier cannot be inferred.
    /// </exception>
    public ISnsEventVerifier? GetSnsEventVerifier()
    {
        return _snsVerifiersByTopic.Count switch
        {
            0 => null,
            1 => _snsVerifiersByTopic.Values.First(),
            _ => throw new InvalidOperationException(
                "Cannot infer which SnsEventVerifier to return because multiple topics are registered: " +
                $"({string.Join(", ", _snsVerifiersByTopic.Keys.OrderBy(x => x, StringComparer.Ordinal))}). " +
                "Call GetSnsEventVerifier(topicName) with the topic name used in CreateSnsTopic.")
        };
    }

    /// <summary>
    /// Retrieves the <see cref="ISnsEventVerifier"/> for the specified topic name.
    /// </summary>
    public ISnsEventVerifier? GetSnsEventVerifier(string topicName)
    {
        ArgumentException.ThrowIfNullOrEmpty(topicName);

        return _snsVerifiersByTopic.TryGetValue(topicName, out var verifier) ? verifier : null;
    }

    /// <summary>
    /// Purges all messages from every queue used in each SnsEventVerifier.
    /// Waits for each purge to complete (same sync-over-async pattern as <see cref="Dispose"/>).
    /// </summary>
    public void PurgeAllQueueMessages()
    {
        foreach (var verifier in _snsVerifiersByTopic.Values)
            verifier.PurgeQueueMessages().ConfigureAwait(false).GetAwaiter().GetResult();
    }

    /// <summary>
    /// Creates the required Sns topic in the configured Sns instance. 
    /// Also creates an <see cref="SnsEventVerifier"/> for the topic.
    /// If a verifier already exists for <paramref name="topicName"/>, it is disposed first
    /// (unsubscribe, delete topic, delete queue) so Localstack resources are not leaked.
    /// </summary>
    /// <exception cref="ArgumentException">If the topicName or topicArnEnvVarName are not provided</exception>
    public void CreateSnsTopic<T>(string topicName, string topicArnEnvVarName, IReadOnlyDictionary<string, string>? snsAttrs = null) where T : class
    {
        ArgumentException.ThrowIfNullOrEmpty(topicName);
        ArgumentException.ThrowIfNullOrEmpty(topicArnEnvVarName);

        // Tear down any previous verifier for this topic before recreating AWS resources.
        if (_snsVerifiersByTopic.Remove(topicName, out var existingVerifier))
            existingVerifier.Dispose();

        Dictionary<string, string> attributes = snsAttrs is null ? [] : new(snsAttrs);

        attributes["FifoTopic"] = "true";
        attributes["ContentBasedDeduplication"] = "true";

        var response = SimpleNotificationService.CreateTopicAsync(new CreateTopicRequest
        {
            Name = topicName,
            Attributes = attributes
        }).GetAwaiter().GetResult();

        var topicArn = response.TopicArn
            ?? throw new InvalidOperationException($"CreateTopicAsync did not return a TopicArn for '{topicName}'.");

        Environment.SetEnvironmentVariable(topicArnEnvVarName, topicArn);

        _snsVerifiersByTopic[topicName] = new SnsEventVerifier(
            AmazonSQS,
            SimpleNotificationService,
            topicArn,
            QueueNameForTopic(topicName));
    }

    /// <summary>
    /// Builds a unique FIFO queue name per topic so multiple topics do not share one SQS queue.
    /// </summary>
    private static string QueueNameForTopic(string topicName)
    {
        var baseName = topicName.EndsWith(".fifo", StringComparison.OrdinalIgnoreCase)
            ? topicName[..^".fifo".Length]
            : topicName;

        return $"test-messages-{baseName}.fifo";
    }
}
