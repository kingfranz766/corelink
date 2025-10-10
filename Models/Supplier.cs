using System.ComponentModel.DataAnnotations;

namespace CoreLink.Models
{
    public class Supplier
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public string Name { get; set; } = null!;

        [Required]
        [EmailAddress]
        public string Email { get; set; } = null!;

        [Required]
        public string Contact { get; set; } = null!;

        [Required]
        public string Location { get; set; } = null!;

        [Required]
        public string Type { get; set; } = null!;

        public int StoreId { get; set; }
        
        //Navigation
        public List<PurchaseOrder>? PurchaseOrders { get; set; }
        public Store Store { get; set; } = null!;
    }
}
