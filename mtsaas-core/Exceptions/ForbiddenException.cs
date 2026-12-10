using System.Net;

namespace Core.Exceptions
{
    // Forbidden access exceptions
    public class ForbiddenException : CustomException
    {
        public override HttpStatusCode StatusCode => HttpStatusCode.Forbidden;

        public ForbiddenException(string messageKey) : base(messageKey) { }
        public ForbiddenException(string messageKey, Exception innerException) : base(messageKey, innerException) { }
    }
}
