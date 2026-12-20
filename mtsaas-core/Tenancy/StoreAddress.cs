namespace Core.Tenancy
{
    // The shape of a storefront address: https://<domain>/store/<slug>.
    // Change PathPrefix here (and STORE_PATH_PREFIX in the front end, src/utils/store-url.ts) to rename it.
    public static class StoreAddress
    {
        public const string PathPrefix = "store";
    }
}
