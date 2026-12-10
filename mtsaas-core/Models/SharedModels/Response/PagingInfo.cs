namespace Core.SharedModels.Response
{
    public class PagingInfo
    {
        public int CurrentPage { get; set; }

        public int PageSize { get; set; }

        public int TotalPages { get; set; }

        public int TotalItems { get; set; }
    }
}
