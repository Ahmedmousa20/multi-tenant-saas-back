using System.Net;

namespace Core.Exceptions
{
    public class NotFoundException : CustomException
    {
        public override HttpStatusCode StatusCode => HttpStatusCode.NotFound;

        public NotFoundException(string messageKey) : base(messageKey) { }
        public NotFoundException(string messageKey, Exception innerException) : base(messageKey, innerException) { }
    }
}
