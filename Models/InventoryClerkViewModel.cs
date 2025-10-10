using System.ComponentModel.DataAnnotations;

namespace CoreLink.Models
{
    public class InventoryClerkViewModel
    {
        [Required]
        public string Firstname { get; set; } = null!;

        [Required]
        public string Lastname { get; set; } = null!;

        [Required]
        [EmailAddress]
        public string Email { get; set; } = null!;

        [Required]
        [StringLength(11, ErrorMessage = "Contact must be 11 digits")]
        public string Contact { get; set; } = null!;

        [Required]
        [DataType(DataType.Password)]
        public string Password { get; set; } = null!;

        [Required]
        [DataType(DataType.Password)]
        [Compare("Password", ErrorMessage = "Passwords do not match.")]
        public string ConfirmPassword { get; set; } = null!;

        // Existing properties
        public List<User> Users { get; set; } = new();
    }
}
