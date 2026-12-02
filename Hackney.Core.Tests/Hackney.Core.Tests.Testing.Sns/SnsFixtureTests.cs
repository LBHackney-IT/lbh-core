using Amazon.Runtime.SharedInterfaces;
using Amazon.SimpleNotificationService;
using Amazon.SimpleNotificationService.Model;
using Amazon.SQS;
using Amazon.SQS.Model;
using AwesomeAssertions;
using Hackney.Core.Testing.Sns;
using Moq;
using Xunit;

namespace Hackney.Core.Tests.Testing.Sns;

public class SnsFixtureTests
{
    private readonly Mock<IAmazonSimpleNotificationService> _mockSns = new();
    private readonly Mock<IAmazonSQS> _mockSqs = new();
    private readonly SnsFixture _fixture;

    public SnsFixtureTests()
    {
        _fixture = new SnsFixture(_mockSns.Object, _mockSqs.Object);
    }

    private sealed class TestEvent
    {
        public string Id { get; set; } = "";
    }

    private CreateTopicRequestCaptor SetupCreateTopicCapture(string topicArn)
    {
        var capturer = new CreateTopicRequestCaptor();
        _mockSns
            .Setup(x => x.CreateTopicAsync(It.IsAny<CreateTopicRequest>(), It.IsAny<CancellationToken>()))
            .Callback<CreateTopicRequest, CancellationToken>((request, _) => capturer.Request = request)
            .ReturnsAsync(new CreateTopicResponse { TopicArn = topicArn });
        return capturer;
    }

