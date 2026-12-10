namespace Services.Modules.Store.StorePages
{
    public interface IStorePageService
    {
        // The HTML of the product page (/p/{id}): the Angular index.html with the product's
        // Open Graph tags added, so a shared link shows the product name, image and price.
        // baseUrl is the public address of the store, for example https://brand1.example.com
        Task<string> GetProductPageAsync(int id, string baseUrl);
    }
}
