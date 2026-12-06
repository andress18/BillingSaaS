using BillingSaaS.Application.Common.Interfaces;
using BillingSaaS.Application.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BillingSaaS.Infrastructure.Identity;

public class IdentityService : IIdentityService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IUserClaimsPrincipalFactory<ApplicationUser> _userClaimsPrincipalFactory;
    private readonly IAuthorizationService _authorizationService;

    public IdentityService(
        UserManager<ApplicationUser> userManager,
        IUserClaimsPrincipalFactory<ApplicationUser> userClaimsPrincipalFactory,
        IAuthorizationService authorizationService)
    {
        _userManager = userManager;
        _userClaimsPrincipalFactory = userClaimsPrincipalFactory;
        _authorizationService = authorizationService;
    }

    public async Task<string?> GetUserNameAsync(string userId)
    {
        var user = await _userManager.FindByIdAsync(userId);

        return user?.UserName;
    }

    public async Task<(Result Result, string UserId)> CreateUserAsync(string userName, string password)
    {
        return await CreateUserAsync(userName, userName.Contains('@') ? userName : null, password);
    }

    public async Task<(Result Result, string UserId)> CreateUserAsync(string userName, string? email, string password)
    {
        var user = new ApplicationUser
        {
            UserName = userName,
            Email = email,
        };

        var result = await _userManager.CreateAsync(user, password);

        return (result.ToApplicationResult(), user.Id);
    }

    public async Task<(Result Result, string UserId)> CreateUserWithTenantAsync(string userName, string password, Guid tenantId, string? role = null)
    {
        return await CreateUserWithTenantAsync(userName, userName.Contains('@') ? userName : null, password, tenantId, role);
    }

    public async Task<(Result Result, string UserId)> CreateUserWithTenantAsync(string userName, string? email, string password, Guid tenantId, string? role = null)
    {
        var user = new ApplicationUser
        {
            UserName = userName,
            Email = email,
            TenantId = tenantId
        };

        var result = await _userManager.CreateAsync(user, password);
        if (result.Succeeded && !string.IsNullOrWhiteSpace(role))
        {
            await _userManager.AddToRoleAsync(user, role);
        }

        return (result.ToApplicationResult(), user.Id);
    }

    public async Task<bool> IsInRoleAsync(string userId, string role)
    {
        var user = await _userManager.FindByIdAsync(userId);

        return user != null && await _userManager.IsInRoleAsync(user, role);
    }

    public async Task<bool> AuthorizeAsync(string userId, string policyName)
    {
        var user = await _userManager.FindByIdAsync(userId);

        if (user == null)
        {
            return false;
        }

        var principal = await _userClaimsPrincipalFactory.CreateAsync(user);

        var result = await _authorizationService.AuthorizeAsync(principal, policyName);

        return result.Succeeded;
    }

    public async Task<Dictionary<Guid, TenantUserInfo>> GetPrimaryUsersByTenantIdsAsync(
        IEnumerable<Guid> tenantIds,
        CancellationToken cancellationToken = default)
    {
        var ids = tenantIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, TenantUserInfo>();
        }

        var users = await _userManager.Users
            .AsNoTracking()
            .Where(u => ids.Contains(u.TenantId))
            .Select(u => new { u.TenantId, u.UserName, u.Email })
            .ToListAsync(cancellationToken);

        return users
            .GroupBy(u => u.TenantId)
            .ToDictionary(
                g => g.Key,
                g =>
                {
                    var first = g.First();
                    return new TenantUserInfo(first.UserName, first.Email);
                });
    }

    public async Task<Result> DeleteUserAsync(string userId)
    {
        var user = await _userManager.FindByIdAsync(userId);

        return user != null ? await DeleteUserAsync(user) : Result.Success();
    }

    public async Task<Result> DeleteUserAsync(ApplicationUser user)
    {
        var result = await _userManager.DeleteAsync(user);

        return result.ToApplicationResult();
    }
}
