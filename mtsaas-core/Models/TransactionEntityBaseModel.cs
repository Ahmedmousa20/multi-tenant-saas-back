namespace Core.Models
{
    // Base class of the DTOs of entities that inherit from TransactionEntityBase.
    public class TransactionEntityBaseModel
    {
        public int? Id { get; set; }
        public DateTime? CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }

        // Must be sent back on update (optimistic concurrency).
        public uint? RowVersion { get; set; }
    }
}
