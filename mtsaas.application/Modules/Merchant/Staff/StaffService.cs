using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Core.Constants;
using Core.Exceptions;
using Core.Models.Auth;
using Core.Models.Merchant;
using Core.SharedModels.Response;
using Core.Tenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Services.Error;
using Services.Modules.Merchant.ActivityLogs;

namespace Services.Modules.Merchant.Staff;

// The accounts of one store ("إدارة المستخدمين"). Only the store administrator calls it.
// An account is an administrator (role Merchant) or an employee (role MerchantStaff).
// New accounts log in with their email.
public interface IStaffService
{
    Task<PaginatedResult<StaffUserModel>> GetPageAsync(StaffFilterModel filter);
    Task<StaffUserModel> CreateAsync(StaffUserWriteModel model);
    Task<StaffUserModel> UpdateAsync(string id, StaffUserWriteModel model);
    Task<StaffUserModel> SetActiveAsync(string id, bool isActive);
    Task DeleteAsync(string id);
}

public partial class StaffService : IStaffService
{
    private const int MaxPageSize = 100;

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ITenantContext _tenantContext;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IActivityLogService _activityLog;

    public StaffService(
        UserManager<ApplicationUser> userManager,
        ITenantContext tenantContext,
        IHttpContextAccessor httpContextAccessor,
        IActivityLogService activityLog)
    {
        _userManager = userManager;
        _tenantContext = tenantContext;
        _httpContextAccessor = httpContextAccessor;
        _activityLog = activityLog;
    }

    private int TenantId => _tenantContext.TenantId ?? throw new ForbiddenException(CommonErrorKeys.TenantRequired);
    private string? CurrentUserId => _httpContextAccessor.HttpContext?.User.FindFirst("uid")?.Value;

