namespace Services.Tenancy
{
    public interface ITenantResolver
    {
        // Fills the tenant context of the current request from the request host.
        Task ResolveAsync(string host);

        // Shared admin host: the store of the signed-in user. False when the tenant no longer exists.
        Task<bool> UseUserTenantAsync(int tenantId);
    }
}
