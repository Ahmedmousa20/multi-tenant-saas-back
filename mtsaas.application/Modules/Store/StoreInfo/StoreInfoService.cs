using Core.Exceptions;
using Core.Models.Store;
using Core.Tenancy;
using Services.Error;
using Services.Security;

namespace Services.Modules.Store.StoreInfo
{
    public class StoreInfoService : IStoreInfoService
    {
        private readonly ITenantContext _tenantContext;
        private readonly ICaptchaVerifier _captcha;

        public StoreInfoService(ITenantContext tenantContext, ICaptchaVerifier captcha)
        {
            _tenantContext = tenantContext;
            _captcha = captcha;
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
                        IsActive = _tenantContext.IsTenantActive,
                        CaptchaSiteKey = _captcha.SiteKey
                    };

                default:
                    throw new NotFoundException(ErrorMessages.StoreNotFound);
            }
        }
    }
}
