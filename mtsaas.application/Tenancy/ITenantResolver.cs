namespace Services.Tenancy
{
    public interface ITenantResolver
    {
        // The one place that decides which tenant a request belongs to. Fills the tenant context from:
        // 1) storeSlug: the store named by the address (/store/{slug}) or by the "X-Store" header the storefront sends
        // 2) the request host: the platform (admin) host, or <slug>.<base domain> when subdomain storefronts are on
        Task ResolveAsync(string host, string? storeSlug);

        // Shared admin host: the store of the signed-in user. False when the tenant no longer exists.
        Task<bool> UseUserTenantAsync(int tenantId);
    }
}
