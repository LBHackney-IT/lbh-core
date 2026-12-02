using Amazon.Runtime.SharedInterfaces;
using Amazon.SimpleNotificationService;
using Amazon.SQS;
using Amazon.SQS.Model;
using AwesomeAssertions;
using Hackney.Core.Testing.Sns;
using Moq;
using System.Text.Json;
using Xunit;

namespace Hackney.Core.Tests.Testing.Sns;

public class SnsEventVerifierTests
{
    private const string TopicArn = "arn:aws:sns:eu-west-2:123456789012:topic.fifo";
    private const string QueueUrl = "http://localhost:4566/000000000000/test-messages-topic.fifo";
    private const string SubscriptionArn = "arn:aws:sns:eu-west-2:123456789012:topic.fifo:sub-1";

    private readonly Mock<IAmazonSQS> _mockSqs = new();
    private readonly Mock<IAmazonSimpleNotificationService> _mockSns = new();

    private async Task<SnsEventVerifier> CreateVerifierAsync(string queueName = "test-messages-topic.fifo")
    {
        _mockSqs
            .Setup(x => x.CreateQueueAsync(It.IsAny<CreateQueueRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CreateQueueResponse { QueueUrl = QueueUrl });

        _mockSns
            .Setup(x => x.SubscribeQueueAsync(TopicArn, It.IsAny<ICoreAmazonSQS>(), QueueUrl))
            .ReturnsAsync(SubscriptionArn);

        return await SnsEventVerifier.CreateAsync(
            _mockSqs.Object, _mockSns.Object, TopicArn, queueName, TestContext.Current.CancellationToken);
    }

    private sealed class TestEvent
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
    }

