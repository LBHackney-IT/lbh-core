using AwesomeAssertions;
using Hackney.Core.Middleware;
using Hackney.Core.Middleware.CorrelationId;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Hackney.Core.Tests.Middleware.CorrelationId;

public class CorrelationIdMiddlewareTests
{
    private static (DefaultHttpContext Context, DummyResponseFeature Feature, RequestDelegate Next) CreateContextWithResponseFeature()
    {
        var feature = new DummyResponseFeature();
        var httpContext = new DefaultHttpContext();
        httpContext.Features.Set<IHttpResponseFeature>(feature);
        RequestDelegate next = async _ => await feature.InvokeCallBack();
        return (httpContext, feature, next);
    }

    [Fact]
    public async Task InvokeAsync_PreservesCorrelationId_WhenHeaderAlreadyExists()
    {
        // arrange
        var middleware = new CorrelationIdMiddleware(_ => Task.CompletedTask);
        var httpContext = new DefaultHttpContext();
        var headerValue = "123";
        httpContext.Request.Headers.Append(HeaderConstants.CorrelationId, headerValue);

        // act
        await middleware.InvokeAsync(httpContext);

        // assert
        httpContext.Request.Headers[HeaderConstants.CorrelationId].Should().BeEquivalentTo(headerValue);
    }

    [Fact]
    public async Task InvokeAsync_AddsCorrelationId_WhenHeaderIsMissing()
    {
        // arrange
        var middleware = new CorrelationIdMiddleware(_ => Task.CompletedTask);
        var httpContext = new DefaultHttpContext();

        // act
        await middleware.InvokeAsync(httpContext);

        // assert
        httpContext.Request.Headers[HeaderConstants.CorrelationId].Should().HaveCountGreaterThan(0);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task InvokeAsync_ReplacesCorrelationId_WhenHeaderIsEmptyOrWhitespace(string blankHeaderValue)
    {
        // arrange
        var middleware = new CorrelationIdMiddleware(_ => Task.CompletedTask);
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Headers.Append(HeaderConstants.CorrelationId, blankHeaderValue);

        // act
        await middleware.InvokeAsync(httpContext);

        // assert
        var correlationId = httpContext.Request.Headers[HeaderConstants.CorrelationId].ToString();
        Guid.TryParse(correlationId, out _).Should().BeTrue();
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
        var middleware = new CorrelationIdMiddleware(next);
        var httpContext = new DefaultHttpContext();

        // act
        await middleware.InvokeAsync(httpContext);

        // assert
        requestDelegateCalled.Should().BeTrue();
    }

    [Fact]
    public async Task InvokeAsync_AddsCorrelationIdToResponse_WhenResponseHeaderIsMissing()
    {
        // arrange
        var (httpContext, _, next) = CreateContextWithResponseFeature();
        var middleware = new CorrelationIdMiddleware(next);

        // act
        await middleware.InvokeAsync(httpContext);

        // assert
        var response = httpContext.Response;
        response.Headers[HeaderConstants.CorrelationId].Should().HaveCountGreaterThan(0);
    }

    [Fact]
    public async Task InvokeAsync_PreservesResponseCorrelationId_WhenResponseHeaderAlreadyExists()
    {
        // arrange
        var existingResponseCorrelationId = "existing-response-id";
        var (httpContext, _, next) = CreateContextWithResponseFeature();
        httpContext.Response.Headers.Append(HeaderConstants.CorrelationId, existingResponseCorrelationId);
        var middleware = new CorrelationIdMiddleware(next);

        // act
        await middleware.InvokeAsync(httpContext);

        // assert
        httpContext.Response.Headers[HeaderConstants.CorrelationId].ToString().Should().Be(existingResponseCorrelationId);
    }

    [Fact]
    public async Task UseCorrelationId_RegistersMiddleware()
    {
        // arrange
        var services = new ServiceCollection().BuildServiceProvider();
        var app = new ApplicationBuilder(services);
        app.UseCorrelationId();
        // Registers a no-op terminal middleware at the end of the pipeline (does not execute it yet).
        app.Run(_ => Task.CompletedTask);

        RequestDelegate requestPipeline = app.Build();
        var httpContext = new DefaultHttpContext();

        // act
        await requestPipeline(httpContext);

        // assert
        httpContext.Request.Headers[HeaderConstants.CorrelationId].Should().HaveCountGreaterThan(0);
    }

    [Fact]
    public async Task InvokeAsync_ThrowsArgumentNullException_WhenContextIsNull()
    {
        // arrange
        var middleware = new CorrelationIdMiddleware(_ => Task.CompletedTask);

        // act
        Func<Task> act = () => middleware.InvokeAsync(null!);

        // assert
        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public void Constructor_ThrowsArgumentNullException_WhenNextIsNull()
    {
        // arrange & act
        Action act = () => _ = new CorrelationIdMiddleware(null!);

        // assert
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void UseCorrelationId_ThrowsArgumentNullException_WhenBuilderIsNull()
    {
        // arrange
        IApplicationBuilder builder = null!;

        // act
        Action act = () => builder.UseCorrelationId();

        // assert
        act.Should().Throw<ArgumentNullException>();
    }
}