    private void SetupVerifierConstruction(string topicArn, string queueUrl, string subscriptionArn)
    {
        _mockSqs
            .Setup(x => x.CreateQueueAsync(It.IsAny<CreateQueueRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CreateQueueResponse { QueueUrl = queueUrl });

        _mockSns
            .Setup(x => x.SubscribeQueueAsync(topicArn, It.IsAny<ICoreAmazonSQS>(), queueUrl))
            .ReturnsAsync(subscriptionArn);

        _mockSns
            .Setup(x => x.UnsubscribeAsync(subscriptionArn, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UnsubscribeResponse());
        _mockSns
            .Setup(x => x.DeleteTopicAsync(topicArn, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DeleteTopicResponse());
        _mockSqs
            .Setup(x => x.DeleteQueueAsync(queueUrl, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DeleteQueueResponse());
        _mockSqs
            .Setup(x => x.PurgeQueueAsync(It.IsAny<PurgeQueueRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PurgeQueueResponse());
    }

    private sealed class CreateTopicRequestCaptor
    {
        public CreateTopicRequest? Request { get; set; }
    }

    [Fact]
    public void Constructor_GivenNullSimpleNotificationService_ThrowsArgumentNullException()
    {
        // arrange
        // Non-NRT consumers can pass null; runtime must still reject it.
        Action act = () => _ = new SnsFixture(null!);

        // act + assert
        act.Should().Throw<ArgumentNullException>()
            .Where(ex => ex.ParamName == "simpleNotificationService");
    }

    [Fact]
    public void Constructor_GivenMissingLocalstackUrlAndNoSqs_ThrowsInvalidOperationException()
    {
        // arrange
        var previous = Environment.GetEnvironmentVariable("Localstack_SnsServiceUrl");
        Environment.SetEnvironmentVariable("Localstack_SnsServiceUrl", null);

        try
        {
            // act
            Action act = () => _ = new SnsFixture(_mockSns.Object);

            // assert
            act.Should().Throw<InvalidOperationException>()
                .WithMessage("*Localstack_SnsServiceUrl*");
        }
        finally
        {
            Environment.SetEnvironmentVariable("Localstack_SnsServiceUrl", previous);
        }
    }

    [Fact]
    public void Constructor_GivenInjectedClients_ExposesThemOnProperties()
    {
        // arrange / act
        var sns = _fixture.SimpleNotificationService;
        var sqs = _fixture.AmazonSQS;

        // assert
        sns.Should().BeSameAs(_mockSns.Object);
        sqs.Should().BeSameAs(_mockSqs.Object);
    }

    [Fact]
    public void GetSnsEventVerifier_GivenNoTopics_ReturnsNull()
    {
        // arrange / act
        var verifier = _fixture.GetSnsEventVerifier();

        // assert
        verifier.Should().BeNull();
    }

    [Fact]
    public void GetSnsEventVerifier_GivenUnknownTopicName_ReturnsNull()
    {
        // arrange / act
        var verifier = _fixture.GetSnsEventVerifier("missing.fifo");

        // assert
        verifier.Should().BeNull();
    }

    [Fact]
    public void GetSnsEventVerifier_GivenNullTopicName_ThrowsArgumentException()
    {
        // arrange
        // Non-NRT consumers can pass null topic names.
        Action act = () => _fixture.GetSnsEventVerifier(null!);

        // act + assert
        act.Should().Throw<ArgumentException>().Where(ex => ex.ParamName == "topicName");
    }

    [Fact]
    public void GetSnsEventVerifier_GivenEmptyTopicName_ThrowsArgumentException()
    {
        // arrange
        Action act = () => _fixture.GetSnsEventVerifier("");

        // act + assert
        act.Should().Throw<ArgumentException>().Where(ex => ex.ParamName == "topicName");
    }

    [Fact]
    public void CreateSnsTopic_GivenNullTopicName_ThrowsArgumentException()
    {
        // arrange
        Action act = () => _fixture.CreateSnsTopic<TestEvent>(null!, "TOPIC_ARN");

        // act + assert
        act.Should().Throw<ArgumentException>().Where(ex => ex.ParamName == "topicName");
    }

    [Fact]
    public void CreateSnsTopic_GivenEmptyTopicName_ThrowsArgumentException()
    {
        // arrange
        Action act = () => _fixture.CreateSnsTopic<TestEvent>("", "TOPIC_ARN");

        // act + assert
        act.Should().Throw<ArgumentException>().Where(ex => ex.ParamName == "topicName");
    }

    [Fact]
    public void CreateSnsTopic_GivenNullTopicArnEnvVarName_ThrowsArgumentException()
    {
        // arrange
        Action act = () => _fixture.CreateSnsTopic<TestEvent>("topic.fifo", null!);

        // act + assert
        act.Should().Throw<ArgumentException>().Where(ex => ex.ParamName == "topicArnEnvVarName");
    }

    [Fact]
    public void CreateSnsTopic_GivenEmptyTopicArnEnvVarName_ThrowsArgumentException()
    {
        // arrange
        Action act = () => _fixture.CreateSnsTopic<TestEvent>("topic.fifo", "");

        // act + assert
        act.Should().Throw<ArgumentException>().Where(ex => ex.ParamName == "topicArnEnvVarName");
    }

    [Fact]
    public void CreateSnsTopic_GivenValidTopic_CreatesFifoTopicSetsEnvAndRegistersVerifier()
    {
        // arrange
        const string topicName = "person-created.fifo";
        const string topicArn = "arn:aws:sns:eu-west-2:123:person-created.fifo";
        const string envVar = "PERSON_SNS_TOPIC_ARN";
        const string queueUrl = "http://localhost/queue/test-messages-person-created.fifo";
        const string subscriptionArn = "arn:aws:sns:eu-west-2:123:sub-1";

        var capturer = SetupCreateTopicCapture(topicArn);
        SetupVerifierConstruction(topicArn, queueUrl, subscriptionArn);

        CreateQueueRequest? queueRequest = null;
        _mockSqs
            .Setup(x => x.CreateQueueAsync(It.IsAny<CreateQueueRequest>(), It.IsAny<CancellationToken>()))
            .Callback<CreateQueueRequest, CancellationToken>((request, _) => queueRequest = request)
            .ReturnsAsync(new CreateQueueResponse { QueueUrl = queueUrl });

        Environment.SetEnvironmentVariable(envVar, null);

        // act
        _fixture.CreateSnsTopic<TestEvent>(topicName, envVar);

        // assert
        capturer.Request.Should().NotBeNull();
        capturer.Request!.Name.Should().Be(topicName);
        capturer.Request.Attributes["FifoTopic"].Should().Be("true");
        capturer.Request.Attributes["ContentBasedDeduplication"].Should().Be("true");

        Environment.GetEnvironmentVariable(envVar).Should().Be(topicArn);

        queueRequest.Should().NotBeNull();
        queueRequest!.QueueName.Should().Be("test-messages-person-created.fifo");

        var verifier = _fixture.GetSnsEventVerifier();
        verifier.Should().NotBeNull();
        // lookup by name works
        _fixture.GetSnsEventVerifier(topicName).Should().BeSameAs(verifier);
    }

    [Fact]
    public async Task CreateSnsTopicAsync_GivenValidTopic_CreatesFifoTopicSetsEnvAndRegistersVerifier()
    {
        // arrange
        const string topicName = "person-created.fifo";
        const string topicArn = "arn:aws:sns:eu-west-2:123:person-created.fifo";
        const string envVar = "PERSON_SNS_TOPIC_ARN_ASYNC";
        const string queueUrl = "http://localhost/queue/test-messages-person-created.fifo";

        SetupCreateTopicCapture(topicArn);
        SetupVerifierConstruction(topicArn, queueUrl, "arn:aws:sns:eu-west-2:123:sub-async");
        Environment.SetEnvironmentVariable(envVar, null);

        // act
        await _fixture.CreateSnsTopicAsync<TestEvent>(topicName, envVar);

        // assert
        Environment.GetEnvironmentVariable(envVar).Should().Be(topicArn);
        _fixture.GetSnsEventVerifier(topicName).Should().NotBeNull();
    }

    [Fact]
    public async Task CreateSnsTopicAsync_GivenNullTopicName_ThrowsArgumentException()
    {
        // arrange
        Func<Task> act = async () => await _fixture.CreateSnsTopicAsync<TestEvent>(null!, "TOPIC_ARN");

        // act + assert
        await act.Should().ThrowAsync<ArgumentException>().Where(ex => ex.ParamName == "topicName");
    }

    [Fact]
    public void CreateSnsTopic_GivenCallerAttributes_CopiesThemWithoutMutatingCallerDictionary()
    {
        // arrange
        const string topicArn = "arn:aws:sns:eu-west-2:123:topic.fifo";
        const string queueUrl = "http://localhost/queue/test-messages-topic.fifo";

        var capturer = SetupCreateTopicCapture(topicArn);
        SetupVerifierConstruction(topicArn, queueUrl, "arn:sub");

        var callerAttrs = new Dictionary<string, string> { ["Custom"] = "value" };

        // act
        _fixture.CreateSnsTopic<TestEvent>("topic.fifo", "TOPIC_ARN", callerAttrs);

        // assert
        callerAttrs.Should().BeEquivalentTo(new Dictionary<string, string> { ["Custom"] = "value" });

        capturer.Request.Should().NotBeNull();
        capturer.Request!.Attributes.Should().ContainKey("Custom");
        capturer.Request.Attributes["Custom"].Should().Be("value");
        capturer.Request.Attributes["FifoTopic"].Should().Be("true");
    }

    [Fact]
    public void CreateSnsTopic_GivenNullAttributes_StillCreatesFifoTopic()
    {
        // arrange
        // Null snsAttrs is the common optional path for both NRT and non-NRT callers.
        const string topicArn = "arn:aws:sns:eu-west-2:123:topic.fifo";
        var capturer = SetupCreateTopicCapture(topicArn);
        SetupVerifierConstruction(topicArn, "http://localhost/q", "arn:sub");

        // act
        _fixture.CreateSnsTopic<TestEvent>("topic.fifo", "TOPIC_ARN", null);

        // assert
        capturer.Request.Should().NotBeNull();
        capturer.Request!.Attributes["FifoTopic"].Should().Be("true");
        capturer.Request.Attributes["ContentBasedDeduplication"].Should().Be("true");
    }

    [Fact]
    public void CreateSnsTopic_GivenCreateTopicReturnsNullArn_ThrowsInvalidOperationException()
    {
        // arrange
        _mockSns
            .Setup(x => x.CreateTopicAsync(It.IsAny<CreateTopicRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CreateTopicResponse { TopicArn = null });

        // act
        Action act = () => _fixture.CreateSnsTopic<TestEvent>("topic.fifo", "TOPIC_ARN");

        // assert
        act.Should().Throw<InvalidOperationException>().WithMessage("*TopicArn*");
    }

    [Fact]
    public void CreateSnsTopic_GivenMultipleTopics_GetByNameReturnsDistinctVerifiers()
    {
        // arrange
        const string firstTopic = "alpha.fifo";
        const string secondTopic = "beta.fifo";
        const string firstArn = "arn:aws:sns:eu-west-2:123:alpha.fifo";
        const string secondArn = "arn:aws:sns:eu-west-2:123:beta.fifo";

        _mockSns
            .Setup(x => x.CreateTopicAsync(It.Is<CreateTopicRequest>(r => r.Name == firstTopic), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CreateTopicResponse { TopicArn = firstArn });
        _mockSns
            .Setup(x => x.CreateTopicAsync(It.Is<CreateTopicRequest>(r => r.Name == secondTopic), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CreateTopicResponse { TopicArn = secondArn });

        SetupVerifierConstruction(firstArn, "http://localhost/q1", "arn:sub-1");
        SetupVerifierConstruction(secondArn, "http://localhost/q2", "arn:sub-2");

        var queueNames = new List<string>();
        _mockSqs
            .Setup(x => x.CreateQueueAsync(It.IsAny<CreateQueueRequest>(), It.IsAny<CancellationToken>()))
            .Callback<CreateQueueRequest, CancellationToken>((request, _) => queueNames.Add(request.QueueName))
            .Returns((CreateQueueRequest request, CancellationToken _) =>
                Task.FromResult(new CreateQueueResponse
                {
                    QueueUrl = request.QueueName == "test-messages-alpha.fifo"
                        ? "http://localhost/q1"
                        : "http://localhost/q2"
                }));

        // act
        _fixture.CreateSnsTopic<TestEvent>(firstTopic, "ALPHA_ARN");
        _fixture.CreateSnsTopic<TestEvent>(secondTopic, "BETA_ARN");

        // assert
        var first = _fixture.GetSnsEventVerifier(firstTopic);
        var second = _fixture.GetSnsEventVerifier(secondTopic);

        first.Should().NotBeNull();
        second.Should().NotBeNull();
        first.Should().NotBeSameAs(second);

        queueNames.Should().BeEquivalentTo(
        [
            "test-messages-alpha.fifo",
            "test-messages-beta.fifo"
        ]);
    }

    [Fact]
    public void GetSnsEventVerifier_GivenMultipleTopics_ParameterlessOverload_ThrowsInvalidOperationException()
    {
        // arrange
        const string firstArn = "arn:aws:sns:eu-west-2:123:alpha.fifo";
        const string secondArn = "arn:aws:sns:eu-west-2:123:beta.fifo";

        _mockSns
            .Setup(x => x.CreateTopicAsync(It.Is<CreateTopicRequest>(r => r.Name == "alpha.fifo"), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CreateTopicResponse { TopicArn = firstArn });
        _mockSns
            .Setup(x => x.CreateTopicAsync(It.Is<CreateTopicRequest>(r => r.Name == "beta.fifo"), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CreateTopicResponse { TopicArn = secondArn });

        SetupVerifierConstruction(firstArn, "http://localhost/q1", "arn:sub-1");
        SetupVerifierConstruction(secondArn, "http://localhost/q2", "arn:sub-2");

        _mockSqs
            .Setup(x => x.CreateQueueAsync(It.IsAny<CreateQueueRequest>(), It.IsAny<CancellationToken>()))
            .Returns((CreateQueueRequest request, CancellationToken _) =>
                Task.FromResult(new CreateQueueResponse
                {
                    QueueUrl = request.QueueName.Contains("alpha", StringComparison.Ordinal)
                        ? "http://localhost/q1"
                        : "http://localhost/q2"
                }));

        _fixture.CreateSnsTopic<TestEvent>("alpha.fifo", "ALPHA_ARN");
        _fixture.CreateSnsTopic<TestEvent>("beta.fifo", "BETA_ARN");

        // act
        Action act = () => _fixture.GetSnsEventVerifier();

        // assert
        var exception = act.Should().Throw<InvalidOperationException>().Which;
        exception.Message.Should().Contain("multiple topics");
        exception.Message.Should().Contain("alpha.fifo");
        exception.Message.Should().Contain("beta.fifo");
    }

    [Fact]
    public void CreateSnsTopic_GivenSameTopicTwice_DisposesPreviousVerifierAndRegistersReplacement()
    {
        // arrange
        const string topicName = "topic.fifo";
        const string topicArn = "arn:aws:sns:eu-west-2:123:topic.fifo";
        const string queueUrl = "http://localhost/q";
        const string subscriptionArn = "arn:sub";

        SetupCreateTopicCapture(topicArn);
        SetupVerifierConstruction(topicArn, queueUrl, subscriptionArn);

        // first verifier instance created
        _fixture.CreateSnsTopic<TestEvent>(topicName, "TOPIC_ARN");
        var first = _fixture.GetSnsEventVerifier(topicName);

        // act
        // overwrite the existing verifier name with second instance
        _fixture.CreateSnsTopic<TestEvent>(topicName, "TOPIC_ARN");
        var second = _fixture.GetSnsEventVerifier(topicName);

        // assert
        first.Should().NotBeNull();
        second.Should().NotBeNull();
        second.Should().NotBeSameAs(first);
        _fixture.GetSnsEventVerifier().Should().BeSameAs(second);

        // Previous verifier must be torn down so the old subscription/topic/queue are not leaked.
        _mockSns.Verify(x => x.UnsubscribeAsync(subscriptionArn, It.IsAny<CancellationToken>()), Times.Once);
        _mockSns.Verify(x => x.DeleteTopicAsync(topicArn, It.IsAny<CancellationToken>()), Times.Once);
        _mockSqs.Verify(x => x.DeleteQueueAsync(queueUrl, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void PurgeAllQueueMessages_GivenRegisteredTopics_PurgesEachVerifierQueue()
    {
        // arrange
        const string firstArn = "arn:aws:sns:eu-west-2:123:alpha.fifo";
        const string secondArn = "arn:aws:sns:eu-west-2:123:beta.fifo";

        _mockSns
            .Setup(x => x.CreateTopicAsync(It.Is<CreateTopicRequest>(r => r.Name == "alpha.fifo"), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CreateTopicResponse { TopicArn = firstArn });
        _mockSns
            .Setup(x => x.CreateTopicAsync(It.Is<CreateTopicRequest>(r => r.Name == "beta.fifo"), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CreateTopicResponse { TopicArn = secondArn });

        SetupVerifierConstruction(firstArn, "http://localhost/q1", "arn:sub-1");
        SetupVerifierConstruction(secondArn, "http://localhost/q2", "arn:sub-2");

        _mockSqs
            .Setup(x => x.CreateQueueAsync(It.IsAny<CreateQueueRequest>(), It.IsAny<CancellationToken>()))
            .Returns((CreateQueueRequest request, CancellationToken _) =>
                Task.FromResult(new CreateQueueResponse
                {
                    QueueUrl = request.QueueName.Contains("alpha", StringComparison.Ordinal)
                        ? "http://localhost/q1"
                        : "http://localhost/q2"
                }));

        _fixture.CreateSnsTopic<TestEvent>("alpha.fifo", "ALPHA_ARN");
        _fixture.CreateSnsTopic<TestEvent>("beta.fifo", "BETA_ARN");

        // act
        _fixture.PurgeAllQueueMessages();

        // assert
        _mockSqs.Verify(
            x => x.PurgeQueueAsync(It.Is<PurgeQueueRequest>(r => r.QueueUrl == "http://localhost/q1"), It.IsAny<CancellationToken>()),
            Times.Once);
        _mockSqs.Verify(
            x => x.PurgeQueueAsync(It.Is<PurgeQueueRequest>(r => r.QueueUrl == "http://localhost/q2"), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task PurgeAllQueueMessagesAsync_GivenRegisteredTopics_PurgesEachVerifierQueue()
    {
        // arrange
        const string topicArn = "arn:aws:sns:eu-west-2:123:topic.fifo";
        const string queueUrl = "http://localhost/q";
        SetupCreateTopicCapture(topicArn);
        SetupVerifierConstruction(topicArn, queueUrl, "arn:sub");

        await _fixture.CreateSnsTopicAsync<TestEvent>("topic.fifo", "TOPIC_ARN");

        // act
        await _fixture.PurgeAllQueueMessagesAsync();

        // assert
        _mockSqs.Verify(
            x => x.PurgeQueueAsync(It.Is<PurgeQueueRequest>(r => r.QueueUrl == queueUrl), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task DisposeAsync_GivenRegisteredTopics_DisposesEachVerifier()
    {
        // arrange
        const string topicArn = "arn:aws:sns:eu-west-2:123:topic.fifo";
        const string queueUrl = "http://localhost/q";
        const string subscriptionArn = "arn:sub";

        SetupCreateTopicCapture(topicArn);
        SetupVerifierConstruction(topicArn, queueUrl, subscriptionArn);

        _fixture.CreateSnsTopic<TestEvent>("topic.fifo", "TOPIC_ARN");

        // act
        await _fixture.DisposeAsync();

        // assert
        _mockSns.Verify(x => x.UnsubscribeAsync(subscriptionArn, It.IsAny<CancellationToken>()), Times.Once);
        _mockSns.Verify(x => x.DeleteTopicAsync(topicArn, It.IsAny<CancellationToken>()), Times.Once);
        _mockSqs.Verify(x => x.DeleteQueueAsync(queueUrl, It.IsAny<CancellationToken>()), Times.Once);

        _fixture.GetSnsEventVerifier().Should().BeNull();
    }

    [Fact]
    public async Task DisposeAsync_GivenAlreadyDisposed_DoesNotTeardownAgain()
    {
        // arrange
        const string topicArn = "arn:aws:sns:eu-west-2:123:topic.fifo";
        const string queueUrl = "http://localhost/q";
        const string subscriptionArn = "arn:sub";
        SetupCreateTopicCapture(topicArn);
        SetupVerifierConstruction(topicArn, queueUrl, subscriptionArn);

        _fixture.CreateSnsTopic<TestEvent>("topic.fifo", "TOPIC_ARN");

        // act
        await _fixture.DisposeAsync();
        await _fixture.DisposeAsync();

        // assert
        _mockSns.Verify(x => x.UnsubscribeAsync(subscriptionArn, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void Dispose_GivenRegisteredTopic_RunsSameTeardownAsDisposeAsync()
    {
        // arrange
        const string topicArn = "arn:aws:sns:eu-west-2:123:topic.fifo";
        const string queueUrl = "http://localhost/q";
        const string subscriptionArn = "arn:sub";

        SetupCreateTopicCapture(topicArn);
        SetupVerifierConstruction(topicArn, queueUrl, subscriptionArn);

        _fixture.CreateSnsTopic<TestEvent>("topic.fifo", "TOPIC_ARN");

        // act
        _fixture.Dispose();

        // assert
        _mockSns.Verify(x => x.UnsubscribeAsync(subscriptionArn, It.IsAny<CancellationToken>()), Times.Once);
        _mockSns.Verify(x => x.DeleteTopicAsync(topicArn, It.IsAny<CancellationToken>()), Times.Once);
        _mockSqs.Verify(x => x.DeleteQueueAsync(queueUrl, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void PurgeAllQueueMessages_GivenNoTopics_DoesNotThrow()
    {
        // arrange / act
        Action act = () => _fixture.PurgeAllQueueMessages();

        // assert
        act.Should().NotThrow();
    }
}
