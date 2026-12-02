using System.Text.Json;
using System.Text.Json.Serialization;

namespace Hackney.Core.Middleware.Exception
{
    public class ExceptionResult
    {
        public const int DefaultStatusCode = 500;

        private static readonly JsonSerializerOptions _options = new()
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        public ExceptionResult(string message, string traceId, string? correlationId, int statusCode = DefaultStatusCode)
        {
            ArgumentNullException.ThrowIfNull(message);
            ArgumentNullException.ThrowIfNull(traceId);

            Message = message;
            TraceId = traceId;
            CorrelationId = correlationId;
            StatusCode = statusCode;
        }

        public string Message { get; private set; }
        public string TraceId { get; private set; }
        public string? CorrelationId { get; private set; }
        public int StatusCode { get; private set; }

        public override string ToString()
        {
            return JsonSerializer.Serialize(this, _options);
        }
    }
}
