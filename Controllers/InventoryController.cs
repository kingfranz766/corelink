using CoreLink.Data;
using CoreLink.Models;
using CoreLink.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using System.Linq.Expressions;

namespace CoreLink.Controllers
{
    public class InventoryController : Controller
    {
        private readonly CoreLinkContext _context;
        private readonly AuditService _auditService;
        public InventoryController(CoreLinkContext context, AuditService auditService)
        {
            _context = context;
            _auditService = auditService;
        }
        public async Task<IActionResult> Index()
        {
            var storeId = HttpContext.Session.GetInt32("StoreId");
            if (storeId == null) {
                TempData["Error"] = "You need to be logged-in to access Corelink.";
                return RedirectToAction("Index", "Login");
            }

            var products =  await _context.Products
            .Where(p => p.StoreId == storeId)  
            .Include(p => p.Category)
            .Include(p => p.Brand)
            .Include(p => p.Batches)
            .OrderBy(p => p.IsArchived)     
            .ThenBy(p => p.Name)
            .ToListAsync();


            var model = new InventoryViewModel
            {
                Products = products,
                Categories = _context.Categories
                    .Where(c => c.StoreId == storeId)
                    .OrderBy(c => c.Name)
                    .ToList(),
                Brands = _context.Brands
                    .Where(b => b.StoreId == storeId)
                    .OrderBy(b => b.Name)
                    .ToList()
            };

            return View(model);
        }

    }
}
