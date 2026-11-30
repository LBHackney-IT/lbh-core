using Amazon.SimpleNotificationService;
using Amazon.SQS;
using Amazon.SQS.Model;
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace Hackney.Core.Testing.Sns
{
    /// <summary>
    /// Sns event verifier class used to verify that an expected event is raised against the specified topic.
    /// </summary>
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

        /// <summary>
        /// The last exception encountered whilst processing <see cref="ISnsEventVerifier.VerifySnsEventRaised{T}(Action{T})"/>
        /// </summary>
        public Exception? LastException { get; private set; }

        /// <summary>
        /// Constructor
        /// * Constructs a temporary queue to receive a copy of all events raised during a test.
        /// * Configures a subscription to ensure events raised to the topic get set to the queue.
        /// </summary>
        /// <param name="amazonSQS">The SQS client</param>
        /// <param name="snsClient">The SNS client</param>
        /// <param name="topicArn">The arn of the topic</param>
        /// <param name="sqsQueueName">FIFO queue name unique to this topic (must end with .fifo)</param>
        public SnsEventVerifier(
            IAmazonSQS amazonSQS,
            IAmazonSimpleNotificationService snsClient,
            string topicArn,
            string sqsQueueName = "test-messages.fifo")
        {
            ArgumentNullException.ThrowIfNull(amazonSQS);
            ArgumentNullException.ThrowIfNull(snsClient);

            if (string.IsNullOrEmpty(topicArn)) throw new ArgumentNullException(nameof(topicArn));
            if (string.IsNullOrEmpty(sqsQueueName)) throw new ArgumentNullException(nameof(sqsQueueName));

            _amazonSQS = amazonSQS;
            _snsClient = snsClient;
            _topicArn = topicArn;
            _sqsQueueName = sqsQueueName;
            _jsonOptions = CreateJsonOptions();

            var createQueueRequest = new CreateQueueRequest
            {
                QueueName = _sqsQueueName,
                Attributes = new Dictionary<string, string>()
                {
                    { QueueAttributeName.FifoQueue, "true" }
                }
            };
            var queueResponse = _amazonSQS.CreateQueueAsync(createQueueRequest).GetAwaiter().GetResult();

            _queueUrl = queueResponse.QueueUrl
                ?? throw new InvalidOperationException($"CreateQueueAsync did not return a QueueUrl for '{_sqsQueueName}'.");

            _subscriptionArn = _snsClient.SubscribeQueueAsync(_topicArn, _amazonSQS, _queueUrl)
                                        .GetAwaiter().GetResult()
                ?? throw new InvalidOperationException($"SubscribeQueueAsync did not return a subscription ARN for topic '{_topicArn}'.");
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

        /// <summary>
        /// Unsubscribes, deletes the topic, and deletes the temporary queue.
        /// Prefer <see cref="DisposeAsync"/> when the caller can await; this sync path waits for the same cleanup.
        /// </summary>
        public void Dispose()
        {
            DisposeAsync().AsTask().GetAwaiter().GetResult();
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Unsubscribes, deletes the topic, and deletes the temporary queue.
        /// </summary>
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

        /// <summary>
        /// Purges all message from the temporary queue created for this verifier.
        /// </summary>
        /// <returns>Task</returns>
        public async Task PurgeQueueMessages()
        {
            var request = new PurgeQueueRequest()
            {
                QueueUrl = _queueUrl
            };
            await _amazonSQS.PurgeQueueAsync(request).ConfigureAwait(false);
        }

        /// <summary>
        /// Verifies that the an expected event has been raised.
        /// </summary>
        /// <typeparam name="T">The event class used to create the event.</typeparam>
        /// <param name="verifyFunction">A function that will receive a copy of each event raised.
        /// This function should attempt to verify that the contents of the message match what is expected.
        /// Throw an exception should then contents not match.
        /// </param>
        /// <returns>true if a message in the temporary queue satisfies the verification function.
        /// false if no message in the temporary queue satisfies the verification function.</returns>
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
            // Here we are assuming the message is not in raw format
            // (which is the case when using SubscribeQueueAsync() in the constructor above)
            if (string.IsNullOrEmpty(msg.Body))
            {
                LastException = new InvalidOperationException("SQS message body was null or empty.");
                return false;
            }

            var payloadString = JsonDocument.Parse(msg.Body).RootElement.GetProperty("Message").GetString();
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
    }
}
