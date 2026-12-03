using AwesomeAssertions;
using Hackney.Core.JWT;
using Hackney.Core.Middleware;
using Hackney.Core.Middleware.Logging;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;
using Microsoft.Net.Http.Headers;
using Moq;
using Xunit;

namespace Hackney.Core.Tests.Middleware.Logging;

public class LoggingScopeMiddlewareTests
{
    private readonly string _correlationId = Guid.NewGuid().ToString();
    private const string AuthHeader = "Bearer test-jwt-token";
    private const string Email = "someone@test.com";
    private const string LegacyTokenId = "legacy-token-123";
    private const string CognitoClientId = "cognito-client-456";

    private readonly HttpContext _httpContext;
    private readonly Mock<ITokenFactory> _mockTokenFactory;
    private readonly Mock<ILogger<LoggingScopeMiddleware>> _mockLogger;

    public LoggingScopeMiddlewareTests()
    {
        _httpContext = new DefaultHttpContext();
        _httpContext.Request.Headers.Append(HeaderConstants.CorrelationId, new StringValues(_correlationId));
        _httpContext.Request.Headers.Append(HeaderNames.Authorization, new StringValues(AuthHeader));

        _mockTokenFactory = new Mock<ITokenFactory>();
        _mockTokenFactory.Setup(x => x.IdentifyHackneyToken(AuthHeader)).Returns(HackneyTokenType.User);
        _mockTokenFactory.Setup(x => x.DecodeStandardToken(AuthHeader)).Returns(new Token
        {
            Sub = "sub-1",
            Groups = [],
            Email = Email,
            Name = "Test User"
        });

        _mockLogger = new Mock<ILogger<LoggingScopeMiddleware>>();
    }

    [Fact]
    public async Task InvokeAsync_BeginsLoggingScopeWithUserEmail_WhenTokenIsUser()
    {
        // arrange
        var middleware = new LoggingScopeMiddleware(_ => Task.CompletedTask);

        // act
        await middleware.InvokeAsync(_httpContext, _mockTokenFactory.Object, _mockLogger.Object);

        // assert
        var expectedState = $"CorrelationId: {_correlationId}; CallerIdentity: {Email}";
        _mockLogger.Verify(x => x.BeginScope(It.Is<object>(y => y.ToString() == expectedState)), Times.Once());
    }

    [Fact]
    public async Task InvokeAsync_SanitizesNewlinesInCorrelationIdAndCallerIdentity()
    {
        // arrange
        _httpContext.Request.Headers[HeaderConstants.CorrelationId] = "corr\r\n-injected";
        _mockTokenFactory.Setup(x => x.DecodeStandardToken(AuthHeader)).Returns(new Token
        {
            Sub = "sub-1",
            Groups = [],
            Email = "user\r\n@test.com",
            Name = "Test User"
        });
        var middleware = new LoggingScopeMiddleware(_ => Task.CompletedTask);

        // act
        await middleware.InvokeAsync(_httpContext, _mockTokenFactory.Object, _mockLogger.Object);

        // assert
        var expectedState = "CorrelationId: corr-injected; CallerIdentity: user@test.com";
        _mockLogger.Verify(x => x.BeginScope(It.Is<object>(y => y.ToString() == expectedState)), Times.Once());
    }

    [Fact]
    public async Task InvokeAsync_BeginsLoggingScopeWithTokenId_WhenTokenIsLegacyMachine()
    {
        // arrange
        _mockTokenFactory.Setup(x => x.IdentifyHackneyToken(AuthHeader)).Returns(HackneyTokenType.MachineLegacy);
        _mockTokenFactory.Setup(x => x.Decode<LegacyMachineToken>(AuthHeader)).Returns(new LegacyMachineToken
        {
            Id = LegacyTokenId,
            ConsumerName = "legacy-service",
            ConsumerType = "api"
        });
        var middleware = new LoggingScopeMiddleware(_ => Task.CompletedTask);

        // act
        await middleware.InvokeAsync(_httpContext, _mockTokenFactory.Object, _mockLogger.Object);

        // assert
        var expectedState = $"CorrelationId: {_correlationId}; CallerIdentity: {LegacyTokenId}";
        _mockLogger.Verify(x => x.BeginScope(It.Is<object>(y => y.ToString() == expectedState)), Times.Once());
    }

