using AutoMapper;
using Core.Constants;
using Core.Entities.Merchant;
using Core.Exceptions;
using Core.FilterParamsModels.Merchant;
using Core.Models.Merchant;
using Infrastructure.Interfaces.Merchant;
using Services.Error;
using Services.Generic;
using Services.Helper;
using System.Linq.Expressions;

namespace Services.Modules.Merchant.Orders
{
    public partial class OrderService : GenericService<Order, OrderModel, IOrderRepository, OrderFilterParams>, IOrderService
    {
        private readonly IProductRepository _productRepository;
        private readonly IAppClock _clock;

        public OrderService(
            IOrderRepository repository,
            IMapper mapper,
            IProductRepository productRepository,
            IAppClock clock) : base(repository, mapper)
        {
            _productRepository = productRepository;
            _clock = clock;
        }

        public override async Task<OrderModel> GetByIdAsync(int id)
        {
            try
            {
                if (id <= 0)
                    throw new BusinessValidationException(ErrorMessages.InvalidId);

                var entity = await _repository.GetWithLinesAsync(id, includeComments: true);

                if (entity == null)
                    throw new NotFoundException(ErrorMessages.NotFound);

                return ConvertToDto(entity);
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

        public async Task<DashboardModel> GetDashboardAsync()
        {
            try
            {
                var today = _clock.Today;
                var filter = AddDateRange(null, today, today);

                return new DashboardModel
                {
                    TodayOrdersCount = await _repository.CountAsync(filter)
                };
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

        public async Task<OrderReportModel> GetReportAsync(OrderReportFilterModel model)
        {
            try
            {
                if (model == null)
                    throw new BusinessValidationException(ErrorMessages.InvalidInput);

                ValidateRange(model.DateFrom, model.DateTo);

                var filter = AddDateRange(null, model.DateFrom, model.DateTo);

                if (model.CategoryId != null)
                {
                    var categoryId = model.CategoryId.Value;
                    Expression<Func<Order, bool>> categoryFilter = o => o.Lines.Any(line => line.Product!.CategoryId == categoryId);
                    filter = filter == null ? categoryFilter : filter.AndAlso(categoryFilter);
                }

                return new OrderReportModel
                {
                    OrdersCount = await _repository.CountAsync(filter)
                };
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

        #region Overrides

        protected override Expression<Func<Order, object>>[] GetPagingIncludes()
        {
            return new Expression<Func<Order, object>>[] { o => o.Lines };
        }

        protected override Expression<Func<Order, bool>>? BuildFilter(OrderFilterParams model)
        {
            ValidateRange(model.DateFrom, model.DateTo);
            ValidateRange(model.FollowUpFrom, model.FollowUpTo);
            var filter = (Expression<Func<Order, bool>>)(_ => true);

            if (!string.IsNullOrWhiteSpace(model.Search))
            {
                var query = TextHelper.ToLatinDigits(model.Search.Trim()).ToLowerInvariant();
                var phone = TextHelper.NormalizeEgyptianPhone(query);
                var isInvoice = int.TryParse(query.TrimStart('#'), out var invoice);
                var hasPhone = phone.Length > 0;
                filter = filter.AndAlso(order => (isInvoice && order.OrderNumber == invoice)
                    || order.CustomerName.ToLower().Contains(query) || (hasPhone && order.Phone.Contains(phone)));
            }

            if (model.OrderNumber is int number)
                filter = filter.AndAlso(order => order.OrderNumber == number);
            if (model.ProductId is int productId)
                filter = filter.AndAlso(order => order.Lines.Any(line => line.ProductId == productId));
            if (model.FollowUpFrom is DateOnly followUpFrom)
                filter = filter.AndAlso(order => order.FollowUpDate >= followUpFrom);
            if (model.FollowUpTo is DateOnly followUpTo)
                filter = filter.AndAlso(order => order.FollowUpDate <= followUpTo);
            if (model.ShippingWeekday is int weekday)
            {
                if (weekday is < 0 or > 6)
                    throw new BusinessValidationException(ErrorMessages.InvalidInput);
                filter = filter.AndAlso(order => order.ShippingDay == (DayOfWeek)weekday);
            }
            if (model.ShippingDate is DateOnly shipped)
            {
                ValidateRange(shipped, shipped);
                var start = _clock.StartOfDayUtc(shipped);
                var end = _clock.StartOfDayUtc(shipped.AddDays(1));
                filter = filter.AndAlso(order => order.ShippedAt >= start && order.ShippedAt < end);
            }

            var name = model.CustomerName?.Trim().ToLowerInvariant();
            var address = model.Address?.Trim().ToLowerInvariant();
            var phoneFilter = TextHelper.NormalizeEgyptianPhone(model.Phone ?? "");
            var status = model.Status?.Trim().ToLowerInvariant();
            var governorate = model.Governorate?.Trim();
            if (!string.IsNullOrEmpty(name))
                filter = filter.AndAlso(order => order.CustomerName.ToLower().Contains(name));
            if (!string.IsNullOrEmpty(address))
                filter = filter.AndAlso(order => order.Address.ToLower().Contains(address) || order.City.ToLower().Contains(address));
            if (!string.IsNullOrEmpty(phoneFilter))
                filter = filter.AndAlso(order => order.Phone.Contains(phoneFilter));
            if (!string.IsNullOrEmpty(status))
                filter = filter.AndAlso(order => order.Status == status);
            if (!string.IsNullOrEmpty(governorate))
                filter = filter.AndAlso(order => order.Governorate == governorate);

            var today = _clock.Today;
            return model.TodayOnly == true
                ? AddDateRange(filter, today, today)
                : AddDateRange(filter, model.DateFrom, model.DateTo);
        }

        #endregion

        #region Private Helper Methods

        private static void ValidateRange(DateOnly? from, DateOnly? to)
        {
            if (from > to || to == DateOnly.MaxValue)
                throw new BusinessValidationException(ErrorMessages.OrderReportInvalidRange);
        }

        // created_at is stored in UTC. A day of the filter is a day of the configured time zone:
        // from 00:00 of dateFrom up to (not including) 00:00 of the day after dateTo.
        private Expression<Func<Order, bool>>? AddDateRange(Expression<Func<Order, bool>>? filter, DateOnly? dateFrom, DateOnly? dateTo)
        {
            if (dateFrom != null)
            {
                var fromUtc = _clock.StartOfDayUtc(dateFrom.Value);
                Expression<Func<Order, bool>> fromFilter = o => o.CreatedAt >= fromUtc;
                filter = filter == null ? fromFilter : filter.AndAlso(fromFilter);
            }

            if (dateTo != null)
            {
                var toUtc = _clock.StartOfDayUtc(dateTo.Value.AddDays(1));
                Expression<Func<Order, bool>> toFilter = o => o.CreatedAt < toUtc;
                filter = filter == null ? toFilter : filter.AndAlso(toFilter);
            }

            return filter;
        }

        #endregion
    }
}
