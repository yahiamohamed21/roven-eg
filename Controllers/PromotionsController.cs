using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Stockify.Common.Constants;
using Stockify.Common.Extensions;
using Stockify.Data;
using Stockify.Models.Entities;
using Stockify.Models.Enums;
using Stockify.ViewModels.Promotions;

namespace Stockify.Controllers;

[Authorize(Roles = Roles.Admin)]
public class PromotionsController : Controller
{
    private readonly ApplicationDbContext _context;

    public PromotionsController(ApplicationDbContext context)
    {
        _context = context;
    }

    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (!User.HasPermission(Permissions.Promotions))
        {
            context.Result = Forbid();
            return;
        }

        await base.OnActionExecutionAsync(context, next);
    }

    // GET: /Promotions?status=all|active|scheduled|expired|disabled
    public async Task<IActionResult> Index(string status = "all")
    {
        var now = DateTime.UtcNow;
        var promotions = await _context.Promotions
            .AsNoTracking()
            .Include(p => p.PromotionProducts)
            .Include(p => p.OrderPromotions)
            .OrderBy(p => p.Priority)
            .ThenByDescending(p => p.CreatedAt)
            .ToListAsync();

        var items = promotions.Select(p =>
        {
            var lifecycle = ResolveLifecycleStatus(p, now);
            return new PromotionListItemViewModel
            {
                Id = p.Id,
                Name = p.Name,
                Description = p.Description,
                CustomerLabel = p.CustomerLabel,
                Type = p.Type,
                DiscountPercentage = p.DiscountPercentage,
                ApplyToAllProducts = p.ApplyToAllProducts,
                ProductRuleCount = p.PromotionProducts.Count,
                IsRepeatable = p.IsRepeatable,
                IsStackable = p.IsStackable,
                Priority = p.Priority,
                StartDate = p.StartDate,
                EndDate = p.EndDate,
                IsActive = p.IsActive,
                LifecycleStatus = lifecycle,
                OrdersAppliedCount = p.OrderPromotions.Count,
                TotalDiscountGiven = p.OrderPromotions.Sum(op => op.TotalDiscountAmount)
            };
        }).ToList();

        var normalizedFilter = (status ?? "all").Trim().ToLowerInvariant();
        var filtered = normalizedFilter switch
        {
            "active" => items.Where(i => i.LifecycleStatus == PromotionLifecycleStatus.Active).ToList(),
            "scheduled" => items.Where(i => i.LifecycleStatus == PromotionLifecycleStatus.Scheduled).ToList(),
            "expired" => items.Where(i => i.LifecycleStatus == PromotionLifecycleStatus.Expired).ToList(),
            "disabled" => items.Where(i => i.LifecycleStatus == PromotionLifecycleStatus.Disabled).ToList(),
            _ => items
        };

        var vm = new PromotionIndexViewModel
        {
            StatusFilter = normalizedFilter,
            ActiveCount = items.Count(i => i.LifecycleStatus == PromotionLifecycleStatus.Active),
            ScheduledCount = items.Count(i => i.LifecycleStatus == PromotionLifecycleStatus.Scheduled),
            ExpiredCount = items.Count(i => i.LifecycleStatus == PromotionLifecycleStatus.Expired),
            DisabledCount = items.Count(i => i.LifecycleStatus == PromotionLifecycleStatus.Disabled),
            Promotions = filtered
        };

        return View(vm);
    }

    // GET: /Promotions/Create
    public async Task<IActionResult> Create()
    {
        var vm = new PromotionFormViewModel
        {
            ApplyToAllProducts = true,
            IsRepeatable = true,
            IsStackable = true,
            IsActive = true,
            Priority = 1,
            DiscountPercentage = 10m,
            AvailableProducts = await LoadProductOptionsAsync()
        };
        return View(vm);
    }

    // POST: /Promotions/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(PromotionFormViewModel model)
    {
        ValidatePromotionForm(model);
        if (!ModelState.IsValid)
        {
            model.AvailableProducts = await LoadProductOptionsAsync();
            return View(model);
        }

        var promotion = new Promotion
        {
            Name = model.Name.Trim(),
            Description = model.Description?.Trim(),
            CustomerLabel = model.CustomerLabel.Trim().ToUpperInvariant(),
            Type = model.Type,
            DiscountPercentage = IsFreePromotion(model.Type) ? 100m : Math.Round(model.DiscountPercentage, 2),
            ApplyToAllProducts = model.ApplyToAllProducts,
            IsRepeatable = model.IsRepeatable,
            IsStackable = model.IsStackable,
            Priority = model.Priority,
            StartDate = model.StartDate,
            EndDate = model.EndDate,
            IsActive = model.IsActive,
            CreatedAt = DateTime.UtcNow
        };

        SyncProductRules(promotion, model);

        _context.Promotions.Add(promotion);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Promotion '{promotion.Name}' created successfully.";
        return RedirectToAction(nameof(Index));
    }

    // GET: /Promotions/Edit/5
    public async Task<IActionResult> Edit(int id)
    {
        var promotion = await _context.Promotions
            .Include(p => p.PromotionProducts)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (promotion == null) return NotFound();

        var vm = new PromotionFormViewModel
        {
            Id = promotion.Id,
            Name = promotion.Name,
            Description = promotion.Description,
            CustomerLabel = promotion.CustomerLabel,
            Type = promotion.Type,
            DiscountPercentage = promotion.DiscountPercentage,
            ApplyToAllProducts = promotion.ApplyToAllProducts,
            IsRepeatable = promotion.IsRepeatable,
            IsStackable = promotion.IsStackable,
            Priority = promotion.Priority,
            StartDate = promotion.StartDate,
            EndDate = promotion.EndDate,
            IsActive = promotion.IsActive,
            SelectedProductIds = promotion.PromotionProducts.Where(pp => !pp.IsExcluded).Select(pp => pp.ProductId).ToList(),
            ExcludedProductIds = promotion.PromotionProducts.Where(pp => pp.IsExcluded).Select(pp => pp.ProductId).ToList(),
            AvailableProducts = await LoadProductOptionsAsync()
        };

        return View(vm);
    }

    // POST: /Promotions/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, PromotionFormViewModel model)
    {
        if (id != model.Id) return BadRequest();

        ValidatePromotionForm(model);
        if (!ModelState.IsValid)
        {
            model.AvailableProducts = await LoadProductOptionsAsync();
            return View(model);
        }

        var promotion = await _context.Promotions
            .Include(p => p.PromotionProducts)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (promotion == null) return NotFound();

        promotion.Name = model.Name.Trim();
        promotion.Description = model.Description?.Trim();
        promotion.CustomerLabel = model.CustomerLabel.Trim().ToUpperInvariant();
        promotion.Type = model.Type;
        promotion.DiscountPercentage = IsFreePromotion(model.Type) ? 100m : Math.Round(model.DiscountPercentage, 2);
        promotion.ApplyToAllProducts = model.ApplyToAllProducts;
        promotion.IsRepeatable = model.IsRepeatable;
        promotion.IsStackable = model.IsStackable;
        promotion.Priority = model.Priority;
        promotion.StartDate = model.StartDate;
        promotion.EndDate = model.EndDate;
        promotion.IsActive = model.IsActive;
        promotion.UpdatedAt = DateTime.UtcNow;

        _context.PromotionProducts.RemoveRange(promotion.PromotionProducts);
        promotion.PromotionProducts.Clear();
        SyncProductRules(promotion, model);

        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Promotion '{promotion.Name}' updated successfully.";
        return RedirectToAction(nameof(Index));
    }

    // POST: /Promotions/ToggleStatus/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleStatus(int id)
    {
        var promotion = await _context.Promotions.FirstOrDefaultAsync(p => p.Id == id);
        if (promotion == null) return NotFound();

        promotion.IsActive = !promotion.IsActive;
        promotion.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = promotion.IsActive
            ? $"Promotion '{promotion.Name}' activated."
            : $"Promotion '{promotion.Name}' deactivated.";

        return RedirectToAction(nameof(Index));
    }

    // POST: /Promotions/Delete/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var promotion = await _context.Promotions
            .Include(p => p.OrderPromotions)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (promotion == null) return NotFound();

        if (promotion.OrderPromotions.Any())
        {
            // Safe delete protection: deactivate instead of deleting if historical orders reference it,
            // or allow deletion only when unused.
            promotion.IsActive = false;
            promotion.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            TempData["ErrorMessage"] = $"Promotion '{promotion.Name}' is referenced by {promotion.OrderPromotions.Count} historical order(s), so it was deactivated instead of deleted.";
            return RedirectToAction(nameof(Index));
        }

        _context.Promotions.Remove(promotion);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Promotion '{promotion.Name}' deleted successfully.";
        return RedirectToAction(nameof(Index));
    }

    private void ValidatePromotionForm(PromotionFormViewModel model)
    {
        if (model.StartDate.HasValue && model.EndDate.HasValue && model.EndDate.Value < model.StartDate.Value)
        {
            ModelState.AddModelError(nameof(model.EndDate), "End date must be after start date.");
        }

        if (!IsFreePromotion(model.Type) && (model.DiscountPercentage <= 0m || model.DiscountPercentage > 100m))
        {
            ModelState.AddModelError(nameof(model.DiscountPercentage), "Discount percentage must be greater than 0 and at most 100.");
        }

        if (!model.ApplyToAllProducts && (model.SelectedProductIds == null || !model.SelectedProductIds.Any()))
        {
            ModelState.AddModelError(nameof(model.SelectedProductIds), "Select at least one product when 'Apply to All Products' is disabled.");
        }
    }

    private static bool IsFreePromotion(PromotionType type) =>
        type is PromotionType.Buy1Get1Free or PromotionType.Buy2Get1Free;

    private static void SyncProductRules(Promotion promotion, PromotionFormViewModel model)
    {
        if (model.ApplyToAllProducts)
        {
            foreach (var prodId in (model.ExcludedProductIds ?? new List<int>()).Distinct())
            {
                promotion.PromotionProducts.Add(new PromotionProduct
                {
                    ProductId = prodId,
                    IsExcluded = true
                });
            }
        }
        else
        {
            foreach (var prodId in (model.SelectedProductIds ?? new List<int>()).Distinct())
            {
                promotion.PromotionProducts.Add(new PromotionProduct
                {
                    ProductId = prodId,
                    IsExcluded = false
                });
            }
        }
    }

    private async Task<List<PromotionProductOptionViewModel>> LoadProductOptionsAsync()
    {
        return await _context.Products
            .AsNoTracking()
            .OrderBy(p => p.Name)
            .Select(p => new PromotionProductOptionViewModel
            {
                Id = p.Id,
                Name = p.Name,
                Sku = p.Sku,
                Price = p.Price,
                IsActive = p.IsActive
            })
            .ToListAsync();
    }

    public static PromotionLifecycleStatus ResolveLifecycleStatus(Promotion p, DateTime utcNow)
    {
        if (!p.IsActive) return PromotionLifecycleStatus.Disabled;
        if (p.StartDate.HasValue && p.StartDate.Value > utcNow) return PromotionLifecycleStatus.Scheduled;
        if (p.EndDate.HasValue && p.EndDate.Value < utcNow) return PromotionLifecycleStatus.Expired;
        return PromotionLifecycleStatus.Active;
    }
}
