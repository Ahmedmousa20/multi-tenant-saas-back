namespace Core.SharedModels.Response
{
    public class PaginatedResult<T>
    {
        public List<T>? List { get; set; }

        public PagingInfo? PaginationInfo { get; set; }
    }
}
