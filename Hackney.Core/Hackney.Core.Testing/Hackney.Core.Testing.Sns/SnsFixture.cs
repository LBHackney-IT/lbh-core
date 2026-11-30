using Amazon.SimpleNotificationService;
using Amazon.SimpleNotificationService.Model;
using Amazon.SQS;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Hackney.Core.Testing.Sns
{
    /// <summary>
    /// Sns fixture class to be used to set up a local Sns instance for use in tests where a 
    /// "real" instance is required.
    /// </summary>
    public sealed class SnsFixture : ISnsFixture
    {
        /// <summary>
        /// An IAmazonSimpleNotificationService reference
        /// </summary>
        public IAmazonSimpleNotificationService SimpleNotificationService { get; }

        /// <summary>
        /// An IAmazonSQS reference
        /// </summary>
        public IAmazonSQS AmazonSQS { get; }

        private readonly Dictionary<string, ISnsEventVerifier> _snsVerifiersByTopic;
        private bool _disposed;

        public SnsFixture(IAmazonSimpleNotificationService simpleNotificationService)
        {
            ArgumentNullException.ThrowIfNull(simpleNotificationService);

            SimpleNotificationService = simpleNotificationService;

            var localstackUrl = Environment.GetEnvironmentVariable("Localstack_SnsServiceUrl");
            if (string.IsNullOrEmpty(localstackUrl))
            {
                throw new InvalidOperationException(
                    "Environment variable Localstack_SnsServiceUrl must be set so the fixture can create an SQS client for event verification.");
            }

            AmazonSQS = new AmazonSQSClient(new AmazonSQSConfig() { ServiceURL = localstackUrl });

            _snsVerifiersByTopic = new Dictionary<string, ISnsEventVerifier>(StringComparer.Ordinal);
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
            if (_snsVerifiersByTopic.Count == 0)
                return null;

            if (_snsVerifiersByTopic.Count > 1)
            {
                var topicNames = string.Join(", ", _snsVerifiersByTopic.Keys.OrderBy(x => x, StringComparer.Ordinal));
                throw new InvalidOperationException(
                    "Cannot infer which SnsEventVerifier to return because multiple topics are registered: " +
                    $"({topicNames}). Call GetSnsEventVerifier(topicName) with the topic name used in CreateSnsTopic.");
            }

            return _snsVerifiersByTopic.Values.First();
        }

        /// <summary>
        /// Retrieves the <see cref="ISnsEventVerifier"/> for the specified topic name.
        /// </summary>
        public ISnsEventVerifier? GetSnsEventVerifier(string topicName)
        {
            if (string.IsNullOrEmpty(topicName))
                throw new ArgumentNullException(nameof(topicName));

            return _snsVerifiersByTopic.TryGetValue(topicName, out var verifier) ? verifier : null;
        }

        /// <summary>
        /// Purges all messages from every queue used in each SnsEventVerifier.
        /// </summary>
        public void PurgeAllQueueMessages()
        {
            foreach (var verifier in _snsVerifiersByTopic.Values)
                verifier.PurgeQueueMessages();
        }

        /// <summary>
        /// Creates the required Sns topic in the configured Sns instance. 
        /// Also creates an <see cref="SnsEventVerifier"/> for the topic.
        /// </summary>
        /// <exception cref="ArgumentNullException">If the topicName or topicArnEnvVarName are not provided</exception>
        public void CreateSnsTopic<T>(string topicName, string topicArnEnvVarName, IReadOnlyDictionary<string, string>? snsAttrs = null) where T : class
        {
            if (string.IsNullOrEmpty(topicName)) throw new ArgumentNullException(nameof(topicName));
            if (string.IsNullOrEmpty(topicArnEnvVarName)) throw new ArgumentNullException(nameof(topicArnEnvVarName));

            var attributes = snsAttrs is null
                ? new Dictionary<string, string>()
                : new Dictionary<string, string>(snsAttrs);

            attributes["FifoTopic"] = "true";
            attributes["ContentBasedDeduplication"] = "true";

            var response = SimpleNotificationService.CreateTopicAsync(new CreateTopicRequest
            {
                Name = topicName,
                Attributes = attributes
            }).Result;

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
                ? topicName.Substring(0, topicName.Length - ".fifo".Length)
                : topicName;

            return $"test-messages-{baseName}.fifo";
        }
    }
}
