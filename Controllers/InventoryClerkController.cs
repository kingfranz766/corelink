using CoreLink.Data;
using CoreLink.Models;
using CoreLink.Services;
using CoreLink.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CoreLink.Controllers
{
    public class InventoryClerkController : Controller
    {
        private readonly CoreLinkContext _context;
        private readonly AuditService _auditService;

        public InventoryClerkController(CoreLinkContext context, AuditService auditservice)
        {
            _context = context;
            _auditService = auditservice;
        }

        public async Task<IActionResult> Index()
        {
            var storeId = HttpContext.Session.GetInt32("StoreId");
            if (storeId == null)
            {
                TempData["Error"] = "You need to be logged-in to access Corelink.";
                return RedirectToAction("Index", "Login");
            }

            // Get all cashiers
            var clerks = await _context.Users
                .Where(u => u.StoreId == storeId.Value && u.Role == "Inventory Clerk")
                .OrderBy(u => u.Firstname)
                .ThenBy(u => u.Lastname)
                .ToListAsync();

            var model = new InventoryClerkViewModel
            {
                Users = clerks,
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateClerk(InventoryClerkViewModel model)
        {
            if (!ModelState.IsValid)
            {
                TempData["Error"] = "Please fill in all required fields correctly.";
                return RedirectToAction("Index");
            }

            var storeId = HttpContext.Session.GetInt32("StoreId");
            if (storeId == null)
            {
                TempData["Error"] = "You must log in to add a cashier.";
                return RedirectToAction("Index", "Login");
            }

            if (await _context.Users.AnyAsync(u => u.Email == model.Email))
            {
                TempData["Error"] = "Email already exists.";
                return RedirectToAction("Index");
            }

            var passwordHasher = new PasswordHasher<User>();
            var newUser = new User
            {
                Firstname = model.Firstname,
                Lastname = model.Lastname,
                Email = model.Email,
                Contact = model.Contact,
                Role = "Inventory Clerk",
                StoreId = storeId.Value,
                IsEmailConfirmed = true
            };
            newUser.Password = passwordHasher.HashPassword(newUser, model.Password);

            try
            {
                _context.Users.Add(newUser);
                await _context.SaveChangesAsync();

                await _auditService.LogAsync(
                    action: "Create",
                    domain: "Clerk Management ",
                    details: $"Created inventory clerk '{newUser.Firstname} {newUser.Lastname}' with email '{newUser.Email}'.",
                    recordId: newUser.Id
                );

                TempData["Success"] = "Clerk account created successfully.";
            }
            catch
            {
                TempData["Error"] = "Something went wrong while saving.";
            }

            return RedirectToAction("Index");
        }
    }
}