    private static string SnsEnvelope(object payload)
    {
        var message = JsonSerializer.Serialize(payload, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });
        return JsonSerializer.Serialize(new { Message = message });
    }

    [Fact]
    public async Task CreateAsync_GivenNullAmazonSqs_ThrowsArgumentNullException()
    {
        // arrange
        // Non-NRT consumers can pass null clients; runtime must still reject them.
        Func<Task> act = async () =>
            await SnsEventVerifier.CreateAsync(
                null!, _mockSns.Object, TopicArn, cancellationToken: TestContext.Current.CancellationToken);

        // act + assert
        await act.Should().ThrowAsync<ArgumentNullException>().Where(ex => ex.ParamName == "amazonSQS");
    }

    [Fact]
    public async Task CreateAsync_GivenNullSnsClient_ThrowsArgumentNullException()
    {
        // arrange
        Func<Task> act = async () =>
            await SnsEventVerifier.CreateAsync(
                _mockSqs.Object, null!, TopicArn, cancellationToken: TestContext.Current.CancellationToken);

        // act + assert
        await act.Should().ThrowAsync<ArgumentNullException>().Where(ex => ex.ParamName == "snsClient");
    }

    [Fact]
    public async Task CreateAsync_GivenNullTopicArn_ThrowsArgumentException()
    {
        // arrange
        Func<Task> act = async () =>
            await SnsEventVerifier.CreateAsync(
                _mockSqs.Object, _mockSns.Object, null!, cancellationToken: TestContext.Current.CancellationToken);

        // act + assert
        await act.Should().ThrowAsync<ArgumentException>().Where(ex => ex.ParamName == "topicArn");
    }

    [Fact]
    public async Task CreateAsync_GivenEmptyTopicArn_ThrowsArgumentException()
    {
        // arrange
        Func<Task> act = async () =>
            await SnsEventVerifier.CreateAsync(
                _mockSqs.Object, _mockSns.Object, "", cancellationToken: TestContext.Current.CancellationToken);

        // act + assert
        await act.Should().ThrowAsync<ArgumentException>().Where(ex => ex.ParamName == "topicArn");
    }

    [Fact]
    public async Task CreateAsync_GivenEmptyQueueName_ThrowsArgumentException()
    {
        // arrange
        Func<Task> act = async () =>
            await SnsEventVerifier.CreateAsync(
                _mockSqs.Object, _mockSns.Object, TopicArn, "", TestContext.Current.CancellationToken);

        // act + assert
        await act.Should().ThrowAsync<ArgumentException>().Where(ex => ex.ParamName == "sqsQueueName");
    }

    [Fact]
    public async Task CreateAsync_GivenValidArgs_CreatesFifoQueueAndSubscribes()
    {
        // arrange
        CreateQueueRequest? captured = null;
        _mockSqs
            .Setup(x => x.CreateQueueAsync(It.IsAny<CreateQueueRequest>(), It.IsAny<CancellationToken>()))
            .Callback<CreateQueueRequest, CancellationToken>((request, _) => captured = request)
            .ReturnsAsync(new CreateQueueResponse { QueueUrl = QueueUrl });

        _mockSns
            .Setup(x => x.SubscribeQueueAsync(TopicArn, It.IsAny<ICoreAmazonSQS>(), QueueUrl))
            .ReturnsAsync(SubscriptionArn);

        // act
        _ = await SnsEventVerifier.CreateAsync(
            _mockSqs.Object,
            _mockSns.Object,
            TopicArn,
            "test-messages-topic.fifo",
            TestContext.Current.CancellationToken);

        // assert
        captured.Should().NotBeNull();
        captured!.QueueName.Should().Be("test-messages-topic.fifo");
        captured.Attributes.Should().ContainKey(QueueAttributeName.FifoQueue);
        captured.Attributes[QueueAttributeName.FifoQueue].Should().Be("true");

        _mockSns.Verify(
            x => x.SubscribeQueueAsync(TopicArn, _mockSqs.Object, QueueUrl),
            Times.Once);
    }

    [Fact]
    public async Task CreateAsync_GivenCreateQueueReturnsNullQueueUrl_ThrowsInvalidOperationException()
    {
        // arrange
        _mockSqs
            .Setup(x => x.CreateQueueAsync(It.IsAny<CreateQueueRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CreateQueueResponse { QueueUrl = null });

        Func<Task> act = async () =>
            await SnsEventVerifier.CreateAsync(
                _mockSqs.Object, _mockSns.Object, TopicArn, cancellationToken: TestContext.Current.CancellationToken);

        // act + assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*QueueUrl*");
    }

    [Fact]
    public async Task CreateAsync_GivenSubscribeReturnsNull_ThrowsInvalidOperationException()
    {
        // arrange
        _mockSqs
            .Setup(x => x.CreateQueueAsync(It.IsAny<CreateQueueRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CreateQueueResponse { QueueUrl = QueueUrl });

        _mockSns
            .Setup(x => x.SubscribeQueueAsync(TopicArn, It.IsAny<ICoreAmazonSQS>(), QueueUrl))
            .ReturnsAsync((string)null!);

        Func<Task> act = async () =>
            await SnsEventVerifier.CreateAsync(
                _mockSqs.Object, _mockSns.Object, TopicArn, cancellationToken: TestContext.Current.CancellationToken);

        // act + assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*subscription*");
    }

    [Fact]
    public async Task TryVerifySnsEventPublished_GivenNullVerifyFunction_ThrowsArgumentNullException()
    {
        // arrange
        var verifier = await CreateVerifierAsync();

        // act
        Func<Task> act = async () => await verifier.TryVerifySnsEventPublished<TestEvent>(null!);

        // assert
        await act.Should().ThrowAsync<ArgumentNullException>()
            .Where(ex => ex.ParamName == "verifyFunction");
    }

    [Fact]
    public async Task TryVerifySnsEventPublished_GivenNoMessages_ReturnsFalseAndSetsLastException()
    {
        // arrange
        var verifier = await CreateVerifierAsync();
        _mockSqs
            .Setup(x => x.ReceiveMessageAsync(It.IsAny<ReceiveMessageRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ReceiveMessageResponse { Messages = [] });

        // act
        var found = await verifier.TryVerifySnsEventPublished<TestEvent>(_ => { });

        // assert
        found.Should().BeFalse();
        verifier.LastException.Should().BeOfType<InvalidOperationException>()
            .Which.Message.Should().Contain("No SQS messages");
    }

    [Fact]
    public async Task TryVerifySnsEventPublished_GivenMatchingMessage_ReturnsTrue()
    {
        // arrange
        var verifier = await CreateVerifierAsync();
        var body = SnsEnvelope(new TestEvent { Id = "1", Name = "created" });

        _mockSqs
            .Setup(x => x.ReceiveMessageAsync(It.IsAny<ReceiveMessageRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ReceiveMessageResponse
            {
                Messages = [new Message { Body = body }]
            });

        // act
        var found = await verifier.TryVerifySnsEventPublished<TestEvent>(evt =>
        {
            evt.Id.Should().Be("1");
            evt.Name.Should().Be("created");
        });

        // assert
        found.Should().BeTrue();
        verifier.LastException.Should().BeNull();
    }

    [Fact]
    public async Task TryVerifySnsEventPublished_GivenVerifyFunctionThrows_ReturnsFalseAndCapturesException()
    {
        // arrange
        var verifier = await CreateVerifierAsync();
        var body = SnsEnvelope(new TestEvent { Id = "1", Name = "created" });

        _mockSqs
            .Setup(x => x.ReceiveMessageAsync(It.IsAny<ReceiveMessageRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ReceiveMessageResponse
            {
                Messages = [new Message { Body = body }]
            });

        // act
        var found = await verifier.TryVerifySnsEventPublished<TestEvent>(_ =>
            throw new InvalidOperationException("payload mismatch"));

        // assert
        found.Should().BeFalse();
        verifier.LastException.Should().BeOfType<InvalidOperationException>()
            .Which.Message.Should().Be("payload mismatch");
    }

    [Fact]
    public async Task TryVerifySnsEventPublished_GivenEmptyMessageBody_ReturnsFalseAndSetsLastException()
    {
        // arrange
        var verifier = await CreateVerifierAsync();
        _mockSqs
            .Setup(x => x.ReceiveMessageAsync(It.IsAny<ReceiveMessageRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ReceiveMessageResponse
            {
                Messages = [new Message { Body = "" }]
            });

        // act
        var found = await verifier.TryVerifySnsEventPublished<TestEvent>(_ => { });

        // assert
        found.Should().BeFalse();
        verifier.LastException.Should().BeOfType<InvalidOperationException>()
            .Which.Message.Should().Contain("body");
    }

    [Fact]
    public async Task AssertSnsEventPublished_GivenMatchingMessage_Completes()
    {
        // arrange
        var verifier = await CreateVerifierAsync();
        var body = SnsEnvelope(new TestEvent { Id = "1", Name = "created" });
        _mockSqs
            .Setup(x => x.ReceiveMessageAsync(It.IsAny<ReceiveMessageRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ReceiveMessageResponse
            {
                Messages = [new Message { Body = body }]
            });

        // act
        Func<Task> act = async () => await verifier.AssertSnsEventPublished<TestEvent>(evt =>
        {
            evt.Id.Should().Be("1");
            evt.Name.Should().Be("created");
        });

        // assert
        await act.Should().NotThrowAsync();
        verifier.LastException.Should().BeNull();
    }

    [Fact]
    public async Task AssertSnsEventPublished_GivenNoMessages_ThrowsLastException()
    {
        // arrange
        var verifier = await CreateVerifierAsync();
        _mockSqs
            .Setup(x => x.ReceiveMessageAsync(It.IsAny<ReceiveMessageRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ReceiveMessageResponse { Messages = [] });

        // act
        Func<Task> act = async () => await verifier.AssertSnsEventPublished<TestEvent>(_ => { });

        // assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*No SQS messages*");
    }

    [Fact]
    public async Task AssertSnsEventPublished_GivenVerifyFunctionThrows_RethrowsCapturedException()
    {
        // arrange
        var verifier = await CreateVerifierAsync();
        var body = SnsEnvelope(new TestEvent { Id = "1", Name = "created" });
        _mockSqs
            .Setup(x => x.ReceiveMessageAsync(It.IsAny<ReceiveMessageRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ReceiveMessageResponse
            {
                Messages = [new Message { Body = body }]
            });

        // act
        Func<Task> act = async () => await verifier.AssertSnsEventPublished<TestEvent>(_ =>
            throw new InvalidOperationException("payload mismatch"));

        // assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("payload mismatch");
    }

    [Fact]
    public async Task PurgeQueueMessages_GivenVerifier_PurgesConfiguredQueue()
    {
        // arrange
        var verifier = await CreateVerifierAsync();
        PurgeQueueRequest? captured = null;
        _mockSqs
            .Setup(x => x.PurgeQueueAsync(It.IsAny<PurgeQueueRequest>(), It.IsAny<CancellationToken>()))
            .Callback<PurgeQueueRequest, CancellationToken>((request, _) => captured = request)
            .ReturnsAsync(new PurgeQueueResponse());

        // act
        await verifier.PurgeQueueMessages();

        // assert
        captured.Should().NotBeNull();
        captured!.QueueUrl.Should().Be(QueueUrl);
    }

    [Fact]
    public async Task DisposeAsync_GivenVerifier_UnsubscribesDeletesTopicAndQueue()
    {
        // arrange
        var verifier = await CreateVerifierAsync();
        _mockSns
            .Setup(x => x.UnsubscribeAsync(SubscriptionArn, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Amazon.SimpleNotificationService.Model.UnsubscribeResponse());
        _mockSns
            .Setup(x => x.DeleteTopicAsync(TopicArn, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Amazon.SimpleNotificationService.Model.DeleteTopicResponse());
        _mockSqs
            .Setup(x => x.DeleteQueueAsync(QueueUrl, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DeleteQueueResponse());

        // act
        await verifier.DisposeAsync();

        // assert
        _mockSns.Verify(x => x.UnsubscribeAsync(SubscriptionArn, It.IsAny<CancellationToken>()), Times.Once);
        _mockSns.Verify(x => x.DeleteTopicAsync(TopicArn, It.IsAny<CancellationToken>()), Times.Once);
        _mockSqs.Verify(x => x.DeleteQueueAsync(QueueUrl, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DisposeAsync_GivenAlreadyDisposed_DoesNotTeardownAgain()
    {
        // arrange
        var verifier = await CreateVerifierAsync();
        _mockSns
            .Setup(x => x.UnsubscribeAsync(SubscriptionArn, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Amazon.SimpleNotificationService.Model.UnsubscribeResponse());
        _mockSns
            .Setup(x => x.DeleteTopicAsync(TopicArn, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Amazon.SimpleNotificationService.Model.DeleteTopicResponse());
        _mockSqs
            .Setup(x => x.DeleteQueueAsync(QueueUrl, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DeleteQueueResponse());

        // act
        await verifier.DisposeAsync();
        await verifier.DisposeAsync();

        // assert
        _mockSns.Verify(x => x.UnsubscribeAsync(SubscriptionArn, It.IsAny<CancellationToken>()), Times.Once);
        _mockSns.Verify(x => x.DeleteTopicAsync(TopicArn, It.IsAny<CancellationToken>()), Times.Once);
        _mockSqs.Verify(x => x.DeleteQueueAsync(QueueUrl, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Dispose_GivenVerifier_RunsSameTeardownAsDisposeAsync()
    {
        // arrange
        var verifier = await CreateVerifierAsync();
        _mockSns
            .Setup(x => x.UnsubscribeAsync(SubscriptionArn, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Amazon.SimpleNotificationService.Model.UnsubscribeResponse());
        _mockSns
            .Setup(x => x.DeleteTopicAsync(TopicArn, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Amazon.SimpleNotificationService.Model.DeleteTopicResponse());
        _mockSqs
            .Setup(x => x.DeleteQueueAsync(QueueUrl, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DeleteQueueResponse());

        // act
        verifier.Dispose();

        // assert
        _mockSns.Verify(x => x.UnsubscribeAsync(SubscriptionArn, It.IsAny<CancellationToken>()), Times.Once);
        _mockSns.Verify(x => x.DeleteTopicAsync(TopicArn, It.IsAny<CancellationToken>()), Times.Once);
        _mockSqs.Verify(x => x.DeleteQueueAsync(QueueUrl, It.IsAny<CancellationToken>()), Times.Once);
    }
}
