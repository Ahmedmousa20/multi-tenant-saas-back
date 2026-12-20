namespace Core.FilterParamsModels.Merchant
{
    public class CategoryFilterParams : BaseFilterParams
    {
        public string? Name { get; set; }
        public bool? IsActive { get; set; }

        // The sub categories of one main category
        public int? ParentId { get; set; }

        // true: main categories only (no parent)
        public bool? MainOnly { get; set; }
    }
}
