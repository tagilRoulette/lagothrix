using System.ComponentModel.DataAnnotations;

namespace Api.DTOs.Lot.Request;

public record RecommendedLotsPriceDeltaRequest(
    [Range(1, int.MaxValue, ErrorMessage = "Value should be greater than or equal to 1")]
    decimal Delta,
    DeltaType DeltaType);

public enum DeltaType
{
    Absolute = 0,
    Percent = 1
}
