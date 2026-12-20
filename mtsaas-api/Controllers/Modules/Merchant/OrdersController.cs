using Core.Entities.Merchant;
using Core.FilterParamsModels.Merchant;
using Core.Models.Generic;
using Core.Models.Merchant;
using Core.SharedModels.Response;
using Services.Modules.Merchant.Orders;
using Services.Modules.Merchant.Products;

namespace WebApi.Controllers.Modules.Merchant
{
    // Staff (MerchantStaff) follow up orders only: list, details, status, delivery and comments.
    // Creating, editing, deleting, the collected amount and the reports are for the store administrator.
    [Authorize(Roles = UserRoles.StoreUser)]
    [Route("api/orders")]
    [ApiController]
    public class OrdersController : GenericBaseController<Order, OrderModel, IOrderService, OrderFilterParams>
    {
        private readonly IOrderService _orderService;
        private readonly IProductService _productService;

        public OrdersController(IOrderService service, IProductService productService) : base(service)
        {
            _orderService = service;
            _productService = productService;
        }

        // Product names for the product filter of the orders page (no prices, costs or stock)
        [HttpGet("products")]
        public async Task<IActionResult> GetProductOptions()
            => Ok(ApiResponse<IEnumerable<BaseLookupModel>>.Success(await _productService.GetAllAsLookupAsync()));

        [HttpPut("{id:int}/status")]
        public async Task<IActionResult> ChangeStatus(int id, [FromBody] OrderStatusModel model)
        {
            var result = await _orderService.ChangeStatusAsync(id, model);
            var apiResponse = ApiResponse<OrderModel>.Success(result);
            return Ok(apiResponse);
        }

        [Authorize(Roles = UserRoles.Merchant)]
        [HttpPost]
        public async Task<IActionResult> CreateOrder([FromBody] OrderWriteModel model)
        {
            var result = await _orderService.CreateOrderAsync(model);
            return CreatedAtAction(nameof(Get), new { id = result.Id }, ApiResponse<OrderModel>.Success(result));
        }

        [Authorize(Roles = UserRoles.Merchant)]
        [HttpPut("{id:int}")]
        public async Task<IActionResult> EditOrder(int id, [FromBody] OrderEditModel model)
            => Ok(ApiResponse<OrderModel>.Success(await _orderService.EditOrderAsync(id, model)));

        [HttpPut("{id:int}/delivery")]
        public async Task<IActionResult> Deliver(int id, [FromBody] OrderDeliveryModel model)
            => Ok(ApiResponse<OrderModel>.Success(await _orderService.DeliverAsync(id, model)));

        [Authorize(Roles = UserRoles.Merchant)]
        [HttpPut("{id:int}/collection")]
        public async Task<IActionResult> UpdateCollection(int id, [FromBody] OrderCollectionModel model)
            => Ok(ApiResponse<OrderModel>.Success(await _orderService.UpdateCollectionAsync(id, model)));

        [HttpPost("{id:int}/comments")]
        public async Task<IActionResult> AddComment(int id, [FromBody] OrderCommentWriteModel model)
        {
            var userId = User.FindFirst("uid")?.Value;
            if (userId is null) return Forbid();

            return Ok(ApiResponse<OrderModel>.Success(await _orderService.AddCommentAsync(id, userId, model.Text)));
        }

        [Authorize(Roles = UserRoles.Merchant)]
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> DeleteOrder(int id, [FromQuery(Name = "row_version"), Microsoft.AspNetCore.Mvc.ModelBinding.BindRequired] uint rowVersion)
        {
            await _orderService.DeleteOrderAsync(id, rowVersion);
            return NoContent();
        }

        [Authorize(Roles = UserRoles.Merchant)]
        [HttpGet("dashboard")]
        public async Task<IActionResult> GetDashboard()
        {
            var result = await _orderService.GetDashboardAsync();
            var apiResponse = ApiResponse<DashboardModel>.Success(result);
            return Ok(apiResponse);
        }

        [Authorize(Roles = UserRoles.Merchant)]
        [HttpPost("overview")]
        public async Task<IActionResult> GetOverview([FromBody] OrderOverviewFilterModel model)
            => Ok(ApiResponse<OrderOverviewModel>.Success(await _orderService.GetOverviewAsync(model)));

        // The orders page's Excel file: the orders of its tab, search and filters (every page)
        [HttpPost("export")]
        public async Task<IActionResult> Export([FromBody] OrderFilterParams model, [FromQuery] string? lang)
        {
            var file = await _orderService.ExportAsync(model, lang);
            return File(file, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"orders-{DateTime.UtcNow:yyyy-MM-dd}.xlsx");
        }

        #region End points of the base controller that orders do not have

        [NonAction]
        public override Task<IActionResult> Post([FromBody] OrderModel dto)
        {
            throw new NotSupportedException();
        }

        [NonAction]
        public override Task<IActionResult> Put([FromBody] OrderModel dto)
        {
            throw new NotSupportedException();
        }

        [NonAction]
        public override Task<IActionResult> GetAsLookup()
        {
            throw new NotSupportedException();
        }

        [NonAction]
        public override Task<IActionResult> Get()
        {
            throw new NotSupportedException();
        }

        #endregion
    }
}
