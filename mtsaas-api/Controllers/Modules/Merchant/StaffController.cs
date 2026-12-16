using Core.Models.Merchant;
using Core.SharedModels.Response;
using Services.Modules.Merchant.Staff;

namespace WebApi.Controllers.Modules.Merchant
{
    // The accounts of the store ("إدارة المستخدمين"). Store administrator only.
    [Authorize(Roles = UserRoles.Merchant)]
    [Route("api/users")]
    [ApiController]
    public class StaffController : ControllerBase
    {
        private readonly IStaffService _service;

        public StaffController(IStaffService service)
        {
            _service = service;
        }

        [HttpGet]
        public async Task<IActionResult> Get([FromQuery] StaffFilterModel filter)
            => Ok(ApiResponse<PaginatedResult<StaffUserModel>>.Success(await _service.GetPageAsync(filter)));

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] StaffUserWriteModel model)
            => Ok(ApiResponse<StaffUserModel>.Success(await _service.CreateAsync(model)));

        [HttpPut("{id}")]
        public async Task<IActionResult> Update(string id, [FromBody] StaffUserWriteModel model)
            => Ok(ApiResponse<StaffUserModel>.Success(await _service.UpdateAsync(id, model)));

        [HttpPut("{id}/status")]
        public async Task<IActionResult> SetStatus(string id, [FromBody] StaffStatusModel model)
            => Ok(ApiResponse<StaffUserModel>.Success(await _service.SetActiveAsync(id, model.IsActive)));

        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(string id)
        {
            await _service.DeleteAsync(id);
            return NoContent();
        }
    }
}
