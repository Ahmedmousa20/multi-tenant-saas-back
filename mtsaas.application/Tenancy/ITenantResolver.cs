namespace Services.Tenancy
{
    public interface ITenantResolver
    {
        // Fills the tenant context of the current request from the request host.
        Task ResolveAsync(string host);
    }
}
