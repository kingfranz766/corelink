using CoreLink.Models;
using System.ComponentModel.DataAnnotations;

public class InventoryViewModel
{
    public List<Category> Categories { get; set; } = new();
    public List<Brand> Brands { get; set; } = new();
    public List<Product> Products { get; set; } = new();

    // For the modals
    public Category NewCategory { get; set; } = new();
    public Brand NewBrand { get; set; } = new();
    public Product NewProduct { get; set; } = new();

    // Edited product
    public Product EditedProduct { get; set; } = new();

    public Dictionary<int, List<ProductBatch>> ProductBatches { get; set; } = new();
    public AddStockModel NewStock { get; set; } = new();

}

public class AddStockModel
{
    [Required]
    public int ProductId { get; set; }

    [Required]
    [Range(1, int.MaxValue)]
    public int Quantity { get; set; }

    [Required]
    public DateOnly ExpirationDate { get; set; }
}

