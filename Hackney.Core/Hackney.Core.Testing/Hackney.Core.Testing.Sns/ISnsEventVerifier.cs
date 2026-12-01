namespace Hackney.Core.Testing.Sns;

/// <summary>
/// Verifies that an expected event was published to a specific SNS topic by reading a temporary subscribed SQS queue.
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
    /// The last exception encountered whilst processing <see cref="TryVerifySnsEventPublished{T}"/>,
    /// or <c>null</c> if the last successful verification did not record one.
    /// </summary>
    Exception? LastException { get; }

    /// <summary>
    /// Tries to verify that an expected event was published to the topic associated with this verifier.
    /// </summary>
    /// <typeparam name="T">The event class used to create the event.</typeparam>
    /// <param name="verifyFunction">
    /// Receives each deserialized event. Throw if the contents do not match what is expected.
    /// </param>
    /// <returns>
    /// <c>true</c> if a message in the temporary queue satisfies <paramref name="verifyFunction"/>;
    /// otherwise <c>false</c> (see <see cref="LastException"/>).
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="verifyFunction"/> is null.</exception>
    /// <remarks>
    /// Use for soft or negative checks. Prefer <see cref="AssertSnsEventPublished{T}"/> when failure should fail the test.
    /// </remarks>
    Task<bool> TryVerifySnsEventPublished<T>(Action<T> verifyFunction) where T : class;

    /// <summary>
    /// Asserts that an expected event was published to the topic associated with this verifier.
    /// </summary>
    /// <typeparam name="T">The event class used to create the event.</typeparam>
    /// <param name="verifyFunction">
    /// Receives each deserialized event. Throw if the contents do not match what is expected.
    /// </param>
    /// <returns>A task that completes when a matching message is found.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="verifyFunction"/> is null.</exception>
    /// <exception cref="Exception">
    /// Thrown when verification fails — typically <see cref="LastException"/> from
    /// <see cref="TryVerifySnsEventPublished{T}"/> (no messages, bad payload, or <paramref name="verifyFunction"/> threw).
    /// </exception>
    Task AssertSnsEventPublished<T>(Action<T> verifyFunction) where T : class;

    /// <summary>
    /// Purges all messages from the temporary queue created for this verifier.
    /// </summary>
    Task PurgeQueueMessages();
}
