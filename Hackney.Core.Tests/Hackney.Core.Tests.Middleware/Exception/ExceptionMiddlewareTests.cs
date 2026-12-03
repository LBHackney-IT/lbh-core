using AwesomeAssertions;
using Hackney.Core.Middleware;
using Hackney.Core.Middleware.Exception;
using Hackney.Core.Testing.Shared;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;
using Moq;
using System.Diagnostics;
using Xunit;

namespace Hackney.Core.Tests.Middleware.Exception;

public class ExceptionMiddlewareTests
{
    private readonly string _traceId = Guid.NewGuid().ToString();
    private readonly string _correlationId = Guid.NewGuid().ToString();
    private const int DEFAULTERRORCODE = 500;
    private const string DEFAULTERRORMESSAGE = "Internal Server Error.";

    private readonly HttpContext _httpContext;
    private readonly Mock<IExceptionHandlerFeature> _mockExHandlerFeature;
    private readonly Mock<ILogger> _mockLogger;

    public ExceptionMiddlewareTests()
    {
        _httpContext = new DefaultHttpContext();
        _httpContext.TraceIdentifier = _traceId;
        _httpContext.Request.Headers.Append(HeaderConstants.CorrelationId, new StringValues(_correlationId));
        _httpContext.Response.Body = new MemoryStream();
        _httpContext.Response.StatusCode = DEFAULTERRORCODE;

        _mockExHandlerFeature = new Mock<IExceptionHandlerFeature>();
        _httpContext.Features.Set(_mockExHandlerFeature.Object);

        _mockLogger = new Mock<ILogger>();
    }

    private async Task VerifyResponse(string resultMessage = DEFAULTERRORMESSAGE, int statusCode = DEFAULTERRORCODE)
    {
        _httpContext.Response.ContentType.Should().Be("application/json");

        var expected = new ExceptionResult(resultMessage, _traceId, _correlationId, statusCode).ToString();
        _httpContext.Response.Body.Position = 0;
        using var streamReader = new StreamReader(_httpContext.Response.Body);
        string actual = await streamReader.ReadToEndAsync(TestContext.Current.CancellationToken);
        expected.Should().Be(actual);
    }

    [Fact]
    public async Task HandleExceptions_WritesDefaultErrorResponse_WhenNoExceptionHandlerFeaturePresent()
    {
        // arrange
        _httpContext.Features.Set<IExceptionHandlerFeature>(null!);

        // act
        await ExceptionMiddlewareExtensions.HandleExceptions(_httpContext, _mockLogger.Object)
;

        // assert
        await VerifyResponse();
    }

    [Fact]
    public async Task HandleExceptions_WritesDefaultErrorResponseAndLogsError_WhenFeatureHasNoException()
    {
        // act
        await ExceptionMiddlewareExtensions.HandleExceptions(_httpContext, _mockLogger.Object)
;

        // assert
        await VerifyResponse();
        _mockLogger.VerifyExact(LogLevel.Error, "Request failed.", Times.Once());
    }

    [Fact]
    public async Task HandleExceptions_WritesExceptionMessageAndLogsError_WhenFeatureHasException()
    {
        // arrange
        var exMessage = "This is an exception";
        var exception = new System.Exception(exMessage);
        _mockExHandlerFeature.SetupGet(x => x.Error).Returns(exception);

        // act
        await ExceptionMiddlewareExtensions.HandleExceptions(_httpContext, _mockLogger.Object)
;

        // assert
        await VerifyResponse(exMessage);
        _mockLogger.VerifyContains(LogLevel.Error, "Request failed.", Times.Once());
    }

    private ApplicationBuilder CreateExceptionHandlerApp(DiagnosticListener diagnosticListener)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMetrics();
        services.AddSingleton(diagnosticListener);

