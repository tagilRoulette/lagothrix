using Dal.Entities.Lot;

namespace Dal.Entities;
public class FavoriteLotEntity
{
    public DateTime AddedAt { get; set; }

    public Guid UserId { get; set; }
    public UserEntity User { get; set; }

    public Guid LotId { get; set; }
    public LotEntity Lot { get; set; }
}
