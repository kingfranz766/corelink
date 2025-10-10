using ClosedXML.Excel;
using CoreLink.Data;
using CoreLink.Models;
using CoreLink.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text;
using System.Text.Json;

namespace CoreLink.Controllers
{
    public class POSController : Controller
    {
        private readonly ILogger<POSController> _logger;
        private readonly CoreLinkContext _context;
        private readonly AuditService _auditService;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IConfiguration _configuration;

        public POSController(
            ILogger<POSController> logger,
            CoreLinkContext context,
            AuditService auditService,
            IHttpClientFactory httpClientFactory,
            IConfiguration configuration)
        {
            _logger = logger;
            _context = context;
            _auditService = auditService;
            _httpClientFactory = httpClientFactory;
            _configuration = configuration;
        }

        public async Task<IActionResult> Index()
        {
            var storeId = HttpContext.Session.GetInt32("StoreId");
            if (storeId == null)
            {
                TempData["Error"] = "You need to be logged-in to access Corelink.";
                return RedirectToAction("Index", "Login");
            }

            var products = await _context.Products
                .Include(p => p.Category)
                .Include(p => p.Brand)
                .Where(p => !p.IsArchived && p.StoreId == storeId)
                .OrderBy(p => p.Name)
                .ToListAsync();

            var viewModel = new POSViewModel
            {
                Products = products,
                Categories = await _context.Categories
                    .Where(c => c.StoreId == storeId)
                    .OrderBy(c => c.Name)
                    .ToListAsync(),
                Brands = await _context.Brands
                    .Where(b => b.StoreId == storeId)
                    .OrderBy(b => b.Name)
                    .ToListAsync(),
                CartItems = GetCart(),
            };

            CalculateTotals(viewModel);

            return View(viewModel);
        }

