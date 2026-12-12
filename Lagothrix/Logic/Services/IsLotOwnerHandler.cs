using Dal.Entities;
using Dal.Entities.Lot;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;

namespace Logic.Services;
public class IsLotOwnerHandler : AuthorizationHandler<IsLotOwnerRequirement, LotEntity>
{
    private readonly UserManager<UserEntity> _userManager;
    public IsLotOwnerHandler(UserManager<UserEntity> userManager)
    {
        _userManager = userManager;
    }

    protected override async Task HandleRequirementAsync(
         AuthorizationHandlerContext context,
         IsLotOwnerRequirement requirement,
         LotEntity resource)
    {
        var appUser = await _userManager.GetUserAsync(context.User);
        if (appUser == null) return;
        if (resource.UserId == appUser.Id) context.Succeed(requirement);
    }
}
