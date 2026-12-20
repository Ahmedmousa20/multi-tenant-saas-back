namespace Services.Modules.Store.StorePages
{
    public interface IStorePageService
    {
        // The HTML of the product page (/store/{store}/p/{id}): the Angular index.html with the product's
        // Open Graph tags added, so a shared link shows the product name, image and price.
        // origin is the public address of the site, for example https://example.com
        Task<string> GetProductPageAsync(int id, string origin);
    }
}
