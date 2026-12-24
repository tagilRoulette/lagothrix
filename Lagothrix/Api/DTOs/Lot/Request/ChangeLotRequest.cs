using System.ComponentModel.DataAnnotations;
using Dal.Entities.Lot;

namespace Api.DTOs.Lot.Request;

public record ChangeLotRequest(

    string? Title,
    string? Description,
    Guid? CategoryId,
    LotType? LotType,
    [Range(1, int.MaxValue, ErrorMessage = "Value should be greater than or equal to 1")]
    decimal? EstimatedValue,
    string? DesiredExchange
);
