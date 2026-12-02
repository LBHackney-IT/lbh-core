using FluentAssertions;
using Hackney.Core.Middleware;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Builder.Internal;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Xunit;

namespace Hackney.Core.Tests.Middleware;

/// <summary>
/// In ASP.NET Core, incoming HTTP request bodies are forward-only (non-seekable) streams by default,
/// meaning they can only be read once. <see cref="BodyRewindMiddleware"/> calls <c>EnableBuffering()</c>
/// so downstream middleware and controllers can rewind and read the request body multiple times.
/// </summary>
public class BodyRewindTests
{
    private static DefaultHttpContext CreateContextWithNonSeekableBody(string content)
    {
        var httpContext = new DefaultHttpContext();
        // A regular MemoryStream is already seekable (CanSeek == true), which would make it
        // impossible to tell whether EnableBuffering() actually replaced it with a buffered stream.
        // NonSeekableMemoryStream simulates a real ASP.NET Core network request stream.
        httpContext.Request.Body = new NonSeekableMemoryStream(Encoding.UTF8.GetBytes(content));
        return httpContext;
    }

    [Fact]
    public async Task Invoke_EnablesBufferingAndCallsNext()
    {
        // arrange
        var bodyContent = "{\"hello\":\"world\"}";
        var httpContext = CreateContextWithNonSeekableBody(bodyContent);
        string? firstRead = null;
        string? secondRead = null;
        var nextCalled = false;

        // Simulates the next middleware or controller in the pipeline reading the body twice.
        RequestDelegate next = async ctx =>
        {
            nextCalled = true;
            ctx.Request.Body.CanSeek.Should().BeTrue();

            // leaveOpen: true prevents StreamReader from closing the request stream after the first read.
            using (var reader = new StreamReader(ctx.Request.Body, Encoding.UTF8, leaveOpen: true))
            {
                firstRead = await reader.ReadToEndAsync().ConfigureAwait(false);
            }

            // Rewind to the start of the buffered stream — this would throw on a non-seekable stream.
            ctx.Request.Body.Position = 0;

            using (var reader = new StreamReader(ctx.Request.Body, Encoding.UTF8, leaveOpen: true))
            {
                secondRead = await reader.ReadToEndAsync().ConfigureAwait(false);
            }
        };

        var middleware = new BodyRewindMiddleware(next);
        // Prove Request.Body starts as non-seekable. BodyRewindMiddleware calls EnableBuffering(),
        // which replaces Request.Body with a seekable buffering stream.
        httpContext.Request.Body.CanSeek.Should().BeFalse();

        // act
        await middleware.Invoke(httpContext).ConfigureAwait(false);

        // assert
        nextCalled.Should().BeTrue();
        firstRead.Should().Be(bodyContent);
        secondRead.Should().Be(bodyContent);
    }

    [Fact]
    public void Constructor_ThrowsArgumentNullException_WhenNextIsNull()
    {
        // arrange & act
        Action act = () => _ = new BodyRewindMiddleware(null!);

        // assert
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public async Task Invoke_ThrowsArgumentNullException_WhenContextIsNull()
    {
        // arrange
        var middleware = new BodyRewindMiddleware(_ => Task.CompletedTask);

        // act
        Func<Task> act = () => middleware.Invoke(null!);

        // assert
        await act.Should().ThrowAsync<ArgumentNullException>().ConfigureAwait(false);
    }

    [Fact]
    public void EnableRequestBodyRewind_ThrowsArgumentNullException_WhenAppIsNull()
    {
        // arrange
        IApplicationBuilder app = null!;

        // act
        Action act = () => app.EnableRequestBodyRewind();

        // assert
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public async Task EnableRequestBodyRewind_RegistersMiddleware()
    {
        // arrange
        var services = new ServiceCollection().BuildServiceProvider();
        var app = new ApplicationBuilder(services);
        var canSeekInNext = false;

        app.EnableRequestBodyRewind();
        // Registers a terminal middleware (end of the request pipeline) to inspect whether
        // BodyRewindMiddleware made the request body seekable. This does not execute the pipeline yet.
        app.Run(ctx =>
        {
            canSeekInNext = ctx.Request.Body.CanSeek;
            return Task.CompletedTask;
        });

        RequestDelegate requestPipeline = app.Build();
        var httpContext = CreateContextWithNonSeekableBody("test");
        // Prove Request.Body starts as non-seekable. Registered middleware calls EnableBuffering(),
        // which replaces Request.Body with a seekable buffering stream.
        httpContext.Request.Body.CanSeek.Should().BeFalse();

        // act
        await requestPipeline(httpContext).ConfigureAwait(false);

        // assert
        canSeekInNext.Should().BeTrue();
    }

    /// <summary>
    /// MemoryStream subclass that reports <see cref="CanSeek"/> as <c>false</c> to mimic a real
    /// forward-only ASP.NET Core HTTP request stream before <c>EnableBuffering()</c> is called.
    /// </summary>
    private sealed class NonSeekableMemoryStream : MemoryStream
    {
        public NonSeekableMemoryStream(byte[] buffer) : base(buffer) { }

        public override bool CanSeek => false;
    }
}