        [HttpGet]
        public async Task<IActionResult> ExportTransactions(string search = "", DateTime? dateFrom = null, DateTime? dateTo = null)
        {
            var storeId = HttpContext.Session.GetInt32("StoreId");
            var store = _context.Stores.FirstOrDefault(s => s.Id == storeId.Value);
            var storeName = store != null ? store.Name.Replace(" ", "_") : "Store";

            if (storeId == null)
            {
                TempData["Error"] = "You need to be logged-in to access Corelink.";
                return RedirectToAction("Index", "Login");
            }

            var transactions = _context.Transactions
                .Include(t => t.Sales).ThenInclude(s => s.Product)
                .Include(t => t.Cashier)
                .Where(t => t.Sales.Any(s => s.StoreId == storeId.Value))
                .OrderByDescending(t => t.TransactionDate)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
                transactions = transactions.Where(t =>
                    t.TransactionNumber.Contains(search) ||
                    (t.CustomerName != null && t.CustomerName.Contains(search))
                );

            if (dateFrom.HasValue)
                transactions = transactions.Where(t => t.TransactionDate >= dateFrom.Value);
            if (dateTo.HasValue)
                transactions = transactions.Where(t => t.TransactionDate < dateTo.Value.AddDays(1));

            var transactionList = transactions.ToList();

            var workbook = new XLWorkbook();
            var worksheet = workbook.Worksheets.Add("Transactions");

            // Headers
            worksheet.Cell(1, 1).Value = "Transaction #";
            worksheet.Cell(1, 2).Value = "Date & Time";
            worksheet.Cell(1, 3).Value = "Customer";
            worksheet.Cell(1, 4).Value = "Items";
            worksheet.Cell(1, 5).Value = "Total";
            worksheet.Cell(1, 6).Value = "Payment Method";
            worksheet.Cell(1, 7).Value = "Cashier";

            int row = 2;
            foreach (var t in transactionList)
            {
                var itemsText = string.Join(", ", t.Sales
                    .Where(s => s.Product != null)
                    .Select(s => $"{s.Product.Name} x{s.Quantity}")
                );

                worksheet.Cell(row, 1).Value = t.TransactionNumber ?? "N/A";
                worksheet.Cell(row, 2).Value = t.TransactionDate.ToString("yyyy-MM-dd HH:mm");
                worksheet.Cell(row, 3).Value = string.IsNullOrEmpty(t.CustomerName) ? "Walk-in" : t.CustomerName;
                worksheet.Cell(row, 4).Value = itemsText;
                worksheet.Cell(row, 5).Value = t.Total;
                worksheet.Cell(row, 6).Value = t.PaymentMethod ?? "N/A";
                worksheet.Cell(row, 7).Value = t.Cashier?.Firstname ?? "Staff";
                row++;
            }

            worksheet.Columns().AdjustToContents();

            var stream = new MemoryStream();
            workbook.SaveAs(stream);
            stream.Position = 0;

            await _auditService.LogAsync(
                action: "Create",
                domain: "Export",
                details: "Exported all transactions record as Excel."
            );

            var fileName = $"{storeName}_Transactions_{DateTime.Now:yyyyMMddHHmmss}.xlsx";
            return File(stream, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
        }

        [HttpGet]
        public IActionResult GetCartJson()
        {
            var cart = GetCart();
            return Json(CartResponse(cart));
        }

        [HttpGet]
        public IActionResult GetTransactionHistory(string search = "", DateTime? dateFrom = null, DateTime? dateTo = null)
        {
            var storeId = HttpContext.Session.GetInt32("StoreId");
            if (storeId == null)
            {
                return Json(new { success = false, message = "Not logged in" });
            }

            var query = _context.Transactions
                .Include(t => t.Sales)
                    .ThenInclude(s => s.Product)
                .Where(t => t.Sales.Any(s => s.StoreId == storeId.Value))
                .OrderByDescending(t => t.TransactionDate)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                query = query.Where(t =>
                    t.TransactionNumber.Contains(search) ||
                    (t.CustomerName != null && t.CustomerName.Contains(search)));
            }

            if (dateFrom.HasValue)
                query = query.Where(t => t.TransactionDate >= dateFrom.Value);
            if (dateTo.HasValue)
            {
                var endDate = dateTo.Value.AddDays(1);
                query = query.Where(t => t.TransactionDate < endDate);
            }

            var transactions = query
                .Select(t => new
                {
                    transactionNumber = t.TransactionNumber,
                    transactionDate = t.TransactionDate,
                    customerName = string.IsNullOrEmpty(t.CustomerName) ? "Walk-in" : t.CustomerName,
                    paymentMethod = t.PaymentMethod,
                    subtotal = t.Subtotal,
                    tax = t.Tax,
                    discount = t.Discount,
                    total = t.Total,
                    cashierName = t.Cashier.Firstname != null ? t.Cashier.Firstname : "Staff",
                    items = t.Sales.Select(s => new
                    {
                        productId = s.ProductId,
                        productName = s.Product.Name,
                        quantity = s.Quantity,
                        unitPrice = s.UnitPrice,
                        subtotal = s.Quantity * s.UnitPrice
                    }).ToList()
                })
                .ToList();

            return Json(transactions);
        }

        [HttpGet]
        public IActionResult GetTransactionDetails(string transactionNumber)
        {
            var storeId = HttpContext.Session.GetInt32("StoreId");
            if (storeId == null)
            {
                return Json(new { success = false, message = "Not logged in" });
            }

            var transaction = _context.Transactions
                .Include(t => t.Sales)
                    .ThenInclude(s => s.Product)
                .Include(t => t.Cashier)
                .Where(t => t.TransactionNumber == transactionNumber)
                .Where(t => t.Sales.Any(s => s.StoreId == storeId.Value))
                .Select(t => new
                {
                    transactionNumber = t.TransactionNumber,
                    transactionDate = t.TransactionDate,
                    customerName = string.IsNullOrEmpty(t.CustomerName) ? "Walk-in" : t.CustomerName,
                    customerPhone = t.CustomerPhone,
                    paymentMethod = t.PaymentMethod,
                    subtotal = t.Subtotal,
                    tax = t.Tax,
                    discount = t.Discount,
                    total = t.Total,
                    cashierName = t.Cashier.Firstname != null ? t.Cashier.Firstname : "Staff",
                    items = t.Sales.Select(s => new
                    {
                        productId = s.ProductId,
                        productName = s.Product.Name,
                        quantity = s.Quantity,
                        unitPrice = s.UnitPrice,
                        subtotal = s.Quantity * s.UnitPrice
                    }).ToList()
                })
                .FirstOrDefault();

            if (transaction == null)
            {
                return Json(new { success = false, message = "Transaction not found" });
            }

            return Json(new { success = true, transaction });
        }

