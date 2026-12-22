using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Api.DTOs.Lot.Response;
using Api.DTOs.User.Request;
using Api.DTOs.User.Response;
using Dal;
using Dal.Entities;
using FluentResults;
using Konscious.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.Data;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("/api")]
[AuthorizeLotManagement]
public partial class UsersController : Controller
{
    private readonly NpgsqlDbContext _context;
    private readonly byte[] _pepper;
    private const int DegreeOfParallelism = 1;
    private const int MemorySize = 65536;
    private const int Iterations = 2;
    internal const string UserNotFoundErrorMsg = "User Manager did not find current user";
    private readonly UserManager<UserEntity> _userManager;
    private readonly Regex _usernameRegex = UsernameRegex();
    private readonly Regex _emailRegex = EmailRegex();
    private readonly SignInManager<UserEntity> _signInManager;

    public UsersController(
        NpgsqlDbContext context,
        IConfiguration config,
        UserManager<UserEntity> userManager,
        SignInManager<UserEntity> signInManager)
    {
        _context = context;
        if (config["Pepper"] == null) throw new ApplicationException("No pepper in the project secrets.");
        _pepper = Encoding.UTF8.GetBytes(config["Pepper"]!, 0, 16);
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
        await _userManager.UpdateSecurityStampAsync(user);
        user.PasswordHash = _userManager.PasswordHasher.HashPassword(user, request.Password);

        await _context.Users.AddAsync(user, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);

        await _signInManager.SignInAsync(user, isPersistent: true, CookieAuthenticationDefaults.AuthenticationScheme);

        return Ok(new UserResponse(user.Id, user.UserName, user.Email, user.CreatedAt));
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
        return Ok(new UserResponse(user.Id, user.UserName!, user.Email!, user.CreatedAt));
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
        if (user == null) return BadRequest(UserNotFoundErrorMsg);
        UserResponse response = new(user.Id, user.UserName!, user.Email!, user.CreatedAt);
        return Ok(response);
    }

    [HttpPut]
    [Route("users/me")]
    public async Task<IActionResult> ChangeCurrentUserDataAsync(
        [FromBody] ChangeUserDataRequest request
        )
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return BadRequest(UserNotFoundErrorMsg);

        if (request.Username != null)
        {
            if (!_usernameRegex.IsMatch(request.Username))
                return BadRequest(request.Username);
            user.UserName = request.Username;
        }
        if (request.Password != null)
            user.PasswordHash = HashPassword(request.Password, _pepper);
        if (request.Email != null)
        {
            if (_context.Users.Any(u => u.Email == request.Email)) return Conflict(request.Email);
            if (!_emailRegex.IsMatch(request.Email)) return BadRequest(request.Email);
            user.Email = request.Email;
        }
        return Ok(new UserResponse(user.Id, user.UserName!, user.Email!, user.CreatedAt));
    }

    [HttpGet]
    [Route("users/me/lots")]
    public async Task<IActionResult> GetCurrentUserLotsAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return BadRequest(UserNotFoundErrorMsg);

        IReadOnlyCollection<LotResponse> response = [..
            _context.Lots.Where(lot => lot.User == user).Select(lot => new LotResponse(
                lot.Id,
                lot.Title,
                lot.Description,
                lot.Type,
                lot.EstimatedValue,
                lot.DesiredExchange,
                lot.Status,
                lot.CreatedAt,
                lot.PublishedAt,
                lot.AiEstimatedValue.EstimatedValue,
                lot.UserId,
                lot.CategoryId
                ))
            ];

        return Ok(response);
    }

    private static string HashPassword(string password, byte[] pepper)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(16);
        byte[] hash = Argon2idHash(password, MemorySize, Iterations, DegreeOfParallelism, salt, pepper);
        string b64(byte[] b) => Convert.ToBase64String(b).TrimEnd('=');
        return $"$argon2id$v=19$m=65536,t=2,p=1${b64(salt)}${b64(hash)}";
    }

    private static bool VerifyPassword(
        string password,
        int memSize,
        int itarations,
        int degOfParalellism,
        byte[] salt,
        byte[] pepper,
        byte[] expected)
    {
        byte[] actual = Argon2idHash(password, memSize, itarations, degOfParalellism, salt, pepper);
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }

    private static bool VerifyPassword(
        string password,
        string expectedPasswordDbRecord,
        byte[] pepper)
    {
        var passwordHashInfo = expectedPasswordDbRecord.Split('$', StringSplitOptions.RemoveEmptyEntries);
        var parameters = passwordHashInfo[2].Split(',').Select(x => int.Parse(x.Substring(2))).ToArray();
        (int memSize, int iterations, int degOfParalellism) = (parameters[0], parameters[1], parameters[2]);
        byte[] salt = FromBase64NoPadding(passwordHashInfo[3]);
        byte[] expectedHash = FromBase64NoPadding(passwordHashInfo[4]);
        return VerifyPassword(password, memSize, iterations, degOfParalellism, salt, pepper, expectedHash);
    }

    private static byte[] Argon2idHash(
        string password,
        int memSize,
        int iterations,
        int degOfParalellism,
        byte[] salt,
        byte[] pepper)
    {
        using var argon2 = new Argon2id(Encoding.UTF8.GetBytes(password))
        {
            Salt = salt,
            KnownSecret = pepper,
            DegreeOfParallelism = degOfParalellism,
            MemorySize = memSize,
            Iterations = iterations
        };
        return argon2.GetBytes(32);
    }

    private static byte[] FromBase64NoPadding(string s)
    {
        ArgumentNullException.ThrowIfNull(s);

        int rem = s.Length % 4;
        switch (rem)
        {
            case 0: break;
            case 2: s += "=="; break;
            case 3: s += "="; break;
            default:
                throw new FormatException("Invalid length of Base64 string.");
        }

        return Convert.FromBase64String(s);
    }

    [GeneratedRegex("^[a-zA-Z][a-zA-Z0-9_]{6,30}$")]
    private static partial Regex UsernameRegex();

    [GeneratedRegex("^((?!\\.)[\\w\\-_.]*[^.])(@\\w+)(\\.\\w+(\\.\\w+)?[^.\\W])$")]
    private static partial Regex EmailRegex();
}
