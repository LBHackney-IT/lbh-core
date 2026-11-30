using Amazon.SimpleNotificationService;
using Amazon.SQS;
using System;
using System.Collections.Generic;

namespace Hackney.Core.Testing.Sns
{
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
        /// <param name="topicName">The topic name passed to <see cref="CreateSnsTopic{T}"/></param>
        /// <returns>The verifier, or <c>null</c> if no verifier was registered for that topic.</returns>
        ISnsEventVerifier? GetSnsEventVerifier(string topicName);

        /// <summary>
        /// Purges all messages from every queue used in each SnsEventVerifier.
        /// </summary>
        /// <returns>Task</returns>
        void PurgeAllQueueMessages();

        /// <summary>
        /// Creates the required Sns topic in the configured Sns instance. 
        /// Also creates an <see cref="SnsEventVerifier"/> for the topic.
        /// </summary>
        /// <typeparam name="T">The type used for the event payload</typeparam>
        /// <param name="topicName">The topic name required</param>
        /// <param name="topicArnEnvVarName">The name of the environment variable against which the created topic arn will be set.</param>
        /// <param name="snsAttrs">(Optional) Additional attributes to use in the topic creation. Copied; the caller's dictionary is not mutated.</param>
        /// <returns>Task</returns>
        void CreateSnsTopic<T>(string topicName, string topicArnEnvVarName, IReadOnlyDictionary<string, string>? snsAttrs = null) where T : class;
    }
}
