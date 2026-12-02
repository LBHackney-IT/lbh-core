using System.Threading.Tasks;
using FluentAssertions;
using Hackney.Core.Middleware;
using Hackney.Core.Middleware.CorrelationId;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Builder.Internal;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Hackney.Core.Tests.Middleware.CorrelationId
{
    public class CorrelationIdMiddlewareTests
    {
        private static (DefaultHttpContext Context, DummyResponseFeature Feature, RequestDelegate Next) CreateContextWithResponseFeature()
        {
            var feature = new DummyResponseFeature();
            var httpContext = new DefaultHttpContext();
            httpContext.Features.Set<IHttpResponseFeature>(feature);
            RequestDelegate next = async _ => await feature.InvokeCallBack().ConfigureAwait(false);
            return (httpContext, feature, next);
        }

        [Fact]
        public async Task InvokeAsync_PreservesCorrelationId_WhenHeaderAlreadyExists()
        {
            // arrange
            var sut = new CorrelationIdMiddleware(null);
            var httpContext = new DefaultHttpContext();
            var headerValue = "123";
            httpContext.Request.Headers.Add(HeaderConstants.CorrelationId, headerValue);

            // act
            await sut.InvokeAsync(httpContext).ConfigureAwait(false);

            // assert
            httpContext.Request.Headers[HeaderConstants.CorrelationId].Should().BeEquivalentTo(headerValue);
        }

        [Fact]
        public async Task InvokeAsync_AddsCorrelationId_WhenHeaderIsMissing()
        {
            // arrange
            var sut = new CorrelationIdMiddleware(null);
            var httpContext = new DefaultHttpContext();

            // act
            await sut.InvokeAsync(httpContext).ConfigureAwait(false);

            // assert
            httpContext.Request.Headers[HeaderConstants.CorrelationId].Should().HaveCountGreaterThan(0);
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
            var sut = new CorrelationIdMiddleware(next);
            var httpContext = new DefaultHttpContext();

            // act
            await sut.InvokeAsync(httpContext).ConfigureAwait(false);

            // assert
            requestDelegateCalled.Should().BeTrue();
        }

        [Fact]
        public async Task InvokeAsync_AddsCorrelationIdToResponse_WhenResponseHeaderIsMissing()
        {
            // arrange
            var (httpContext, _, next) = CreateContextWithResponseFeature();
            var sut = new CorrelationIdMiddleware(next);

            // act
            await sut.InvokeAsync(httpContext).ConfigureAwait(false);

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
            httpContext.Response.Headers.Add(HeaderConstants.CorrelationId, existingResponseCorrelationId);
            var sut = new CorrelationIdMiddleware(next);

            // act
            await sut.InvokeAsync(httpContext).ConfigureAwait(false);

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
            app.Run(_ => Task.CompletedTask);
            var httpContext = new DefaultHttpContext();

            // act
            await app.Build()(httpContext).ConfigureAwait(false);

            // assert
            httpContext.Request.Headers[HeaderConstants.CorrelationId].Should().HaveCountGreaterThan(0);
        }
    }
}
