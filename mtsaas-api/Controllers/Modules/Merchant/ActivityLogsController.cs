using Core.Models.Merchant;
using Core.SharedModels.Response;
using Services.Modules.Merchant.ActivityLogs;

namespace WebApi.Controllers.Modules.Merchant
{
    // The store's activity log ("سجل النشاط"). Store administrator only.
    [Authorize(Roles = UserRoles.Merchant)]
    [Route("api/activity-logs")]
    [ApiController]
    public class ActivityLogsController : ControllerBase
    {
        private readonly IActivityLogService _service;

        public ActivityLogsController(IActivityLogService service)
        {
            _service = service;
        }

        // ?search=&action=&date_from=&date_to=&page_number=1&page_size=20 (newest first)
        [HttpGet]
        public async Task<IActionResult> Get([FromQuery] ActivityLogFilterModel filter)
            => Ok(ApiResponse<PaginatedResult<ActivityLogModel>>.Success(await _service.GetPageAsync(filter)));
    }
}
