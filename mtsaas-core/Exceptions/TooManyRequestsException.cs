using System.Net;

namespace Core.Exceptions
{
    // The caller sent too many requests (429): too many orders from one phone, a locked login, ...
    public class TooManyRequestsException : CustomException
    {
        public override HttpStatusCode StatusCode => HttpStatusCode.TooManyRequests;

        public TooManyRequestsException(string messageKey) : base(messageKey) { }
    }
}
