using CoreLink.Data;
using CoreLink.Models;
using CoreLink.Services;
using iText.IO.Font.Constants;
using iText.Kernel.Font;
using iText.Kernel.Pdf;
using iText.Layout;
using iText.Layout.Element;
using iText.Layout.Properties;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OfficeOpenXml;
using System.Diagnostics;

namespace CoreLink.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly CoreLinkContext _context;
        private readonly AuditService _auditService;

        public HomeController(ILogger<HomeController> logger, CoreLinkContext context, AuditService auditService)
        {
            _logger = logger;
            _context = context;
            _auditService = auditService;
        }

        public async Task<IActionResult> Index(string range = "this-week", DateTime? startDate = null, DateTime? endDate = null)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            var storeId = HttpContext.Session.GetInt32("StoreId");

            if (userId == null || storeId == null)
            {
                TempData["Error"] = "You need to be logged-in to access Corelink.";
                return RedirectToAction("Index", "Login");
            }

            ViewData["IsLoggedIn"] = true;
            ViewData["UserName"] = HttpContext.Session.GetString("UserName");
            ViewData["UserEmail"] = HttpContext.Session.GetString("UserEmail");

            var vm = await GetDashboardData(range, storeId.Value, startDate, endDate);

            // Set custom date values for form
            if (range == "custom" && startDate.HasValue && endDate.HasValue)
            {
                ViewBag.CustomStartDate = startDate.Value.ToString("yyyy-MM-dd");
                ViewBag.CustomEndDate = endDate.Value.ToString("yyyy-MM-dd");
            }
            else
            {
                ViewBag.CustomStartDate = "";
                ViewBag.CustomEndDate = "";
            }

            ViewBag.Ranges = new Dictionary<string, string>
            {
                { "this-week", "This week" },
                { "last-week", "Last week" },
                { "this-month", "This month" },
                { "last-month", "Last month" },
                { "this-quarter", "This quarter" },
                { "this-year", "This year" },
                { "all-time", "All time" },
                { "custom", "Custom Range" }
            };

            ViewBag.Range = range;

            return View(vm);
        }

        private async Task<DashboardViewModel> GetDashboardData(string range, int storeId, DateTime? customStart = null, DateTime? customEnd = null)
        {
            DateTime startDate, endDate;
            var today = DateTime.Today;

            if (range == "custom" && customStart.HasValue && customEnd.HasValue)
            {
                startDate = customStart.Value.Date;
                endDate = customEnd.Value.Date.AddHours(23).AddMinutes(59).AddSeconds(59);
            }
            else
            {
                switch (range)
                {
                    case "last-week":
                        startDate = today.AddDays(-(int)today.DayOfWeek - 7);
                        endDate = startDate.AddDays(6);
                        break;
                    case "this-month":
                        startDate = new DateTime(today.Year, today.Month, 1);
                        endDate = startDate.AddMonths(1).AddDays(-1);
                        break;
                    case "last-month":
                        startDate = new DateTime(today.Year, today.Month, 1).AddMonths(-1);
                        endDate = startDate.AddMonths(1).AddDays(-1);
                        break;
                    case "this-quarter":
                        int currentQuarter = (today.Month - 1) / 3 + 1;
                        startDate = new DateTime(today.Year, (currentQuarter - 1) * 3 + 1, 1);
                        endDate = startDate.AddMonths(3).AddDays(-1);
                        break;
                    case "this-year":
                        startDate = new DateTime(today.Year, 1, 1);
                        endDate = new DateTime(today.Year, 12, 31);
                        break;
                    case "all-time":
                        startDate = DateTime.MinValue;
                        endDate = DateTime.MaxValue;
                        break;
                    default: // this-week
                        startDate = today.AddDays(-(int)today.DayOfWeek);
                        endDate = startDate.AddDays(6);
                        break;
                }
            }

            ViewBag.StartDate = startDate;
            ViewBag.EndDate = endDate;
            ViewBag.DateRangeDisplay = GetDateRangeDisplay(range, startDate, endDate, customStart, customEnd);

            var sales = await _context.Sales
                .Include(s => s.Product)
                .Include(s => s.Transaction)
                .ThenInclude(t => t.Cashier)
                .Where(s => s.Date >= startDate && s.Date <= endDate && s.StoreId == storeId)
                .AsNoTracking()
                .ToListAsync();

            var bestProducts = sales
                .GroupBy(s => s.Product?.Name)
                .Select(g => new ProductTopViewModel
                {
                    Name = g.Key ?? "N/A",
                    Units = g.Sum(x => x.Quantity),
                    Total = g.Sum(x => x.Total)
                })
                .OrderByDescending(p => p.Units)
                .Take(5)
                .ToList();

            var topCashiers = sales
                .GroupBy(s => s.Transaction?.Cashier?.Firstname)
                .Select(g => new CashierTopViewModel
                {
                    Name = g.Key ?? "N/A",
                    Total = g.Sum(x => x.Total)
                })
                .OrderByDescending(c => c.Total)
                .Take(5)
                .ToList();

            var paymentMethods = sales
                .GroupBy(s => s.Transaction?.PaymentMethod)
                .Select(g => new PaymentMethodViewModel
                {
                    Method = g.Key ?? "N/A",
                    Total = g.Sum(s => s.Total)
                })
                .ToList();

            var salesByDate = sales
                .GroupBy(s => s.Date.Date)
                .Select(g => new SalesByDateViewModel
                {
                    Date = g.Key,
                    DateLabel = g.Key.ToString("MMM dd"),
                    Cash = g.Where(x => x.Transaction?.PaymentMethod == "Cash").Sum(x => x.Total),
                    Digital = g.Where(x => x.Transaction?.PaymentMethod == "Digital").Sum(x => x.Total)
                })
                .OrderBy(x => x.Date)
                .ToList();

            return new DashboardViewModel
            {
                BestProducts = bestProducts,
                TopCashiers = topCashiers,
                PaymentMethods = paymentMethods,
                SalesByDate = salesByDate,
                TotalSales = sales.Sum(x => x.Total),
                TotalUnits = sales.Sum(x => x.Quantity),
                NewCustomers = sales.Select(s => s.Transaction?.CustomerName).Where(n => n != null).Distinct().Count(),
                Range = range
            };
        }

        private string GetDateRangeDisplay(string range, DateTime startDate, DateTime endDate, DateTime? customStart = null, DateTime? customEnd = null)
        {
            switch (range.ToLower())
            {
                case "this-quarter":
                    int quarter = (startDate.Month - 1) / 3 + 1;
                    return $"Q{quarter} {startDate.Year}";

                case "this-year":
                    return startDate.Year.ToString();

                case "all-time":
                    return "All Time";

                case "custom":
                    if (customStart.HasValue && customEnd.HasValue)
                    {
                        return $"{customStart.Value:MMM dd, yyyy} - {customEnd.Value:MMM dd, yyyy}";
                    }
                    return "Custom Range";

                case "this-week":
                case "last-week":
                    return $"{startDate:MMM dd} - {endDate:MMM dd, yyyy}";

                case "last-month":
                case "this-month":
                default:
                    return startDate.ToString("MMMM yyyy");
            }
        }

        [HttpGet]
        public async Task<IActionResult> ExportDashboard(string range = "this-week", string format = "pdf", DateTime? startDate = null, DateTime? endDate = null)
        {
            try
            {
                _logger.LogInformation("Starting export for range: {Range} as {Format}", range, format);

                var storeId = HttpContext.Session.GetInt32("StoreId");
                var store = _context.Stores.FirstOrDefault(s => s.Id == storeId.Value);

                if (storeId == null)
                {
                    _logger.LogWarning("Export attempted without storeId in session");
                    return Unauthorized();
                }

                var data = await GetDashboardData(range, storeId.Value, startDate, endDate);
                var storeName = store != null ? store.Name.Replace(" ", "_") : "Store";
                var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");

                if (format == "excel")
                {
                    var excelBytes = GenerateExcelBytes(data, storeName, range);
                    var fileName = $"{storeName}_Dashboard_Report_{range}_{timestamp}.xlsx";

                    await _auditService.LogAsync(
                        action: "Create",
                        domain: "Export",
                        details: $"Exported dashboard report as Excel for range: {range}"
                    );

                    return File(excelBytes,
                        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                        fileName);
                }
                else
                {
                    var pdfBytes = GeneratePdfBytes(data, storeName, range);
                    var fileName = $"{storeName}_Dashboard_Report_{range}_{timestamp}.pdf";

                    await _auditService.LogAsync(
                        action: "Create",
                        domain: "Export",
                        details: $"Exported dashboard report as PDF for range: {range}"
                    );

                    return File(pdfBytes, "application/pdf", fileName);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error exporting dashboard");

                if (HttpContext.Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                {
                    return Json(new { error = $"Export failed: {ex.Message}" });
                }

                TempData["Error"] = $"Export failed: {ex.Message}";
                return RedirectToAction("Index", new { range });
            }
        }

        private byte[] GenerateExcelBytes(DashboardViewModel data, string storeName, string range)
        {
            using var package = new ExcelPackage();
            var ws = package.Workbook.Worksheets.Add("Dashboard Report");

            int row = 1;

            // ===== HEADER SECTION =====
            ws.Cells[row, 1].Value = $"Dashboard Report - {storeName}";
            ws.Cells[row, 1].Style.Font.Bold = true;
            ws.Cells[row, 1].Style.Font.Size = 16;
            row++;

            ws.Cells[row++, 1].Value = $"Range: {range}";
            ws.Cells[row++, 1].Value = $"Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}";
            row++;

            // ===== SUMMARY SECTION =====
            ws.Cells[row, 1].Value = "Summary";
            ws.Cells[row, 1].Style.Font.Bold = true;
            ws.Cells[row, 1].Style.Font.Size = 14;
            row++;

            ws.Cells[row++, 1].Value = $"Total Sales: ₱{data.TotalSales:N2}";
            ws.Cells[row++, 1].Value = $"Total Units: {data.TotalUnits}";
            ws.Cells[row++, 1].Value = $"New Customers: {data.NewCustomers}";
            row++;

            // Helper for formatting tables
            void FormatTableHeader(int startRow, int startCol, int endCol)
            {
                using var range = ws.Cells[startRow, startCol, startRow, endCol];
                range.Style.Font.Bold = true;
                range.Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                range.Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.FromArgb(220, 230, 241));
                range.Style.Border.Top.Style = OfficeOpenXml.Style.ExcelBorderStyle.Thin;
                range.Style.Border.Bottom.Style = OfficeOpenXml.Style.ExcelBorderStyle.Thin;
                range.Style.Border.Left.Style = OfficeOpenXml.Style.ExcelBorderStyle.Thin;
                range.Style.Border.Right.Style = OfficeOpenXml.Style.ExcelBorderStyle.Thin;
            }

            void FormatTableBody(int startRow, int startCol, int endRow, int endCol)
            {
                using var range = ws.Cells[startRow, startCol, endRow, endCol];
                range.Style.Border.Top.Style = OfficeOpenXml.Style.ExcelBorderStyle.Thin;
                range.Style.Border.Bottom.Style = OfficeOpenXml.Style.ExcelBorderStyle.Thin;
                range.Style.Border.Left.Style = OfficeOpenXml.Style.ExcelBorderStyle.Thin;
                range.Style.Border.Right.Style = OfficeOpenXml.Style.ExcelBorderStyle.Thin;
            }

            // ===== BEST PRODUCTS =====
            if (data.BestProducts?.Any() == true)
            {
                ws.Cells[row, 1].Value = "Best Products";
                ws.Cells[row, 1].Style.Font.Bold = true;
                ws.Cells[row, 1].Style.Font.Size = 14;
                row++;

                int headerRow = row;
                ws.Cells[row, 1].Value = "Name";
                ws.Cells[row, 2].Value = "Units";
                ws.Cells[row, 3].Value = "Total";
                FormatTableHeader(headerRow, 1, 3);
                row++;

                int startBody = row;
                foreach (var p in data.BestProducts)
                {
                    ws.Cells[row, 1].Value = p.Name;
                    ws.Cells[row, 2].Value = p.Units;
                    ws.Cells[row, 3].Value = p.Total;
                    row++;
                }
                FormatTableBody(startBody, 1, row - 1, 3);
                row++;
            }

            // ===== TOP CASHIERS =====
            if (data.TopCashiers?.Any() == true)
            {
                ws.Cells[row, 1].Value = "Top Cashiers";
                ws.Cells[row, 1].Style.Font.Bold = true;
                ws.Cells[row, 1].Style.Font.Size = 14;
                row++;

                int headerRow = row;
                ws.Cells[row, 1].Value = "Name";
                ws.Cells[row, 2].Value = "Total";
                FormatTableHeader(headerRow, 1, 2);
                row++;

                int startBody = row;
                foreach (var c in data.TopCashiers)
                {
                    ws.Cells[row, 1].Value = c.Name;
                    ws.Cells[row, 2].Value = c.Total;
                    row++;
                }
                FormatTableBody(startBody, 1, row - 1, 2);
                row++;
            }

            // ===== PAYMENT METHODS =====
            if (data.PaymentMethods?.Any() == true)
            {
                ws.Cells[row, 1].Value = "Payment Methods";
                ws.Cells[row, 1].Style.Font.Bold = true;
                ws.Cells[row, 1].Style.Font.Size = 14;
                row++;

                int headerRow = row;
                ws.Cells[row, 1].Value = "Method";
                ws.Cells[row, 2].Value = "Total";
                FormatTableHeader(headerRow, 1, 2);
                row++;

                int startBody = row;
                foreach (var pm in data.PaymentMethods)
                {
                    ws.Cells[row, 1].Value = pm.Method;
                    ws.Cells[row, 2].Value = pm.Total;
                    row++;
                }
                FormatTableBody(startBody, 1, row - 1, 2);
                row++;
            }

            // ===== SALES BY DATE =====
            if (data.SalesByDate?.Any() == true)
            {
                ws.Cells[row, 1].Value = "Sales By Date (Last 30 days)";
                ws.Cells[row, 1].Style.Font.Bold = true;
                ws.Cells[row, 1].Style.Font.Size = 14;
                row++;

                int headerRow = row;
                ws.Cells[row, 1].Value = "Date";
                ws.Cells[row, 2].Value = "Cash";
                ws.Cells[row, 3].Value = "Digital";
                FormatTableHeader(headerRow, 1, 3);
                row++;

                int startBody = row;
                foreach (var s in data.SalesByDate.TakeLast(30))
                {
                    ws.Cells[row, 1].Value = s.DateLabel;
                    ws.Cells[row, 2].Value = s.Cash;
                    ws.Cells[row, 3].Value = s.Digital;
                    row++;
                }
                FormatTableBody(startBody, 1, row - 1, 3);
                row++;
            }

            ws.Cells.AutoFitColumns();
            ws.View.FreezePanes(6, 1);

            return package.GetAsByteArray();
        }

        private byte[] GeneratePdfBytes(DashboardViewModel data, string storeName, string range)
        {
            var stream = new MemoryStream();

            try
            {
                using (var writer = new PdfWriter(stream))
                {
                    writer.SetCloseStream(false);

                    using (var pdf = new PdfDocument(writer))
                    using (var document = new Document(pdf))
                    {
                        var font = PdfFontFactory.CreateFont(StandardFonts.HELVETICA);
                        var boldFont = PdfFontFactory.CreateFont(StandardFonts.HELVETICA_BOLD);

                        document.SetFont(font);

                        document.Add(new Paragraph($"Dashboard Report - {storeName}")
                            .SetFont(boldFont)
                            .SetFontSize(16));
                        document.Add(new Paragraph($"Range: {range}"));
                        document.Add(new Paragraph($"Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}"));
                        document.Add(new Paragraph("\n"));

                        document.Add(new Paragraph("Summary").SetFont(boldFont));
                        document.Add(new Paragraph($"Total Sales: ₱{data.TotalSales:N2}"));
                        document.Add(new Paragraph($"Total Units: {data.TotalUnits}"));
                        document.Add(new Paragraph($"New Customers: {data.NewCustomers}"));
                        document.Add(new Paragraph("\n"));

                        if (data.BestProducts?.Any() == true)
                        {
                            document.Add(new Paragraph("Best Products").SetFont(boldFont));
                            var bestTable = new Table(UnitValue.CreatePercentArray(new float[] { 50, 25, 25 }))
                                .UseAllAvailableWidth();

                            bestTable.AddHeaderCell(new Cell().Add(new Paragraph("Name").SetFont(boldFont)));
                            bestTable.AddHeaderCell(new Cell().Add(new Paragraph("Units").SetFont(boldFont)));
                            bestTable.AddHeaderCell(new Cell().Add(new Paragraph("Total").SetFont(boldFont)));

                            foreach (var p in data.BestProducts)
                            {
                                bestTable.AddCell(p.Name ?? "N/A");
                                bestTable.AddCell(p.Units.ToString());
                                bestTable.AddCell($"₱{p.Total:N2}");
                            }
                            document.Add(bestTable);
                            document.Add(new Paragraph("\n"));
                        }

                        if (data.TopCashiers?.Any() == true)
                        {
                            document.Add(new Paragraph("Top Cashiers").SetFont(boldFont));
                            var cashierTable = new Table(UnitValue.CreatePercentArray(new float[] { 70, 30 }))
                                .UseAllAvailableWidth();

                            cashierTable.AddHeaderCell(new Cell().Add(new Paragraph("Name").SetFont(boldFont)));
                            cashierTable.AddHeaderCell(new Cell().Add(new Paragraph("Total").SetFont(boldFont)));

                            foreach (var c in data.TopCashiers)
                            {
                                cashierTable.AddCell(c.Name);
                                cashierTable.AddCell($"₱{c.Total:N2}");
                            }
                            document.Add(cashierTable);
                            document.Add(new Paragraph("\n"));
                        }

                        if (data.PaymentMethods?.Any() == true)
                        {
                            document.Add(new Paragraph("Payment Methods").SetFont(boldFont));
                            var pmTable = new Table(UnitValue.CreatePercentArray(new float[] { 70, 30 }))
                                .UseAllAvailableWidth();

                            pmTable.AddHeaderCell(new Cell().Add(new Paragraph("Method").SetFont(boldFont)));
                            pmTable.AddHeaderCell(new Cell().Add(new Paragraph("Total").SetFont(boldFont)));

                            foreach (var pm in data.PaymentMethods)
                            {
                                pmTable.AddCell(pm.Method);
                                pmTable.AddCell($"₱{pm.Total:N2}");
                            }
                            document.Add(pmTable);
                            document.Add(new Paragraph("\n"));
                        }

                        if (data.SalesByDate?.Any() == true)
                        {
                            document.Add(new Paragraph("Sales By Date").SetFont(boldFont));
                            var salesTable = new Table(UnitValue.CreatePercentArray(new float[] { 40, 30, 30 }))
                                .UseAllAvailableWidth();

                            salesTable.AddHeaderCell(new Cell().Add(new Paragraph("Date").SetFont(boldFont)));
                            salesTable.AddHeaderCell(new Cell().Add(new Paragraph("Cash").SetFont(boldFont)));
                            salesTable.AddHeaderCell(new Cell().Add(new Paragraph("Digital").SetFont(boldFont)));

                            var recentSales = data.SalesByDate.TakeLast(30);
                            foreach (var s in recentSales)
                            {
                                salesTable.AddCell(s.DateLabel);
                                salesTable.AddCell($"₱{s.Cash:N2}");
                                salesTable.AddCell($"₱{s.Digital:N2}");
                            }
                            document.Add(salesTable);
                        }

                        document.Close();
                    }
                }

                return stream.ToArray();
            }
            finally
            {
                stream.Dispose();
            }
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}