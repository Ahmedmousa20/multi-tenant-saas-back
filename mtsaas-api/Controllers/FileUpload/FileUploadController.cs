using Core.Models.FileUpload;
using Core.SharedModels.Response;
using Services.FileUpload;

namespace WebApi.Controllers.FileUpload
{
    // Product images. The file is saved first, then its file_name is sent with the product.
    [Authorize(Roles = UserRoles.Merchant)]
    [Route("api/fileupload")]
    [ApiController]
    public class FileUploadController(IFileUploadService service) : ControllerBase
    {
        [HttpPost("Upload")]
        public async Task<IActionResult> Upload([FromBody] FileUploadModel model)
        {
            var result = await service.Upload(model);
            var apiResponse = ApiResponse<UploadedFileModel>.Success(result);
            return Ok(apiResponse);
        }
    }
}