    public async Task<PaginatedResult<StaffUserModel>> GetPageAsync(StaffFilterModel filter)
    {
        filter ??= new StaffFilterModel();
        if (filter.PageNumber < 1 || filter.PageSize < 1 || filter.PageSize > MaxPageSize)
            throw new BusinessValidationException(ErrorMessages.InvalidPagingParams);

        var tenantId = TenantId;
        var query = _userManager.Users.Where(user => user.TenantId == tenantId);

        var search = filter.Search?.Trim().ToUpperInvariant();
        if (!string.IsNullOrEmpty(search))
            query = query.Where(user => (user.NormalizedEmail != null && user.NormalizedEmail.Contains(search))
                || (user.NormalizedUserName != null && user.NormalizedUserName.Contains(search))
                || (user.FullName != null && user.FullName.ToUpper().Contains(search)));

        var total = await query.CountAsync();
        var users = await query
            .OrderBy(user => user.CreatedAt)
            .Skip((filter.PageNumber - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync();

        return new PaginatedResult<StaffUserModel>
        {
            List = users.Select(ToModel).ToList(),
            PaginationInfo = new PagingInfo
            {
                CurrentPage = filter.PageNumber,
                PageSize = filter.PageSize,
                TotalItems = total,
                TotalPages = total == 0 ? 0 : (int)Math.Ceiling(total / (double)filter.PageSize),
            }
        };
    }

    public async Task<StaffUserModel> CreateAsync(StaffUserWriteModel model)
    {
        var (fullName, email, role) = Validate(model);
        ValidatePassword(model.Password);
        await EnsureEmailIsFree(email, null);

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FullName = fullName,
            TenantId = TenantId,
            RoleId = RoleIdOf(role),
            IsActive = true,
        };

        var result = await _userManager.CreateAsync(user, model.Password!);
        if (!result.Succeeded)
            throw new BusinessValidationException(MapIdentityError(result));

        var roleResult = await _userManager.AddToRoleAsync(user, RoleNameOf(role));
        if (!roleResult.Succeeded)
        {
            await _userManager.DeleteAsync(user);
            throw new ExternalServiceException(ErrorMessages.ServiceUnavailable);
        }

        await _activityLog.LogAsync(ActivityActions.UserCreated, subject: DisplayName(user), details: new { role });
        return ToModel(user);
    }

    public async Task<StaffUserModel> UpdateAsync(string id, StaffUserWriteModel model)
    {
        var user = await LoadAsync(id);
        var (fullName, email, role) = Validate(model);
        var isSelf = user.Id == CurrentUserId;
        var currentRole = RoleOf(user);

        if (role != currentRole)
        {
            if (isSelf)
                throw new BusinessValidationException(ErrorMessages.StaffCannotChangeSelf);
            if (currentRole == StaffRoles.Admin && user.IsActive)
                await EnsureAnotherActiveAdmin(user.Id);
        }

        await EnsureEmailIsFree(email, user.Id);

        // Accounts that log in with their email keep doing so with the new address.
        var logsInWithEmail = user.Email != null
            && string.Equals(user.UserName, user.Email, StringComparison.OrdinalIgnoreCase);

        user.FullName = fullName;
        user.Email = email;
        user.NormalizedEmail = _userManager.NormalizeEmail(email);
        if (logsInWithEmail)
            user.UserName = email;

        if (role != currentRole)
        {
            await _userManager.RemoveFromRoleAsync(user, RoleNameOf(currentRole));
            await _userManager.AddToRoleAsync(user, RoleNameOf(role));
            user.RoleId = RoleIdOf(role);
        }

        // Ends the other sessions, so a new role or login name takes effect at once.
        user.UserUpdateVersion = Guid.NewGuid().ToString();
        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
            throw new BusinessValidationException(MapIdentityError(result));
        if (role != currentRole || logsInWithEmail)
            await _userManager.UpdateSecurityStampAsync(user);

        await _activityLog.LogAsync(ActivityActions.UserEdited, subject: DisplayName(user),
            details: role != currentRole ? new { from = currentRole, to = role } : null);
        return ToModel(user);
    }

    public async Task<StaffUserModel> SetActiveAsync(string id, bool isActive)
    {
        var user = await LoadAsync(id);
        if (user.Id == CurrentUserId)
            throw new BusinessValidationException(ErrorMessages.StaffCannotChangeSelf);
        if (user.IsActive == isActive)
            return ToModel(user);
        if (!isActive && RoleOf(user) == StaffRoles.Admin)
            await EnsureAnotherActiveAdmin(user.Id);

        user.IsActive = isActive;
        user.UserUpdateVersion = Guid.NewGuid().ToString();
        await _userManager.UpdateAsync(user);
        await _userManager.UpdateSecurityStampAsync(user);

        await _activityLog.LogAsync(isActive ? ActivityActions.UserActivated : ActivityActions.UserDeactivated,
            subject: DisplayName(user));
        return ToModel(user);
    }

    public async Task DeleteAsync(string id)
    {
        var user = await LoadAsync(id);
        if (user.Id == CurrentUserId)
            throw new BusinessValidationException(ErrorMessages.StaffCannotChangeSelf);
        if (RoleOf(user) == StaffRoles.Admin && user.IsActive)
            await EnsureAnotherActiveAdmin(user.Id);

        var name = DisplayName(user);
        var result = await _userManager.DeleteAsync(user);
        if (!result.Succeeded)
            throw new ExternalServiceException(ErrorMessages.ServiceUnavailable);

        await _activityLog.LogAsync(ActivityActions.UserDeleted, subject: name);
    }

    #region Private Helper Methods

    private async Task<ApplicationUser> LoadAsync(string id)
    {
        var tenantId = TenantId;
        if (string.IsNullOrWhiteSpace(id))
            throw new BusinessValidationException(ErrorMessages.InvalidId);

        // Another store's account answers as if it did not exist.
        return await _userManager.Users.FirstOrDefaultAsync(user => user.Id == id && user.TenantId == tenantId)
            ?? throw new NotFoundException(ErrorMessages.UserNotFound);
    }

    private static (string FullName, string Email, string Role) Validate(StaffUserWriteModel model)
    {
        if (model is null)
            throw new BusinessValidationException(ErrorMessages.InvalidInput);

        var fullName = model.FullName?.Trim() ?? string.Empty;
        var email = model.Email?.Trim() ?? string.Empty;
        var role = model.Role?.Trim().ToLowerInvariant() ?? string.Empty;

        if (fullName.Length is 0 or > 150 || role is not (StaffRoles.Admin or StaffRoles.Staff))
            throw new BusinessValidationException(ErrorMessages.InvalidInput);
        if (email.Length > 256 || !new EmailAddressAttribute().IsValid(email) || !email.Contains('.'))
            throw new BusinessValidationException(ErrorMessages.StaffInvalidEmail);

        return (fullName, email, role);
    }

    // At least 8 characters with an upper case letter, a lower case letter, a digit and a symbol.
    private static void ValidatePassword(string? password)
    {
        if (string.IsNullOrEmpty(password) || password.Length < 8 || password.Length > 100
            || !UpperCase().IsMatch(password) || !LowerCase().IsMatch(password)
            || !Digit().IsMatch(password) || !Symbol().IsMatch(password))
            throw new BusinessValidationException(ErrorMessages.WeakPassword);
    }

    // The email is a login name for every store: it must not be anyone's login name or email.
    private async Task EnsureEmailIsFree(string email, string? exceptUserId)
    {
        var normalized = _userManager.NormalizeEmail(email);
        var taken = await _userManager.Users.AnyAsync(user => user.Id != exceptUserId
            && (user.NormalizedEmail == normalized || user.NormalizedUserName == normalized));
        if (taken)
            throw new ConflictException(ErrorMessages.StaffEmailExists);
    }

    private async Task EnsureAnotherActiveAdmin(string exceptUserId)
    {
        var tenantId = TenantId;
        var hasAnother = await _userManager.Users.AnyAsync(user => user.TenantId == tenantId
            && user.Id != exceptUserId && user.IsActive && user.RoleId == RoleIds.Merchant);
        if (!hasAnother)
            throw new BusinessValidationException(ErrorMessages.StaffLastAdmin);
    }

    private StaffUserModel ToModel(ApplicationUser user) => new()
    {
        Id = user.Id,
        FullName = user.FullName ?? user.UserName,
        Email = user.Email,
        UserName = user.UserName,
        Role = RoleOf(user),
        IsActive = user.IsActive,
        IsCurrentUser = user.Id == CurrentUserId,
        CreatedAt = user.CreatedAt,
        LastLoginDate = user.LastLoginDate,
    };

    // RoleId is kept in step with the Identity role, so the list needs no join.
    private static string RoleOf(ApplicationUser user)
        => user.RoleId == RoleIds.MerchantStaff ? StaffRoles.Staff : StaffRoles.Admin;

    private static string RoleIdOf(string role) => role == StaffRoles.Admin ? RoleIds.Merchant : RoleIds.MerchantStaff;
    private static string RoleNameOf(string role) => role == StaffRoles.Admin ? RoleNames.Merchant : RoleNames.MerchantStaff;
    private static string DisplayName(ApplicationUser user) => user.FullName ?? user.UserName ?? user.Id;

    private static string MapIdentityError(IdentityResult result)
    {
        var code = result.Errors.FirstOrDefault()?.Code ?? string.Empty;
        if (code is "DuplicateUserName" or "DuplicateEmail") return ErrorMessages.StaffEmailExists;
        if (code == "InvalidUserName") return ErrorMessages.InvalidUserName;
        if (code == "InvalidEmail") return ErrorMessages.StaffInvalidEmail;
        if (code.StartsWith("Password", StringComparison.Ordinal)) return ErrorMessages.WeakPassword;
        return ErrorMessages.InvalidInput;
    }

    [GeneratedRegex("[A-Z]")] private static partial Regex UpperCase();
    [GeneratedRegex("[a-z]")] private static partial Regex LowerCase();
    [GeneratedRegex("[0-9]")] private static partial Regex Digit();
    [GeneratedRegex("[^A-Za-z0-9]")] private static partial Regex Symbol();

    #endregion
}
