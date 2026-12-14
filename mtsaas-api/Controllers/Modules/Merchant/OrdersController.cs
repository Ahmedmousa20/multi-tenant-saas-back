using Core.Entities.Merchant;
using Core.FilterParamsModels.Merchant;
using Core.Models.Generic;
using Core.Models.Merchant;
using Core.SharedModels.Response;
using Services.Modules.Merchant.Orders;

namespace WebApi.Controllers.Modules.Merchant
{
    [Authorize(Roles = UserRoles.Merchant)]
    [Route("api/orders")]
    [ApiController]
    public class OrdersController : GenericBaseController<Order, OrderModel, IOrderService, OrderFilterParams>
    {
        private readonly IOrderService _orderService;

        public OrdersController(IOrderService service) : base(service)
        {
            _orderService = service;
        }

        [HttpPut("{id:int}/status")]
        public async Task<IActionResult> ChangeStatus(int id, [FromBody] OrderStatusModel model)
        {
            var result = await _orderService.ChangeStatusAsync(id, model);
            var apiResponse = ApiResponse<OrderModel>.Success(result);
            return Ok(apiResponse);
        }

        [HttpPost]
        public async Task<IActionResult> CreateOrder([FromBody] OrderWriteModel model)
        {
            var result = await _orderService.CreateOrderAsync(model);
            return CreatedAtAction(nameof(Get), new { id = result.Id }, ApiResponse<OrderModel>.Success(result));
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> EditOrder(int id, [FromBody] OrderEditModel model)
            => Ok(ApiResponse<OrderModel>.Success(await _orderService.EditOrderAsync(id, model)));

        [HttpPut("{id:int}/delivery")]
        public async Task<IActionResult> Deliver(int id, [FromBody] OrderDeliveryModel model)
            => Ok(ApiResponse<OrderModel>.Success(await _orderService.DeliverAsync(id, model)));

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

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> DeleteOrder(int id, [FromQuery(Name = "row_version"), Microsoft.AspNetCore.Mvc.ModelBinding.BindRequired] uint rowVersion)
        {
            await _orderService.DeleteOrderAsync(id, rowVersion);
            return NoContent();
        }

        [HttpGet("dashboard")]
        public async Task<IActionResult> GetDashboard()
        {
            var result = await _orderService.GetDashboardAsync();
            var apiResponse = ApiResponse<DashboardModel>.Success(result);
            return Ok(apiResponse);
        }

        [HttpPost("report")]
        public async Task<IActionResult> GetReport([FromBody] OrderReportFilterModel model)
        {
            var result = await _orderService.GetReportAsync(model);
            var apiResponse = ApiResponse<OrderReportModel>.Success(result);
            return Ok(apiResponse);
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
