using CoreLink.Data;
using CoreLink.Models;
using CoreLink.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using System.Security.Cryptography;

namespace CoreLink.Controllers
{
    public class RegisterController : Controller
    {
        private readonly CoreLinkContext _context;
        private readonly PsgcService _psgcService;
        private readonly EmailService _emailService;

        public RegisterController(CoreLinkContext context, PsgcService psgcService, EmailService emailService)
        {
            _context = context;
            _psgcService = psgcService;
            _emailService = emailService;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var model = new RegisterViewModel
            {
                Regions = await _psgcService.GetRegionsAsync(),
                Provinces = new List<SelectListItem>(),
                Cities = new List<SelectListItem>(),
                Barangays = new List<SelectListItem>()
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (!ModelState.IsValid)
            {
                model.Regions = await _psgcService.GetRegionsAsync();
                model.Provinces = string.IsNullOrEmpty(model.RegionCode) ? new List<SelectListItem>() : await _psgcService.GetProvincesAsync(model.RegionCode);
                model.Cities = string.IsNullOrEmpty(model.ProvinceCode) ? new List<SelectListItem>() : await _psgcService.GetCitiesAsync(model.ProvinceCode);
                model.Barangays = string.IsNullOrEmpty(model.CityCode) ? new List<SelectListItem>() : await _psgcService.GetBarangaysAsync(model.CityCode);
                return View("Index", model);
            }

            if (await _context.Users.AnyAsync(u => u.Email == model.Email))
            {
                ModelState.AddModelError("Email", "Email is already registered.");
                return View("Index", model);
            }

            var regionName = await _psgcService.GetRegionName(model.RegionCode);
            var provinceName = await _psgcService.GetProvinceName(model.ProvinceCode);
            var cityName = await _psgcService.GetCityName(model.CityCode);
            var barangayName = await _psgcService.GetBarangayName(model.BarangayCode);

            var address = $"{barangayName}, {cityName}, {provinceName}, {regionName}".Trim().Trim(',');

            var store = new Store { Name = model.StoreName, Location = address };
            _context.Stores.Add(store);
            await _context.SaveChangesAsync();

            var user = new User
            {
                Firstname = model.Firstname,
                Lastname = model.Lastname,
                Email = model.Email,
                Contact = model.Contact,
                StoreId = store.Id,
                CreatedAt = DateTime.UtcNow,
                IsEmailConfirmed = false,
                EmailConfirmationToken = GenerateToken(),
                EmailConfirmationTokenExpiry = DateTime.UtcNow.AddHours(24),
            };

            var passwordHasher = new PasswordHasher<User>();
            user.Password = passwordHasher.HashPassword(user, model.Password);

            _context.Users.Add(user);
            await _context.SaveChangesAsync();

            // =======================
            // Populate default categories
            // =======================
            var defaultCategories = new List<string>
            {
                "Snacks",
                "Beverages",
                "Condiments",
                "Fruits",
                "Candies",
                "Sweets",
                "Instant",
                "Dairy"
            };

            foreach (var cat in defaultCategories)
            {
                var category = new Category
                {
                    Name = cat,
                    StoreId = store.Id,
                };
                _context.Categories.Add(category);
            }
            await _context.SaveChangesAsync();

            var confirmationLink = Url.Action("ConfirmEmail", "Register",
                new { email = user.Email, token = user.EmailConfirmationToken },
                Request.Scheme);

            await _emailService.SendEmailAsync(user.Email, "Confirm your email",
                $@"
                <p>Hi {user.Firstname},</p>
                <p>Thanks for signing up with <b>CoreLink</b>! To complete your registration and secure your account, please confirm your email by clicking the link below:</p>
                <p><a href='{confirmationLink}' style='background-color:#007bff;color:#ffffff;padding:10px 15px;text-decoration:none;border-radius:5px;'>Confirm Email</a></p>
                <p>This link will expire in 24 hours.</p>
                <p>If you didn’t create an account, you can safely ignore this email.</p>
                <p>Best regards,<br/>The CoreLink Team</p>
            ");

            TempData["Message"] = "Registration successful! Please check your email to confirm your account.";
            return RedirectToAction("Index", "Login");
        }


        public async Task<IActionResult> ConfirmEmail(string email, string token)
        {
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == email && u.EmailConfirmationToken == token);
            if (user == null || user.EmailConfirmationTokenExpiry < DateTime.UtcNow)
            {
                TempData["Error"] = "Invalid or expired confirmation link.";
                return RedirectToAction("Index", "Login");
            }

            user.IsEmailConfirmed = true;
            user.EmailConfirmationToken = null;
            user.EmailConfirmationTokenExpiry = null;
            await _context.SaveChangesAsync();

            TempData["Message"] = "Your email has been confirmed! You can now log in.";
            return RedirectToAction("Index", "Login");
        }
        private string GenerateToken() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));

        public async Task<IActionResult> GetProvinces(string regionCode)
        {
            var provinces = await _psgcService.GetProvincesAsync(regionCode);
            return Json(provinces);
        }

        public async Task<IActionResult> GetCities(string provinceCode)
        {
            var cities = await _psgcService.GetCitiesAsync(provinceCode);
            return Json(cities);
        }

        public async Task<IActionResult> GetBarangays(string cityCode)
        {
            var barangays = await _psgcService.GetBarangaysAsync(cityCode);
            return Json(barangays);
        }

    }
}