        var app = new ApplicationBuilder(services.BuildServiceProvider());
        app.UseCustomExceptionHandler(_mockLogger.Object);
        return app;
    }

    [Fact]
    public async Task UseCustomExceptionHandler_WritesErrorResponseAndLogsError_WhenPipelineThrows()
    {
        // arrange
        using var diagnosticListener = new DiagnosticListener("Test");
        var app = CreateExceptionHandlerApp(diagnosticListener);

        // Register a terminal middleware that throws when the pipeline executes.
        var exMessage = "Unhandled pipeline exception";
        app.Run(_ => throw new InvalidOperationException(exMessage));

        RequestDelegate requestPipeline = app.Build();

        var httpContext = new DefaultHttpContext
        {
            TraceIdentifier = _traceId
        };
        httpContext.Request.Headers.Append(HeaderConstants.CorrelationId, new StringValues(_correlationId));
        httpContext.Response.Body = new MemoryStream();

        // act
        await requestPipeline(httpContext);

        // assert
        httpContext.Response.StatusCode.Should().Be(DEFAULTERRORCODE);
        httpContext.Response.ContentType.Should().Be("application/json");
        httpContext.Response.Body.Position = 0;

        using var reader = new StreamReader(httpContext.Response.Body);
        var actual = await reader.ReadToEndAsync(TestContext.Current.CancellationToken);
        var expected = new ExceptionResult(exMessage, _traceId, _correlationId, DEFAULTERRORCODE).ToString();
        actual.Should().Be(expected);
        _mockLogger.VerifyContains(LogLevel.Error, "Request failed.", Times.Once());
    }

    [Fact]
    public async Task UseCustomExceptionHandler_PassesThrough_WhenPipelineDoesNotThrow()
    {
        // arrange
        using var diagnosticListener = new DiagnosticListener("Test");
        var app = CreateExceptionHandlerApp(diagnosticListener);

        // Register a terminal middleware that succeeds without throwing.
        var terminalCalled = false;
        app.Run(_ =>
        {
            terminalCalled = true;
            return Task.CompletedTask;
        });

        RequestDelegate requestPipeline = app.Build();
        var httpContext = new DefaultHttpContext();

        // act
        await requestPipeline(httpContext);

        // assert
        terminalCalled.Should().BeTrue();
        httpContext.Response.StatusCode.Should().Be(200);

        _mockLogger.Verify(x => x.Log(
            LogLevel.Error,
            It.IsAny<EventId>(),
            It.IsAny<It.IsAnyType>(),
            It.IsAny<System.Exception>(),
            It.IsAny<Func<It.IsAnyType, System.Exception?, string>>()), Times.Never);
    }

    [Fact]
    public void UseCustomExceptionHandler_ThrowsArgumentNullException_WhenAppIsNull()
    {
        // arrange
        IApplicationBuilder app = null!;

        // act
        Action act = () => app.UseCustomExceptionHandler(_mockLogger.Object);

        // assert
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void UseCustomExceptionHandlerWithoutLogger_ThrowsArgumentNullException_WhenAppIsNull()
    {
        // arrange
        IApplicationBuilder app = null!;

        // act
        Action act = () => app.UseCustomExceptionHandler();

        // assert
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public async Task UseCustomExceptionHandlerWithoutLogger_ResolvesLoggerFromDIAndWritesErrorResponse_WhenPipelineThrows()
    {
        // arrange
        var mockLoggerFactory = new Mock<ILoggerFactory>();
        mockLoggerFactory.Setup(x => x.CreateLogger(It.IsAny<string>())).Returns(_mockLogger.Object);

        using var diagnosticListener = new DiagnosticListener("Test");

        var services = new ServiceCollection();
        services.AddSingleton(mockLoggerFactory.Object);
        services.AddMetrics();
        services.AddSingleton(diagnosticListener);

        var serviceProvider = services.BuildServiceProvider();

        var app = new ApplicationBuilder(serviceProvider);
        app.UseCustomExceptionHandler();

        var exMessage = "Unhandled DI pipeline exception";
        app.Run(_ => throw new InvalidOperationException(exMessage));

        RequestDelegate requestPipeline = app.Build();

        var httpContext = new DefaultHttpContext
        {
            TraceIdentifier = _traceId,
            RequestServices = serviceProvider
        };
        httpContext.Request.Headers.Append(HeaderConstants.CorrelationId, new StringValues(_correlationId));
        httpContext.Response.Body = new MemoryStream();

        // act
        await requestPipeline(httpContext);

        // assert
        httpContext.Response.StatusCode.Should().Be(DEFAULTERRORCODE);
        httpContext.Response.ContentType.Should().Be("application/json");
        httpContext.Response.Body.Position = 0;

        using var reader = new StreamReader(httpContext.Response.Body);

        var actual = await reader.ReadToEndAsync(TestContext.Current.CancellationToken);
        var expected = new ExceptionResult(exMessage, _traceId, _correlationId, DEFAULTERRORCODE).ToString();

        actual.Should().Be(expected);
        _mockLogger.VerifyContains(LogLevel.Error, "Request failed.", Times.Once());
    }

    [Fact]
    public void UseCustomExceptionHandler_ThrowsArgumentNullException_WhenLoggerIsNull()
    {
        // arrange
        var services = new ServiceCollection().BuildServiceProvider();
        var app = new ApplicationBuilder(services);

        // act
        Action act = () => app.UseCustomExceptionHandler(null!);

        // assert
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public async Task HandleExceptions_ThrowsArgumentNullException_WhenContextIsNull()
    {
        // arrange & act
        Func<Task> act = () => ExceptionMiddlewareExtensions.HandleExceptions(null!, _mockLogger.Object);

        // assert
        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task HandleExceptions_ThrowsArgumentNullException_WhenLoggerIsNull()
    {
        // arrange & act
        Func<Task> act = () => ExceptionMiddlewareExtensions.HandleExceptions(_httpContext, null!);

        // assert
        await act.Should().ThrowAsync<ArgumentNullException>();
    }
}
