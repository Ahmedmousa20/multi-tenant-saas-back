using System.Net;

namespace Core.Exceptions
{
    // Base custom exception class.
    // The message is an i18n key that the front end translates (COMMON.<messageKey>).
    public abstract class CustomException : Exception
    {
        public abstract HttpStatusCode StatusCode { get; }

        protected CustomException(string messageKey) : base(messageKey) { }
        protected CustomException(string messageKey, Exception innerException) : base(messageKey, innerException) { }
    }
}
