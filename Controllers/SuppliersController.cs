using CoreLink.Data;
using CoreLink.Models;
using CoreLink.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CoreLink.Controllers
{
    public class SuppliersController : Controller
    {
        private readonly CoreLinkContext _context;
        private readonly PsgcService _psgcService;
        private readonly AuditService _auditService;

        public SuppliersController(CoreLinkContext context, PsgcService psgcService, AuditService auditService)
        {
            _context = context;
            _psgcService = psgcService;
            _auditService = auditService;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var storeId = HttpContext.Session.GetInt32("StoreId");
            if (storeId == null)
            {
                TempData["Error"] = "You need to be logged-in to access Corelink.";
                return RedirectToAction("Index", "Login");
            }

            var supplierList = await _context.Suppliers
                .Where(s => s.StoreId == storeId.Value)
                .OrderBy(s => s.Name)
                .ToListAsync();

            var purchaseOrders = await _context.PurchaseOrders
                .Where(po => po.StoreId == storeId.Value)
                .OrderByDescending(po => po.Date)
                .ToListAsync();

            var suppliersWithStats = supplierList.Select(s =>
            {
                var supplierPOs = purchaseOrders.Where(po => po.SupplierId == s.Id).ToList();

                var pendingPOs = supplierPOs.Where(po => po.Status == "Pending").ToList();

                return new SupplierWithStats
                {
                    Id = s.Id,
                    Name = s.Name,
                    Email = s.Email,
                    Contact = s.Contact,
                    Type = s.Type,
                    Location = s.Location,
                    StoreId = s.StoreId,

                    OpenPOs = supplierPOs.Count,

                    PendingBalance = pendingPOs.Sum(po => po.UnitPrice * po.Quantity),

                    RecentPOs = supplierPOs
                        .OrderByDescending(po => po.Date)
                        .Take(3)
                        .Select(po => new PurchaseOrderSummary
                        {
                            Id = po.Id,
                            Date = po.Date,
                            Status = po.Status,
                            Total = po.Status == "Cancelled" ? 0 : po.UnitPrice * po.Quantity
                        })
                        .ToList()
                };
            })
            .OrderBy(s => s.Name)
            .ToList();

            // Build the ViewModel
            var model = new SupplierViewModel
            {
                Regions = await _psgcService.GetRegionsAsync(),
                Provinces = new List<SelectListItem>(),
                Cities = new List<SelectListItem>(),
                Barangays = new List<SelectListItem>(),
                Suppliers = suppliersWithStats,
                StoreId = storeId.Value
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(SupplierViewModel model)
        {
            var storeId = HttpContext.Session.GetInt32("StoreId");
            if (storeId == null) return RedirectToAction("Index", "Login");

            // Fetch PSGC names for full location
            var regionName = await _psgcService.GetRegionName(model.RegionCode);
            var provinceName = await _psgcService.GetProvinceName(model.ProvinceCode);
            var cityName = await _psgcService.GetCityName(model.CityCode);
            var barangayName = await _psgcService.GetBarangayName(model.BarangayCode);

            // Concatenate full location
            model.NewSupplier.Location = $"{barangayName}, {cityName}, {provinceName}, {regionName}".Trim().Trim(',');

            var supplier = new Supplier
            {
                Name = model.NewSupplier.Name,
                Email = model.NewSupplier.Email,
                Contact = model.NewSupplier.Contact,
                Location = model.NewSupplier.Location,
                Type = model.NewSupplier.Type,
                StoreId = storeId.Value
            };

            _context.Suppliers.Add(supplier);
            await _context.SaveChangesAsync();

            await _auditService.LogAsync(
                action: "Create",
                domain: "Supplier",
                recordId: supplier.Id,
                details: $"Created new supplier: {supplier.Name}"
            );

            TempData["SuccessMessage"] = "Suppliers added successfully.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreatePO(SupplierViewModel model)
        {
            var storeId = HttpContext.Session.GetInt32("StoreId");
            if (storeId == null) return RedirectToAction("Index", "Login");

            var newPO = model.NewPO;

            if (string.IsNullOrWhiteSpace(newPO.ProductName) ||
                newPO.UnitPrice <= 0 ||
                newPO.Quantity < 1 ||
                newPO.SupplierId == 0)
            {
                TempData["ErrorMessage"] = "Please fill all required fields with valid values.";
                return RedirectToAction("Index");
            }

            newPO.StoreId = storeId.Value;
            newPO.Date = DateTime.UtcNow; 

            _context.PurchaseOrders.Add(newPO);
            await _context.SaveChangesAsync();

            await _auditService.LogAsync(
                action: "Create",
                domain: "Supplier",
                recordId: newPO.Id,
                details: $"Created new purchase order for supplier ID {newPO.SupplierId} ({newPO.ProductName}, Qty: {newPO.Quantity}, Price: {newPO.UnitPrice})"
            );

            TempData["SuccessMessage"] = "Purchase Order created successfully.";
            return RedirectToAction("Index");
        }

        [HttpGet]
        public async Task<JsonResult> GetProvinces(string regionCode)
        {
            var provinces = await _psgcService.GetProvincesAsync(regionCode);
            return Json(provinces);
        }

        [HttpGet]
        public async Task<JsonResult> GetCities(string provinceCode)
        {
            var cities = await _psgcService.GetCitiesAsync(provinceCode);
            return Json(cities);
        }

        [HttpGet]
        public async Task<JsonResult> GetBarangays(string cityCode)
        {
            var barangays = await _psgcService.GetBarangaysAsync(cityCode);
            return Json(barangays);
        }
    }
}
