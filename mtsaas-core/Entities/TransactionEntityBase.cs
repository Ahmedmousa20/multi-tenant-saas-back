using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Core.Entities
{
    public class TransactionEntityBase
    {
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        [Key]
        public int Id { get; set; }

        public DateTime CreatedAt { get; set; }

        [StringLength(450)]
        public string? CreatedByUserId { get; set; }

        public DateTime? UpdatedAt { get; set; }

        [StringLength(450)]
        public string? UpdatedByUserId { get; set; }

        // Optimistic concurrency token. Mapped to the PostgreSQL system column "xmin"
        // in ApplicationDBContext, so no extra column is created for it.
        public uint RowVersion { get; set; }
    }
}