        #region Cart Actions
        [HttpPost]
        public IActionResult AddToCart([FromBody] AddToCartRequest request)
        {
            try
            {
                var cart = GetCart();
                var product = _context.Products.FirstOrDefault(p => p.Id == request.ProductId);
                if (product == null)
                    return Json(new { success = false, message = "Product not found" });

                if (product.QuantityOnHand < request.Quantity)
                    return Json(new { success = false, message = "Insufficient stock" });

                var existing = cart.FirstOrDefault(i => i.ProductId == request.ProductId);
                if (existing != null)
                {
                    existing.Quantity += request.Quantity;
                    existing.QuantityOnHand = product.QuantityOnHand;
                }
                else
                    cart.Add(new CartItem
                    {
                        ProductId = product.Id,
                        ProductName = product.Name,
                        Price = (float)product.SellingPrice,
                        Quantity = request.Quantity,
                        QuantityOnHand = product.QuantityOnHand
                    });

                SaveCart(cart);
                return Json(CartResponse(cart));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error adding item to cart");
                return Json(new { success = false, message = "Error adding item to cart" });
            }
        }

        [HttpPost]
        public IActionResult UpdateCartItem([FromBody] UpdateCartRequest request)
        {
            try
            {
                var cart = GetCart();
                var item = cart.FirstOrDefault(i => i.ProductId == request.ProductId);

                if (item != null)
                {
                    var product = _context.Products.FirstOrDefault(p => p.Id == request.ProductId);
                    if (product != null)
                    {
                        if (request.Quantity > product.QuantityOnHand)
                            request.Quantity = product.QuantityOnHand;
                    }

                    if (request.Quantity <= 0)
                        cart.Remove(item);
                    else
                        item.Quantity = request.Quantity;

                    SaveCart(cart);
                }

                return Json(CartResponse(cart));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating cart item");
                return Json(new { success = false, message = "Error updating cart item" });
            }
        }

        [HttpPost]
        public IActionResult RemoveFromCart([FromBody] RemoveFromCartRequest request)
        {
            try
            {
                var cart = GetCart();
                var item = cart.FirstOrDefault(i => i.ProductId == request.ProductId);
                if (item != null)
                {
                    cart.Remove(item);
                    SaveCart(cart);
                }

                return Json(CartResponse(cart));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error removing item from cart");
                return Json(new { success = false, message = "Error removing item from cart" });
            }
        }

        [HttpPost]
        public IActionResult ClearCart()
        {
            HttpContext.Session.Remove("Cart");
            return Json(new
            {
                success = true,
                cart = new { items = new List<CartItem>(), subtotal = 0f, tax = 0f, total = 0f }
            });
        }

        private object CartResponse(List<CartItem> cart)
        {
            var subtotal = cart.Sum(i => i.Subtotal);
            var tax = subtotal * 0.12f;
            var total = subtotal + tax;

            return new
            {
                success = true,
                cart = new
                {
                    items = cart,
                    subtotal,
                    tax,
                    total
                }
            };
        }
        #endregion

