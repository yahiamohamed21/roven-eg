using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Stockify.Common.Constants;
using Stockify.Common.Extensions;
using Stockify.Data;
using Stockify.Models.DTOs;
using Stockify.Models.Entities;
using Stockify.Models.Enums;
using Stockify.Services.Interfaces;
using Stockify.ViewModels.Orders;

namespace Stockify.Controllers;

[Authorize]
public class OrdersController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IOrderService _orderService;
    private readonly IStoreCacheService _storeCacheService;

    public OrdersController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        IOrderService orderService,
        IStoreCacheService storeCacheService)
    {
        _context = context;
        _userManager = userManager;
        _orderService = orderService;
        _storeCacheService = storeCacheService;
    }

    // GET: Orders
    public async Task<IActionResult> Index(string? search, OrderStatus? status, OrderSource? source, DateTime? date)
    {
        var query = _context.Orders
            .Include(o => o.Customer)
            .Include(o => o.OrderItems)
                .ThenInclude(i => i.Product)
            .AsNoTracking();

        // 1. Calculate Summary Statistics across all orders (Single Combined Aggregate Query)
        var orderKpis = await _context.Orders.AsNoTracking()
            .GroupBy(_ => 1)
            .Select(g => new
            {
                TotalOrders = g.Count(),
                CompletedOrders = g.Count(o => o.Status == OrderStatus.Completed),
                PendingOrders = g.Count(o => o.Status == OrderStatus.Pending || o.Status == OrderStatus.Processing),
                CancelledOrders = g.Count(o => o.Status == OrderStatus.Cancelled),
                TotalSalesRevenue = g.Where(o => o.Status != OrderStatus.Cancelled).Sum(o => o.TotalAmount),
                WebsiteOrders = g.Count(o => o.OrderSource == OrderSource.Website),
                PendingWebsiteOrders = g.Count(o => o.OrderSource == OrderSource.Website && o.Status == OrderStatus.Pending),
                ManualOrders = g.Count(o => o.OrderSource == OrderSource.Manual),
                WebsiteRevenue = g.Where(o => o.OrderSource == OrderSource.Website && o.Status != OrderStatus.Cancelled).Sum(o => o.TotalAmount)
            })
            .FirstOrDefaultAsync();

        ViewBag.TotalOrders = orderKpis?.TotalOrders ?? 0;
        ViewBag.CompletedOrders = orderKpis?.CompletedOrders ?? 0;
        ViewBag.PendingOrders = orderKpis?.PendingOrders ?? 0;
        ViewBag.CancelledOrders = orderKpis?.CancelledOrders ?? 0;
        ViewBag.TotalSalesRevenue = orderKpis?.TotalSalesRevenue ?? 0m;
        ViewBag.WebsiteOrders = orderKpis?.WebsiteOrders ?? 0;
        ViewBag.PendingWebsiteOrders = orderKpis?.PendingWebsiteOrders ?? 0;
        ViewBag.ManualOrders = orderKpis?.ManualOrders ?? 0;
        ViewBag.WebsiteRevenue = orderKpis?.WebsiteRevenue ?? 0m;

        ViewBag.CurrentSearch = search;
        ViewBag.CurrentStatus = status;
        ViewBag.CurrentSource = source;
        ViewBag.CurrentDate = date?.ToString("yyyy-MM-dd");

        // 2. Apply Filters
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            query = query.Where(o => o.OrderNumber.Contains(s)
                                  || (o.Customer != null && (o.Customer.FullName.Contains(s) || o.Customer.Email.Contains(s) || (o.Customer.PhoneNumber != null && o.Customer.PhoneNumber.Contains(s))))
                                  || (o.CustomerName != null && o.CustomerName.Contains(s))
                                  || (o.CustomerPhone != null && o.CustomerPhone.Contains(s))
                                  || (o.City != null && o.City.Contains(s)));
        }

        if (status.HasValue)
        {
            query = query.Where(o => o.Status == status.Value);
        }

        if (source.HasValue)
        {
            query = query.Where(o => o.OrderSource == source.Value);
        }

        if (date.HasValue)
        {
            var targetLocal = date.Value.Date;
            var startUtc = targetLocal.ToUtcFromEgypt();
            var endUtc = targetLocal.AddDays(1).ToUtcFromEgypt();
            query = query.Where(o => o.OrderDate >= startUtc && o.OrderDate < endUtc);
        }

        var orders = await query
            .OrderByDescending(o => o.OrderDate)
            .ToListAsync();

        return View(orders);
    }

    // GET: Orders/ExportToExcel
    [HttpGet]
    public async Task<IActionResult> ExportToExcel(string? search, OrderStatus? status, OrderSource? source, DateTime? date)
    {
        var query = _context.Orders
            .Include(o => o.Customer)
            .Include(o => o.OrderItems)
                .ThenInclude(i => i.Product)
            .AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            query = query.Where(o => o.OrderNumber.Contains(s)
                                  || (o.Customer != null && (o.Customer.FullName.Contains(s) || o.Customer.Email.Contains(s) || (o.Customer.PhoneNumber != null && o.Customer.PhoneNumber.Contains(s))))
                                  || (o.CustomerName != null && o.CustomerName.Contains(s))
                                  || (o.CustomerPhone != null && o.CustomerPhone.Contains(s))
                                  || (o.City != null && o.City.Contains(s)));
        }

        if (status.HasValue)
        {
            query = query.Where(o => o.Status == status.Value);
        }

        if (source.HasValue)
        {
            query = query.Where(o => o.OrderSource == source.Value);
        }

        if (date.HasValue)
        {
            var targetDate = date.Value.Date;
            query = query.Where(o => o.OrderDate.Date == targetDate);
        }

        var orders = await query
            .OrderByDescending(o => o.OrderDate)
            .ToListAsync();

        using var workbook = new XLWorkbook();
        var worksheet = workbook.Worksheets.Add("ROVEN Orders");

        // Title / Brand block
        worksheet.Cell(1, 1).Value = "ROVEN HAUTE PARFUMERIE - OMNICHANNEL SALES ORDERS";
        worksheet.Range(1, 1, 1, 11).Merge();
        worksheet.Cell(1, 1).Style.Font.Bold = true;
        worksheet.Cell(1, 1).Style.Font.FontSize = 14;
        worksheet.Cell(1, 1).Style.Font.FontColor = XLColor.FromHtml("#630000");
        worksheet.Cell(1, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        worksheet.Row(1).Height = 28;

        worksheet.Cell(2, 1).Value = $"Export Date: {DateTime.UtcNow.ToEgyptTimeString("yyyy-MM-dd HH:mm:ss")} (Cairo Time) | Total Orders: {orders.Count}";
        worksheet.Range(2, 1, 2, 11).Merge();
        worksheet.Cell(2, 1).Style.Font.Italic = true;
        worksheet.Cell(2, 1).Style.Font.FontSize = 9;
        worksheet.Cell(2, 1).Style.Font.FontColor = XLColor.FromHtml("#6c6358");
        worksheet.Cell(2, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        worksheet.Row(2).Height = 18;

        // Headers on row 4
        string[] headers =
        {
            "Order #", "Date & Time", "Source", "Customer Name", "Phone",
            "City / Address", "Line Items", "Total Units", "Payment Method", "Status", "Total Amount (EGP)"
        };

        for (int i = 0; i < headers.Length; i++)
        {
            var cell = worksheet.Cell(4, i + 1);
            cell.Value = headers[i];
            cell.Style.Font.Bold = true;
            cell.Style.Font.FontSize = 10;
            cell.Style.Font.FontColor = XLColor.FromHtml("#EDEBDD");
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#630000");
            cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            cell.Style.Border.OutsideBorderColor = XLColor.FromHtml("#810100");
        }
        worksheet.Row(4).Height = 26;

        // Rows
        int rowIdx = 5;
        foreach (var o in orders)
        {
            var custName = !string.IsNullOrWhiteSpace(o.CustomerName) ? o.CustomerName : (o.Customer?.FullName ?? "Direct Guest");
            var custPhone = !string.IsNullOrWhiteSpace(o.CustomerPhone) ? o.CustomerPhone : (o.Customer?.PhoneNumber ?? "-");
            var destination = !string.IsNullOrWhiteSpace(o.City) ? $"{o.City} - {o.ShippingAddress}" : (o.Customer?.Address ?? "Boutique Counter");
            var totalUnits = o.OrderItems.Sum(i => i.Quantity);

            worksheet.Cell(rowIdx, 1).Value = o.OrderNumber;
            worksheet.Cell(rowIdx, 1).Style.Font.Bold = true;
            worksheet.Cell(rowIdx, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

            worksheet.Cell(rowIdx, 2).Value = o.OrderDate.ToEgyptTime().ToString("yyyy-MM-dd HH:mm");
            worksheet.Cell(rowIdx, 2).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

            worksheet.Cell(rowIdx, 3).Value = o.OrderSource == OrderSource.Website ? "Website / E-Commerce" : "POS / Boutique";
            worksheet.Cell(rowIdx, 3).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

            worksheet.Cell(rowIdx, 4).Value = custName;

            worksheet.Cell(rowIdx, 5).Value = custPhone;
            worksheet.Cell(rowIdx, 5).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

            worksheet.Cell(rowIdx, 6).Value = destination;

            worksheet.Cell(rowIdx, 7).Value = o.OrderItems.Count;
            worksheet.Cell(rowIdx, 7).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

            worksheet.Cell(rowIdx, 8).Value = totalUnits;
            worksheet.Cell(rowIdx, 8).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

            worksheet.Cell(rowIdx, 9).Value = o.PaymentMethod.ToString();
            worksheet.Cell(rowIdx, 9).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

            worksheet.Cell(rowIdx, 10).Value = o.Status.ToString();
            worksheet.Cell(rowIdx, 10).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

            worksheet.Cell(rowIdx, 11).Value = o.TotalAmount;
            worksheet.Cell(rowIdx, 11).Style.NumberFormat.Format = "#,##0.00 \"EGP\"";
            worksheet.Cell(rowIdx, 11).Style.Font.Bold = true;

            var rowRange = worksheet.Range(rowIdx, 1, rowIdx, 11);
            rowRange.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
            rowRange.Style.Border.BottomBorderColor = XLColor.FromHtml("#e8e3d5");

            if (rowIdx % 2 == 0)
            {
                rowRange.Style.Fill.BackgroundColor = XLColor.FromHtml("#FAF9F5");
            }
            worksheet.Row(rowIdx).Height = 22;
            rowIdx++;
        }

        // Totals row
        if (orders.Any())
        {
            worksheet.Cell(rowIdx, 1).Value = "TOTAL (NON-CANCELLED)";
            worksheet.Range(rowIdx, 1, rowIdx, 7).Merge();
            worksheet.Cell(rowIdx, 1).Style.Font.Bold = true;
            worksheet.Cell(rowIdx, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;

            worksheet.Cell(rowIdx, 8).Value = orders.Where(o => o.Status != OrderStatus.Cancelled).Sum(o => o.OrderItems.Sum(i => i.Quantity));
            worksheet.Cell(rowIdx, 8).Style.Font.Bold = true;
            worksheet.Cell(rowIdx, 8).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

            worksheet.Cell(rowIdx, 11).Value = orders.Where(o => o.Status != OrderStatus.Cancelled).Sum(o => o.TotalAmount);
            worksheet.Cell(rowIdx, 11).Style.NumberFormat.Format = "#,##0.00 \"EGP\"";
            worksheet.Cell(rowIdx, 11).Style.Font.Bold = true;

            var totalRange = worksheet.Range(rowIdx, 1, rowIdx, 11);
            totalRange.Style.Fill.BackgroundColor = XLColor.FromHtml("#EDEBDD");
            totalRange.Style.Border.TopBorder = XLBorderStyleValues.Medium;
            totalRange.Style.Border.BottomBorder = XLBorderStyleValues.Double;
            worksheet.Row(rowIdx).Height = 24;
        }

        worksheet.Columns().AdjustToContents();

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        stream.Seek(0, SeekOrigin.Begin);

        var fileName = $"ROVEN_Orders_{DateTime.UtcNow.ToEgyptTime():yyyyMMdd_HHmmss}.xlsx";
        return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
    }

    // GET: Orders/Create
    public async Task<IActionResult> Create(int? customerId)
    {
        ViewBag.Customers = await _context.Customers.OrderBy(c => c.FullName).ToListAsync();
        ViewBag.SelectedCustomerId = customerId;

        // Take active products with categories for initial instant load
        ViewBag.Products = await _context.Products
            .Include(p => p.Category)
            .Where(p => p.IsActive)
            .OrderBy(p => p.Name)
            .Take(50)
            .ToListAsync();

        return View();
    }

    // GET: Orders/SearchProducts
    [HttpGet]
    public async Task<IActionResult> SearchProducts(string? q)
    {
        var query = _context.Products.AsNoTracking().Where(p => p.IsActive);

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(p => p.Name.Contains(term) || p.Sku.Contains(term));
        }

        var products = await query
            .OrderBy(p => p.Name)
            .Take(50)
            .Select(p => new
            {
                id = p.Id,
                name = p.Name,
                sku = p.Sku,
                price = p.Price,
                stock = p.StockQuantity,
                category = p.Category != null ? p.Category.Name : "General"
            })
            .ToListAsync();

        return Json(products);
    }

    // POST: Orders/CreateOrder (Delegated to Unified IOrderService with Atomic Database Concurrency Locking)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateOrder([FromBody] OrderCreateDto request)
    {
        if (request == null || request.Items == null || !request.Items.Any())
        {
            return BadRequest(new { success = false, message = "لم يتم تحديد أي عطور في هذا الطلب." });
        }

        var orderRequest = new CreateOrderRequest
        {
            OrderSource = OrderSource.Manual,
            Status = OrderStatus.Completed,
            CustomerId = request.CustomerId > 0 ? request.CustomerId : null,
            CustomerName = request.CustomerName,
            CustomerPhone = request.CustomerPhone,
            CustomerEmail = request.CustomerEmail,
            City = request.City,
            ShippingAddress = request.ShippingAddress,
            PaymentMethod = request.PaymentMethod ?? "Cash on Delivery",
            OrderNotes = request.Notes,
            CouponCode = request.CouponCode,
            UserId = _userManager.GetUserId(User),
            Items = request.Items.Select(i => new CreateOrderItemRequest
            {
                ProductId = i.ProductId,
                ProductSizeId = i.ProductSizeId,
                Quantity = i.Quantity,
                SelectedTesterProductIds = i.SelectedTesterProductIds ?? new List<int>(),
                SelectedTestersSummary = i.SelectedTestersSummary
            }).ToList()
        };

        var result = await _orderService.CreateOrderAsync(orderRequest);

        if (!result.Success)
        {
            return BadRequest(new
            {
                success = false,
                message = result.ErrorMessage,
                outOfStockProductId = result.OutOfStockProductId
            });
        }

        var order = result.Order!;
        decimal subtotal = order.OrderItems.Sum(oi => oi.UnitPrice * oi.Quantity);

        return Json(new
        {
            success = true,
            orderId = order.Id,
            orderNumber = order.OrderNumber,
            subtotal = subtotal,
            tax = 0m,
            totalAmount = order.TotalAmount,
            message = $"تم تسجيل الطلب #{order.OrderNumber} بنجاح وخصم المخزون بشكل ذري آمن!"
        });
    }

    // GET: Orders/Details/5
    public async Task<IActionResult> Details(int id)
    {
        var order = await _context.Orders
            .Include(o => o.Customer)
            .Include(o => o.OrderItems)
                .ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(o => o.Id == id);

        if (order == null)
        {
            return NotFound();
        }

        return View(order);
    }

    // GET: Orders/Edit/5 (Admin Only)
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Edit(int id)
    {
        var order = await _context.Orders
            .Include(o => o.OrderItems)
            .FirstOrDefaultAsync(o => o.Id == id);

        if (order == null)
        {
            return NotFound();
        }

        var vm = new OrderEditViewModel
        {
            Id = order.Id,
            OrderNumber = order.OrderNumber,
            CustomerName = order.CustomerName ?? string.Empty,
            CustomerPhone = order.CustomerPhone ?? string.Empty,
            CustomerEmail = order.CustomerEmail,
            ShippingAddress = order.ShippingAddress,
            City = order.City,
            OrderNotes = order.OrderNotes,
            PaymentMethod = order.PaymentMethod,
            ShippingFee = order.ShippingFee,
            DiscountAmount = order.DiscountAmount,
            ItemsSubtotal = order.OrderItems.Sum(i => i.UnitPrice * i.Quantity),
            PromotionDiscountAmount = order.PromotionDiscountAmount,
            Items = order.OrderItems.Select(i => new OrderEditItemViewModel
            {
                ProductId = i.ProductId,
                ProductSizeId = i.ProductSizeId,
                Quantity = i.Quantity,
                UnitPrice = i.UnitPrice
            }).ToList(),
            AvailableProducts = await LoadOrderEditProductsAsync(order.OrderItems.Select(i => i.ProductId))
        };

        return View(vm);
    }

    // POST: Orders/Edit/5 (Admin Only)
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Edit(int id, OrderEditViewModel model)
    {
        if (id != model.Id) return BadRequest();

        var validItems = (model.Items ?? new List<OrderEditItemViewModel>())
            .Where(i => i.ProductId > 0 && i.Quantity > 0)
            .ToList();

        if (!validItems.Any())
        {
            ModelState.AddModelError(string.Empty, "يجب أن يحتوي الطلب على منتج واحد على الأقل.");
        }

        if (!ModelState.IsValid)
        {
            var existingOrder = await _context.Orders.Include(o => o.OrderItems).AsNoTracking().FirstOrDefaultAsync(o => o.Id == id);
            if (existingOrder == null) return NotFound();
            model.OrderNumber = existingOrder.OrderNumber;
            model.ItemsSubtotal = existingOrder.OrderItems.Sum(i => i.UnitPrice * i.Quantity);
            model.PromotionDiscountAmount = existingOrder.PromotionDiscountAmount;
            model.AvailableProducts = await LoadOrderEditProductsAsync(existingOrder.OrderItems.Select(i => i.ProductId));
            return View(model);
        }

        using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            var order = await _context.Orders
                .Include(o => o.OrderItems)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null)
            {
                return NotFound();
            }

            var involvedProductIds = order.OrderItems.Select(i => i.ProductId)
                .Concat(validItems.Select(i => i.ProductId))
                .Distinct()
                .ToList();

            var productsMap = await _context.Products
                .Include(p => p.ProductSizes)
                .Where(p => involvedProductIds.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id);

            foreach (var item in validItems)
            {
                if (!productsMap.ContainsKey(item.ProductId))
                {
                    await transaction.RollbackAsync();
                    ModelState.AddModelError(string.Empty, $"المنتج #{item.ProductId} غير موجود.");
                    model.OrderNumber = order.OrderNumber;
                    model.AvailableProducts = await LoadOrderEditProductsAsync(order.OrderItems.Select(i => i.ProductId));
                    return View(model);
                }
            }

            bool stockChanged = false;
            var currentUserId = _userManager.GetUserId(User);

            if (order.Status != OrderStatus.Cancelled)
            {
                var oldQtyByProd = order.OrderItems
                    .GroupBy(i => i.ProductId)
                    .ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));

                var newQtyByProd = validItems
                    .GroupBy(i => i.ProductId)
                    .ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));

                foreach (var pid in involvedProductIds)
                {
                    oldQtyByProd.TryGetValue(pid, out var oldQty);
                    newQtyByProd.TryGetValue(pid, out var newQty);
                    var delta = newQty - oldQty;
                    if (delta == 0) continue;

                    var prod = productsMap[pid];
                    if (delta > 0)
                    {
                        if (prod.StockQuantity < delta)
                        {
                            await transaction.RollbackAsync();
                            ModelState.AddModelError(string.Empty, $"المخزون المتاح للعطر '{prod.Name}' غير كافٍ (المطلوب زيادة {delta}، المتاح {prod.StockQuantity}).");
                            model.OrderNumber = order.OrderNumber;
                            model.AvailableProducts = await LoadOrderEditProductsAsync(order.OrderItems.Select(i => i.ProductId));
                            return View(model);
                        }
                        prod.StockQuantity -= delta;
                        _context.InventoryTransactions.Add(new InventoryTransaction
                        {
                            ProductId = pid,
                            Quantity = delta,
                            TransactionType = TransactionType.StockOut,
                            TransactionDate = DateTime.UtcNow,
                            Notes = $"Order #{order.OrderNumber} edited by Admin (+{delta})",
                            OrderId = order.Id,
                            UserId = currentUserId
                        });
                    }
                    else
                    {
                        var returnQty = -delta;
                        prod.StockQuantity += returnQty;
                        _context.InventoryTransactions.Add(new InventoryTransaction
                        {
                            ProductId = pid,
                            Quantity = returnQty,
                            TransactionType = TransactionType.Return,
                            TransactionDate = DateTime.UtcNow,
                            Notes = $"Order #{order.OrderNumber} edited by Admin (-{returnQty})",
                            OrderId = order.Id,
                            UserId = currentUserId
                        });
                    }

                    _context.Products.Update(prod);
                    stockChanged = true;
                }
            }

            _context.OrderItems.RemoveRange(order.OrderItems);
            order.OrderItems.Clear();

            decimal newItemsSubtotal = 0m;
            foreach (var reqItem in validItems)
            {
                var prod = productsMap[reqItem.ProductId];
                var matchedSize = reqItem.ProductSizeId.HasValue
                    ? prod.ProductSizes.FirstOrDefault(s => s.Id == reqItem.ProductSizeId.Value)
                    : prod.ProductSizes.OrderByDescending(s => s.IsDefault).ThenBy(s => s.DisplayOrder).FirstOrDefault();

                var unitCost = matchedSize?.CostPrice ?? prod.CostPrice;
                var unitPrice = Math.Max(0m, Math.Round(reqItem.UnitPrice, 2, MidpointRounding.AwayFromZero));
                var unitProfit = Math.Round(unitPrice - unitCost, 2, MidpointRounding.AwayFromZero);

                order.OrderItems.Add(new OrderItem
                {
                    OrderId = order.Id,
                    ProductId = prod.Id,
                    ProductSizeId = matchedSize?.Id,
                    SizeLabel = matchedSize?.SizeLabel,
                    Quantity = reqItem.Quantity,
                    UnitCost = unitCost,
                    UnitProfit = unitProfit,
                    OriginalUnitPrice = matchedSize?.SellingPrice ?? prod.Price,
                    UnitPrice = unitPrice
                });

                newItemsSubtotal += unitPrice * reqItem.Quantity;
            }

            order.CustomerName = model.CustomerName.Trim();
            order.CustomerPhone = model.CustomerPhone.Trim();
            order.CustomerEmail = string.IsNullOrWhiteSpace(model.CustomerEmail) ? null : model.CustomerEmail.Trim();
            order.ShippingAddress = string.IsNullOrWhiteSpace(model.ShippingAddress) ? null : model.ShippingAddress.Trim();
            order.City = string.IsNullOrWhiteSpace(model.City) ? null : model.City.Trim();
            order.OrderNotes = string.IsNullOrWhiteSpace(model.OrderNotes) ? null : model.OrderNotes.Trim();
            order.PaymentMethod = string.IsNullOrWhiteSpace(model.PaymentMethod) ? "Cash on Delivery" : model.PaymentMethod.Trim();
            order.ShippingFee = Math.Max(0m, model.ShippingFee);
            order.DiscountAmount = Math.Max(0m, model.DiscountAmount);
            order.TotalAmount = Math.Max(0m, newItemsSubtotal - order.DiscountAmount + order.ShippingFee);

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            if (stockChanged)
            {
                _storeCacheService.InvalidateCatalogCache();
            }

            TempData["SuccessMessage"] = $"تم تحديث بيانات ومنتجات الطلب {order.OrderNumber} بنجاح.";
            return RedirectToAction(nameof(Details), new { id = order.Id });
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError(string.Empty, $"حدث خطأ أثناء تحديث الطلب: {ex.Message}");
            model.AvailableProducts = await LoadOrderEditProductsAsync(validItems.Select(i => i.ProductId));
            return View(model);
        }
    }

    private async Task<List<OrderEditProductOptionViewModel>> LoadOrderEditProductsAsync(IEnumerable<int> includeProductIds)
    {
        var ids = includeProductIds.Distinct().ToList();
        return await _context.Products
            .AsNoTracking()
            .Include(p => p.ProductSizes)
            .Where(p => p.IsActive || ids.Contains(p.Id))
            .OrderBy(p => p.Name)
            .Select(p => new OrderEditProductOptionViewModel
            {
                Id = p.Id,
                Name = p.Name,
                Sku = p.Sku,
                Price = p.Price,
                StockQuantity = p.StockQuantity,
                Sizes = p.ProductSizes
                    .OrderByDescending(s => s.IsDefault)
                    .ThenBy(s => s.DisplayOrder)
                    .Select(s => new OrderEditProductSizeOptionViewModel
                    {
                        Id = s.Id,
                        SizeLabel = s.SizeLabel,
                        SellingPrice = s.SellingPrice,
                        IsDefault = s.IsDefault
                    }).ToList()
            })
            .ToListAsync();
    }

    // POST: Orders/Delete/5 (Admin Only)
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Delete(int id)
    {
        using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            var order = await _context.Orders
                .Include(o => o.OrderItems)
                    .ThenInclude(i => i.Product)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null)
            {
                return NotFound();
            }

            var currentUserId = _userManager.GetUserId(User);
            bool stockChanged = false;

            if (order.Status != OrderStatus.Cancelled)
            {
                foreach (var item in order.OrderItems)
                {
                    if (item.Product != null)
                    {
                        item.Product.StockQuantity += item.Quantity;
                        _context.Products.Update(item.Product);

                        _context.InventoryTransactions.Add(new InventoryTransaction
                        {
                            ProductId = item.ProductId,
                            Quantity = item.Quantity,
                            TransactionType = TransactionType.Return,
                            TransactionDate = DateTime.UtcNow,
                            Notes = $"Restocked from deleted order #{order.OrderNumber}",
                            OrderId = null,
                            UserId = currentUserId
                        });
                        stockChanged = true;
                    }
                }
            }

            var relatedTxs = await _context.InventoryTransactions
                .Where(t => t.OrderId == order.Id)
                .ToListAsync();
            if (relatedTxs.Any())
            {
                _context.InventoryTransactions.RemoveRange(relatedTxs);
            }

            var recoveredCheckouts = await _context.AbandonedCheckouts
                .Where(a => a.RecoveredOrderId == order.Id)
                .ToListAsync();
            foreach (var ac in recoveredCheckouts)
            {
                ac.RecoveredOrderId = null;
            }

            var orderNum = order.OrderNumber;
            _context.Orders.Remove(order);
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            if (stockChanged)
            {
                _storeCacheService.InvalidateCatalogCache();
            }

            TempData["SuccessMessage"] = $"تم حذف الطلب {orderNum} بنجاح.";
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            TempData["ErrorMessage"] = $"تعذر حذف الطلب: {ex.Message}";
            return RedirectToAction(nameof(Index));
        }
    }

    // POST: Orders/UpdateStatus/5 (Lifecycle Transitions with Stock Restoration on Cancellation)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(int id, OrderStatus newStatus)
    {
        using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            var order = await _context.Orders
                .Include(o => o.OrderItems)
                    .ThenInclude(i => i.Product)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null)
            {
                return NotFound();
            }

            if (order.Status == newStatus)
            {
                return RedirectToAction(nameof(Details), new { id });
            }

            var previousStatus = order.Status;
            var currentUserId = _userManager.GetUserId(User);
            bool stockChanged = false;

            // Business Rule: If an active order is Cancelled, restore all inventory back to stock!
            if (previousStatus != OrderStatus.Cancelled && newStatus == OrderStatus.Cancelled)
            {
                foreach (var item in order.OrderItems)
                {
                    if (item.Product != null)
                    {
                        item.Product.StockQuantity += item.Quantity;
                        _context.Products.Update(item.Product);

                        _context.InventoryTransactions.Add(new InventoryTransaction
                        {
                            ProductId = item.ProductId,
                            Quantity = item.Quantity,
                            TransactionType = TransactionType.Return,
                            TransactionDate = DateTime.UtcNow,
                            Notes = $"Restocked from cancelled order #{order.OrderNumber}",
                            UserId = currentUserId
                        });
                        stockChanged = true;
                    }
                }
            }
            // If transitioning FROM Cancelled back to Active status, re-check and deduct inventory
            else if (previousStatus == OrderStatus.Cancelled && newStatus != OrderStatus.Cancelled)
            {
                foreach (var item in order.OrderItems)
                {
                    if (item.Product != null)
                    {
                        if (item.Product.StockQuantity < item.Quantity)
                        {
                            await transaction.RollbackAsync();
                            TempData["ErrorMessage"] = $"Cannot reactivate order: Insufficient stock for '{item.Product.Name}'. Required: {item.Quantity}, Available: {item.Product.StockQuantity}.";
                            return RedirectToAction(nameof(Details), new { id });
                        }

                        item.Product.StockQuantity -= item.Quantity;
                        _context.Products.Update(item.Product);

                        _context.InventoryTransactions.Add(new InventoryTransaction
                        {
                            ProductId = item.ProductId,
                            Quantity = item.Quantity,
                            TransactionType = TransactionType.StockOut,
                            TransactionDate = DateTime.UtcNow,
                            Notes = $"Deducted stock on reactivating order #{order.OrderNumber}",
                            UserId = currentUserId
                        });
                        stockChanged = true;
                    }
                }
            }

            order.Status = newStatus;
            _context.Orders.Update(order);
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            // Only invalidate catalog cache when inventory actually changed and transaction committed
            if (stockChanged)
            {
                _storeCacheService.InvalidateCatalogCache();
            }

            TempData["SuccessMessage"] = $"Order #{order.OrderNumber} status successfully updated to '{newStatus}'!";
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            TempData["ErrorMessage"] = $"Failed to update order status: {ex.Message}";
            return RedirectToAction(nameof(Details), new { id });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult MarkNotificationsAsRead([FromBody] MarkNotificationReadRequest? request)
    {
        var timestamp = request?.Timestamp ?? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        Response.Cookies.Append("roven_notifs_read_at", timestamp.ToString(), new CookieOptions
        {
            Expires = DateTimeOffset.UtcNow.AddDays(30),
            HttpOnly = false,
            SameSite = SameSiteMode.Lax,
            Path = "/"
        });

        if (request?.OrderId.HasValue == true)
        {
            var existing = Request.Cookies["roven_read_orders"] ?? "";
            var ids = existing.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();
            var orderIdStr = request.OrderId.Value.ToString();
            if (!ids.Contains(orderIdStr))
            {
                ids.Add(orderIdStr);
            }
            Response.Cookies.Append("roven_read_orders", string.Join(",", ids), new CookieOptions
            {
                Expires = DateTimeOffset.UtcNow.AddDays(30),
                HttpOnly = false,
                SameSite = SameSiteMode.Lax,
                Path = "/"
            });
        }

        return Json(new { success = true, timestamp });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult ClearReadNotifications([FromBody] ClearReadNotificationsRequest? request)
    {
        var timestamp = request?.Timestamp ?? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        Response.Cookies.Append("roven_notifs_cleared_at", timestamp.ToString(), new CookieOptions
        {
            Expires = DateTimeOffset.UtcNow.AddDays(30),
            HttpOnly = false,
            SameSite = SameSiteMode.Lax,
            Path = "/"
        });

        if (request?.DismissedIds?.Any() == true)
        {
            var existing = Request.Cookies["roven_dismissed_orders"] ?? "";
            var ids = existing.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();
            foreach (var id in request.DismissedIds)
            {
                if (!string.IsNullOrWhiteSpace(id) && !ids.Contains(id))
                {
                    ids.Add(id);
                }
            }
            Response.Cookies.Append("roven_dismissed_orders", string.Join(",", ids), new CookieOptions
            {
                Expires = DateTimeOffset.UtcNow.AddDays(30),
                HttpOnly = false,
                SameSite = SameSiteMode.Lax,
                Path = "/"
            });
        }

        return Json(new { success = true, timestamp });
    }
}

public class MarkNotificationReadRequest
{
    public long? Timestamp { get; set; }
    public int? OrderId { get; set; }
}

public class ClearReadNotificationsRequest
{
    public long? Timestamp { get; set; }
    public List<string>? DismissedIds { get; set; }
}
