using CoreLink.Data;
using CoreLink.Models;
using CoreLink.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CoreLink.Controllers
{
    public class ProfileController : Controller
    {
        private readonly CoreLinkContext _context;
        private readonly AuditService _auditService;

        public ProfileController(CoreLinkContext context, AuditService auditService)
        {
            _context = context;
            _auditService = auditService;
        }

        public async Task<IActionResult> Index()
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                TempData["Error"] = "You must log in to view your profile.";
                return RedirectToAction("Index", "Login");
            }

            var user = await _context.Users
                .Include(u => u.Store)
                .FirstOrDefaultAsync(u => u.Id == userId);

            if (user == null) return NotFound();

            var vm = new ProfileViewModel
            {
                FirstName = user.Firstname,
                LastName = user.Lastname,
                StoreName = user.Store?.Name ?? "No Store",
                Location = user.Store?.Location ?? "Location not specified",
                Email = user.Email,
                Contact = user.Contact
            };

            return View(vm);
        }

        public IActionResult ChangePassword()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(string currentPassword, string newPassword, string confirmPassword)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null) return RedirectToAction("Index", "Login");

            var user = await _context.Users.FindAsync(userId);
            if (user == null) return NotFound();

            if (newPassword != confirmPassword)
            {
                TempData["Error"] = "Passwords do not match.";
                return View();
            }

            var passwordHasher = new PasswordHasher<User>();

            var verification = passwordHasher.VerifyHashedPassword(user, user.Password, currentPassword);
            if (verification == PasswordVerificationResult.Failed)
            {
                TempData["Error"] = "Current password is incorrect.";
                return View();
            }

            user.Password = passwordHasher.HashPassword(user, newPassword);
            await _context.SaveChangesAsync();

            await _auditService.LogAsync(
                action: "Update",
                domain: "Authentication",
                recordId: user.Id,
                details: "User changed their password."
            );

            TempData["Success"] = "Password changed successfully.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateProfile(ProfileViewModel model)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null) return RedirectToAction("Index", "Login");

            // Get the user along with their store
            var user = await _context.Users
                .Include(u => u.Store)
                .FirstOrDefaultAsync(u => u.Id == userId);

            if (user == null) return NotFound();

            // Update allowed fields
            user.Firstname = model.FirstName;
            user.Lastname = model.LastName;
            user.Contact = model.Contact;

            // Update the store name directly
            if (user.Store != null)
            {
                user.Store.Name = model.StoreName;
            }

            await _context.SaveChangesAsync();

            await _auditService.LogAsync(
                action: "Update",
                domain: "User",
                recordId: user.Id,
                details: "User updated their profile information."
            );

            TempData["Success"] = "Profile updated successfully!";
            return RedirectToAction("Index");
        }

    }
}
