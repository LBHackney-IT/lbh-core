using Amazon.SimpleNotificationService;
using Amazon.SQS;

namespace Hackney.Core.Testing.Sns;

/// <summary>
/// Sns fixture interface to be used to set up a local Sns instance for use in tests where a 
/// "real" instance is required.
/// </summary>
public interface ISnsFixture : IAsyncDisposable, IDisposable
{
    /// <summary>
    /// An IAmazonSimpleNotificationService reference
    /// </summary>
    IAmazonSimpleNotificationService SimpleNotificationService { get; }

    /// <summary>
    /// An IAmazonSQS reference
    /// </summary>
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
    /// <param name="topicName">The topic name passed to <see cref="CreateSnsTopic{T}"/> / <see cref="CreateSnsTopicAsync{T}"/></param>
    /// <returns>The verifier, or <c>null</c> if no verifier was registered for that topic.</returns>
    ISnsEventVerifier? GetSnsEventVerifier(string topicName);

    /// <summary>
    /// Purges all messages from every queue used in each SnsEventVerifier.
    /// Waits for each purge to complete before returning.
    /// Prefer <see cref="PurgeAllQueueMessagesAsync"/> when the caller can await.
    /// </summary>
    void PurgeAllQueueMessages();

    /// <summary>
    /// Purges all messages from every queue used in each SnsEventVerifier.
    /// </summary>
    Task PurgeAllQueueMessagesAsync();

    /// <summary>
    /// Creates the required Sns topic in the configured Sns instance. 
    /// Also creates an <see cref="SnsEventVerifier"/> for the topic.
    /// Recreating the same <paramref name="topicName"/> disposes the previous verifier first.
    /// Prefer <see cref="CreateSnsTopicAsync{T}"/> when the caller can await.
    /// </summary>
    /// <typeparam name="T">The type used for the event payload</typeparam>
    /// <param name="topicName">The topic name required</param>
    /// <param name="topicArnEnvVarName">The name of the environment variable against which the created topic arn will be set.</param>
    /// <param name="snsAttrs">(Optional) Additional attributes to use in the topic creation. Copied; the caller's dictionary is not mutated.</param>
    void CreateSnsTopic<T>(string topicName, string topicArnEnvVarName, IReadOnlyDictionary<string, string>? snsAttrs = null) where T : class;

    /// <summary>
    /// Creates the required Sns topic in the configured Sns instance. 
    /// Also creates an <see cref="SnsEventVerifier"/> for the topic.
    /// Recreating the same <paramref name="topicName"/> disposes the previous verifier first.
    /// </summary>
    /// <typeparam name="T">The type used for the event payload</typeparam>
    /// <param name="topicName">The topic name required</param>
    /// <param name="topicArnEnvVarName">The name of the environment variable against which the created topic arn will be set.</param>
    /// <param name="snsAttrs">(Optional) Additional attributes to use in the topic creation. Copied; the caller's dictionary is not mutated.</param>
    Task CreateSnsTopicAsync<T>(string topicName, string topicArnEnvVarName, IReadOnlyDictionary<string, string>? snsAttrs = null) where T : class;
}
