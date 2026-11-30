using Amazon.SimpleNotificationService;
using Amazon.SimpleNotificationService.Model;
using Amazon.SQS;

namespace Hackney.Core.Testing.Sns;

/// <inheritdoc />
/// <param name="simpleNotificationService">SNS client used for topic operations.</param>
/// <param name="amazonSqs">
/// Optional SQS client for verifier queues. When null, created from <c>Localstack_SnsServiceUrl</c>.
/// </param>
public sealed class SnsFixture(
    IAmazonSimpleNotificationService simpleNotificationService,
    IAmazonSQS? amazonSqs = null) : ISnsFixture
{
    /// <inheritdoc />
    public IAmazonSimpleNotificationService SimpleNotificationService { get; } =
        simpleNotificationService ?? throw new ArgumentNullException(nameof(simpleNotificationService));

    /// <inheritdoc />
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

    /// <inheritdoc cref="IDisposable.Dispose" />
    public void Dispose()
    {
        DisposeAsync().AsTask().GetAwaiter().GetResult();
        GC.SuppressFinalize(this);
    }

    /// <inheritdoc cref="IAsyncDisposable.DisposeAsync" />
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

    /// <inheritdoc />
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

    /// <inheritdoc />
    public ISnsEventVerifier? GetSnsEventVerifier(string topicName)
    {
        ArgumentException.ThrowIfNullOrEmpty(topicName);

        return _snsVerifiersByTopic.TryGetValue(topicName, out var verifier) ? verifier : null;
    }

    /// <inheritdoc />
    public void PurgeAllQueueMessages() =>
        PurgeAllQueueMessagesAsync().ConfigureAwait(false).GetAwaiter().GetResult();

    /// <inheritdoc />
    public async Task PurgeAllQueueMessagesAsync()
    {
        foreach (var verifier in _snsVerifiersByTopic.Values)
            await verifier.PurgeQueueMessages().ConfigureAwait(false);
    }

    /// <inheritdoc />
    public void CreateSnsTopic<T>(string topicName, string topicArnEnvVarName, IReadOnlyDictionary<string, string>? snsAttrs = null) where T : class =>
        CreateSnsTopicAsync<T>(topicName, topicArnEnvVarName, snsAttrs).ConfigureAwait(false).GetAwaiter().GetResult();

    /// <inheritdoc />
    public async Task CreateSnsTopicAsync<T>(string topicName, string topicArnEnvVarName, IReadOnlyDictionary<string, string>? snsAttrs = null) where T : class
    {
        ArgumentException.ThrowIfNullOrEmpty(topicName);
        ArgumentException.ThrowIfNullOrEmpty(topicArnEnvVarName);

        // Tear down any previous verifier for this topic before recreating AWS resources.
        if (_snsVerifiersByTopic.Remove(topicName, out var existingVerifier))
            await existingVerifier.DisposeAsync().ConfigureAwait(false);

        Dictionary<string, string> attributes = snsAttrs is null ? [] : new(snsAttrs);

        attributes["FifoTopic"] = "true";
        attributes["ContentBasedDeduplication"] = "true";

        var response = await SimpleNotificationService.CreateTopicAsync(new CreateTopicRequest
        {
            Name = topicName,
            Attributes = attributes
        }).ConfigureAwait(false);

        var topicArn = response.TopicArn
            ?? throw new InvalidOperationException($"CreateTopicAsync did not return a TopicArn for '{topicName}'.");

        Environment.SetEnvironmentVariable(topicArnEnvVarName, topicArn);

        // Verifier construction still performs sync-over-async AWS setup (queue + subscribe).
        _snsVerifiersByTopic[topicName] = new SnsEventVerifier(
            AmazonSQS,
            SimpleNotificationService,
            topicArn,
            QueueNameForTopic(topicName));
    }

    private static string QueueNameForTopic(string topicName)
    {
        var baseName = topicName.EndsWith(".fifo", StringComparison.OrdinalIgnoreCase)
            ? topicName[..^".fifo".Length]
            : topicName;

        return $"test-messages-{baseName}.fifo";
    }
}
