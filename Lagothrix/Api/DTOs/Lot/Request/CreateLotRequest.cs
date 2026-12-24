using System.ComponentModel.DataAnnotations;
using Dal.Entities.Lot;

namespace Api.DTOs.Lot.Request;

public record CreateLotRequest
{
    public string Title { get; set; }
    public string Description { get; set; }
    public Guid CategoryId { get; set; }
    public LotType LotType { get; set; }
    [Range(typeof(decimal), "1", "79228162514264337593543950335", ErrorMessage = "Value should be greater than or equal to 1")]
    public decimal? EstimatedValue { get; set; }
    public string? DesiredExchange { get; set; }
}
