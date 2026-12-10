namespace Core.FilterParamsModels.Merchant
{
    public class CategoryFilterParams : BaseFilterParams
    {
        public string? Name { get; set; }
        public bool? IsActive { get; set; }
    }
}
