using Core.Entities.Merchant;
using Core.FilterParamsModels.Merchant;
using Core.Models.Generic;
using Core.Models.Merchant;
using Core.SharedModels.Response;
using Services.Modules.Merchant.Orders;

namespace WebApi.Controllers.Modules.Merchant
{
    // Merchant only. List and details come from the base controller.
    // The merchant does not add or edit orders (they are placed from the storefront), only changes their status.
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
            var result = await _orderService.ChangeStatusAsync(id, model.Status);
            var apiResponse = ApiResponse<OrderModel>.Success(result);
            return Ok(apiResponse);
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
