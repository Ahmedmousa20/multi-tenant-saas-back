using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace Core.Models.Merchant;

public static class StaffRoles
{
    // Sent and received by the API instead of the role names.
    public const string Admin = "admin";
    public const string Staff = "staff";
}

public class StaffUserModel
{
    public string Id { get; set; } = string.Empty;
    public string? FullName { get; set; }
    public string? Email { get; set; }

    // The login name.
    public string? UserName { get; set; }

    // StaffRoles.Admin or StaffRoles.Staff
    public string Role { get; set; } = StaffRoles.Staff;
    public bool IsActive { get; set; }

    // The account of the user who made the request.
    public bool IsCurrentUser { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? LastLoginDate { get; set; }
}

public class StaffUserWriteModel
{
    [StringLength(150), Required]
    public string FullName { get; set; } = string.Empty;

    [StringLength(256), Required]
    public string Email { get; set; } = string.Empty;

    [Required]
    public string Role { get; set; } = StaffRoles.Staff;

    // Required when creating, ignored when editing.
    [StringLength(100)]
    public string? Password { get; set; }
}

public class StaffStatusModel
{
    public bool IsActive { get; set; }
}

public class StaffFilterModel
{
    [FromQuery(Name = "search")]
    public string? Search { get; set; }

    [FromQuery(Name = "page_number")]
    public int PageNumber { get; set; } = 1;

    [FromQuery(Name = "page_size")]
    public int PageSize { get; set; } = 20;
}
