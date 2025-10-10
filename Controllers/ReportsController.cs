using CoreLink.Data;
using CoreLink.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CoreLink.Controllers
{
    public class ReportsController : Controller
    {
        private readonly CoreLinkContext _context;

        public ReportsController(CoreLinkContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index(string range = "month", DateTime? startDate = null, DateTime? endDate = null)
        {
            var storeId = HttpContext.Session.GetInt32("StoreId");
            if (storeId == null)
            {
                TempData["Error"] = "You need to be logged-in to access Corelink.";
                return RedirectToAction("Index", "Login");
            }

            DateTime rangeStartDate, rangeEndDate;

            // Handle custom date range
            if (range.ToLower() == "custom" && startDate.HasValue && endDate.HasValue)
            {
                rangeStartDate = startDate.Value.Date;
                rangeEndDate = endDate.Value.Date.AddHours(23).AddMinutes(59).AddSeconds(59);

                ViewBag.CustomStartDate = startDate.Value.ToString("yyyy-MM-dd");
                ViewBag.CustomEndDate = endDate.Value.ToString("yyyy-MM-dd");
            }
            else
            {
                (rangeStartDate, rangeEndDate) = GetDateRange(range);
                ViewBag.CustomStartDate = "";
                ViewBag.CustomEndDate = "";
            }

            var products = await _context.Products
                .Where(p => p.StoreId == storeId && !p.IsArchived)
                .ToListAsync();

            var salesQuery = _context.Sales
                .Where(s => s.StoreId == storeId)
                .Include(s => s.Product)
                .ThenInclude(p => p.Category)
                .AsQueryable();

            if (range.ToLower() != "all")
            {
                salesQuery = salesQuery.Where(s => s.Date >= rangeStartDate && s.Date <= rangeEndDate);
            }

            var sales = await salesQuery.ToListAsync();

            var salesWithProducts = sales
                .Join(products,
                      s => s.ProductId,
                      p => p.Id,
                      (s, p) => new { s.Quantity, s.UnitPrice, p.CostPrice })
                .ToList();

            var totalSales = salesWithProducts.Sum(x => x.Quantity * x.UnitPrice);
            var unitsSold = salesWithProducts.Sum(x => x.Quantity);
            var avgOrderValue = salesWithProducts.Any() ? salesWithProducts.Average(x => x.Quantity * x.UnitPrice) : 0;
            var totalCost = salesWithProducts.Sum(x => x.Quantity * x.CostPrice);
            var grossMargin = totalSales > 0 ? (totalSales - totalCost) / totalSales * 100 : 0;

            List<string> salesTrendLabels;
            List<float> salesTrendData;
            var now = DateTime.Now;

            // Adjust trend calculation for custom range
            if (range.ToLower() == "custom" && startDate.HasValue && endDate.HasValue)
            {
                var daysDiff = (endDate.Value - startDate.Value).Days + 1;

                if (daysDiff <= 31)
                {
                    // Show daily trend
                    salesTrendLabels = Enumerable.Range(0, daysDiff)
                        .Select(d => startDate.Value.AddDays(d).ToString("MMM dd"))
                        .ToList();
                    salesTrendData = Enumerable.Range(0, daysDiff)
                        .Select(d => sales
                            .Where(s => s.Date.Date == startDate.Value.AddDays(d).Date)
                            .Sum(s => (float)(s.Quantity * s.UnitPrice)))
                        .ToList();
                }
                else if (daysDiff <= 365)
                {
                    // Show monthly trend
                    var months = new List<DateTime>();
                    var current = new DateTime(startDate.Value.Year, startDate.Value.Month, 1);
                    var end = new DateTime(endDate.Value.Year, endDate.Value.Month, 1);

                    while (current <= end)
                    {
                        months.Add(current);
                        current = current.AddMonths(1);
                    }

                    salesTrendLabels = months.Select(m => m.ToString("MMM yyyy")).ToList();
                    salesTrendData = months
                        .Select(m => sales
                            .Where(s => s.Date.Year == m.Year && s.Date.Month == m.Month)
                            .Sum(s => (float)(s.Quantity * s.UnitPrice)))
                        .ToList();
                }
                else
                {
                    // Show yearly trend
                    var years = sales.Select(s => s.Date.Year).Distinct().OrderBy(y => y).ToList();
                    salesTrendLabels = years.Select(y => y.ToString()).ToList();
                    salesTrendData = years
                        .Select(y => sales
                            .Where(s => s.Date.Year == y)
                            .Sum(s => (float)(s.Quantity * s.UnitPrice)))
                        .ToList();
                }
            }
            else
            {
                switch (range.ToLower())
                {
                    case "month":
                        int daysInMonth = DateTime.DaysInMonth(now.Year, now.Month);
                        salesTrendLabels = Enumerable.Range(1, daysInMonth).Select(d => d.ToString()).ToList();
                        salesTrendData = Enumerable.Range(1, daysInMonth)
                            .Select(d => sales
                                .Where(s => s.Date.Day == d && s.Date.Month == now.Month && s.Date.Year == now.Year)
                                .Sum(s => (float)(s.Quantity * s.UnitPrice)))
                            .ToList();
                        break;

                    case "quarter":
                        int currentQuarter = (now.Month - 1) / 3 + 1;
                        var quarterMonths = Enumerable.Range((currentQuarter - 1) * 3 + 1, 3).ToList();
                        salesTrendLabels = quarterMonths.Select(m => new DateTime(now.Year, m, 1).ToString("MMM")).ToList();
                        salesTrendData = quarterMonths
                            .Select(m => sales
                                .Where(s => s.Date.Month == m && s.Date.Year == now.Year)
                                .Sum(s => (float)(s.Quantity * s.UnitPrice)))
                            .ToList();
                        break;

                    case "year":
                        salesTrendLabels = Enumerable.Range(1, 12)
                            .Select(m => new DateTime(now.Year, m, 1).ToString("MMM"))
                            .ToList();
                        salesTrendData = Enumerable.Range(1, 12)
                            .Select(m => sales
                                .Where(s => s.Date.Month == m && s.Date.Year == now.Year)
                                .Sum(s => (float)(s.Quantity * s.UnitPrice)))
                            .ToList();
                        break;

                    case "all":
                    default:
                        var years = sales.Select(s => s.Date.Year).Distinct().OrderBy(y => y).ToList();
                        salesTrendLabels = years.Select(y => y.ToString()).ToList();
                        salesTrendData = years
                            .Select(y => sales
                                .Where(s => s.Date.Year == y)
                                .Sum(s => (float)(s.Quantity * s.UnitPrice)))
                            .ToList();
                        break;
                }
            }

            var topProducts = sales
                .GroupBy(s => s.ProductId)
                .Select(g => new
                {
                    ProductId = g.Key,
                    UnitsSold = g.Sum(x => x.Quantity),
                    TotalSales = g.Sum(x => x.Quantity * x.UnitPrice)
                })
                .OrderByDescending(x => x.TotalSales)
                .Take(5)
                .ToList();

            var topSellingProducts = topProducts
                .Join(products, t => t.ProductId, p => p.Id, (t, p) => new TopSellingProductDto
                {
                    ProductName = p.Name,
                    UnitsSold = t.UnitsSold,
                    TotalSales = t.TotalSales,
                }).ToList();

            var lowStockProducts = products
                .Where(p => p.QuantityOnHand <= 10)
                .Select(p => new LowStockProductDto
                {
                    Sku = p.Sku,
                    ProductName = p.Name,
                    Quantity = p.QuantityOnHand
                })
                .OrderBy(p => p.Quantity)
                .ToList();

            var categoryMix = sales
                .Where(s => s.Product != null && s.Product.Category != null)
                .GroupBy(s => s.Product.Category.Name)
                .Select(g => new CategoryMixDto
                {
                    CategoryName = g.Key,
                    UnitsSold = g.Sum(x => x.Quantity)
                })
                .OrderByDescending(c => c.UnitsSold)
                .ToList();

            var viewModel = new ReportsViewModel
            {
                Products = products,
                Sales = sales,
                TopSellingProducts = topSellingProducts,
                LowStockProducts = lowStockProducts,
                CategoryMix = categoryMix,
                TotalSales = totalSales,
                UnitsSold = unitsSold,
                AvgOrderValue = avgOrderValue,
                GrossMargin = grossMargin,
                SalesTrendLabels = salesTrendLabels,
                SalesTrendData = salesTrendData
            };

            ViewBag.Range = range;
            ViewBag.RangeOptions = new SelectList(
                new[]
                {
                    new { Value = "month", Text = "This Month" },
                    new { Value = "quarter", Text = "This Quarter" },
                    new { Value = "year", Text = "This Year" },
                    new { Value = "all", Text = "All Time" },
                    new { Value = "custom", Text = "Custom Range" }
                }, "Value", "Text", range);

            ViewBag.StartDate = rangeStartDate;
            ViewBag.EndDate = rangeEndDate;
            ViewBag.DateRangeDisplay = GetDateRangeDisplay(range, rangeStartDate, rangeEndDate, startDate, endDate);

            return View(viewModel);
        }

        private (DateTime start, DateTime end) GetDateRange(string range)
        {
            var now = DateTime.Now;
            switch (range.ToLower())
            {
                case "month":
                    var startOfMonth = new DateTime(now.Year, now.Month, 1);
                    var endOfMonth = startOfMonth.AddMonths(1).AddDays(-1);
                    return (startOfMonth, endOfMonth);

                case "quarter":
                    int quarter = (now.Month - 1) / 3 + 1;
                    var startOfQuarter = new DateTime(now.Year, (quarter - 1) * 3 + 1, 1);
                    var endOfQuarter = startOfQuarter.AddMonths(3).AddDays(-1);
                    return (startOfQuarter, endOfQuarter);

                case "year":
                    var startOfYear = new DateTime(now.Year, 1, 1);
                    var endOfYear = new DateTime(now.Year, 12, 31);
                    return (startOfYear, endOfYear);

                case "all":
                default:
                    return (DateTime.MinValue, DateTime.MaxValue);
            }
        }

        private string GetDateRangeDisplay(string range, DateTime startDate, DateTime endDate, DateTime? customStart = null, DateTime? customEnd = null)
        {
            switch (range.ToLower())
            {
                case "month":
                    return startDate.ToString("MMMM yyyy");
                case "quarter":
                    int quarter = (startDate.Month - 1) / 3 + 1;
                    return $"Q{quarter} {startDate.Year}";
                case "year":
                    return startDate.Year.ToString();
                case "all":
                    return "All Time";
                case "custom":
                    if (customStart.HasValue && customEnd.HasValue)
                    {
                        return $"{customStart.Value:MMM dd, yyyy} - {customEnd.Value:MMM dd, yyyy}";
                    }
                    return "Custom Range";
                default:
                    return $"{startDate:MMM dd} - {endDate:MMM dd, yyyy}";
            }
        }
    }
}