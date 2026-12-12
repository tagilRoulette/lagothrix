using Microsoft.AspNetCore.Authorization;

namespace Logic.Services;

public record IsLotOwnerRequirement(string RouteParameterName) : IAuthorizationRequirement;