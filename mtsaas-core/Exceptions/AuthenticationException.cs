using System.Net;

namespace Core.Exceptions
{
    public class AuthenticationException : CustomException
    {
        public override HttpStatusCode StatusCode => HttpStatusCode.Unauthorized;

        public AuthenticationException(string messageKey) : base(messageKey) { }
        public AuthenticationException(string messageKey, Exception innerException) : base(messageKey, innerException) { }
    }
}