    [Fact]
    public async Task InvokeAsync_BeginsLoggingScopeWithClientId_WhenTokenIsCognitoM2M()
    {
        // arrange
        _mockTokenFactory.Setup(x => x.IdentifyHackneyToken(AuthHeader)).Returns(HackneyTokenType.CognitoM2M);
        _mockTokenFactory.Setup(x => x.DecodeCognitoM2MToken(AuthHeader)).Returns(new CognitoM2MToken
        {
            ClientId = CognitoClientId,
            Scopes = []
        });
        var middleware = new LoggingScopeMiddleware(_ => Task.CompletedTask);

        // act
        await middleware.InvokeAsync(_httpContext, _mockTokenFactory.Object, _mockLogger.Object);

        // assert
        var expectedState = $"CorrelationId: {_correlationId}; CallerIdentity: {CognitoClientId}";
        _mockLogger.Verify(x => x.BeginScope(It.Is<object>(y => y.ToString() == expectedState)), Times.Once());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task InvokeAsync_BeginsLoggingScopeWithNullIdentity_WhenAuthorizationHeaderIsMissingOrWhitespace(string? headerValue)
    {
        // arrange
        _httpContext.Request.Headers.Remove(HeaderNames.Authorization);
        if (headerValue is not null)
            _httpContext.Request.Headers.Append(HeaderNames.Authorization, new StringValues(headerValue));
        var middleware = new LoggingScopeMiddleware(_ => Task.CompletedTask);

        // act
        await middleware.InvokeAsync(_httpContext, _mockTokenFactory.Object, _mockLogger.Object);

        // assert
        var expectedState = $"CorrelationId: {_correlationId}; CallerIdentity: (null)";
        _mockLogger.Verify(x => x.BeginScope(It.Is<object>(y => y.ToString() == expectedState)), Times.Once());
        _mockTokenFactory.Verify(x => x.IdentifyHackneyToken(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task InvokeAsync_BeginsLoggingScopeWithNullIdentity_WhenTokenTypeIsUnknown()
    {
        // arrange
        _mockTokenFactory.Setup(x => x.IdentifyHackneyToken(AuthHeader)).Returns(HackneyTokenType.Unknown);
        var middleware = new LoggingScopeMiddleware(_ => Task.CompletedTask);

        // act
        await middleware.InvokeAsync(_httpContext, _mockTokenFactory.Object, _mockLogger.Object);

        // assert
        var expectedState = $"CorrelationId: {_correlationId}; CallerIdentity: (null)";
        _mockLogger.Verify(x => x.BeginScope(It.Is<object>(y => y.ToString() == expectedState)), Times.Once());
    }

    [Theory]
    [InlineData(HackneyTokenType.User)]
    [InlineData(HackneyTokenType.MachineLegacy)]
    [InlineData(HackneyTokenType.CognitoM2M)]
    public async Task InvokeAsync_BeginsLoggingScopeWithNullIdentity_WhenTokenCannotBeDecoded(HackneyTokenType tokenType)
    {
        // arrange
        _mockTokenFactory.Setup(x => x.IdentifyHackneyToken(AuthHeader)).Returns(tokenType);
        _mockTokenFactory.Setup(x => x.DecodeStandardToken(AuthHeader)).Returns((Token?)null);
        _mockTokenFactory.Setup(x => x.Decode<LegacyMachineToken>(AuthHeader)).Returns((LegacyMachineToken?)null);
        _mockTokenFactory.Setup(x => x.DecodeCognitoM2MToken(AuthHeader)).Returns((CognitoM2MToken?)null);
        var middleware = new LoggingScopeMiddleware(_ => Task.CompletedTask);

        // act
        await middleware.InvokeAsync(_httpContext, _mockTokenFactory.Object, _mockLogger.Object);

        // assert
        var expectedState = $"CorrelationId: {_correlationId}; CallerIdentity: (null)";
        _mockLogger.Verify(x => x.BeginScope(It.Is<object>(y => y.ToString() == expectedState)), Times.Once());
    }

    [Fact]
    public async Task InvokeAsync_CallsNextDelegate()
    {
        // arrange
        var requestDelegateCalled = false;
        RequestDelegate next = _ =>
        {
            requestDelegateCalled = true;
            return Task.CompletedTask;
        };
        var middleware = new LoggingScopeMiddleware(next);
        var httpContext = new DefaultHttpContext();

        // act
        await middleware.InvokeAsync(httpContext, _mockTokenFactory.Object, _mockLogger.Object);

        // assert
        requestDelegateCalled.Should().BeTrue();
    }

    [Fact]
    public async Task UseLoggingScope_RegistersMiddleware()
    {
        // arrange
        var services = new ServiceCollection();
        services.AddSingleton(_mockTokenFactory.Object);
        services.AddSingleton(_mockLogger.Object);
        var serviceProvider = services.BuildServiceProvider();

        var app = new ApplicationBuilder(serviceProvider);
        app.UseLoggingScope();
        // Registers a no-op terminal middleware at the end of the pipeline (does not execute it yet).
        app.Run(_ => Task.CompletedTask);
        RequestDelegate requestPipeline = app.Build();

        _httpContext.RequestServices = serviceProvider;

        // act
        await requestPipeline(_httpContext);

        // assert
        var expectedState = $"CorrelationId: {_correlationId}; CallerIdentity: {Email}";
        _mockLogger.Verify(x => x.BeginScope(It.Is<object>(y => y.ToString() == expectedState)), Times.Once());
    }

    [Fact]
    public async Task InvokeAsync_ThrowsArgumentNullException_WhenContextIsNull()
    {
        // arrange
        var middleware = new LoggingScopeMiddleware(_ => Task.CompletedTask);

        // act
        Func<Task> act = () => middleware.InvokeAsync(null!, _mockTokenFactory.Object, _mockLogger.Object);

        // assert
        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task InvokeAsync_ThrowsArgumentNullException_WhenTokenFactoryIsNull()
    {
        // arrange
        var middleware = new LoggingScopeMiddleware(_ => Task.CompletedTask);

        // act
        Func<Task> act = () => middleware.InvokeAsync(_httpContext, null!, _mockLogger.Object);

        // assert
        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task InvokeAsync_ThrowsArgumentNullException_WhenLoggerIsNull()
    {
        // arrange
        var middleware = new LoggingScopeMiddleware(_ => Task.CompletedTask);

        // act
        Func<Task> act = () => middleware.InvokeAsync(_httpContext, _mockTokenFactory.Object, null!);

        // assert
        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public void Constructor_ThrowsArgumentNullException_WhenNextIsNull()
    {
        // arrange & act
        Action act = () => _ = new LoggingScopeMiddleware(null!);

        // assert
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void UseLoggingScope_ThrowsArgumentNullException_WhenBuilderIsNull()
    {
        // arrange
        IApplicationBuilder builder = null!;

        // act
        Action act = () => builder.UseLoggingScope();

        // assert
        act.Should().Throw<ArgumentNullException>();
    }
}
