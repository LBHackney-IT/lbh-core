using FluentAssertions;
using Hackney.Core.Middleware.Exception;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using System;
using Xunit;

namespace Hackney.Core.Tests.Middleware.Exception
{
    public class ExceptionResultTests
    {
        private readonly string _errorMessage = "This is some error message";
        private readonly string _traceId = Guid.NewGuid().ToString();
        private readonly string _correlationId = Guid.NewGuid().ToString();

        [Fact]
        public void Constructor_SetsDefaultStatusCode_WhenStatusCodeIsOmitted()
        {
            // arrange & act
            var exceptionResult = new ExceptionResult(_errorMessage, _traceId, _correlationId);

            // assert
            exceptionResult.CorrelationId.Should().Be(_correlationId);
            exceptionResult.Message.Should().Be(_errorMessage);
            exceptionResult.StatusCode.Should().Be(ExceptionResult.DefaultStatusCode);
            exceptionResult.TraceId.Should().Be(_traceId);
        }

        [Theory]
        [InlineData(200)]
        [InlineData(404)]
        public void Constructor_SetsStatusCode_WhenStatusCodeIsProvided(int statusCode)
        {
            // arrange & act
            var exceptionResult = new ExceptionResult(_errorMessage, _traceId, _correlationId, statusCode);

            // assert
            exceptionResult.CorrelationId.Should().Be(_correlationId);
            exceptionResult.Message.Should().Be(_errorMessage);
            exceptionResult.StatusCode.Should().Be(statusCode);
            exceptionResult.TraceId.Should().Be(_traceId);
        }

        [Fact]
        public void ToString_SerializesToCamelCaseJson()
        {
            // arrange
            var exceptionResult = new ExceptionResult(_errorMessage, _traceId, _correlationId);
            var settings = new JsonSerializerSettings()
            {
                NullValueHandling = NullValueHandling.Ignore,
                ContractResolver = new CamelCasePropertyNamesContractResolver()
            };

            // act
            var asJson = exceptionResult.ToString();

            // assert
            exceptionResult.Should().BeEquivalentTo(JsonConvert.DeserializeObject<ExceptionResult>(asJson, settings));
        }

        [Fact]
        public void Constructor_ThrowsArgumentNullException_WhenMessageIsNull()
        {
            // arrange & act
            Action act = () => _ = new ExceptionResult(null!, _traceId, _correlationId);

            // assert
            act.Should().Throw<ArgumentNullException>();
        }

        [Fact]
        public void Constructor_ThrowsArgumentNullException_WhenTraceIdIsNull()
        {
            // arrange & act
            Action act = () => _ = new ExceptionResult(_errorMessage, null!, _correlationId);

            // assert
            act.Should().Throw<ArgumentNullException>();
        }
    }
}
