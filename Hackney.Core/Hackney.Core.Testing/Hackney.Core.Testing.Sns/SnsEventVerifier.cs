using Amazon.SimpleNotificationService;
using Amazon.SQS;
using Amazon.SQS.Model;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Hackney.Core.Testing.Sns;

/// <inheritdoc />
public sealed class SnsEventVerifier : ISnsEventVerifier
{
    private readonly JsonSerializerOptions _jsonOptions;

    private readonly IAmazonSQS _amazonSQS;
    private readonly IAmazonSimpleNotificationService _snsClient;
    private readonly string _topicArn;
    private readonly string _queueUrl;
    private readonly string _subscriptionArn;

    private readonly string _sqsQueueName;
    private bool _disposed;

    /// <inheritdoc />
    public Exception? LastException { get; private set; }

    /// <summary>
    /// Creates a temporary FIFO SQS queue and subscribes it to <paramref name="topicArn"/> so tests can read published events.
    /// Prefer <see cref="CreateAsync"/> when the caller can await; this sync constructor waits for the same setup.
    /// </summary>
    /// <param name="amazonSQS">The SQS client.</param>
    /// <param name="snsClient">The SNS client.</param>
    /// <param name="topicArn">The topic ARN to subscribe to.</param>
    /// <param name="sqsQueueName">FIFO queue name unique to this topic (must end with <c>.fifo</c>).</param>
    public SnsEventVerifier(
        IAmazonSQS amazonSQS,
        IAmazonSimpleNotificationService snsClient,
        string topicArn,
        string sqsQueueName = "test-messages.fifo")
        : this(CreateStateAsync(amazonSQS, snsClient, topicArn, sqsQueueName)
            .ConfigureAwait(false).GetAwaiter().GetResult())
    {
    }

    private SnsEventVerifier(CreatedState state)
    {
        _amazonSQS = state.AmazonSQS;
        _snsClient = state.SnsClient;
        _topicArn = state.TopicArn;
        _queueUrl = state.QueueUrl;
        _subscriptionArn = state.SubscriptionArn;
        _sqsQueueName = state.SqsQueueName;
        _jsonOptions = state.JsonOptions;
    }

    /// <summary>
    /// Creates a temporary FIFO SQS queue and subscribes it to <paramref name="topicArn"/> so tests can read published events.
    /// </summary>
    /// <param name="amazonSQS">The SQS client.</param>
    /// <param name="snsClient">The SNS client.</param>
    /// <param name="topicArn">The topic ARN to subscribe to.</param>
    /// <param name="sqsQueueName">FIFO queue name unique to this topic (must end with <c>.fifo</c>).</param>
    /// <param name="cancellationToken">Token used for the create-queue call.</param>
    public static async Task<SnsEventVerifier> CreateAsync(
        IAmazonSQS amazonSQS,
        IAmazonSimpleNotificationService snsClient,
        string topicArn,
        string sqsQueueName = "test-messages.fifo",
        CancellationToken cancellationToken = default)
    {
        var state = await CreateStateAsync(amazonSQS, snsClient, topicArn, sqsQueueName, cancellationToken)
            .ConfigureAwait(false);
        return new SnsEventVerifier(state);
    }

    private static async Task<CreatedState> CreateStateAsync(
        IAmazonSQS amazonSQS,
        IAmazonSimpleNotificationService snsClient,
        string topicArn,
        string sqsQueueName,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(amazonSQS);
        ArgumentNullException.ThrowIfNull(snsClient);
        ArgumentException.ThrowIfNullOrEmpty(topicArn);
        ArgumentException.ThrowIfNullOrEmpty(sqsQueueName);

        var createQueueRequest = new CreateQueueRequest
        {
            QueueName = sqsQueueName,
            Attributes = new Dictionary<string, string>
            {
                [QueueAttributeName.FifoQueue] = "true"
            }
        };

        var queueResponse = await amazonSQS
            .CreateQueueAsync(createQueueRequest, cancellationToken)
            .ConfigureAwait(false);

        var queueUrl = queueResponse.QueueUrl
            ?? throw new InvalidOperationException($"CreateQueueAsync did not return a QueueUrl for '{sqsQueueName}'.");

        var subscriptionArn = await snsClient
            .SubscribeQueueAsync(topicArn, amazonSQS, queueUrl)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException($"SubscribeQueueAsync did not return a subscription ARN for topic '{topicArn}'.");

        return new CreatedState(
            amazonSQS,
            snsClient,
            topicArn,
            queueUrl,
            subscriptionArn,
            sqsQueueName,
            CreateJsonOptions());
    }

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true
        };
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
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

        await _snsClient.UnsubscribeAsync(_subscriptionArn).ConfigureAwait(false);
        await _snsClient.DeleteTopicAsync(_topicArn).ConfigureAwait(false);
        await _amazonSQS.DeleteQueueAsync(_queueUrl).ConfigureAwait(false);

        _disposed = true;
        GC.SuppressFinalize(this);
    }

    /// <inheritdoc />
    public async Task PurgeQueueMessages()
    {
        var request = new PurgeQueueRequest
        {
            QueueUrl = _queueUrl
        };
        await _amazonSQS.PurgeQueueAsync(request).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<bool> VerifySnsEventRaised<T>(Action<T> verifyFunction) where T : class
    {
        ArgumentNullException.ThrowIfNull(verifyFunction);

        bool eventFound = false;
        var request = new ReceiveMessageRequest(_queueUrl)
        {
            MaxNumberOfMessages = 10,
            WaitTimeSeconds = 2
        };
        var response = await _amazonSQS.ReceiveMessageAsync(request).ConfigureAwait(false);
        var messages = response.Messages ?? [];

        if (messages.Count == 0)
            LastException = new InvalidOperationException("No SQS messages received.");

        foreach (var msg in messages)
        {
            eventFound = IsExpectedMessage(msg, verifyFunction);
            if (eventFound) break;
        }

        return eventFound;
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types")]
    private bool IsExpectedMessage<T>(Message msg, Action<T> verifyFunction) where T : class
    {
        // SNS→SQS subscription via SubscribeQueueAsync delivers a non-raw SNS envelope.
        if (string.IsNullOrEmpty(msg.Body))
        {
            LastException = new InvalidOperationException("SQS message body was null or empty.");
            return false;
        }

        using var document = JsonDocument.Parse(msg.Body);
        var payloadString = document.RootElement.GetProperty("Message").GetString();
        if (payloadString is null)
        {
            LastException = new InvalidOperationException("SNS envelope Message property was null.");
            return false;
        }

        var eventObject = JsonSerializer.Deserialize<T>(payloadString, _jsonOptions);
        if (eventObject is null)
        {
            LastException = new InvalidOperationException($"Failed to deserialize SNS payload as {typeof(T).Name}.");
            return false;
        }

        try
        {
            verifyFunction(eventObject);
            return true;
        }
        catch (Exception e)
        {
            LastException = e;
            return false;
        }
    }

    private sealed record CreatedState(
        IAmazonSQS AmazonSQS,
        IAmazonSimpleNotificationService SnsClient,
        string TopicArn,
        string QueueUrl,
        string SubscriptionArn,
        string SqsQueueName,
        JsonSerializerOptions JsonOptions);
}
