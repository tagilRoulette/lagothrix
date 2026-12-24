using Dal.Entities;
using Dal.Entities.Lot;

namespace Logic.Models;
public record LotModel
(
    Guid Id,
    string Title,
    string? Description,
    LotType Type,
    decimal? EstimatedValue,
    string? DesiredExchange,
    LotStatus Status,
    DateTime CreatedAt,
    DateTime PublishedAt,
    decimal? AiEstimatedValue,
    UserEntity Owner,
    CategoryEntity Category)
{
    public static LotModel FromEntity(LotEntity lot, decimal aiEstimatedValue)
    {
        return new(
            lot.Id, lot.Title, lot.Description, lot.Type, lot.EstimatedValue,
            lot.DesiredExchange, lot.Status, lot.CreatedAt, lot.PublishedAt,
            aiEstimatedValue, lot.User, lot.Category);
    }
}
