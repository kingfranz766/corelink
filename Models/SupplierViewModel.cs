using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;
using System.ComponentModel.DataAnnotations;

namespace CoreLink.Models
{
    public class SupplierViewModel
    {
        public Supplier NewSupplier { get; set; } = new();
        public PurchaseOrder NewPO { get; set; } = new();

        // Location via PSGC
        [Required]
        [Display(Name = "Region")]
        public string RegionCode { get; set; }

        [Required]
        [Display(Name = "Province")]
        public string ProvinceCode { get; set; }

        [Required]
        [Display(Name = "City / Municipality")]
        public string CityCode { get; set; }

        [Required]
        [Display(Name = "Barangay")]
        public string BarangayCode { get; set; }


        [ValidateNever]
        public List<SelectListItem> Regions { get; set; }

        [ValidateNever]
        public List<SelectListItem> Provinces { get; set; }

        [ValidateNever]
        public List<SelectListItem> Cities { get; set; }

        [ValidateNever]
        public List<SelectListItem> Barangays { get; set; }

        [ValidateNever]
        public List<SupplierWithStats> Suppliers { get; set; } = new();

        [ValidateNever]
        public int StoreId { get; set; }

    }
    public class SupplierWithStats : Supplier
    {
        public int OpenPOs { get; set; } = 0;
        public float PendingBalance { get; set; } = 0f;
        public List<PurchaseOrderSummary> RecentPOs { get; set; } = new();
    }

    public class PurchaseOrderSummary
    {
        public int Id { get; set; }
        public DateTime Date { get; set; }
        public string Status { get; set; } = "";
        public float Total { get; set; }
    }
}
