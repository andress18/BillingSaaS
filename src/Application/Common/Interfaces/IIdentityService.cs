using BillingSaaS.Application.Common.Models;

namespace BillingSaaS.Application.Common.Interfaces;

public record TenantUserInfo(string? UserName, string? Email);

public interface IIdentityService
{
    Task<string?> GetUserNameAsync(string userId);

    Task<bool> IsInRoleAsync(string userId, string role);

    Task<bool> AuthorizeAsync(string userId, string policyName);

    Task<(Result Result, string UserId)> CreateUserAsync(string userName, string password);

    Task<(Result Result, string UserId)> CreateUserAsync(string userName, string? email, string password);

    Task<(Result Result, string UserId)> CreateUserWithTenantAsync(string userName, string password, Guid tenantId, string? role = null);

    Task<(Result Result, string UserId)> CreateUserWithTenantAsync(string userName, string? email, string password, Guid tenantId, string? role = null);

    Task<Dictionary<Guid, TenantUserInfo>> GetPrimaryUsersByTenantIdsAsync(
        IEnumerable<Guid> tenantIds,
        CancellationToken cancellationToken = default);

    Task<Result> DeleteUserAsync(string userId);
}
