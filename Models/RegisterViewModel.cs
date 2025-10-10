using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace CoreLink.Models
{
    public class RegisterViewModel
    {
        [Required]
        [Display(Name = "First Name")]
        public string Firstname { get; set; }

        [Required]
        [Display(Name = "Last Name")]
        public string Lastname { get; set; }

        [Required]
        [EmailAddress]
        [Display(Name = "Email Address")]
        public string Email { get; set; }

        [Required]
        [DataType(DataType.Password)]
        public string Password { get; set; }

        [Required]
        [DataType(DataType.Password)]
        [Compare("Password", ErrorMessage = "Passwords do not match.")]
        [Display(Name = "Confirm Password")]
        public string ConfirmPassword { get; set; }

        [Required]
        [Display(Name = "Phone Number")]
        public string Contact { get; set; }

        [Required]
        [Display(Name = "Store Name")]
        public string StoreName { get; set; }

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

        [Required(ErrorMessage = "You must agree to the terms.")]
        [Display(Name = "Agree to Terms")]
        public bool AgreeToTerms { get; set; }
    }
}
