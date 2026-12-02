using FluentAssertions;
using Hackney.Core.JWT;
using Hackney.Core.Middleware;
using Hackney.Core.Middleware.Logging;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Builder.Internal;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;
using Moq;
using System;
using System.Threading.Tasks;
using Xunit;

namespace Hackney.Core.Tests.Middleware.Logging
{
    public class LoggingScopeMiddlewareTests
    {
        private readonly string _correlationId = Guid.NewGuid().ToString();
        private const string Email = "someone@test.com";
        private readonly Token _token;

        private readonly HttpContext _httpContext;
        private readonly Mock<ITokenFactory> _mockTokenFactory;
        private readonly Mock<ILogger<LoggingScopeMiddleware>> _mockLogger;

        public LoggingScopeMiddlewareTests()
        {
            _httpContext = new DefaultHttpContext();
            _httpContext.Request.Headers.Add(HeaderConstants.CorrelationId, new StringValues(_correlationId));

            _mockTokenFactory = new Mock<ITokenFactory>();
            _token = new Token() { Email = Email };
            _mockTokenFactory.Setup(x => x.Create(_httpContext.Request.Headers, ITokenFactory.DefaultHeaderName)).Returns(_token);

            _mockLogger = new Mock<ILogger<LoggingScopeMiddleware>>();
        }

        [Theory]
        [InlineData(null)]
        [InlineData(Email)]
        public async Task InvokeAsync_BeginsLoggingScopeWithCorrelationIdAndEmail(string? email)
        {
            // arrange
            _token.Email = email;
            var middleware = new LoggingScopeMiddleware(null);

            // act
            await middleware.InvokeAsync(_httpContext, _mockTokenFactory.Object, _mockLogger.Object).ConfigureAwait(false);

            // assert
            var expectedState = $"CorrelationId: {_correlationId}; UserEmail: {email ?? "(null)"}";
            _mockLogger.Verify(x => x.BeginScope(It.Is<object>(y => y.ToString() == expectedState)), Times.Once());
        }

        [Fact]
        public async Task InvokeAsync_BeginsLoggingScopeWithNullEmail_WhenNoTokenIsReturned()
        {
            // arrange
            _mockTokenFactory.Setup(x => x.Create(_httpContext.Request.Headers, ITokenFactory.DefaultHeaderName)).Returns((Token)null!);
            var middleware = new LoggingScopeMiddleware(null);

            // act
            await middleware.InvokeAsync(_httpContext, _mockTokenFactory.Object, _mockLogger.Object).ConfigureAwait(false);

            // assert
            var expectedState = $"CorrelationId: {_correlationId}; UserEmail: (null)";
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
            await middleware.InvokeAsync(httpContext, _mockTokenFactory.Object, _mockLogger.Object).ConfigureAwait(false);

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
            app.UseLoggingScope(); // register
            // Registers a no-op terminal middleware at the end of the pipeline (does not execute it yet).
            app.Run(_ => Task.CompletedTask);

            RequestDelegate requestPipeline = app.Build();

            _httpContext.RequestServices = serviceProvider;

            // act
            await requestPipeline(_httpContext).ConfigureAwait(false);

            // assert
            var expectedState = $"CorrelationId: {_correlationId}; UserEmail: {Email}";
            _mockLogger.Verify(x => x.BeginScope(It.Is<object>(y => y.ToString() == expectedState)), Times.Once());
        }

        [Fact]
        public async Task InvokeAsync_ThrowsArgumentNullException_WhenContextIsNull()
        {
            // arrange
            var middleware = new LoggingScopeMiddleware(null);

            // act
            Func<Task> act = () => middleware.InvokeAsync(null!, _mockTokenFactory.Object, _mockLogger.Object);

            // assert
            await act.Should().ThrowAsync<ArgumentNullException>().ConfigureAwait(false);
        }

        [Fact]
        public async Task InvokeAsync_ThrowsArgumentNullException_WhenTokenFactoryIsNull()
        {
            // arrange
            var middleware = new LoggingScopeMiddleware(null);

            // act
            Func<Task> act = () => middleware.InvokeAsync(_httpContext, null!, _mockLogger.Object);

            // assert
            await act.Should().ThrowAsync<ArgumentNullException>().ConfigureAwait(false);
        }

        [Fact]
        public async Task InvokeAsync_ThrowsArgumentNullException_WhenLoggerIsNull()
        {
            // arrange
            var middleware = new LoggingScopeMiddleware(null);

            // act
            Func<Task> act = () => middleware.InvokeAsync(_httpContext, _mockTokenFactory.Object, null!);

            // assert
            await act.Should().ThrowAsync<ArgumentNullException>().ConfigureAwait(false);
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
}
