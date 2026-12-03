using Microsoft.AspNetCore.Identity;
using PulseMvc.Repositories.Interfaces;

namespace PulseMvc.Identity;

public class DapperRoleStore : IRoleStore<IdentityRole>
{
    private readonly IRoleRepository _roleRepository;

    public DapperRoleStore(IRoleRepository roleRepository)
    {
        _roleRepository = roleRepository;
    }

    public async Task<IdentityResult> CreateAsync(IdentityRole role, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrEmpty(role.Id)) role.Id = Guid.NewGuid().ToString("D");
        if (string.IsNullOrEmpty(role.NormalizedName) && !string.IsNullOrEmpty(role.Name))
            role.NormalizedName = role.Name.ToUpperInvariant();

        var ok = await _roleRepository.CreateAsync(role);
        return ok ? IdentityResult.Success : IdentityResult.Failed(new IdentityError { Description = "Failed to create role." });
    }

    public async Task<IdentityResult> DeleteAsync(IdentityRole role, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var ok = await _roleRepository.DeleteAsync(role.Id);
        return ok ? IdentityResult.Success : IdentityResult.Failed(new IdentityError { Description = "Failed to delete role." });
    }

    public async Task<IdentityRole?> FindByIdAsync(string roleId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return await _roleRepository.FindByIdAsync(roleId);
    }

    public async Task<IdentityRole?> FindByNameAsync(string normalizedRoleName, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return await _roleRepository.FindByNameAsync(normalizedRoleName);
    }

    public Task<string?> GetNormalizedRoleNameAsync(IdentityRole role, CancellationToken cancellationToken)
        => Task.FromResult(role.NormalizedName);

    public Task<string> GetRoleIdAsync(IdentityRole role, CancellationToken cancellationToken)
        => Task.FromResult(role.Id);

    public Task<string?> GetRoleNameAsync(IdentityRole role, CancellationToken cancellationToken)
        => Task.FromResult(role.Name);

    public Task SetNormalizedRoleNameAsync(IdentityRole role, string? normalizedName, CancellationToken cancellationToken)
    {
        role.NormalizedName = normalizedName;
        return Task.CompletedTask;
    }

    public Task SetRoleNameAsync(IdentityRole role, string? roleName, CancellationToken cancellationToken)
    {
        role.Name = roleName;
        return Task.CompletedTask;
    }

    public async Task<IdentityResult> UpdateAsync(IdentityRole role, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var ok = await _roleRepository.UpdateAsync(role);
        return ok ? IdentityResult.Success : IdentityResult.Failed(new IdentityError { Description = "Failed to update role." });
    }

    public void Dispose() { }
}
