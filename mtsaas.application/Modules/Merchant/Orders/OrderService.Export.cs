using Core.Entities.Merchant;
using Core.Exceptions;
using Core.FilterParamsModels.Merchant;
using Services.Error;
using Services.Helper;

namespace Services.Modules.Merchant.Orders
{
    // The orders page's Excel file: the orders that match its tab, search and filters (all pages),
    // newest first: who ordered, where to ship, what and for how much.
    public partial class OrderService
    {
        // An Excel sheet this large is no longer useful (and keeps the request short)
        private const int ExportLimit = 10_000;

        private static readonly string[] HeadersAr =
            ["اسم العميل", "رقم الهاتف", "المحافظة", "المدينة", "العنوان", "المنتج", "عدد القطع", "إجمالي السعر (ج.م)"];

        private static readonly string[] HeadersEn =
            ["Customer", "Phone", "Governorate", "City", "Address", "Product", "Pieces", "Total price (EGP)"];

        private static readonly double[] ColumnWidths = [24, 15, 14, 16, 40, 36, 10, 17];

        public async Task<byte[]> ExportAsync(OrderFilterParams model, string? language)
        {
            try
            {
                if (model == null)
                    throw new BusinessValidationException(ErrorMessages.InvalidInput);

                var arabic = !string.Equals(language, "en", StringComparison.OrdinalIgnoreCase);
                var filter = BuildFilter(model);
                // Sorted and limited in the database; no paging: every order that matches the filter, up to the limit
                var (orders, _) = await _repository.GetPagedAsync(filter, nameof(Order.CreatedAt), descending: true, pageNumber: 1, pageSize: ExportLimit, o => o.Lines);

                var rows = orders.Select(order => (IReadOnlyList<object?>)new object?[]
                {
                    order.CustomerName,
                    order.Phone,
                    order.Governorate,
                    order.City,
                    order.Address,
                    string.Join("\n", order.Lines.OrderBy(line => line.Id).Select(line => line.VariantName == null ? line.ProductName : $"{line.ProductName} ({line.VariantName})")),
                    order.Lines.Sum(line => line.Quantity),
                    order.TotalAmount,
                });

                return XlsxWriter.Write(arabic ? "الطلبات" : "Orders", arabic ? HeadersAr : HeadersEn, rows, ColumnWidths, rightToLeft: arabic);
            }
            catch (CustomException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new ExternalServiceException(ErrorMessages.ServiceUnavailable, ex);
            }
        }
    }
}
