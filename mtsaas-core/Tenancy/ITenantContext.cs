namespace Core.Tenancy
{
    public enum HostType
    {
        Unknown = 0,
        Platform = 1,
        Tenant = 2
    }

    // The tenant resolved from the request host. One instance per request.
    public interface ITenantContext
    {
        HostType HostType { get; }
        int? TenantId { get; }
        string? Subdomain { get; }
        string? BrandName { get; }
        bool IsTenantActive { get; }
    }
}
