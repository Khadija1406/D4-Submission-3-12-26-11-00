using Microsoft.AspNetCore.Identity;

namespace PulseMvc.Repositories.Interfaces;

public interface IRoleRepository
{
    Task<IdentityRole?> FindByIdAsync(string id);
    Task<IdentityRole?> FindByNameAsync(string normalizedName);
    Task<bool> CreateAsync(IdentityRole role);
    Task<bool> UpdateAsync(IdentityRole role);
    Task<bool> DeleteAsync(string id);
    Task<IList<string>> GetRolesForUserAsync(string userId);
    Task<bool> AddUserToRoleAsync(string userId, string normalizedRoleName);
    Task<bool> RemoveUserFromRoleAsync(string userId, string normalizedRoleName);
    Task<bool> IsUserInRoleAsync(string userId, string normalizedRoleName);
}
