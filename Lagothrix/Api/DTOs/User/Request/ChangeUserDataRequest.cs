using System.ComponentModel.DataAnnotations;

namespace Api.DTOs.User.Request;

public record ChangeUserDataRequest(
    string? UserName,
    [EmailAddress] string? Email,
    string? Password);
