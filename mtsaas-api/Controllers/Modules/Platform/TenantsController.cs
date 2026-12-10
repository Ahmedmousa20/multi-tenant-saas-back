using Core.Entities.Platform;
using Core.FilterParamsModels.Platform;
using Core.Models.Platform;
using Core.SharedModels.Response;
using Services.Modules.Platform.Tenants;

namespace WebApi.Controllers.Modules.Platform
{
    // Platform owner only. List / get / add / edit come from the base controller.
    [Authorize(Roles = UserRoles.PlatformOwner)]
    [Route("api/tenants")]
    [ApiController]
    public class TenantsController : GenericBaseController<Tenant, TenantModel, ITenantService, TenantFilterParams>
    {
        private readonly ITenantService _tenantService;

        public TenantsController(ITenantService service) : base(service)
        {
            _tenantService = service;
        }

        // Activate or deactivate a tenant at any time.
        [HttpPut("{id:int}/status")]
        public async Task<IActionResult> SetStatus(int id, [FromBody] TenantStatusModel model)
        {
            var result = await _tenantService.SetStatusAsync(id, model.IsActive);
            var apiResponse = ApiResponse<TenantModel>.Success(result);
            return Ok(apiResponse);
        }
    }
}
