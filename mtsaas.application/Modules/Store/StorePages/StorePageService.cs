using Core.Exceptions;
using Core.Models.Store;
using Core.Tenancy;
using Microsoft.AspNetCore.Hosting;
using Services.Modules.Store.StoreProducts;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Services.Modules.Store.StorePages
{
    // Facebook, WhatsApp and the other link previews do not run JavaScript: they read the meta tags of the
    // HTML the server returns. So the product page is answered here with the tags already inside index.html;
    // the browser of a real customer then starts the Angular application from the same HTML as usual.
    public class StorePageService : IStorePageService
    {
        private const string IndexFileName = "index.html";
        private const int DescriptionMaxLength = 200;

        private static readonly Regex TitleRegex = new Regex("<title>.*?</title>", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);
        private static readonly Regex WhitespaceRegex = new Regex("\\s+", RegexOptions.Compiled);

        private readonly IStoreProductService _storeProductService;
        private readonly ITenantContext _tenantContext;
        private readonly IWebHostEnvironment _environment;

        public StorePageService(
            IStoreProductService storeProductService,
            ITenantContext tenantContext,
            IWebHostEnvironment environment)
        {
            _storeProductService = storeProductService;
            _tenantContext = tenantContext;
            _environment = environment;
        }

        public async Task<string> GetProductPageAsync(int id, string origin)
        {
            var indexHtml = await ReadIndexHtml();

            StoreProductModel? product = null;
            try
            {
                product = await _storeProductService.GetProductAsync(id);
            }
            catch (CustomException)
            {
                // Unknown product, unknown store or suspended store: the plain page is returned
                // and the Angular application shows the right message.
            }

            var tags = product == null ? string.Empty : BuildTags(product, origin.TrimEnd('/'));

            // The Angular build is not in wwwroot (development with "ng serve"): a small page with the same
            // tags, so the result can still be checked with curl or the Facebook sharing debugger.
            if (indexHtml == null)
                return $"<!doctype html>\n<html lang=\"ar\" dir=\"rtl\">\n<head>\n<meta charset=\"utf-8\">\n{tags}</head>\n<body></body>\n</html>\n";

            if (tags.Length == 0)
                return indexHtml;

            var html = TitleRegex.Replace(indexHtml, string.Empty, 1);
            var headEnd = html.IndexOf("</head>", StringComparison.OrdinalIgnoreCase);

            return headEnd < 0 ? html : html.Insert(headEnd, tags);
        }

        #region Private Helper Methods

        private async Task<string?> ReadIndexHtml()
        {
            var file = _environment.WebRootFileProvider.GetFileInfo(IndexFileName);
            if (!file.Exists) return null;

            using var stream = file.CreateReadStream();
            using var reader = new StreamReader(stream, Encoding.UTF8);
            return await reader.ReadToEndAsync();
        }

        // Every value is HTML-encoded: product names and descriptions are free text typed by the merchant.
        private string BuildTags(StoreProductModel product, string origin)
        {
            // The store lives under /{StoreAddress.PathPrefix}/{slug} of the site; images come from R2 (full address) or from the site root (/uploads/...)
            var storeUrl = $"{origin}/{StoreAddress.PathPrefix}/{Uri.EscapeDataString(_tenantContext.Subdomain ?? string.Empty)}";
            var brandName = _tenantContext.BrandName ?? string.Empty;
            var price = product.Price.ToString("0.00", CultureInfo.InvariantCulture);
            var description = BuildDescription(product, price);
            var title = brandName.Length == 0 ? product.Name : $"{product.Name} | {brandName}";

            var builder = new StringBuilder();
            builder.Append("<title>").Append(Encode(title)).Append("</title>\n");
            AppendMeta(builder, "name", "description", description);
            AppendMeta(builder, "property", "og:type", "product");
            AppendMeta(builder, "property", "og:site_name", brandName);
            AppendMeta(builder, "property", "og:title", product.Name);
            AppendMeta(builder, "property", "og:description", description);
            AppendMeta(builder, "property", "og:url", $"{storeUrl}/p/{product.Id}");
            AppendMeta(builder, "property", "og:locale", "ar_AR");
            if (!string.IsNullOrEmpty(product.ImageUrl))
            {
                // Link previews need the full address of the image
                // (R2 images already have one; local images are under /uploads of this site)
                var imageUrl = Uri.IsWellFormedUriString(product.ImageUrl, UriKind.Absolute) ? product.ImageUrl : origin + product.ImageUrl;
                AppendMeta(builder, "property", "og:image", imageUrl);
                AppendMeta(builder, "name", "twitter:card", "summary_large_image");
            }
            AppendMeta(builder, "property", "product:price:amount", price);
            AppendMeta(builder, "property", "product:price:currency", "EGP");

            return builder.ToString();
        }

        private static string BuildDescription(StoreProductModel product, string price)
        {
            var priceText = $"{price} ج.م";

            if (string.IsNullOrWhiteSpace(product.Description))
                return priceText;

            var text = WhitespaceRegex.Replace(product.Description, " ").Trim();
            if (text.Length > DescriptionMaxLength)
                text = text.Substring(0, DescriptionMaxLength).TrimEnd() + "…";

            return $"{priceText} — {text}";
        }

        private static void AppendMeta(StringBuilder builder, string attribute, string key, string content)
        {
            if (string.IsNullOrEmpty(content)) return;

            builder.Append("<meta ").Append(attribute).Append("=\"").Append(key)
                .Append("\" content=\"").Append(Encode(content)).Append("\">\n");
        }

        private static string Encode(string value)
        {
            return WebUtility.HtmlEncode(value);
        }

        #endregion
    }
}
