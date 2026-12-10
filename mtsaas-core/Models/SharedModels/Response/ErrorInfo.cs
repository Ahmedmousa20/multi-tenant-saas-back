namespace Core.SharedModels.Response
{
    public class ErrorInfo
    {
        /// <summary>
        /// An i18n key that the front end can use to look up a localized string.
        /// </summary>
        public string MessageKey { get; set; } = string.Empty;

        /// <summary>
        /// (Optional) A default/fallback English message, primarily for debugging.
        /// The front end can ignore this or display it if translation is missing.
        /// </summary>
        public string Message { get; set; } = string.Empty;

        /// <summary>
        /// (Optional) Additional details, e.g. validation-specific fields or parameter names.
        /// </summary>
        public IDictionary<string, string[]>? Details { get; set; }
    }
}
