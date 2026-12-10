using System.Net;

namespace Core.Exceptions
{
    public class ExternalServiceException : CustomException
    {
        public override HttpStatusCode StatusCode => HttpStatusCode.BadGateway;

        public ExternalServiceException(string messageKey) : base(messageKey) { }
        public ExternalServiceException(string messageKey, Exception innerException) : base(messageKey, innerException) { }
    }
}
