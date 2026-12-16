using System.ComponentModel.DataAnnotations;

namespace Core.Models.Auth.Login
{
    public class LoginModel
    {
        [Required]
        [StringLength(256)]
        public string UserName { get; set; } = string.Empty;

        // Upper bound: a huge password would only cost hashing time
        [Required]
        [StringLength(128)]
        public string Password { get; set; } = string.Empty;
    }
}
