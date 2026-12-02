using Amazon.SimpleNotificationService;
using Amazon.SQS;

namespace Hackney.Core.Testing.Sns;

/// <summary>
/// Fixture used to set up a local SNS instance for tests where a "real" endpoint is required
/// (typically Localstack). Creates FIFO topics and topic-scoped <see cref="ISnsEventVerifier"/> instances.
/// </summary>
/// <remarks>
/// <para>
/// Resolve via <c>ConfigureSnsFixture()</c>. Verifiers are created by
/// <see cref="CreateSnsTopicAsync{T}"/> / <see cref="CreateSnsTopic{T}"/> — they are not registered in DI.
/// </para>
/// <para>
/// <see cref="IDisposable.Dispose"/> and <see cref="IAsyncDisposable.DisposeAsync"/> dispose all registered
/// verifiers (unsubscribe, delete topics, delete temporary queues). Prefer <see cref="IAsyncDisposable.DisposeAsync"/>
/// when the caller can await; sync <see cref="IDisposable.Dispose"/> waits for the same cleanup.
/// </para>
/// </remarks>
public interface ISnsFixture : IAsyncDisposable, IDisposable
{
    /// <summary>
    /// The SNS client used for topic operations.
    /// </summary>
    IAmazonSimpleNotificationService SimpleNotificationService { get; }

    /// <summary>
    /// The SQS client used by verifiers for temporary queues.
    /// </summary>
    /// <remarks>
    /// When constructing <see cref="SnsFixture"/>, an <see cref="IAmazonSQS"/> may be injected (including via DI).
    /// If omitted, the fixture creates a client from the <c>Localstack_SnsServiceUrl</c> environment variable.
    /// </remarks>
    IAmazonSQS AmazonSQS { get; }

    /// <summary>
    /// Retrieves the only registered <see cref="ISnsEventVerifier"/>.
    /// </summary>
    /// <returns>The verifier when exactly one topic has been created; otherwise <c>null</c> when none exist.</returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown when more than one topic has been created — pass the topic name to
    /// <see cref="GetSnsEventVerifier(string)"/> instead.
    /// </exception>
    ISnsEventVerifier? GetSnsEventVerifier();

    /// <summary>
    /// Retrieves the <see cref="ISnsEventVerifier"/> for the specified topic name.
    /// </summary>
    /// <param name="topicName">The topic name passed to <see cref="CreateSnsTopic{T}"/> / <see cref="CreateSnsTopicAsync{T}"/>.</param>
    /// <returns>The verifier, or <c>null</c> if no verifier was registered for that topic.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="topicName"/> is null or empty.</exception>
    ISnsEventVerifier? GetSnsEventVerifier(string topicName);

    /// <summary>
    /// Purges all messages from every queue used in each registered <see cref="ISnsEventVerifier"/>.
    /// </summary>
    /// <remarks>
    /// Prefer <see cref="PurgeAllQueueMessagesAsync"/> when the caller can await; this sync method waits for the same work.
    /// </remarks>
    void PurgeAllQueueMessages();

    /// <summary>
    /// Purges all messages from every queue used in each registered <see cref="ISnsEventVerifier"/>.
    /// </summary>
    Task PurgeAllQueueMessagesAsync();

    /// <summary>
    /// Creates a FIFO SNS topic, stores its ARN in <paramref name="topicArnEnvVarName"/>, and registers a
    /// topic-scoped <see cref="ISnsEventVerifier"/> with a unique temporary queue.
    /// </summary>
    /// <typeparam name="T">The event payload type associated with the topic.</typeparam>
    /// <param name="topicName">The topic name (typically ending with <c>.fifo</c>).</param>
    /// <param name="topicArnEnvVarName">Environment variable name that will be set to the created topic ARN.</param>
    /// <param name="snsAttrs">
    /// Optional extra topic attributes. Copied so the caller's dictionary is not mutated; FIFO attributes are then applied.
    /// </param>
    /// <remarks>
    /// Recreating the same <paramref name="topicName"/> disposes the previous verifier first.
    /// Prefer <see cref="CreateSnsTopicAsync{T}"/> when the caller can await; this sync method waits for the same work.
    /// </remarks>
    /// <exception cref="ArgumentException">Thrown when <paramref name="topicName"/> or <paramref name="topicArnEnvVarName"/> is null or empty.</exception>
    void CreateSnsTopic<T>(string topicName, string topicArnEnvVarName, IReadOnlyDictionary<string, string>? snsAttrs = null) where T : class;

    /// <summary>
    /// Creates a FIFO SNS topic, stores its ARN in <paramref name="topicArnEnvVarName"/>, and registers a
    /// topic-scoped <see cref="ISnsEventVerifier"/> with a unique temporary queue.
    /// </summary>
    /// <typeparam name="T">The event payload type associated with the topic.</typeparam>
    /// <param name="topicName">The topic name (typically ending with <c>.fifo</c>).</param>
    /// <param name="topicArnEnvVarName">Environment variable name that will be set to the created topic ARN.</param>
    /// <param name="snsAttrs">
    /// Optional extra topic attributes. Copied so the caller's dictionary is not mutated; FIFO attributes are then applied.
    /// </param>
    /// <remarks>
    /// Recreating the same <paramref name="topicName"/> disposes the previous verifier first
    /// (unsubscribe, delete topic, delete queue) so Localstack resources are not leaked.
    /// </remarks>
    /// <exception cref="ArgumentException">Thrown when <paramref name="topicName"/> or <paramref name="topicArnEnvVarName"/> is null or empty.</exception>
    Task CreateSnsTopicAsync<T>(string topicName, string topicArnEnvVarName, IReadOnlyDictionary<string, string>? snsAttrs = null) where T : class;
}
