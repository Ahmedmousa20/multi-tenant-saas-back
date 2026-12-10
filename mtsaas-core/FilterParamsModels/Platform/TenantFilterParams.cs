namespace Core.FilterParamsModels.Platform
{
    public class TenantFilterParams : BaseFilterParams
    {
        public string? BrandName { get; set; }
        public string? Subdomain { get; set; }
        public bool? IsActive { get; set; }

        // true: overdue tenants only, false: paid tenants only
        public bool? IsOverdue { get; set; }
    }
}
