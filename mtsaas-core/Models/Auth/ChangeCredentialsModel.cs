using System.ComponentModel.DataAnnotations;

namespace Core.Models.Auth
{
    // The logged-in user changes the user name, the password, or both.
    public class ChangeCredentialsModel
    {
        [Required]
        [StringLength(128)]
        public string CurrentPassword { get; set; } = string.Empty;

        [StringLength(50, MinimumLength = 3)]
        public string? NewUserName { get; set; }

        [StringLength(50, MinimumLength = 8)]
        public string? NewPassword { get; set; }
    }
}
