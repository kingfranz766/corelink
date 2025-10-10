using System.ComponentModel.DataAnnotations;
using System.Numerics;

namespace CoreLink.Models
{
    public class PurchaseOrder
    {
        public int Id { get; set; }

        [Required]
        public string Status { get; set; } = null!;

        [Required]
        public string ProductName { get; set; } = null!;

        [Required]
        [Range(0.01, double.MaxValue)]
        public float UnitPrice { get; set; }

        [Required]
        [Range(1, int.MaxValue)]
        public int Quantity { get; set; }

        [Required]
        public int StoreId { get; set; }

        [Required]
        public int SupplierId { get; set; }

        public float? Total { get; set; }

        [DataType(DataType.Date)]
        public DateTime Date { get; set; } = DateTime.UtcNow;

        public Store? Store { get; set; }
        public Supplier? Supplier { get; set; }
    }

}
