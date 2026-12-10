using System.Net;

namespace Core.Exceptions
{
    // Business logic validation exceptions
    public class BusinessValidationException : CustomException
    {
        public override HttpStatusCode StatusCode => HttpStatusCode.BadRequest;

        public BusinessValidationException(string messageKey) : base(messageKey) { }
        public BusinessValidationException(string messageKey, Exception innerException) : base(messageKey, innerException) { }
    }
}
