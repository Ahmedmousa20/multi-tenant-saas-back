using Core.Models.Store;

namespace Services.Modules.Store.StoreInfo
{
    public interface IStoreInfoService
    {
        Task<StoreInfoModel> GetStoreInfoAsync();
    }
}
