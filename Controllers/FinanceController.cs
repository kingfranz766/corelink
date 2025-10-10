using ClosedXML.Excel;
using CoreLink.Data;
using CoreLink.Models;
using CoreLink.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace CoreLink.Controllers
{
    public class FinanceController : Controller
    {
        private readonly CoreLinkContext _context;
        private readonly AuditService _auditService;
        private const float INCOME_TAX_RATE = 0.20f; // 20% income tax rate

        public FinanceController(CoreLinkContext context, AuditService auditService)
        {
            _context = context;
            _auditService = auditService;
        }

        [HttpGet]
        public async Task<IActionResult> Index(string range = "month", DateTime? startDate = null, DateTime? endDate = null)
        {
            var storeId = HttpContext.Session.GetInt32("StoreId");
            if (storeId == null)
            {
                TempData["Error"] = "You need to be logged-in to access Corelink.";
                return RedirectToAction("Index", "Login");
            }

            // Get date range based on selection
            var (dateStart, dateEnd) = GetDateRange(range, startDate, endDate);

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

            ViewBag.SelectedRange = range;
            ViewBag.RangeOptions = new Dictionary<string, string>
            {
                {"month", "This month"},
                {"quarter", "This quarter"},
                {"year", "This year"},
                {"custom", "Custom Range"}
            };

            var vm = new FinanceViewModel();

            ViewBag.StartDate = dateStart;
            ViewBag.EndDate = dateEnd;
            ViewBag.DateRangeDisplay = GetDateRangeDisplay(range, dateStart, dateEnd, startDate, endDate);

            // Initialize collections to avoid null references
            vm.RevenueExpenseTrend = new List<RevenueExpensePoint>();
            vm.ExpenseBreakdown = new List<ExpenseBreakdownPoint>();
            vm.RecentExpenses = new List<FinanceExpenseDto>();

            // Transactions filtered by date
            var transactions = _context.Transactions
                .Where(t =>
                    t.Cashier != null &&
                    t.Cashier.StoreId == storeId &&
                    (range == "all" || (t.TransactionDate >= dateStart && t.TransactionDate <= dateEnd)));

            // Expenses filtered by date
            var finances = _context.Expenses
                .Where(f =>
                    f.StoreId == storeId &&
                    (range == "all" || (f.Date >= dateStart && f.Date <= dateEnd)));

            // Calculate Totals
            vm.TotalSales = await transactions.SumAsync(t => (float?)t.Total) ?? 0;
            vm.TotalExpenses = await finances.SumAsync(f => (float?)f.Amount) ?? 0;

            // Calculate current month's EVAT and Tax
            var currentMonthStart = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1);
            var currentMonthEnd = currentMonthStart.AddMonths(1).AddDays(-1);

            var currentMonthTransactions = await _context.Transactions
                .Where(t =>
                    t.Cashier != null &&
                    t.Cashier.StoreId == storeId &&
                    t.TransactionDate >= currentMonthStart &&
                    t.TransactionDate <= currentMonthEnd)
                .ToListAsync();

            // Current month EVAT (actual VAT/tax from transactions)
            vm.CurrentMonthEVAT = currentMonthTransactions.Sum(t => t.Tax);

            // Current month Income Tax (20% of total sales)
            var currentMonthSales = currentMonthTransactions.Sum(t => t.Total);
            vm.CurrentMonthTax = currentMonthSales * INCOME_TAX_RATE;

            // Recent Expenses
            var recentExpenses = await finances
                .OrderByDescending(f => f.Date)
                .Take(10)
                .ToListAsync();

            if (recentExpenses.Count != 0)
            {
                vm.RecentExpenses = recentExpenses.Select(f => new FinanceExpenseDto
                {
                    Category = f.Category,
                    Amount = f.Amount,
                    Date = f.Date,
                    RefNo = f.RefNo
                }).ToList();
            }

            // Expense breakdown
            var breakdown = await finances
                .GroupBy(f => f.Category)
                .Select(g => new { Category = g.Key, Amount = g.Sum(f => f.Amount) })
                .ToListAsync();

            if (breakdown.Count != 0)
            {
                var totalExpenses = breakdown.Sum(b => b.Amount);
                vm.ExpenseBreakdown = breakdown
                    .Select(b => new ExpenseBreakdownPoint
                    {
                        Category = b.Category,
                        Amount = b.Amount,
                        Percentage = totalExpenses > 0 ? (double)(b.Amount / totalExpenses * 100) : 0
                    })
                    .ToList();
            }

            // Revenue vs Expenses trend
            await BuildRevenueExpenseTrend(vm, transactions, finances, range, dateStart, dateEnd);

            var today = DateTime.Today;

            // EVAT History (actual VAT collected)
            vm.MonthlyEVATHistory = await _context.Transactions
                .Where(t => t.Cashier != null && t.Cashier.StoreId == storeId && t.TransactionDate.Year == today.Year)
                .GroupBy(t => new { t.TransactionDate.Year, t.TransactionDate.Month })
                .OrderBy(g => g.Key.Year)
                .ThenBy(g => g.Key.Month)
                .Select(g => new TaxHistoryPoint
                {
                    Label = $"{CultureInfo.CurrentCulture.DateTimeFormat.GetMonthName(g.Key.Month)} {g.Key.Year}",
                    Amount = g.Sum(t => (float?)t.Tax) ?? 0
                })
                .Take(12)
                .ToListAsync();

            vm.YearlyEVATHistory = await _context.Transactions
                .Where(t => t.Cashier != null && t.Cashier.StoreId == storeId)
                .GroupBy(t => t.TransactionDate.Year)
                .OrderBy(g => g.Key)
                .Select(g => new TaxHistoryPoint
                {
                    Label = g.Key.ToString(),
                    Amount = g.Sum(t => (float?)t.Tax) ?? 0
                })
                .Take(3)
                .ToListAsync();

            // Income Tax History (20% of sales)
            vm.MonthlyTaxHistory = await _context.Transactions
                .Where(t => t.Cashier != null && t.Cashier.StoreId == storeId && t.TransactionDate.Year == today.Year)
                .GroupBy(t => new { t.TransactionDate.Year, t.TransactionDate.Month })
                .OrderBy(g => g.Key.Year)
                .ThenBy(g => g.Key.Month)
                .Select(g => new TaxHistoryPoint
                {
                    Label = $"{CultureInfo.CurrentCulture.DateTimeFormat.GetMonthName(g.Key.Month)} {g.Key.Year}",
                    Amount = (g.Sum(t => (float?)t.Total) ?? 0) * INCOME_TAX_RATE
                })
                .Take(12)
                .ToListAsync();

            vm.YearlyTaxHistory = await _context.Transactions
                .Where(t => t.Cashier != null && t.Cashier.StoreId == storeId)
                .GroupBy(t => t.TransactionDate.Year)
                .OrderBy(g => g.Key)
                .Select(g => new TaxHistoryPoint
                {
                    Label = g.Key.ToString(),
                    Amount = (g.Sum(t => (float?)t.Total) ?? 0) * INCOME_TAX_RATE
                })
                .Take(3)
                .ToListAsync();

            return View(vm);
        }

        private (DateTime start, DateTime end) GetDateRange(string range, DateTime? customStart = null, DateTime? customEnd = null)
        {
            var now = DateTime.Now;

            if (range.ToLower() == "custom" && customStart.HasValue && customEnd.HasValue)
            {
                return (customStart.Value.Date, customEnd.Value.Date.AddHours(23).AddMinutes(59).AddSeconds(59));
            }

            switch (range.ToLower())
            {
                case "month":
                    var startOfMonth = new DateTime(now.Year, now.Month, 1);
                    var endOfMonth = startOfMonth.AddMonths(1).AddDays(-1);
                    return (startOfMonth, endOfMonth);

                case "quarter":
                    int quarterNumber = (now.Month - 1) / 3 + 1;
                    var startOfQuarter = new DateTime(now.Year, (quarterNumber - 1) * 3 + 1, 1);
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
                case "custom":
                    if (customStart.HasValue && customEnd.HasValue)
                    {
                        return $"{customStart.Value:MMM dd, yyyy} - {customEnd.Value:MMM dd, yyyy}";
                    }
                    return "Custom Range";
                default:
                    return $"{startDate:MMM dd, yyyy} - {endDate:MMM dd, yyyy}";
            }
        }

        private async Task BuildRevenueExpenseTrend(FinanceViewModel vm,
            IQueryable<Transaction> transactions,
            IQueryable<Expense> finances,
            string range,
            DateTime startDate,
            DateTime endDate)
        {
            switch (range.ToLower())
            {
                case "quarter":
                    await BuildQuarterlyTrend(vm, transactions, finances, startDate, endDate);
                    break;
                case "year":
                    await BuildYearlyTrend(vm, transactions, finances, startDate, endDate);
                    break;
                case "custom":
                    // For custom range, decide based on duration
                    var duration = (endDate - startDate).Days;
                    if (duration <= 31)
                    {
                        await BuildMonthlyTrend(vm, transactions, finances, startDate, endDate);
                    }
                    else if (duration <= 120)
                    {
                        await BuildQuarterlyTrend(vm, transactions, finances, startDate, endDate);
                    }
                    else
                    {
                        await BuildYearlyTrend(vm, transactions, finances, startDate, endDate);
                    }
                    break;
                default: // month
                    await BuildMonthlyTrend(vm, transactions, finances, startDate, endDate);
                    break;
            }
        }

        private async Task BuildMonthlyTrend(FinanceViewModel vm,
            IQueryable<Transaction> transactions,
            IQueryable<Expense> finances,
            DateTime startDate,
            DateTime endDate)
        {
            // For monthly view, show daily data
            var revenueByDay = await transactions
                .GroupBy(t => t.TransactionDate.Date)
                .Select(g => new
                {
                    Date = g.Key,
                    Revenue = g.Sum(t => (float?)t.Total) ?? 0
                })
                .OrderBy(x => x.Date)
                .ToListAsync();

            var expensesByDay = await finances
                .GroupBy(f => f.Date.Date)
                .Select(g => new
                {
                    Date = g.Key,
                    Expenses = g.Sum(f => (float?)f.Amount) ?? 0
                })
                .OrderBy(x => x.Date)
                .ToListAsync();

            // Generate all days in the range
            var allDays = new List<DateTime>();
            for (var date = startDate; date <= endDate; date = date.AddDays(1))
            {
                allDays.Add(date);
            }

            vm.RevenueExpenseTrend = allDays.Select(date => new RevenueExpensePoint
            {
                Period = date.ToString("MMM dd"),
                Revenue = revenueByDay.FirstOrDefault(r => r.Date == date)?.Revenue ?? 0,
                Expenses = expensesByDay.FirstOrDefault(e => e.Date == date)?.Expenses ?? 0
            }).ToList();
        }

        private async Task BuildQuarterlyTrend(FinanceViewModel vm,
            IQueryable<Transaction> transactions,
            IQueryable<Expense> finances,
            DateTime startDate,
            DateTime endDate)
        {
            // For quarterly view, show monthly data within the quarter
            var revenueByMonth = await transactions
                .GroupBy(t => new { t.TransactionDate.Year, t.TransactionDate.Month })
                .Select(g => new
                {
                    g.Key.Year,
                    g.Key.Month,
                    Revenue = g.Sum(t => (float?)t.Total) ?? 0
                })
                .OrderBy(x => x.Year)
                .ThenBy(x => x.Month)
                .ToListAsync();

            var expensesByMonth = await finances
                .GroupBy(f => new { f.Date.Year, f.Date.Month })
                .Select(g => new
                {
                    g.Key.Year,
                    g.Key.Month,
                    Expenses = g.Sum(f => (float?)f.Amount) ?? 0
                })
                .OrderBy(x => x.Year)
                .ThenBy(x => x.Month)
                .ToListAsync();

            // Generate all months in the range
            var allMonths = new List<DateTime>();
            for (var date = startDate; date <= endDate; date = date.AddMonths(1))
            {
                allMonths.Add(new DateTime(date.Year, date.Month, 1));
            }

            vm.RevenueExpenseTrend = allMonths.Select(month => new RevenueExpensePoint
            {
                Period = month.ToString("MMM yyyy"),
                Revenue = revenueByMonth.FirstOrDefault(r => r.Year == month.Year && r.Month == month.Month)?.Revenue ?? 0,
                Expenses = expensesByMonth.FirstOrDefault(e => e.Year == month.Year && e.Month == month.Month)?.Expenses ?? 0
            }).ToList();
        }

        private async Task BuildYearlyTrend(FinanceViewModel vm,
            IQueryable<Transaction> transactions,
            IQueryable<Expense> finances,
            DateTime startDate,
            DateTime endDate)
        {
            // For yearly view, show monthly data for the year
            var revenueByMonth = await transactions
                .GroupBy(t => new { t.TransactionDate.Year, t.TransactionDate.Month })
                .Select(g => new
                {
                    g.Key.Year,
                    g.Key.Month,
                    Revenue = g.Sum(t => (float?)t.Total) ?? 0
                })
                .OrderBy(x => x.Year)
                .ThenBy(x => x.Month)
                .ToListAsync();

            var expensesByMonth = await finances
                .GroupBy(f => new { f.Date.Year, f.Date.Month })
                .Select(g => new
                {
                    g.Key.Year,
                    g.Key.Month,
                    Expenses = g.Sum(f => (float?)f.Amount) ?? 0
                })
                .OrderBy(x => x.Year)
                .ThenBy(x => x.Month)
                .ToListAsync();

            // Generate all months in the year
            var allMonths = new List<DateTime>();
            for (int month = 1; month <= 12; month++)
            {
                allMonths.Add(new DateTime(startDate.Year, month, 1));
            }

            vm.RevenueExpenseTrend = allMonths.Select(month => new RevenueExpensePoint
            {
                Period = CultureInfo.CurrentCulture.DateTimeFormat.GetAbbreviatedMonthName(month.Month),
                Revenue = revenueByMonth.FirstOrDefault(r => r.Year == month.Year && r.Month == month.Month)?.Revenue ?? 0,
                Expenses = expensesByMonth.FirstOrDefault(e => e.Year == month.Year && e.Month == month.Month)?.Expenses ?? 0
            }).ToList();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddExpense(FinanceViewModel vm, string range = "month")
        {
            var storeId = HttpContext.Session.GetInt32("StoreId");
            if (storeId == null)
            {
                TempData["Error"] = "You need to be logged-in to access Corelink.";
                return RedirectToAction("Index", "Login");
            }

            if (!ModelState.IsValid || vm.NewExpense == null)
            {
                TempData["Error"] = "Invalid Data.";
                return RedirectToAction("Index", new { range = range });
            }

            // Determine category code
            string categoryCode = vm.NewExpense.Category switch
            {
                "Rent" => "RNT",
                "Utilities" => "UTL",
                "Supplies" => "SUP",
                "Salaries" => "SAL",
                "Miscellaneous" => "MSC",
                _ => "EXP"
            };

            var expenseDateOnly = vm.NewExpense.Date.Date;

            int existingCount = await _context.Expenses
                .Where(e => e.Category == vm.NewExpense.Category && e.Date.Date == expenseDateOnly)
                .CountAsync();

            int nextNumber = existingCount + 1;

            string refNo = $"{categoryCode}-{expenseDateOnly:yyyyMMdd}-{nextNumber:D3}";

            var expense = new Expense
            {
                Category = vm.NewExpense.Category,
                Amount = vm.NewExpense.Amount,
                Date = vm.NewExpense.Date,
                StoreId = storeId.Value,
                RefNo = refNo
            };

            _context.Expenses.Add(expense);
            await _context.SaveChangesAsync();

            await _auditService.LogAsync(
                action: "Create",
                domain: "Finance",
                details: $"Added expense '{expense.Category}' amounting to {expense.Amount:C} on {expense.Date:yyyy-MM-dd}. RefNo: {expense.RefNo}",
                recordId: expense.Id
            );

            TempData["Success"] = "Expense added successfully.";
            return RedirectToAction("Index", new { range = range });
        }

        [HttpGet]
        public async Task<IActionResult> ExportToExcel(string range = "month", DateTime? startDate = null, DateTime? endDate = null)
        {
            var storeId = HttpContext.Session.GetInt32("StoreId");
            var store = _context.Stores.FirstOrDefault(s => s.Id == storeId.Value);
            var storeName = store != null ? store.Name.Replace(" ", "_") : "Store";

            if (storeId == null)
            {
                TempData["Error"] = "You need to be logged-in to access Corelink.";
                return RedirectToAction("Index", "Login");
            }

            var (dateStart, dateEnd) = GetDateRange(range, startDate, endDate);

            // Fetch all required data
            var expenses = await _context.Expenses
                .Where(f => f.StoreId == storeId &&
                           (range == "all" || (f.Date >= dateStart && f.Date <= dateEnd)))
                .OrderBy(f => f.Date)
                .ToListAsync();

            var transactions = await _context.Transactions
                .Where(t => t.Cashier != null &&
                           t.Cashier.StoreId == storeId &&
                           (range == "all" || (t.TransactionDate >= dateStart && t.TransactionDate <= dateEnd)))
                .OrderBy(t => t.TransactionDate)
                .ToListAsync();

            // Generate comprehensive Excel file
            byte[] excelBytes = GenerateComprehensiveExcelReport(transactions, expenses, range, dateStart, dateEnd, storeName);

            // Log audit record
            await _auditService.LogAsync(
                action: "Export",
                domain: "Finance",
                details: $"Exported comprehensive financial report for {range} ({dateStart:yyyy-MM-dd} to {dateEnd:yyyy-MM-dd})"
            );

            string fileName = $"{storeName}_Financial_Report_{range}_{DateTime.Now:yyyyMMddHHmmss}.xlsx";
            return File(excelBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
        }

        private byte[] GenerateComprehensiveExcelReport(
            List<Transaction> transactions,
            List<Expense> expenses,
            string range,
            DateTime startDate,
            DateTime endDate,
            string storeName)
        {
            using var workbook = new XLWorkbook();

            // 1. Executive Summary Sheet
            CreateSummarySheet(workbook, transactions, expenses, startDate, endDate, storeName);

            // 2. Sales Details Sheet
            CreateSalesSheet(workbook, transactions);

            // 3. Expenses Details Sheet
            CreateExpensesSheet(workbook, expenses);

            // 4. Tax Summary Sheet
            CreateTaxSheet(workbook, transactions);

            // 5. Monthly Breakdown Sheet
            CreateMonthlyBreakdownSheet(workbook, transactions, expenses, startDate, endDate);

            // 6. Daily Revenue Sheet
            CreateDailyRevenueSheet(workbook, transactions, expenses, startDate, endDate);

            using var stream = new MemoryStream();
            workbook.SaveAs(stream);
            return stream.ToArray();
        }

        private void CreateSummarySheet(XLWorkbook workbook, List<Transaction> transactions, List<Expense> expenses,
    DateTime startDate, DateTime endDate, string storeName)
        {
            var ws = workbook.Worksheets.Add("Executive Summary");
            int row = 1;

            // Title
            ws.Cell(row, 1).Value = $"{storeName} - Financial Report";
            ws.Range(row, 1, row, 4).Merge();
            ws.Row(row).Style.Font.Bold = true;
            ws.Row(row).Style.Font.FontSize = 18;
            ws.Row(row).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            row++;

            ws.Cell(row, 1).Value = $"Period: {startDate:yyyy-MM-dd} to {endDate:yyyy-MM-dd}";
            ws.Range(row, 1, row, 4).Merge();
            ws.Row(row).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            ws.Row(row).Style.Font.FontSize = 12;
            row += 2;

            // Key Metrics Section
            ws.Cell(row, 1).Value = "KEY FINANCIAL METRICS";
            ws.Range(row, 1, row, 4).Merge();
            ws.Row(row).Style.Font.Bold = true;
            ws.Row(row).Style.Fill.BackgroundColor = XLColor.FromArgb(0, 32, 96);
            ws.Row(row).Style.Font.FontColor = XLColor.White;
            row++;

            // Calculate metrics
            var totalSales = transactions.Sum(t => t.Total);
            var totalExpenses = expenses.Sum(e => e.Amount);
            var totalTax = transactions.Sum(t => t.Tax);
            var netProfit = totalSales - totalExpenses;
            var profitMargin = totalSales > 0 ? (netProfit / totalSales * 100) : 0;
            var avgTransactionValue = transactions.Count > 0 ? totalSales / transactions.Count : 0;
            var incomeTax = totalSales * INCOME_TAX_RATE;

            // Revenue Section
            ws.Cell(row, 1).Value = "Revenue Metrics";
            ws.Cell(row, 1).Style.Font.Bold = true;
            ws.Cell(row, 1).Style.Fill.BackgroundColor = XLColor.LightBlue;
            ws.Range(row, 1, row, 4).Style.Fill.BackgroundColor = XLColor.LightBlue;
            row++;

            AddMetricRow(ws, row++, "Total Gross Sales", totalSales, "₱");
            AddMetricRow(ws, row++, "Number of Transactions", transactions.Count);
            AddMetricRow(ws, row++, "Average Transaction Value", avgTransactionValue, "₱");
            AddMetricRow(ws, row++, "Total VAT Collected", totalTax, "₱");
            row++;

            // Expense Section
            ws.Cell(row, 1).Value = "Expense Metrics";
            ws.Cell(row, 1).Style.Font.Bold = true;
            ws.Cell(row, 1).Style.Fill.BackgroundColor = XLColor.Orange;
            ws.Range(row, 1, row, 4).Style.Fill.BackgroundColor = XLColor.Orange;
            row++;

            AddMetricRow(ws, row++, "Total Operating Expenses", totalExpenses, "₱");
            AddMetricRow(ws, row++, "Number of Expense Entries", expenses.Count);
            AddMetricRow(ws, row++, "Average Expense Amount", expenses.Count > 0 ? totalExpenses / expenses.Count : 0, "₱");
            row++;

            // Profitability Section
            ws.Cell(row, 1).Value = "Profitability Metrics";
            ws.Cell(row, 1).Style.Font.Bold = true;
            ws.Cell(row, 1).Style.Fill.BackgroundColor = XLColor.LightGreen;
            ws.Range(row, 1, row, 4).Style.Fill.BackgroundColor = XLColor.LightGreen;
            row++;

            AddMetricRow(ws, row++, "Net Profit (Before Tax)", netProfit, "₱", netProfit >= 0 ? XLColor.Green : XLColor.Red);
            AddMetricRow(ws, row++, "Profit Margin", profitMargin, "%");
            AddMetricRow(ws, row++, "Net Profit (After Tax)", netProfit - incomeTax, "₱", (netProfit - incomeTax) >= 0 ? XLColor.Green : XLColor.Red);
            row++;

            // Tax Obligations Section
            ws.Cell(row, 1).Value = "Tax Obligations";
            ws.Cell(row, 1).Style.Font.Bold = true;
            ws.Cell(row, 1).Style.Fill.BackgroundColor = XLColor.LightGray;
            ws.Range(row, 1, row, 4).Style.Fill.BackgroundColor = XLColor.LightGray;
            row++;

            AddMetricRow(ws, row++, "VAT/EVAT Payable", totalTax, "₱");
            AddMetricRow(ws, row++, "Income Tax (20%)", incomeTax, "₱");
            AddMetricRow(ws, row++, "Total Tax Liability", totalTax + incomeTax, "₱");
            row += 2;

            // Expense Breakdown by Category
            ws.Cell(row, 1).Value = "EXPENSE BREAKDOWN BY CATEGORY";
            ws.Range(row, 1, row, 4).Merge();
            ws.Row(row).Style.Font.Bold = true;
            ws.Row(row).Style.Fill.BackgroundColor = XLColor.FromArgb(0, 32, 96);
            ws.Row(row).Style.Font.FontColor = XLColor.White;
            row++;

            var expenseByCategory = expenses
                .GroupBy(e => e.Category)
                .Select(g => new { Category = g.Key, Total = g.Sum(e => e.Amount) })
                .OrderByDescending(e => e.Total);

            foreach (var category in expenseByCategory)
            {
                ws.Cell(row, 1).Value = category.Category;
                ws.Cell(row, 2).Value = category.Total;
                ws.Cell(row, 2).Style.NumberFormat.Format = "₱#,##0.00";
                ws.Cell(row, 3).Value = totalExpenses > 0 ? category.Total / totalExpenses : 0;
                ws.Cell(row, 3).Style.NumberFormat.Format = "0.00%";
                row++;
            }

            // Format columns
            ws.Columns().AdjustToContents();
            ws.Column(2).Width = 20;
            ws.Column(3).Width = 15;
        }

        private void CreateSalesSheet(XLWorkbook workbook, List<Transaction> transactions)
        {
            var ws = workbook.Worksheets.Add("Sales Details");
            int row = 1;

            // Title
            ws.Cell(row, 1).Value = "Sales Transaction Details";
            ws.Range(row, 1, row, 6).Merge();
            ws.Row(row).Style.Font.Bold = true;
            ws.Row(row).Style.Font.FontSize = 16;
            ws.Row(row).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            row += 2;

            // Headers
            ws.Cell(row, 1).Value = "Transaction ID";
            ws.Cell(row, 2).Value = "Date & Time";
            ws.Cell(row, 3).Value = "Subtotal";
            ws.Cell(row, 4).Value = "VAT";
            ws.Cell(row, 5).Value = "Total";
            ws.Cell(row, 6).Value = "Payment Method";

            ws.Row(row).Style.Font.Bold = true;
            ws.Row(row).Style.Fill.BackgroundColor = XLColor.FromArgb(220, 230, 241);
            ws.Row(row).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            row++;

            // Data rows
            foreach (var t in transactions.OrderBy(t => t.TransactionDate))
            {
                ws.Cell(row, 1).Value = t.Id;
                ws.Cell(row, 2).Value = t.TransactionDate.ToString("yyyy-MM-dd HH:mm:ss");
                ws.Cell(row, 3).Value = t.Subtotal;
                ws.Cell(row, 3).Style.NumberFormat.Format = "₱#,##0.00";
                ws.Cell(row, 4).Value = t.Tax;
                ws.Cell(row, 4).Style.NumberFormat.Format = "₱#,##0.00";
                ws.Cell(row, 5).Value = t.Total;
                ws.Cell(row, 5).Style.NumberFormat.Format = "₱#,##0.00";
                ws.Cell(row, 6).Value = t.PaymentMethod ?? "Cash";
                row++;
            }

            // Totals row
            row++;
            ws.Cell(row, 2).Value = "TOTALS:";
            ws.Cell(row, 2).Style.Font.Bold = true;
            ws.Cell(row, 3).FormulaA1 = $"SUM(C4:C{row - 2})";
            ws.Cell(row, 3).Style.Font.Bold = true;
            ws.Cell(row, 3).Style.NumberFormat.Format = "₱#,##0.00";
            ws.Cell(row, 4).FormulaA1 = $"SUM(D4:D{row - 2})";
            ws.Cell(row, 4).Style.Font.Bold = true;
            ws.Cell(row, 4).Style.NumberFormat.Format = "₱#,##0.00";
            ws.Cell(row, 5).FormulaA1 = $"SUM(E4:E{row - 2})";
            ws.Cell(row, 5).Style.Font.Bold = true;
            ws.Cell(row, 5).Style.NumberFormat.Format = "₱#,##0.00";

            // Apply borders
            var dataRange = ws.Range(3, 1, row, 6);
            dataRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            dataRange.Style.Border.InsideBorder = XLBorderStyleValues.Thin;

            ws.Columns().AdjustToContents();
        }

        private void CreateExpensesSheet(XLWorkbook workbook, List<Expense> expenses)
        {
            var ws = workbook.Worksheets.Add("Expense Details");
            int row = 1;

            // Title
            ws.Cell(row, 1).Value = "Expense Transaction Details";
            ws.Range(row, 1, row, 4).Merge();
            ws.Row(row).Style.Font.Bold = true;
            ws.Row(row).Style.Font.FontSize = 16;
            ws.Row(row).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            row += 2;

            // Headers
            ws.Cell(row, 1).Value = "Reference No";
            ws.Cell(row, 2).Value = "Date";
            ws.Cell(row, 3).Value = "Category";
            ws.Cell(row, 4).Value = "Amount";

            ws.Row(row).Style.Font.Bold = true;
            ws.Row(row).Style.Fill.BackgroundColor = XLColor.FromArgb(220, 230, 241);
            ws.Row(row).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            row++;

            // Data rows
            foreach (var e in expenses.OrderBy(e => e.Date))
            {
                ws.Cell(row, 1).Value = e.RefNo;
                ws.Cell(row, 2).Value = e.Date.ToString("yyyy-MM-dd");
                ws.Cell(row, 3).Value = e.Category;
                ws.Cell(row, 4).Value = e.Amount;
                ws.Cell(row, 4).Style.NumberFormat.Format = "₱#,##0.00";
                row++;
            }

            // Total row
            row++;
            ws.Cell(row, 3).Value = "TOTAL:";
            ws.Cell(row, 3).Style.Font.Bold = true;
            ws.Cell(row, 4).FormulaA1 = $"SUM(D4:D{row - 2})";
            ws.Cell(row, 4).Style.Font.Bold = true;
            ws.Cell(row, 4).Style.NumberFormat.Format = "₱#,##0.00";

            // Apply borders
            var dataRange = ws.Range(3, 1, row, 4);
            dataRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            dataRange.Style.Border.InsideBorder = XLBorderStyleValues.Thin;

            ws.Columns().AdjustToContents();
        }

        private void CreateTaxSheet(XLWorkbook workbook, List<Transaction> transactions)
        {
            var ws = workbook.Worksheets.Add("Tax Summary");
            int row = 1;

            // Title
            ws.Cell(row, 1).Value = "Tax Summary Report";
            ws.Range(row, 1, row, 5).Merge();
            ws.Row(row).Style.Font.Bold = true;
            ws.Row(row).Style.Font.FontSize = 16;
            ws.Row(row).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            row += 2;

            // Monthly Tax Summary
            ws.Cell(row, 1).Value = "MONTHLY TAX BREAKDOWN";
            ws.Range(row, 1, row, 5).Merge();
            ws.Row(row).Style.Font.Bold = true;
            ws.Row(row).Style.Fill.BackgroundColor = XLColor.FromArgb(0, 32, 96);
            ws.Row(row).Style.Font.FontColor = XLColor.White;
            row++;

            // Headers
            ws.Cell(row, 1).Value = "Month";
            ws.Cell(row, 2).Value = "Gross Sales";
            ws.Cell(row, 3).Value = "VAT Collected";
            ws.Cell(row, 4).Value = "Income Tax (20%)";
            ws.Cell(row, 5).Value = "Total Tax";

            ws.Row(row).Style.Font.Bold = true;
            ws.Row(row).Style.Fill.BackgroundColor = XLColor.FromArgb(220, 230, 241);
            row++;

            // Group by month
            var monthlyData = transactions
                .GroupBy(t => new { t.TransactionDate.Year, t.TransactionDate.Month })
                .Select(g => new
                {
                    Year = g.Key.Year,
                    Month = g.Key.Month,
                    Sales = g.Sum(t => t.Total),
                    VAT = g.Sum(t => t.Tax)
                })
                .OrderBy(m => m.Year)
                .ThenBy(m => m.Month);

            foreach (var month in monthlyData)
            {
                var incomeTax = month.Sales * INCOME_TAX_RATE;
                var monthName = $"{CultureInfo.CurrentCulture.DateTimeFormat.GetMonthName(month.Month)} {month.Year}";

                ws.Cell(row, 1).Value = monthName;
                ws.Cell(row, 2).Value = month.Sales;
                ws.Cell(row, 2).Style.NumberFormat.Format = "₱#,##0.00";
                ws.Cell(row, 3).Value = month.VAT;
                ws.Cell(row, 3).Style.NumberFormat.Format = "₱#,##0.00";
                ws.Cell(row, 4).Value = incomeTax;
                ws.Cell(row, 4).Style.NumberFormat.Format = "₱#,##0.00";
                ws.Cell(row, 5).Value = month.VAT + incomeTax;
                ws.Cell(row, 5).Style.NumberFormat.Format = "₱#,##0.00";
                row++;
            }

            // Totals
            row++;
            ws.Cell(row, 1).Value = "TOTALS:";
            ws.Cell(row, 1).Style.Font.Bold = true;
            ws.Cell(row, 2).FormulaA1 = $"SUM(B5:B{row - 2})";
            ws.Cell(row, 2).Style.Font.Bold = true;
            ws.Cell(row, 2).Style.NumberFormat.Format = "₱#,##0.00";
            ws.Cell(row, 3).FormulaA1 = $"SUM(C5:C{row - 2})";
            ws.Cell(row, 3).Style.Font.Bold = true;
            ws.Cell(row, 3).Style.NumberFormat.Format = "₱#,##0.00";
            ws.Cell(row, 4).FormulaA1 = $"SUM(D5:D{row - 2})";
            ws.Cell(row, 4).Style.Font.Bold = true;
            ws.Cell(row, 4).Style.NumberFormat.Format = "₱#,##0.00";
            ws.Cell(row, 5).FormulaA1 = $"SUM(E5:E{row - 2})";
            ws.Cell(row, 5).Style.Font.Bold = true;
            ws.Cell(row, 5).Style.NumberFormat.Format = "₱#,##0.00";

            // Apply borders
            var dataRange = ws.Range(4, 1, row, 5);
            dataRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            dataRange.Style.Border.InsideBorder = XLBorderStyleValues.Thin;

            ws.Columns().AdjustToContents();
        }

        private void CreateMonthlyBreakdownSheet(XLWorkbook workbook, List<Transaction> transactions,
            List<Expense> expenses, DateTime startDate, DateTime endDate)
        {
            var ws = workbook.Worksheets.Add("Monthly P&L");
            int row = 1;

            // Title
            ws.Cell(row, 1).Value = "Monthly Profit & Loss Statement";
            ws.Range(row, 1, row, 6).Merge();
            ws.Row(row).Style.Font.Bold = true;
            ws.Row(row).Style.Font.FontSize = 16;
            ws.Row(row).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            row += 2;

            // Headers
            ws.Cell(row, 1).Value = "Month";
            ws.Cell(row, 2).Value = "Revenue";
            ws.Cell(row, 3).Value = "Expenses";
            ws.Cell(row, 4).Value = "Gross Profit";
            ws.Cell(row, 5).Value = "Tax";
            ws.Cell(row, 6).Value = "Net Profit";

            ws.Row(row).Style.Font.Bold = true;
            ws.Row(row).Style.Fill.BackgroundColor = XLColor.FromArgb(220, 230, 241);
            row++;

            // Generate monthly data
            var monthlyRevenue = transactions
                .GroupBy(t => new { t.TransactionDate.Year, t.TransactionDate.Month })
                .ToDictionary(
                    g => new DateTime(g.Key.Year, g.Key.Month, 1),
                    g => g.Sum(t => t.Total)
                );

            var monthlyExpenses = expenses
                .GroupBy(e => new { e.Date.Year, e.Date.Month })
                .ToDictionary(
                    g => new DateTime(g.Key.Year, g.Key.Month, 1),
                    g => g.Sum(e => e.Amount)
                );

            // Create month list
            var currentMonth = new DateTime(startDate.Year, startDate.Month, 1);
            var endMonth = new DateTime(endDate.Year, endDate.Month, 1);

            while (currentMonth <= endMonth)
            {
                var revenue = monthlyRevenue.ContainsKey(currentMonth) ? monthlyRevenue[currentMonth] : 0;
                var expense = monthlyExpenses.ContainsKey(currentMonth) ? monthlyExpenses[currentMonth] : 0;
                var grossProfit = revenue - expense;
                var tax = revenue * INCOME_TAX_RATE;
                var netProfit = grossProfit - tax;

                ws.Cell(row, 1).Value = currentMonth.ToString("MMM yyyy");
                ws.Cell(row, 2).Value = revenue;
                ws.Cell(row, 2).Style.NumberFormat.Format = "₱#,##0.00";
                ws.Cell(row, 3).Value = expense;
                ws.Cell(row, 3).Style.NumberFormat.Format = "₱#,##0.00";
                ws.Cell(row, 4).Value = grossProfit;
                ws.Cell(row, 4).Style.NumberFormat.Format = "₱#,##0.00";
                if (grossProfit < 0)
                    ws.Cell(row, 4).Style.Font.FontColor = XLColor.Red;
                ws.Cell(row, 5).Value = tax;
                ws.Cell(row, 5).Style.NumberFormat.Format = "₱#,##0.00";
                ws.Cell(row, 6).Value = netProfit;
                ws.Cell(row, 6).Style.NumberFormat.Format = "₱#,##0.00";
                if (netProfit < 0)
                    ws.Cell(row, 6).Style.Font.FontColor = XLColor.Red;

                row++;
                currentMonth = currentMonth.AddMonths(1);
            }

            // Totals
            row++;
            ws.Cell(row, 1).Value = "TOTALS:";
            ws.Cell(row, 1).Style.Font.Bold = true;
            ws.Cell(row, 2).FormulaA1 = $"SUM(B4:B{row - 2})";
            ws.Cell(row, 2).Style.Font.Bold = true;
            ws.Cell(row, 2).Style.NumberFormat.Format = "₱#,##0.00";
            ws.Cell(row, 3).FormulaA1 = $"SUM(C4:C{row - 2})";
            ws.Cell(row, 3).Style.Font.Bold = true;
            ws.Cell(row, 3).Style.NumberFormat.Format = "₱#,##0.00";
            ws.Cell(row, 4).FormulaA1 = $"SUM(D4:D{row - 2})";
            ws.Cell(row, 4).Style.Font.Bold = true;
            ws.Cell(row, 4).Style.NumberFormat.Format = "₱#,##0.00";
            ws.Cell(row, 5).FormulaA1 = $"SUM(E4:E{row - 2})";
            ws.Cell(row, 5).Style.Font.Bold = true;
            ws.Cell(row, 5).Style.NumberFormat.Format = "₱#,##0.00";
            ws.Cell(row, 6).FormulaA1 = $"SUM(F4:F{row - 2})";
            ws.Cell(row, 6).Style.Font.Bold = true;
            ws.Cell(row, 6).Style.NumberFormat.Format = "₱#,##0.00";

            // Apply borders
            var dataRange = ws.Range(3, 1, row, 6);
            dataRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            dataRange.Style.Border.InsideBorder = XLBorderStyleValues.Thin;

            ws.Columns().AdjustToContents();
        }

        private void CreateDailyRevenueSheet(XLWorkbook workbook, List<Transaction> transactions,
            List<Expense> expenses, DateTime startDate, DateTime endDate)
        {
            var ws = workbook.Worksheets.Add("Daily Summary");
            int row = 1;

            // Title
            ws.Cell(row, 1).Value = "Daily Revenue & Expense Summary";
            ws.Range(row, 1, row, 5).Merge();
            ws.Row(row).Style.Font.Bold = true;
            ws.Row(row).Style.Font.FontSize = 16;
            ws.Row(row).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            row += 2;

            // Headers
            ws.Cell(row, 1).Value = "Date";
            ws.Cell(row, 2).Value = "Revenue";
            ws.Cell(row, 3).Value = "Expenses";
            ws.Cell(row, 4).Value = "Net";
            ws.Cell(row, 5).Value = "Cumulative";

            ws.Row(row).Style.Font.Bold = true;
            ws.Row(row).Style.Fill.BackgroundColor = XLColor.FromArgb(220, 230, 241);
            row++;

            // Group data by day
            var dailyRevenue = transactions
                .GroupBy(t => t.TransactionDate.Date)
                .ToDictionary(
                    g => g.Key,
                    g => g.Sum(t => t.Total)
                );

            var dailyExpenses = expenses
                .GroupBy(e => e.Date.Date)
                .ToDictionary(
                    g => g.Key,
                    g => g.Sum(e => e.Amount)
                );

            // Generate daily data
            var currentDate = startDate.Date;
            float cumulative = 0;

            while (currentDate <= endDate.Date)
            {
                var revenue = dailyRevenue.ContainsKey(currentDate) ? dailyRevenue[currentDate] : 0;
                var expense = dailyExpenses.ContainsKey(currentDate) ? dailyExpenses[currentDate] : 0;
                var net = revenue - expense;
                cumulative += net;

                ws.Cell(row, 1).Value = currentDate.ToString("yyyy-MM-dd");
                ws.Cell(row, 2).Value = revenue;
                ws.Cell(row, 2).Style.NumberFormat.Format = "₱#,##0.00";
                ws.Cell(row, 3).Value = expense;
                ws.Cell(row, 3).Style.NumberFormat.Format = "₱#,##0.00";
                ws.Cell(row, 4).Value = net;
                ws.Cell(row, 4).Style.NumberFormat.Format = "₱#,##0.00";
                if (net < 0)
                    ws.Cell(row, 4).Style.Font.FontColor = XLColor.Red;
                ws.Cell(row, 5).Value = cumulative;
                ws.Cell(row, 5).Style.NumberFormat.Format = "₱#,##0.00";
                if (cumulative < 0)
                    ws.Cell(row, 5).Style.Font.FontColor = XLColor.Red;

                row++;
                currentDate = currentDate.AddDays(1);
            }

            // Totals
            row++;
            ws.Cell(row, 1).Value = "TOTALS:";
            ws.Cell(row, 1).Style.Font.Bold = true;
            ws.Cell(row, 2).FormulaA1 = $"SUM(B4:B{row - 2})";
            ws.Cell(row, 2).Style.Font.Bold = true;
            ws.Cell(row, 2).Style.NumberFormat.Format = "₱#,##0.00";
            ws.Cell(row, 3).FormulaA1 = $"SUM(C4:C{row - 2})";
            ws.Cell(row, 3).Style.Font.Bold = true;
            ws.Cell(row, 3).Style.NumberFormat.Format = "₱#,##0.00";
            ws.Cell(row, 4).FormulaA1 = $"SUM(D4:D{row - 2})";
            ws.Cell(row, 4).Style.Font.Bold = true;
            ws.Cell(row, 4).Style.NumberFormat.Format = "₱#,##0.00";

            // Apply borders
            var dataRange = ws.Range(3, 1, row, 5);
            dataRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            dataRange.Style.Border.InsideBorder = XLBorderStyleValues.Thin;

            ws.Columns().AdjustToContents();
        }

        private void AddMetricRow(IXLWorksheet ws, int row, string label, object value, string prefix = "", XLColor? fontColor = null)
        {
            ws.Cell(row, 1).Value = label;
            ws.Cell(row, 1).Style.Alignment.Indent = 1;

            if (prefix == "₱")
            {
                ws.Cell(row, 2).Value = XLCellValue.FromObject(Convert.ToDouble(value));
                ws.Cell(row, 2).Style.NumberFormat.Format = "₱#,##0.00";
            }
            else if (prefix == "%")
            {
                ws.Cell(row, 2).Value = XLCellValue.FromObject(Convert.ToDouble(value) / 100);
                ws.Cell(row, 2).Style.NumberFormat.Format = "0.00%";
            }
            else
            {
                ws.Cell(row, 2).Value = XLCellValue.FromObject(value);
                ws.Cell(row, 2).Style.NumberFormat.Format = "#,##0";
            }

            if (fontColor != null)
            {
                ws.Cell(row, 2).Style.Font.FontColor = fontColor;
            }
        }

        //PDF Making 
        [HttpGet]
        public async Task<IActionResult> ExportToPdf(string range = "month", DateTime? startDate = null, DateTime? endDate = null)
        {
            var storeId = HttpContext.Session.GetInt32("StoreId");
            var store = _context.Stores.FirstOrDefault(s => s.Id == storeId.Value);
            var storeName = store != null ? store.Name.Replace(" ", "_") : "Store";

            if (storeId == null)
            {
                TempData["Error"] = "You need to be logged-in to access Corelink.";
                return RedirectToAction("Index", "Login");
            }

            var (dateStart, dateEnd) = GetDateRange(range, startDate, endDate);

            // Fetch all required data
            var expenses = await _context.Expenses
                .Where(f => f.StoreId == storeId &&
                           (range == "all" || (f.Date >= dateStart && f.Date <= dateEnd)))
                .OrderBy(f => f.Date)
                .ToListAsync();

            var transactions = await _context.Transactions
                .Where(t => t.Cashier != null &&
                           t.Cashier.StoreId == storeId &&
                           (range == "all" || (t.TransactionDate >= dateStart && t.TransactionDate <= dateEnd)))
                .OrderBy(t => t.TransactionDate)
                .ToListAsync();

            // Generate comprehensive PDF report
            var pdfBytes = GenerateComprehensivePdfReport(transactions, expenses, range, dateStart, dateEnd, storeName, store?.Name ?? "Store");

            // Log audit record
            await _auditService.LogAsync(
                action: "Export",
                domain: "Finance",
                details: $"Exported comprehensive financial PDF report for {range} ({dateStart:yyyy-MM-dd} to {dateEnd:yyyy-MM-dd})"
            );

            string fileName = $"{storeName}_Financial_Report_{range}_{DateTime.Now:yyyyMMddHHmmss}.pdf";
            return File(pdfBytes, "application/pdf", fileName);
        }

        private byte[] GenerateComprehensivePdfReport(
            List<Transaction> transactions,
            List<Expense> expenses,
            string range,
            DateTime startDate,
            DateTime endDate,
            string storeFileName,
            string storeDisplayName)
        {
            var document = Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(2, Unit.Centimetre);
                    page.PageColor(Colors.White);
                    page.DefaultTextStyle(x => x.FontSize(10));

                    // Header
                    page.Header().Element(c => ComposeHeader(c, storeDisplayName, range, startDate, endDate));

                    // Content
                    page.Content().Element(c => ComposeContent(c, transactions, expenses, startDate, endDate));

                    // Footer
                    page.Footer().AlignCenter().Text(text =>
                    {
                        text.Span("Page ");
                        text.CurrentPageNumber();
                        text.Span(" of ");
                        text.TotalPages();
                        text.Span($" | Generated on {DateTime.Now:yyyy-MM-dd HH:mm}");
                    });
                });
            });

            return document.GeneratePdf();
        }

        private void ComposeHeader(IContainer container, string storeName, string range, DateTime startDate, DateTime endDate)
        {
            container.Column(column =>
            {
                column.Item().AlignCenter().Text(text =>
                {
                    text.Span($"{storeName} - Financial Report").Bold().FontSize(16);
                    text.EmptyLine();
                    text.Span($"Period: {startDate:yyyy-MM-dd} to {endDate:yyyy-MM-dd}").FontSize(12);
                    text.EmptyLine();
                });

                column.Item().LineHorizontal(1).LineColor(Colors.Black);
            });
        }

        private void ComposeContent(IContainer container, List<Transaction> transactions, List<Expense> expenses, DateTime startDate, DateTime endDate)
        {
            container.PaddingVertical(10).Column(column =>
            {
                // Key Financial Metrics
                column.Item().Element(c => ComposeFinancialMetrics(c, transactions, expenses));

                column.Item().PaddingTop(15).Element(c => ComposeExpenseBreakdown(c, expenses));

                column.Item().PaddingTop(15).Element(c => ComposeSalesSummary(c, transactions));

                column.Item().PaddingTop(15).Element(c => ComposeTaxSummary(c, transactions));

                column.Item().PaddingTop(15).Element(c => ComposeRecentExpenses(c, expenses));
            });
        }

        private void ComposeFinancialMetrics(IContainer container, List<Transaction> transactions, List<Expense> expenses)
        {
            var totalSales = transactions.Sum(t => t.Total);
            var totalExpenses = expenses.Sum(e => e.Amount);
            var totalTax = transactions.Sum(t => t.Tax);
            var netProfit = totalSales - totalExpenses;
            var profitMargin = totalSales > 0 ? (netProfit / totalSales * 100) : 0;
            var incomeTax = totalSales * INCOME_TAX_RATE;

            container.Background(Colors.Grey.Lighten3).Padding(10).Column(column =>
            {
                column.Item().Text("KEY FINANCIAL METRICS").Bold().FontSize(12);

                column.Item().PaddingTop(5).Grid(grid =>
                {
                    grid.Columns(2);
                    grid.Spacing(5);

                    // Revenue Metrics
                    grid.Item().Background(Colors.White).Padding(5).Column(col =>
                    {
                        col.Item().Background(Colors.Blue.Lighten4).Padding(2).Text("REVENUE METRICS").Bold().FontSize(9);
                        col.Item().PaddingTop(2).Text($"Total Sales: ₱{totalSales:N2}");
                        col.Item().Text($"Transactions: {transactions.Count}");
                        col.Item().Text($"VAT Collected: ₱{totalTax:N2}");
                    });

                    // Expense Metrics
                    grid.Item().Background(Colors.White).Padding(5).Column(col =>
                    {
                        col.Item().Background(Colors.Orange.Lighten4).Padding(2).Text("EXPENSE METRICS").Bold().FontSize(9);
                        col.Item().PaddingTop(2).Text($"Total Expenses: ₱{totalExpenses:N2}");
                        col.Item().Text($"Expense Entries: {expenses.Count}");
                        col.Item().Text($"Avg Expense: ₱{(expenses.Count > 0 ? totalExpenses / expenses.Count : 0):N2}");
                    });

                    // Profitability
                    grid.Item().Background(Colors.White).Padding(5).Column(col =>
                    {
                        col.Item().Background(Colors.Green.Lighten4).Padding(2).Text("PROFITABILITY").Bold().FontSize(9);
                        col.Item().PaddingTop(2).Text($"Net Profit: ₱{netProfit:N2}").FontColor(netProfit >= 0 ? Colors.Green.Darken3 : Colors.Red.Darken3);
                        col.Item().Text($"Profit Margin: {profitMargin:N1}%");
                        col.Item().Text($"Net After Tax: ₱{(netProfit - incomeTax):N2}").FontColor((netProfit - incomeTax) >= 0 ? Colors.Green.Darken3 : Colors.Red.Darken3);
                    });

                    // Tax Obligations
                    grid.Item().Background(Colors.White).Padding(5).Column(col =>
                    {
                        col.Item().Background(Colors.Grey.Lighten1).Padding(2).Text("TAX OBLIGATIONS").Bold().FontSize(9);
                        col.Item().PaddingTop(2).Text($"VAT Payable: ₱{totalTax:N2}");
                        col.Item().Text($"Income Tax: ₱{incomeTax:N2}");
                        col.Item().Text($"Total Tax: ₱{(totalTax + incomeTax):N2}");
                    });
                });
            });
        }

        private void ComposeExpenseBreakdown(IContainer container, List<Expense> expenses)
        {
            var expenseByCategory = expenses
                .GroupBy(e => e.Category)
                .Select(g => new { Category = g.Key, Total = g.Sum(e => e.Amount) })
                .OrderByDescending(e => e.Total)
                .ToList();

            var totalExpenses = expenses.Sum(e => e.Amount);

            container.Background(Colors.Grey.Lighten3).Padding(10).Column(column =>
            {
                column.Item().Text("EXPENSE BREAKDOWN BY CATEGORY").Bold().FontSize(12);

                if (expenseByCategory.Any())
                {
                    column.Item().PaddingTop(5).Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(3); // Category
                            columns.RelativeColumn(2); // Amount
                            columns.RelativeColumn(2); // Percentage
                        });

                        table.Header(header =>
                        {
                            header.Cell().Background(Colors.Blue.Darken3).Padding(5).Text("Category").FontColor(Colors.White).Bold();
                            header.Cell().Background(Colors.Blue.Darken3).Padding(5).Text("Amount").FontColor(Colors.White).Bold();
                            header.Cell().Background(Colors.Blue.Darken3).Padding(5).Text("Percentage").FontColor(Colors.White).Bold();
                        });

                        foreach (var category in expenseByCategory)
                        {
                            var percentage = totalExpenses > 0 ? (category.Total / totalExpenses * 100) : 0;

                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).Text(category.Category);
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).Text($"₱{category.Total:N2}");
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).Text($"{percentage:N1}%");
                        }
                    });
                }
                else
                {
                    column.Item().PaddingTop(5).Text("No expenses found for this period").Italic();
                }
            });
        }

        private void ComposeSalesSummary(IContainer container, List<Transaction> transactions)
        {
            container.Background(Colors.Grey.Lighten3).Padding(10).Column(column =>
            {
                column.Item().Text("SALES SUMMARY").Bold().FontSize(12);

                if (transactions.Any())
                {
                    column.Item().PaddingTop(5).Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(2); // Date
                            columns.RelativeColumn(2); // Transactions
                            columns.RelativeColumn(2); // Total Sales
                            columns.RelativeColumn(2); // VAT
                        });

                        table.Header(header =>
                        {
                            header.Cell().Background(Colors.Green.Darken3).Padding(5).Text("Date").FontColor(Colors.White).Bold();
                            header.Cell().Background(Colors.Green.Darken3).Padding(5).Text("Transactions").FontColor(Colors.White).Bold();
                            header.Cell().Background(Colors.Green.Darken3).Padding(5).Text("Total Sales").FontColor(Colors.White).Bold();
                            header.Cell().Background(Colors.Green.Darken3).Padding(5).Text("VAT").FontColor(Colors.White).Bold();
                        });

                        var dailySales = transactions
                            .GroupBy(t => t.TransactionDate.Date)
                            .Select(g => new
                            {
                                Date = g.Key,
                                Count = g.Count(),
                                Sales = g.Sum(t => t.Total),
                                VAT = g.Sum(t => t.Tax)
                            })
                            .OrderBy(x => x.Date)
                            .ToList();

                        foreach (var day in dailySales.Take(20)) // Limit to first 20 days for readability
                        {
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).Text(day.Date.ToString("MMM dd"));
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).Text(day.Count.ToString());
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).Text($"₱{day.Sales:N2}");
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).Text($"₱{day.VAT:N2}");
                        }

                        if (dailySales.Count > 20)
                        {
                            table.Cell().ColumnSpan(4).Padding(5).Text($"... and {dailySales.Count - 20} more days").Italic();
                        }
                    });
                }
                else
                {
                    column.Item().PaddingTop(5).Text("No sales transactions found for this period").Italic();
                }
            });
        }

        private void ComposeTaxSummary(IContainer container, List<Transaction> transactions)
        {
            container.Background(Colors.Grey.Lighten3).Padding(10).Column(column =>
            {
                column.Item().Text("TAX SUMMARY").Bold().FontSize(12);

                var monthlyTaxData = transactions
                    .GroupBy(t => new { t.TransactionDate.Year, t.TransactionDate.Month })
                    .Select(g => new
                    {
                        Year = g.Key.Year,
                        Month = g.Key.Month,
                        Sales = g.Sum(t => t.Total),
                        VAT = g.Sum(t => t.Tax),
                        IncomeTax = g.Sum(t => t.Total) * INCOME_TAX_RATE
                    })
                    .OrderBy(m => m.Year)
                    .ThenBy(m => m.Month)
                    .ToList();

                if (monthlyTaxData.Any())
                {
                    column.Item().PaddingTop(5).Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(3); // Month
                            columns.RelativeColumn(2); // Sales
                            columns.RelativeColumn(2); // VAT
                            columns.RelativeColumn(2); // Income Tax
                            columns.RelativeColumn(2); // Total Tax
                        });

                        table.Header(header =>
                        {
                            header.Cell().Background(Colors.Purple.Darken3).Padding(5).Text("Month").FontColor(Colors.White).Bold();
                            header.Cell().Background(Colors.Purple.Darken3).Padding(5).Text("Sales").FontColor(Colors.White).Bold();
                            header.Cell().Background(Colors.Purple.Darken3).Padding(5).Text("VAT").FontColor(Colors.White).Bold();
                            header.Cell().Background(Colors.Purple.Darken3).Padding(5).Text("Income Tax").FontColor(Colors.White).Bold();
                            header.Cell().Background(Colors.Purple.Darken3).Padding(5).Text("Total Tax").FontColor(Colors.White).Bold();
                        });

                        foreach (var month in monthlyTaxData)
                        {
                            var monthName = $"{CultureInfo.CurrentCulture.DateTimeFormat.GetAbbreviatedMonthName(month.Month)} {month.Year}";
                            var totalTax = month.VAT + month.IncomeTax;

                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).Text(monthName);
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).Text($"₱{month.Sales:N2}");
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).Text($"₱{month.VAT:N2}");
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).Text($"₱{month.IncomeTax:N2}");
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).Text($"₱{totalTax:N2}");
                        }
                    });
                }
                else
                {
                    column.Item().PaddingTop(5).Text("No tax data available for this period").Italic();
                }
            });
        }

        private void ComposeRecentExpenses(IContainer container, List<Expense> expenses)
        {
            var recentExpenses = expenses
                .OrderByDescending(e => e.Date)
                .Take(15)
                .ToList();

            container.Background(Colors.Grey.Lighten3).Padding(10).Column(column =>
            {
                column.Item().Text("RECENT EXPENSES").Bold().FontSize(12);

                if (recentExpenses.Any())
                {
                    column.Item().PaddingTop(5).Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(3); // Ref No
                            columns.RelativeColumn(2); // Date
                            columns.RelativeColumn(2); // Category
                            columns.RelativeColumn(2); // Amount
                        });

                        table.Header(header =>
                        {
                            header.Cell().Background(Colors.Red.Darken3).Padding(5).Text("Reference").FontColor(Colors.White).Bold();
                            header.Cell().Background(Colors.Red.Darken3).Padding(5).Text("Date").FontColor(Colors.White).Bold();
                            header.Cell().Background(Colors.Red.Darken3).Padding(5).Text("Category").FontColor(Colors.White).Bold();
                            header.Cell().Background(Colors.Red.Darken3).Padding(5).Text("Amount").FontColor(Colors.White).Bold();
                        });

                        foreach (var expense in recentExpenses)
                        {
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).Text(expense.RefNo);
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).Text(expense.Date.ToString("MMM dd"));
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).Text(expense.Category);
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).Text($"₱{expense.Amount:N2}");
                        }
                    });
                }
                else
                {
                    column.Item().PaddingTop(5).Text("No expenses found for this period").Italic();
                }
            });
        }

    }
}