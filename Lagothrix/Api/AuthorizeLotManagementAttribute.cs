using Logic.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public class AuthorizeLotManagementAttribute : TypeFilterAttribute
{
    public string? RouteParameterName { get; }

    public AuthorizeLotManagementAttribute() : base(typeof(LotManagementFilter))
        => Arguments = [this];

    public AuthorizeLotManagementAttribute(string routeParameterName) : base(typeof(LotManagementFilter))
    {
        RouteParameterName = routeParameterName;
        Arguments = [this];
    }
}