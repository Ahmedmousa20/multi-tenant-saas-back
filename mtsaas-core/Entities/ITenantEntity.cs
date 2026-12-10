namespace Core.Entities
{
    // Marks an entity as owned by one tenant.
    // ApplicationDBContext adds a global query filter on TenantId for every entity that implements it,
    // fills TenantId on insert and rejects any change to a row of another tenant.
    public interface ITenantEntity
    {
        int TenantId { get; set; }
    }
}
