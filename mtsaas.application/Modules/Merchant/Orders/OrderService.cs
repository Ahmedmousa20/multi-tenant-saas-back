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
    public class OrderService : GenericService<Order, OrderModel, IOrderRepository, OrderFilterParams>, IOrderService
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

                var entity = await _repository.GetWithLinesAsync(id);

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

        // Status rules:
        //  - any status can be changed to any other status, except a delivered order:
        //    it can only become returned or cancelled.
        // Stock rules:
        //  - becoming delivered takes the ordered quantities out of the stock (once: StockDeducted);
        //  - leaving delivered (returned / cancelled) puts them back;
        //  - returned or cancelled without a delivery does not touch the stock.
        // The stock may become negative: the merchant is allowed to deliver before updating the stock.
        public async Task<OrderModel> ChangeStatusAsync(int id, string status)
        {
            try
            {
                if (id <= 0)
                    throw new BusinessValidationException(ErrorMessages.InvalidId);

                var newStatus = (status ?? string.Empty).Trim().ToLowerInvariant();
                if (!OrderStatuses.All.Contains(newStatus))
                    throw new BusinessValidationException(ErrorMessages.OrderInvalidStatus);

                var order = await _repository.GetWithLinesAsync(id);
                if (order == null)
                    throw new NotFoundException(ErrorMessages.NotFound);

                if (order.Status == newStatus)
                    return ConvertToDto(order);

                if (order.Status == OrderStatuses.Delivered
                    && newStatus != OrderStatuses.Returned
                    && newStatus != OrderStatuses.Cancelled)
                    throw new BusinessValidationException(ErrorMessages.OrderDeliveredStatusLocked);

                await _repository.BeginTransactionAsync();
                try
                {
                    if (newStatus == OrderStatuses.Delivered && !order.StockDeducted)
                    {
                        foreach (var line in order.Lines)
                        {
                            await _productRepository.AdjustStockAsync(line.ProductId, -line.Quantity);
                        }
                        order.StockDeducted = true;
                    }
                    else if (newStatus != OrderStatuses.Delivered && order.StockDeducted)
                    {
                        foreach (var line in order.Lines)
                        {
                            await _productRepository.AdjustStockAsync(line.ProductId, line.Quantity);
                        }
                        order.StockDeducted = false;
                    }

                    order.Status = newStatus;

                    // The order is tracked, so only its changed columns are saved (the lines are not touched).
                    // If another request changed this order after it was loaded here, the save fails
                    // (row version) and the stock changes above are rolled back with it.
                    await _repository.SaveChangesAsync();
                    await _repository.CommitAsync();
                }
                catch
                {
                    await _repository.RollbackAsync();
                    throw;
                }

                return ConvertToDto(order);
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

                if (model.DateFrom != null && model.DateTo != null && model.DateFrom > model.DateTo)
                    throw new BusinessValidationException(ErrorMessages.OrderReportInvalidRange);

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
            var filter = base.BuildFilter(model);

            if (model == null)
                return filter;

            if (model.TodayOnly == true)
            {
                var today = _clock.Today;
                return AddDateRange(filter, today, today);
            }

            return AddDateRange(filter, model.DateFrom, model.DateTo);
        }

        #endregion

        #region Private Helper Methods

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
