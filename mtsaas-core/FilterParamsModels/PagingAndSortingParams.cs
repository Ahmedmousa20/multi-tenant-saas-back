using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;

namespace Core.FilterParamsModels
{
    // Query string: ?page_number=1&page_size=10&order_by=brand_name&sort_dir=desc
    public class PagingAndSortingParams
    {
        [FromQuery(Name = "page_number")]
        [Range(1, int.MaxValue, ErrorMessage = "Page number must be greater than 0")]
        public int PageNumber { get; set; } = 1;

        [FromQuery(Name = "page_size")]
        [Range(1, int.MaxValue, ErrorMessage = "Page size must be greater than 0")]
        public int PageSize { get; set; } = 10;

        [FromQuery(Name = "order_by")]
        public string? OrderBy { get; set; }

        [FromQuery(Name = "sort_dir")]
        public string? SortDir { get; set; }
    }
}
