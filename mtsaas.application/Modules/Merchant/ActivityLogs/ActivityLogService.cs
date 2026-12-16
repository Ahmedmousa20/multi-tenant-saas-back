using System.Text.Json;
using Core.Constants;
using Core.Entities.Merchant;
using Core.Exceptions;
using Core.Models.Auth;
using Core.Models.Merchant;
using Core.SharedModels.Response;
using Core.Tenancy;
using Infrastructure.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Services.Error;
using Services.Helper;
using System.Linq.Expressions;

namespace Services.Modules.Merchant.ActivityLogs;

public interface IActivityLogService
{
    // Records what the signed-in user just did. Never throws: a failed log line must not undo the action.
    Task LogAsync(string action, Order? order = null, string? subject = null, object? details = null);

    // A login on the store host (the user is not in the request yet).
    Task LogLoginAsync(ApplicationUser user);

    // An order placed by a customer on the storefront.
    Task LogStoreOrderAsync(Order order);

    Task<PaginatedResult<ActivityLogModel>> GetPageAsync(ActivityLogFilterModel filter);
}

public class ActivityLogService : IActivityLogService
{
    private const int MaxPageSize = 100;
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    private readonly IGenericRepository<ActivityLog> _repository;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ITenantContext _tenantContext;
    private readonly IAppClock _clock;
    private readonly ILogger<ActivityLogService> _logger;

    public ActivityLogService(
        IGenericRepository<ActivityLog> repository,
        UserManager<ApplicationUser> userManager,
        IHttpContextAccessor httpContextAccessor,
        ITenantContext tenantContext,
        IAppClock clock,
        ILogger<ActivityLogService> logger)
    {
        _repository = repository;
        _userManager = userManager;
        _httpContextAccessor = httpContextAccessor;
        _tenantContext = tenantContext;
        _clock = clock;
        _logger = logger;
    }

    public async Task LogAsync(string action, Order? order = null, string? subject = null, object? details = null)
    {
        var userId = _httpContextAccessor.HttpContext?.User.FindFirst("uid")?.Value;
        ApplicationUser? user = null;
        if (!string.IsNullOrEmpty(userId))
            user = await _userManager.FindByIdAsync(userId);

        await WriteAsync(new ActivityLog
        {
            Action = action,
            UserId = userId,
            UserName = user is null ? null : DisplayName(user),
            OrderId = order?.Id,
            OrderNumber = order?.OrderNumber,
            Subject = Truncate(subject, 256),
            Details = Serialize(details),
        });
    }

    public Task LogLoginAsync(ApplicationUser user) => WriteAsync(new ActivityLog
    {
        Action = ActivityActions.Login,
        UserId = user.Id,
        UserName = DisplayName(user),
        Subject = Truncate(user.UserName, 256),
    });

    public Task LogStoreOrderAsync(Order order) => WriteAsync(new ActivityLog
    {
        Action = ActivityActions.OrderCreated,
        Source = "store",
        UserName = order.CustomerName,
        OrderId = order.Id,
        OrderNumber = order.OrderNumber,
    });

    public async Task<PaginatedResult<ActivityLogModel>> GetPageAsync(ActivityLogFilterModel filter)
    {
        try
        {
            filter ??= new ActivityLogFilterModel();
            if (filter.PageNumber < 1 || filter.PageSize < 1 || filter.PageSize > MaxPageSize)
                throw new BusinessValidationException(ErrorMessages.InvalidPagingParams);
            if (filter.DateFrom > filter.DateTo)
                throw new BusinessValidationException(ErrorMessages.OrderReportInvalidRange);

            Expression<Func<ActivityLog, bool>> condition = _ => true;

            var action = filter.Action?.Trim().ToLowerInvariant();
            if (!string.IsNullOrEmpty(action))
                condition = condition.AndAlso(log => log.Action == action);

            if (filter.DateFrom is DateOnly from)
            {
                var fromUtc = _clock.StartOfDayUtc(from);
                condition = condition.AndAlso(log => log.CreatedAt >= fromUtc);
            }

            if (filter.DateTo is DateOnly to)
            {
                var toUtc = _clock.StartOfDayUtc(to.AddDays(1));
                condition = condition.AndAlso(log => log.CreatedAt < toUtc);
            }

            var search = TextHelper.ToLatinDigits(filter.Search?.Trim() ?? string.Empty).ToLowerInvariant();
            if (search.Length > 0)
            {
                var isNumber = int.TryParse(search.TrimStart('#'), out var number);
                condition = condition.AndAlso(log =>
                    (isNumber && (log.OrderNumber == number || log.Id == number))
                    || (log.UserName != null && log.UserName.ToLower().Contains(search))
                    || (log.Subject != null && log.Subject.ToLower().Contains(search)));
            }

            var (items, total) = await _repository.GetPagedAsync(
                condition, nameof(ActivityLog.Id), true, filter.PageNumber, filter.PageSize);

            return new PaginatedResult<ActivityLogModel>
            {
                List = items.Select(ToModel).ToList(),
                PaginationInfo = new PagingInfo
                {
                    CurrentPage = filter.PageNumber,
                    PageSize = filter.PageSize,
                    TotalItems = total,
                    TotalPages = total == 0 ? 0 : (int)Math.Ceiling(total / (double)filter.PageSize),
                }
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

    private async Task WriteAsync(ActivityLog log)
    {
        // The log is per store: the platform host has nothing to record.
        if (_tenantContext.TenantId is null)
            return;

        try
        {
            await _repository.AddAsync(log);
        }
        catch (Exception ex)
        {
            _repository.Remove(log);
            _logger.LogWarning(ex, "Could not write the activity log line {Action}", log.Action);
        }
    }

    private static ActivityLogModel ToModel(ActivityLog log) => new()
    {
        Id = log.Id,
        Action = log.Action,
        UserName = log.UserName,
        Source = log.Source,
        OrderId = log.OrderId,
        OrderNumber = log.OrderNumber,
        Subject = log.Subject,
        Succeeded = log.Succeeded,
        Details = log.Details,
        CreatedAt = log.CreatedAt,
    };

    private static string DisplayName(ApplicationUser user)
        => Truncate(string.IsNullOrWhiteSpace(user.FullName) ? user.UserName : user.FullName, 256) ?? string.Empty;

    private static string? Serialize(object? details)
        => details is null ? null : Truncate(JsonSerializer.Serialize(details, JsonOptions), 4000);

    private static string? Truncate(string? value, int length)
        => value is null || value.Length <= length ? value : value[..length];
}
