using Core.Entities.Platform;

namespace Infrastructure.Interfaces.Platform
{
    public interface ITenantRepository : IGenericRepository<Tenant>
    {
        Task<Tenant?> GetBySubdomainAsync(string subdomain);
    }
}