        #region PayMongo Integration
        [HttpPost]
        public async Task<IActionResult> CreatePayMongoPayment([FromBody] PayMongoPaymentRequest request)
        {
            try
            {
                var storeId = HttpContext.Session.GetInt32("StoreId");
                if (storeId == null)
                    return Json(new { success = false, message = "Store not selected" });

                if (request.TotalAmount < 20.00m)
                    return Json(new { success = false, message = "Minimum amount for digital payments is ₱20.00" });

                var amountInCents = (long)(request.TotalAmount * 100);

                var baseUrl = $"{Request.Scheme}://{Request.Host}";
                var successUrl = $"{baseUrl}/POS/PaymentReturn?status=success";
                var failedUrl = $"{baseUrl}/POS/PaymentReturn?status=failed";

                var checkoutRequest = new
                {
                    data = new
                    {
                        attributes = new
                        {
                            send_email_receipt = false,
                            show_description = true,
                            show_line_items = true,
                            cancel_url = failedUrl,
                            success_url = successUrl,
                            description = $"POS Transaction - Store {storeId}",
                            line_items = new[]
                            {
                                new
                                {
                                    currency = "PHP",
                                    amount = amountInCents,
                                    description = "POS Purchase",
                                    name = "POS Purchase",
                                    quantity = 1
                                }
                            },
                            payment_method_types = new[] { "gcash", "grab_pay", "card" }
                        }
                    }
                };

                var client = _httpClientFactory.CreateClient();
                var secretKey = _configuration["PayMongo:SecretKey"];

                client.DefaultRequestHeaders.Authorization =
                    new System.Net.Http.Headers.AuthenticationHeaderValue("Basic",
                        Convert.ToBase64String(Encoding.ASCII.GetBytes($"{secretKey}:")));

                var jsonContent = JsonSerializer.Serialize(checkoutRequest);
                var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");

                var response = await client.PostAsync("https://api.paymongo.com/v1/checkout_sessions", content);
                var responseContent = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogError("PayMongo API error: {StatusCode} - {Response}", response.StatusCode, responseContent);
                    return Json(new { success = false, message = "Payment initialization failed. Please try again." });
                }

                using var document = JsonDocument.Parse(responseContent);
                var checkoutUrl = document.RootElement
                    .GetProperty("data")
                    .GetProperty("attributes")
                    .GetProperty("checkout_url")
                    .GetString();

                var checkoutSessionId = document.RootElement
                    .GetProperty("data")
                    .GetProperty("id")
                    .GetString();

                if (string.IsNullOrEmpty(checkoutUrl))
                    return Json(new { success = false, message = "Failed to create payment session" });

                return Json(new
                {
                    success = true,
                    paymentUrl = checkoutUrl,
                    checkoutSessionId = checkoutSessionId,
                    amount = request.TotalAmount
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "PayMongo Checkout creation failed");
                return Json(new { success = false, message = "Payment initialization failed. Please try again." });
            }
        }

        [HttpGet]
        public IActionResult PaymentReturn(string status)
        {
            if (status == "success")
            {
                TempData["PaymentMessage"] = "Payment successful! Your transaction is being processed.";
                TempData["PaymentStatus"] = "success";
            }
            else
            {
                TempData["PaymentMessage"] = "Payment was cancelled or failed. Please try again.";
                TempData["PaymentStatus"] = "cancelled";
            }

            return RedirectToAction("Index");
        }
        #endregion

