namespace Hackney.Core.Testing.Sns;

/// <summary>
/// Verifies that an expected event was raised against a specific SNS topic by reading a temporary subscribed SQS queue.
/// </summary>
/// <remarks>
/// Created per topic by <see cref="ISnsFixture.CreateSnsTopicAsync{T}"/> / <see cref="ISnsFixture.CreateSnsTopic{T}"/> —
/// not registered in DI. Obtain via <see cref="ISnsFixture.GetSnsEventVerifier()"/> or
/// <see cref="ISnsFixture.GetSnsEventVerifier(string)"/>.
/// <para>
/// <see cref="IDisposable.Dispose"/> and <see cref="IAsyncDisposable.DisposeAsync"/> unsubscribe, delete the topic,
/// and delete the temporary queue. Prefer <see cref="IAsyncDisposable.DisposeAsync"/> when the caller can await.
/// </para>
/// </remarks>
public interface ISnsEventVerifier : IAsyncDisposable, IDisposable
{
    /// <summary>
    /// The last exception encountered whilst processing <see cref="VerifySnsEventRaised{T}"/>,
    /// or <c>null</c> if the last successful verification did not record one.
    /// </summary>
    Exception? LastException { get; }

    /// <summary>
    /// Verifies that an expected event has been raised to the topic associated with this verifier.
    /// </summary>
    /// <typeparam name="T">The event class used to create the event.</typeparam>
    /// <param name="verifyFunction">
    /// Receives each deserialized event. Throw if the contents do not match what is expected.
    /// </param>
    /// <returns>
    /// <c>true</c> if a message in the temporary queue satisfies <paramref name="verifyFunction"/>;
    /// otherwise <c>false</c>.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="verifyFunction"/> is null.</exception>
    Task<bool> VerifySnsEventRaised<T>(Action<T> verifyFunction) where T : class;

    /// <summary>
    /// Purges all messages from the temporary queue created for this verifier.
    /// </summary>
    Task PurgeQueueMessages();
}
