using System.ComponentModel.DataAnnotations;

namespace Api.DTOs.Lot.Request;

public record RecommendedLotsPriceDeltaRequest(
    [Range(typeof(decimal), "1", "79228162514264337593543950335", ErrorMessage = "Value should be greater than or equal to 1")]
    decimal Delta,
    DeltaType DeltaType);

public enum DeltaType
{
    Absolute = 0,
    Percent = 1
}
