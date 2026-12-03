using Microsoft.AspNetCore.Identity;
using PulseMvc.Models.Attributes;

namespace PulseMvc.Models;

/// <summary>
/// Customized Identity User for Pulse application
/// </summary>
[DbTable("AspNetUsers")]
public class ApplicationUser : IdentityUser
{
    [DbKey]
    public override string Id { get; set; } = Guid.NewGuid().ToString("D");

    public string FullName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string? AvatarUrl { get; set; }
}
