using Logic.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using System.Security.Claims;

namespace Api;
public class LotManagementFilter : IAsyncAuthorizationFilter
{
    private readonly IAuthorizationService _authService;
    private readonly AuthorizeLotManagementAttribute _attribute;

    public LotManagementFilter(
        IAuthorizationService authService,
        AuthorizeLotManagementAttribute attribute)
    {
        _authService = authService;
        _attribute = attribute;
    }

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        // игнор если есть атрибут [AllowAnonymous]
        if (context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            return;

        var user = context.HttpContext.User;

        // 1. Общая проверка: пользователь должен быть аутентифицирован
        if (user.Identity?.IsAuthenticated != true)
        {
            context.Result = new UnauthorizedResult();
            return;
        }

        // 2. Параметр маршрута не задан - [Authorize]
        if (_attribute.RouteParameterName is null)
            return;

        // 3. Ресурсный режим
        if (!context.RouteData.Values.TryGetValue(_attribute.RouteParameterName, out var raw))
        {
            context.Result = new ForbidResult();
            return;
        }

        if (!Guid.TryParse(raw?.ToString(), out var lotId))
        {
            context.Result = new BadRequestResult();
            return;
        }

        var result = await _authService.AuthorizeAsync(
                    user,
                    lotId,
                    new IsLotOwnerRequirement(_attribute.RouteParameterName));

        if (!result.Succeeded)
            context.Result = new ForbidResult();
    }
}