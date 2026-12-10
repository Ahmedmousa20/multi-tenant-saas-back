using Core.Models.Generic;
using Core.SharedModels.Response;
using Services.Generic;

namespace WebApi.Controllers.GenericBase
{
    // Receives the input and passes it to the service. No business logic and no data access here.
    // Errors are thrown as exceptions by the service and turned into the response envelope by the global middleware.
    [ApiController]
    [Route("api/[controller]")]
    public class GenericBaseController<TEntity, TDto, TService, TFilter> : ControllerBase
        where TEntity : class
        where TDto : class
        where TFilter : BaseFilterParams
        where TService : IGenericService<TEntity, TDto, TFilter>
    {
        private readonly TService _service;

        public GenericBaseController(TService service)
        {
            _service = service ?? throw new ArgumentNullException(nameof(service));
        }

        [HttpPost]
        [Route("GetWithPaging")]
        public virtual async Task<IActionResult> GetWithPagingAsync([FromQuery] PagingAndSortingParams pagingAndSortingParams, [FromBody] TFilter model)
        {
            var result = await _service.GetAllWithPagingAsync(pagingAndSortingParams, model);
            var apiResponse = ApiResponse<PaginatedResult<TDto>>.Success(result);
            return Ok(apiResponse);
        }

        [HttpGet("lookup")]
        public virtual async Task<IActionResult> GetAsLookup()
        {
            var result = await _service.GetAllAsLookupAsync();
            var apiResponse = ApiResponse<IEnumerable<BaseLookupModel>>.Success(result);
            return Ok(apiResponse);
        }

        [HttpGet]
        public virtual async Task<IActionResult> Get()
        {
            var dtos = await _service.GetAllAsync();
            var apiResponse = ApiResponse<IEnumerable<TDto>>.Success(dtos);
            return Ok(apiResponse);
        }

        [HttpGet("{id:int}")]
        public virtual async Task<IActionResult> Get(int id)
        {
            var dto = await _service.GetByIdAsync(id);
            var apiResponse = ApiResponse<TDto>.Success(dto);
            return Ok(apiResponse);
        }

        [HttpPost]
        public virtual async Task<IActionResult> Post([FromBody] TDto dto)
        {
            var createdDto = await _service.AddAsync(dto);
            var apiResponse = ApiResponse<TDto>.Success(createdDto);
            return Ok(apiResponse);
        }

        [HttpPut]
        public virtual async Task<IActionResult> Put([FromBody] TDto dto)
        {
            var updatedDto = await _service.UpdateAsync(dto);
            var apiResponse = ApiResponse<TDto>.Success(updatedDto);
            return Ok(apiResponse);
        }
    }
}