        #region Transaction Processing
        [HttpPost]
        public async Task<IActionResult> ProcessTransaction([FromBody] ProcessTransactionRequest request)
        {
            using var dbTransaction = _context.Database.BeginTransaction();
            try
            {
                var cart = GetCart();
                if (!cart.Any())
                    return Json(new { success = false, message = "Cart is empty" });

                var userId = HttpContext.Session.GetInt32("UserId");
                if (userId == null)
                    return Json(new { success = false, message = "User not logged in" });

                var storeId = HttpContext.Session.GetInt32("StoreId");
                if (storeId == null)
                    return Json(new { success = false, message = "Store not selected" });

                var user = _context.Users.FirstOrDefault(u => u.Id == userId.Value);
                var cashierName = user != null ? user.Firstname : "Unknown";

                var transaction = new Transaction
                {
                    TransactionNumber = GenerateTransactionNumber(),
                    CustomerName = request.CustomerName,
                    CustomerPhone = request.CustomerPhone,
                    PaymentMethod = request.PaymentMethod,
                    TransactionDate = DateTime.Now,
                    UserId = userId.Value,
                    Subtotal = cart.Sum(i => i.Subtotal),
                    Tax = cart.Sum(i => i.Subtotal) * 0.12f,
                    Discount = 0f,
                };
                transaction.Total = transaction.Subtotal + transaction.Tax - transaction.Discount;

                _context.Transactions.Add(transaction);
                await _context.SaveChangesAsync();

                foreach (var item in cart)
                {
                    var sale = new Sale
                    {
                        TransactionId = transaction.Id,
                        ProductId = item.ProductId,
                        Quantity = item.Quantity,
                        UnitPrice = item.Price,
                        StoreId = storeId.Value,
                        Date = DateTime.Now
                    };
                    _context.Sales.Add(sale);

                    var product = _context.Products.FirstOrDefault(p => p.Id == item.ProductId);
                    if (product != null)
                    {
                        product.QuantityOnHand -= item.Quantity;
                        _context.Products.Update(product);
                    }
                }

                await _context.SaveChangesAsync();
                await dbTransaction.CommitAsync();

                await _auditService.LogAsync(
                    action: "Create",
                    domain: "POS",
                    recordId: transaction.Id,
                    details: $"Processed {request.PaymentMethod} transaction #{transaction.TransactionNumber} with {cart.Count} item(s), total {transaction.Total:C}"
                );

                HttpContext.Session.Remove("Cart");

                return Json(new
                {
                    success = true,
                    transactionNumber = transaction.TransactionNumber,
                    cashierName = cashierName
                });
            }
            catch (Exception ex)
            {
                await dbTransaction.RollbackAsync();
                _logger.LogError(ex, "Error processing transaction");
                return Json(new { success = false, message = "Error processing transaction: " + ex.Message });
            }
        }
        #endregion

        #region Helpers
        private List<CartItem> GetCart()
        {
            var json = HttpContext.Session.GetString("Cart");
            if (string.IsNullOrEmpty(json)) return new List<CartItem>();

            try
            {
                return JsonSerializer.Deserialize<List<CartItem>>(json) ?? new List<CartItem>();
            }
            catch
            {
                return new List<CartItem>();
            }
        }

        private void SaveCart(List<CartItem> cart)
        {
            var json = JsonSerializer.Serialize(cart);
            HttpContext.Session.SetString("Cart", json);
        }

        private void CalculateTotals(POSViewModel vm)
        {
            vm.Subtotal = vm.CartItems.Sum(i => i.Subtotal);
            vm.Tax = vm.Subtotal * 0.12f;
            vm.Discount = 0f;
            vm.Total = vm.Subtotal + vm.Tax - vm.Discount;
        }

        private string GenerateTransactionNumber() => $"TXN{DateTime.Now:yyyyMMddHHmmss}";
        #endregion
    }

    #region Request Models
    public class PayMongoPaymentRequest
    {
        public decimal TotalAmount { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string CustomerPhone { get; set; } = string.Empty;
    }

    public class AddToCartRequest
    {
        public int ProductId { get; set; }
        public int Quantity { get; set; }
    }

    public class UpdateCartRequest
    {
        public int ProductId { get; set; }
        public int Quantity { get; set; }
    }

    public class RemoveFromCartRequest
    {
        public int ProductId { get; set; }
    }

    public class ProcessTransactionRequest
    {
        public string PaymentMethod { get; set; } = string.Empty;
        public string CustomerName { get; set; } = string.Empty;
        public string CustomerPhone { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;
    }
    #endregion
}