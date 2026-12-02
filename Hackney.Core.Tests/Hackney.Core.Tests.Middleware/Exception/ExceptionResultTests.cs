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
            var sut = new ExceptionResult(_errorMessage, _traceId, _correlationId);

            // assert
            sut.CorrelationId.Should().Be(_correlationId);
            sut.Message.Should().Be(_errorMessage);
            sut.StatusCode.Should().Be(ExceptionResult.DefaultStatusCode);
            sut.TraceId.Should().Be(_traceId);
        }

        [Theory]
        [InlineData(200)]
        [InlineData(404)]
        public void Constructor_SetsStatusCode_WhenStatusCodeIsProvided(int statusCode)
        {
            // arrange & act
            var sut = new ExceptionResult(_errorMessage, _traceId, _correlationId, statusCode);

            // assert
            sut.CorrelationId.Should().Be(_correlationId);
            sut.Message.Should().Be(_errorMessage);
            sut.StatusCode.Should().Be(statusCode);
            sut.TraceId.Should().Be(_traceId);
        }

        [Fact]
        public void ToString_SerializesToCamelCaseJson()
        {
            // arrange
            var sut = new ExceptionResult(_errorMessage, _traceId, _correlationId);
            var settings = new JsonSerializerSettings()
            {
                NullValueHandling = NullValueHandling.Ignore,
                ContractResolver = new CamelCasePropertyNamesContractResolver()
            };

            // act
            var asJson = sut.ToString();

            // assert
            sut.Should().BeEquivalentTo(JsonConvert.DeserializeObject<ExceptionResult>(asJson, settings));
        }
    }
}
