using System.Text.RegularExpressions;
using Api.DTOs.Lot.Response;
using Api.DTOs.User.Request;
using Api.DTOs.User.Response;
using Dal;
using Dal.Entities;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Api.Controllers;

[ApiController]
[Route("/api")]
[AuthorizeLotManagement]
public partial class UsersController : Controller
{
    private readonly NpgsqlDbContext _context;
    private readonly UserManager<UserEntity> _userManager;
    private readonly Regex _usernameRegex = UsernameRegex();
    private readonly SignInManager<UserEntity> _signInManager;

    public UsersController(
        NpgsqlDbContext context,
        UserManager<UserEntity> userManager,
        SignInManager<UserEntity> signInManager)
    {
        _context = context;
        _userManager = userManager;
        _signInManager = signInManager;
    }

    [HttpPost]
    [AllowAnonymous]
    [Route("auth/register")]
    public async Task<IActionResult> Create(
        [FromBody] CreateUserRequest request,
        CancellationToken cancellationToken
        )
    {
        if (_context.Users.Any(user => user.Email == request.Email))
            return Conflict(request.Email);
        if (_context.Users.Any(user => user.NormalizedUserName == _userManager.NormalizeName(request.UserName)))
            return Conflict(request.UserName);

        UserEntity user = new()
        {
            Id = Guid.NewGuid(),
            Email = request.Email,
            CreatedAt = DateTime.UtcNow,
            UserName = request.UserName,
        };

        await _userManager.UpdateNormalizedEmailAsync(user);
        await _userManager.UpdateNormalizedUserNameAsync(user);
        user.PasswordHash = _userManager.PasswordHasher.HashPassword(user, request.Password);
        await _userManager.UpdateSecurityStampAsync(user);

        await _context.Users.AddAsync(user, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);

        await _signInManager.SignInAsync(user, isPersistent: true, CookieAuthenticationDefaults.AuthenticationScheme);

        return Ok(UserResponse.FromEntity(user));
    }

    [HttpPost]
    [AllowAnonymous]
    [Route("auth/login")]
    public async Task<IActionResult> Login(
        [FromBody] LoginRequest request)
    {
        var user = await _userManager.FindByEmailAsync(request.Email);
        if (user == null) return NotFound(request.Email);

        var signInResult = await _signInManager.PasswordSignInAsync(user, request.Password, isPersistent: true, lockoutOnFailure: false);
        if (!signInResult.Succeeded) return BadRequest(request);
        return Ok(UserResponse.FromEntity(user));
    }

    [HttpPost]
    [Route("auth/logout")]
    public async Task<NoContentResult> Logout()
    {
        await _signInManager.SignOutAsync();
        return NoContent();
    }

    [HttpGet]
    [Route("users/me")]
    public async Task<IActionResult> GetCurrentUserDataAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();
        return Ok(UserResponse.FromEntity(user));
    }

    [HttpPut]
    [Route("users/me")]
    public async Task<IActionResult> ChangeCurrentUserDataAsync(
        [FromBody] ChangeUserDataRequest request
        )
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        if (request.UserName != null)
        {
            if (!_usernameRegex.IsMatch(request.UserName))
                return UnprocessableEntity(request.UserName);
            if (_context.Users.Any(u => u.UserName == request.UserName))
                return Conflict(request.UserName);
            user.UserName = request.UserName;
            await _userManager.UpdateNormalizedUserNameAsync(user);
        }
        if (request.Password != null)
        {
            var isPasswordValid = await ValidatePasswordAsync(request.Password, user);
            if (!isPasswordValid) return UnprocessableEntity(request.Password);
            user.PasswordHash = _userManager.PasswordHasher.HashPassword(user, request.Password);
        }
        if (request.Email != null)
        {
            if (_context.Users.Any(u => u.Email == request.Email))
                return Conflict(request.Email);
            user.Email = request.Email;
            await _userManager.UpdateNormalizedEmailAsync(user);
        }
        await _userManager.UpdateSecurityStampAsync(user);
        _context.SaveChanges();
        return Ok(UserResponse.FromEntity(user));
    }

    private async Task<bool> ValidatePasswordAsync(string password, UserEntity user)
    {
        foreach (var validator in _userManager.PasswordValidators)
        {
            var identityResult = await validator.ValidateAsync(_userManager, user, password);
            if (!identityResult.Succeeded) return false;
        }
        return true;
    }

    [HttpGet]
    [Route("users/me/lots")]
    public async Task<IActionResult> GetCurrentUserLotsAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        IReadOnlyCollection<LotResponse> lots = [..
            _context.Lots
            .Include(lot => lot.AiEstimatedValue)
            .Where(lot => lot.User == user)
            .Select(lot => LotResponse.FromEntity(lot))
            ];

        return Ok(new LotsListResponse(lots));
    }

    [HttpGet]
    [Route("users/me/favorite/lots")]
    public async Task<IActionResult> GetCurrentUserFavoriteLotsAsync()
    {
        throw new NotImplementedException();
        //var user = await _userManager.GetUserAsync(User);
        //if (user == null) return Unauthorized();

        //IReadOnlyCollection<LotResponse> lots = [..
        //    user.FavoriteLots.Select(LotResponse.FromEntity)
        //    ];

        //return Ok(new LotsListResponse(lots));
    }

    [GeneratedRegex("^[a-zA-Z][a-zA-Z0-9_]{6,30}$")]
    private static partial Regex UsernameRegex();
}
