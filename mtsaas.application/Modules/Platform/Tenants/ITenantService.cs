using Core.Entities.Platform;
using Core.FilterParamsModels.Platform;
using Core.Models.Platform;
using Services.Generic;

namespace Services.Modules.Platform.Tenants
{
    public interface ITenantService : IGenericService<Tenant, TenantModel, TenantFilterParams>
    {
        // Suspends a tenant (unpaid subscription) or restores it. No data is deleted.
        Task<TenantModel> SetStatusAsync(int id, bool isActive);
    }
}
