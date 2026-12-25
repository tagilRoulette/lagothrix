using System.ComponentModel.DataAnnotations;
using Api.Controllers;

namespace Api.DTOs.User.Request;

public record CreateUserRequest(
    [RegularExpression(UsersController.UsernameRegexPattern)] string UserName,
    [EmailAddress] string Email,
    string Password);