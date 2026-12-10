namespace Core.Entities
{
    // Base class of every tenant-owned table (categories, products, orders, ...).
    public class TenantEntityBase : TransactionEntityBase, ITenantEntity
    {
        public int TenantId { get; set; }
    }
}
