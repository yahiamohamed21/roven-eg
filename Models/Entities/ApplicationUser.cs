using Microsoft.AspNetCore.Identity;

namespace Stockify.Models.Entities;

public class ApplicationUser : IdentityUser
{
    public string FullName { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string? Permissions { get; set; }
    public string? ProfileImageUrl { get; set; }
}

