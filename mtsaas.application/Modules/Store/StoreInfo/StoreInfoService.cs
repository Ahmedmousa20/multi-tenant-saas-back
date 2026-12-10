using Core.Exceptions;
using Core.Models.Store;
using Core.Tenancy;
using Services.Error;

namespace Services.Modules.Store.StoreInfo
{
    public class StoreInfoService : IStoreInfoService
    {
        private readonly ITenantContext _tenantContext;

        public StoreInfoService(ITenantContext tenantContext)
        {
            _tenantContext = tenantContext;
        }

        public StoreInfoModel GetStoreInfo()
        {
            switch (_tenantContext.HostType)
            {
                case HostType.Platform:
                    return new StoreInfoModel { HostType = "platform", IsActive = true };

                case HostType.Tenant:
                    return new StoreInfoModel
                    {
                        HostType = "tenant",
                        BrandName = _tenantContext.BrandName,
                        IsActive = _tenantContext.IsTenantActive
                    };

                default:
                    throw new NotFoundException(ErrorMessages.StoreNotFound);
            }
        }
    }
}
