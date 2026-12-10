using Core.Entities.Platform;
using Infrastructure.Interfaces.Platform;
using Infrastructure.Persistence.Data;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Repository.Platform
{
    public class TenantRepository(ApplicationDBContext context) : GenericRepository<Tenant>(context), ITenantRepository
    {
        public async Task<Tenant?> GetBySubdomainAsync(string subdomain)
        {
            return await Context.Tenants.AsNoTracking().FirstOrDefaultAsync(t => t.Subdomain == subdomain);
        }
    }
}
