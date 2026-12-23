using Dal;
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
    private readonly NpgsqlDbContext _context;

    public LotManagementFilter(
        IAuthorizationService authService,
        AuthorizeLotManagementAttribute attribute,
        NpgsqlDbContext context)
    {
        _authService = authService;
        _attribute = attribute;
        _context = context;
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

        var lot = await _context.Lots.FindAsync(lotId);
        if (lot == null)
        {
            context.Result = new NotFoundResult();
            return;
        }

        var result = await _authService.AuthorizeAsync(
                    user,
                    lot,
                    new IsLotOwnerRequirement(_attribute.RouteParameterName));

        if (!result.Succeeded)
            context.Result = new ForbidResult();
    }
}