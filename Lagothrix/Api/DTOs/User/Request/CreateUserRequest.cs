using System.ComponentModel.DataAnnotations;

namespace Api.DTOs.User.Request;

public record CreateUserRequest(
    string UserName,
    [EmailAddress] string Email,
    string Password);