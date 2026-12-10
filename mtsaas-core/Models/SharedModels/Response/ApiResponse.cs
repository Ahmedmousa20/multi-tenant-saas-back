namespace Core.SharedModels.Response
{
    // The single response envelope of the API: { data, error }.
    // Property names are serialized in snake_case by the global JSON naming policy.
    public class ApiResponse<T>
    {
        public T? Data { get; set; }

        public ErrorInfo? Error { get; set; }

        public static ApiResponse<T> Success(T data) => new ApiResponse<T> { Data = data };

        public static ApiResponse<T> Fail(string messageKey, string? defaultMessage = null, Dictionary<string, string[]>? details = null) =>
            new ApiResponse<T>
            {
                Error = new ErrorInfo
                {
                    MessageKey = messageKey,
                    Message = defaultMessage ?? messageKey,
                    Details = details
                }
            };
    }
}
