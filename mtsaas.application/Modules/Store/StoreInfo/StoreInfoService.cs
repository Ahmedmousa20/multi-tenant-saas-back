using Core.Exceptions;
using Core.Models.Store;
using Core.Tenancy;
using Services.Error;
using Services.Modules.Merchant.StoreSettings;
using Services.Security;

namespace Services.Modules.Store.StoreInfo
{
    public class StoreInfoService : IStoreInfoService
    {
        private readonly ITenantContext _tenantContext;
        private readonly ICaptchaVerifier _captcha;
        private readonly IStoreSettingsService _storeSettings;

        public StoreInfoService(ITenantContext tenantContext, ICaptchaVerifier captcha, IStoreSettingsService storeSettings)
        {
            _tenantContext = tenantContext;
            _captcha = captcha;
            _storeSettings = storeSettings;
        }

        public async Task<StoreInfoModel> GetStoreInfoAsync()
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
                        CaptchaSiteKey = _captcha.SiteKey,
                        HeroImageUrl = await _storeSettings.GetHeroImageUrlAsync()
                    };

                default:
                    throw new NotFoundException(ErrorMessages.StoreNotFound);
            }
        }
    }
}
