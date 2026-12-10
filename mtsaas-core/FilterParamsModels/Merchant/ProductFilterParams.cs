namespace Core.FilterParamsModels.Merchant
{
    public class ProductFilterParams : BaseFilterParams
    {
        public string? Name { get; set; }
        public int? CategoryId { get; set; }
        public bool? IsActive { get; set; }
    }
}
