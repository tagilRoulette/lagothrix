using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Dal.Entities.Lot;
using Logic;

namespace Api.DTOs.Lot.Request;

public record GetAllLotsRequest
{
    public Guid? CategoryId { get; set; }
    public LotType? LotType { get; set; }
    public string? SearchQuery { get; set; }
    public PriceFork? EstimatedValueFork { get; set; }
    [DefaultValue(true)]
    public bool IsSortAscending { get; set; } = true;
    [DefaultValue("Title")]
    public string SortByFieldName { get; set; } = "Title";
}
