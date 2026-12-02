using FluentAssertions;
using Hackney.Core.Middleware;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;
using Moq;
using System;
using Xunit;

namespace Hackney.Core.Tests.Middleware
{
    public class HttpHeadersExtensionsTests
    {
        private const string KEY = "someHeaderKey";
        private const string VALUE = "some value";

        private readonly Mock<IHeaderDictionary> _mockHeaders = new Mock<IHeaderDictionary>();

        private delegate void TryGetValueCallback(string key, out StringValues value);

        private void SetupTryGetValue(bool returns, StringValues value = default)
        {
            StringValues outVal;
            _mockHeaders.Setup(x => x.TryGetValue(KEY, out outVal))
                .Callback(new TryGetValueCallback((string _, out StringValues y) => y = value))
                .Returns(returns);
        }

        [Fact]
        public void GetHeaderValue_ThrowsArgumentNullException_WhenHeadersIsNull()
        {
            // arrange & act
            Func<string?> func = () => HttpHeadersExtensions.GetHeaderValue(null!, KEY);

            // assert
            func.Should().Throw<ArgumentNullException>();
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void GetHeaderValue_ThrowsArgumentNullException_WhenKeyIsNullOrEmpty(string? key)
        {
            // arrange & act
            Func<string?> func = () => _mockHeaders.Object.GetHeaderValue(key!);

            // assert
            func.Should().Throw<ArgumentNullException>();
        }

        [Fact]
        public void GetHeaderValue_ReturnsNull_WhenKeyIsNotFound()
        {
            // arrange
            SetupTryGetValue(returns: false);

            // act
            var result = _mockHeaders.Object.GetHeaderValue(KEY);

            // assert
            result.Should().BeNull();
        }

        [Fact]
        public void GetHeaderValue_ReturnsNull_WhenHeaderValueIsNull()
        {
            // arrange
            SetupTryGetValue(returns: true);

            // act
            var result = _mockHeaders.Object.GetHeaderValue(KEY);

            // assert
            result.Should().BeNull();
        }

        [Fact]
        public void GetHeaderValue_ReturnsEmptyString_WhenHeaderValueIsEmpty()
        {
            // arrange
            SetupTryGetValue(returns: true, new StringValues(""));

            // act
            var result = _mockHeaders.Object.GetHeaderValue(KEY);

            // assert
            result.Should().Be(string.Empty);
        }

        [Fact]
        public void GetHeaderValue_ReturnsValue_WhenHeaderHasSingleValue()
        {
            // arrange
            SetupTryGetValue(returns: true, new StringValues(VALUE));

            // act
            var result = _mockHeaders.Object.GetHeaderValue(KEY);

            // assert
            result.Should().Be(VALUE);
        }

        [Fact]
        public void GetHeaderValue_ReturnsFirstValue_WhenHeaderHasMultipleValues()
        {
            // arrange
            SetupTryGetValue(returns: true, new StringValues(new[] { VALUE, "val 2", "val 3" }));

            // act
            var result = _mockHeaders.Object.GetHeaderValue(KEY);

            // assert
            result.Should().Be(VALUE);
        }
    }
}
