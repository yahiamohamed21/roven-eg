using Microsoft.EntityFrameworkCore;
using Stockify.Data;
using Stockify.Models.Entities;
using Stockify.Models.Enums;
using Stockify.Services.Interfaces;
using Stockify.ViewModels.Store;

namespace Stockify.Services.Implementations;

public class PromotionCalculationService : IPromotionCalculationService
{
    private readonly ApplicationDbContext _context;

    public PromotionCalculationService(ApplicationDbContext context)
    {
        _context = context;
    }

    private sealed class UnitSlot
    {
        public string LineKey { get; init; } = string.Empty;
        public int ProductId { get; init; }
        public int UnitIndex { get; init; }
        public decimal OriginalPrice { get; init; }
        public decimal RemainingPayable { get; set; }
        public bool IsFree { get; set; }
        public bool HasMonetaryBenefit { get; set; }
        public List<PromotionUnitAllocation> Allocations { get; } = new();
    }

    public async Task<PromotionCalculationResult> CalculateAsync(
        PromotionCalculationRequest request,
        CancellationToken cancellationToken = default)
    {
        var now = request.AsOfUtc ?? DateTime.UtcNow;

        var activePromotions = await _context.Promotions
            .AsNoTracking()
            .Include(p => p.PromotionProducts)
            .Where(p => p.IsActive
                        && (!p.StartDate.HasValue || p.StartDate.Value <= now)
                        && (!p.EndDate.HasValue || p.EndDate.Value >= now))
            .OrderBy(p => p.Priority)
            .ThenBy(p => p.Id)
            .ToListAsync(cancellationToken);

        return CalculateFromPromotions(request, activePromotions);
    }

    public PromotionCalculationResult CalculateFromPromotions(
        PromotionCalculationRequest request,
        IReadOnlyCollection<Promotion> promotions)
    {
        var result = new PromotionCalculationResult();
        if (request?.Lines == null || request.Lines.Count == 0)
        {
            return result;
        }

        var now = request.AsOfUtc ?? DateTime.UtcNow;

        var orderedPromotions = (promotions ?? Array.Empty<Promotion>())
            .Where(p => p.IsActive
                        && (!p.StartDate.HasValue || p.StartDate.Value <= now)
                        && (!p.EndDate.HasValue || p.EndDate.Value >= now))
            .OrderBy(p => p.Priority)
            .ThenBy(p => p.Id)
            .ToList();

        // Build discrete unit slots for eligible non-HomeOffer lines
        var allUnits = new List<UnitSlot>();
        foreach (var line in request.Lines)
        {
            if (line.Quantity <= 0 || line.UnitPrice < 0m) continue;

            var lineOriginalTotal = RoundMoney(line.UnitPrice * line.Quantity);
            result.SubtotalBeforePromotions += lineOriginalTotal;

            if (line.IsHomeOfferPriced)
            {
                result.Lines[line.LineKey] = new PromotionLineResult
                {
                    LineKey = line.LineKey,
                    ProductId = line.ProductId,
                    Quantity = line.Quantity,
                    OriginalUnitPrice = RoundMoney(line.UnitPrice),
                    OriginalLineTotal = lineOriginalTotal,
                    TotalDiscountAmount = 0m,
                    FinalLineTotal = lineOriginalTotal,
                    FreeUnitsCount = 0,
                    IsHomeOfferPriced = true
                };
                continue;
            }

            for (int idx = 0; idx < line.Quantity; idx++)
            {
                var unitPrice = RoundMoney(line.UnitPrice);
                allUnits.Add(new UnitSlot
                {
                    LineKey = line.LineKey,
                    ProductId = line.ProductId,
                    UnitIndex = idx,
                    OriginalPrice = unitPrice,
                    RemainingPayable = unitPrice
                });
            }
        }

        // Evaluate each promotion independently in priority order (supporting stacking & bundle unit reuse)
        foreach (var promo in orderedPromotions)
        {
            var eligibleUnits = allUnits
                .Where(u => IsProductEligible(promo, u.ProductId))
                .Where(u => promo.IsStackable || !u.HasMonetaryBenefit)
                .OrderBy(u => u.OriginalPrice)
                .ThenBy(u => u.LineKey, StringComparer.Ordinal)
                .ThenBy(u => u.ProductId)
                .ThenBy(u => u.UnitIndex)
                .ToList();

            if (eligibleUnits.Count == 0) continue;

            decimal promoDiscountTotal = 0m;
            int freeGranted = 0;
            int qualifiedGroups = 0;

            switch (promo.Type)
            {
                case PromotionType.SingleProductPercentage:
                {
                    var pct = Math.Clamp(promo.DiscountPercentage, 0m, 100m);
                    foreach (var unit in eligibleUnits)
                    {
                        var discount = CalculateSequentialDiscount(unit.RemainingPayable, pct);
                        unit.RemainingPayable = Math.Max(0m, unit.RemainingPayable - discount);
                        if (discount > 0m) unit.HasMonetaryBenefit = true;

                        promoDiscountTotal += discount;
                        unit.Allocations.Add(new PromotionUnitAllocation
                        {
                            PromotionId = promo.Id,
                            PromotionName = promo.Name,
                            CustomerLabel = promo.CustomerLabel,
                            PromotionType = promo.Type,
                            Priority = promo.Priority,
                            UnitIndex = unit.UnitIndex,
                            OriginalUnitPrice = unit.OriginalPrice,
                            AppliedDiscountPercentage = pct,
                            DiscountAmount = discount,
                            FinalUnitPriceAfterStep = unit.RemainingPayable,
                            ParticipatedInPromotion = true,
                            QualifiedForPromotion = true,
                            IsFreeItem = false
                        });
                    }
                    qualifiedGroups = eligibleUnits.Count;
                    break;
                }

                case PromotionType.Buy1GetSecondPercentage:
                {
                    int possiblePairs = eligibleUnits.Count / 2;
                    qualifiedGroups = promo.IsRepeatable ? possiblePairs : Math.Min(1, possiblePairs);
                    if (qualifiedGroups <= 0) break;

                    var pct = Math.Clamp(promo.DiscountPercentage, 0m, 100m);
                    // Cheapest units receive the discount; highest-priced units act as qualifying first items
                    var discountedUnits = eligibleUnits.Take(qualifiedGroups).ToList();
                    var qualifyingUnits = eligibleUnits.Skip(eligibleUnits.Count - qualifiedGroups).ToList();

                    foreach (var qUnit in qualifyingUnits)
                    {
                        qUnit.HasMonetaryBenefit = true;
                        qUnit.Allocations.Add(new PromotionUnitAllocation
                        {
                            PromotionId = promo.Id,
                            PromotionName = promo.Name,
                            CustomerLabel = promo.CustomerLabel,
                            PromotionType = promo.Type,
                            Priority = promo.Priority,
                            UnitIndex = qUnit.UnitIndex,
                            OriginalUnitPrice = qUnit.OriginalPrice,
                            AppliedDiscountPercentage = 0m,
                            DiscountAmount = 0m,
                            FinalUnitPriceAfterStep = qUnit.RemainingPayable,
                            ParticipatedInPromotion = true,
                            QualifiedForPromotion = true,
                            IsFreeItem = false
                        });
                    }

                    foreach (var dUnit in discountedUnits)
                    {
                        var discount = CalculateSequentialDiscount(dUnit.RemainingPayable, pct);
                        dUnit.RemainingPayable = Math.Max(0m, dUnit.RemainingPayable - discount);
                        if (discount > 0m) dUnit.HasMonetaryBenefit = true;

                        promoDiscountTotal += discount;
                        dUnit.Allocations.Add(new PromotionUnitAllocation
                        {
                            PromotionId = promo.Id,
                            PromotionName = promo.Name,
                            CustomerLabel = promo.CustomerLabel,
                            PromotionType = promo.Type,
                            Priority = promo.Priority,
                            UnitIndex = dUnit.UnitIndex,
                            OriginalUnitPrice = dUnit.OriginalPrice,
                            AppliedDiscountPercentage = pct,
                            DiscountAmount = discount,
                            FinalUnitPriceAfterStep = dUnit.RemainingPayable,
                            ParticipatedInPromotion = true,
                            QualifiedForPromotion = true,
                            IsFreeItem = false
                        });
                    }
                    break;
                }

                case PromotionType.Buy1Get1Free:
                {
                    int possibleGroups = eligibleUnits.Count / 2;
                    qualifiedGroups = promo.IsRepeatable ? possibleGroups : Math.Min(1, possibleGroups);
                    if (qualifiedGroups <= 0) break;

                    var freeUnits = eligibleUnits.Take(qualifiedGroups).ToList();
                    var qualifyingUnits = eligibleUnits.Skip(eligibleUnits.Count - qualifiedGroups).ToList();

                    RecordFreeBundle(promo, qualifyingUnits, freeUnits, ref promoDiscountTotal, ref freeGranted);
                    break;
                }

                case PromotionType.Buy2Get1Free:
                {
                    int possibleGroups = eligibleUnits.Count / 3;
                    qualifiedGroups = promo.IsRepeatable ? possibleGroups : Math.Min(1, possibleGroups);
                    if (qualifiedGroups <= 0) break;

                    var freeUnits = eligibleUnits.Take(qualifiedGroups).ToList();
                    var qualifyingUnits = eligibleUnits.Skip(eligibleUnits.Count - (qualifiedGroups * 2)).ToList();

                    RecordFreeBundle(promo, qualifyingUnits, freeUnits, ref promoDiscountTotal, ref freeGranted);
                    break;
                }
            }

            if (qualifiedGroups > 0 && (promoDiscountTotal > 0m || freeGranted > 0))
            {
                result.AppliedPromotions.Add(new AppliedPromotionSummary
                {
                    PromotionId = promo.Id,
                    PromotionName = promo.Name,
                    CustomerLabel = promo.CustomerLabel,
                    PromotionType = promo.Type,
                    DiscountPercentage = promo.Type is PromotionType.Buy1Get1Free or PromotionType.Buy2Get1Free
                        ? 100m
                        : promo.DiscountPercentage,
                    Priority = promo.Priority,
                    TotalDiscountAmount = RoundMoney(promoDiscountTotal),
                    FreeUnitsGranted = freeGranted,
                    QualifiedGroupsCount = qualifiedGroups
                });
            }
        }

        // Aggregate unit results back into line results
        foreach (var line in request.Lines)
        {
            if (line.IsHomeOfferPriced || line.Quantity <= 0) continue;

            var lineUnits = allUnits
                .Where(u => string.Equals(u.LineKey, line.LineKey, StringComparison.Ordinal))
                .OrderBy(u => u.UnitIndex)
                .ToList();

            var origTotal = RoundMoney(lineUnits.Sum(u => u.OriginalPrice));
            var finalTotal = RoundMoney(lineUnits.Sum(u => u.RemainingPayable));
            var lineDiscount = RoundMoney(origTotal - finalTotal);

            var eligibleForLine = orderedPromotions
                .Where(p => IsProductEligible(p, line.ProductId))
                .ToList();

            var singlePromos = eligibleForLine
                .Where(p => p.Type == PromotionType.SingleProductPercentage)
                .ToList();

            var bundlePromos = eligibleForLine
                .Where(p => p.Type != PromotionType.SingleProductPercentage)
                .ToList();

            var unlockedBundles = bundlePromos
                .Where(p => allUnits.Count(u => IsProductEligible(p, u.ProductId)) >= 2)
                .ToList();

            IEnumerable<Promotion> selectedLabelPromos;
            if (unlockedBundles.Any())
            {
                selectedLabelPromos = unlockedBundles;
            }
            else if (singlePromos.Any())
            {
                selectedLabelPromos = singlePromos;
            }
            else
            {
                selectedLabelPromos = bundlePromos;
            }

            var labels = selectedLabelPromos
                .Select(p => (p.CustomerLabel ?? string.Empty).Trim().ToUpperInvariant())
                .Where(l => !string.IsNullOrWhiteSpace(l))
                .Distinct(StringComparer.Ordinal)
                .ToList();

            result.Lines[line.LineKey] = new PromotionLineResult
            {
                LineKey = line.LineKey,
                ProductId = line.ProductId,
                Quantity = line.Quantity,
                OriginalUnitPrice = RoundMoney(line.UnitPrice),
                OriginalLineTotal = origTotal,
                TotalDiscountAmount = lineDiscount,
                FinalLineTotal = finalTotal,
                FreeUnitsCount = lineUnits.Count(u => u.IsFree),
                IsHomeOfferPriced = false,
                AppliedLabels = labels,
                Units = lineUnits.Select(u => new PromotionUnitResult
                {
                    LineKey = u.LineKey,
                    ProductId = u.ProductId,
                    UnitIndex = u.UnitIndex,
                    OriginalPrice = u.OriginalPrice,
                    FinalPrice = RoundMoney(u.RemainingPayable),
                    TotalDiscount = RoundMoney(u.OriginalPrice - u.RemainingPayable),
                    IsFree = u.IsFree,
                    Allocations = u.Allocations
                }).ToList()
            };
        }

        result.SubtotalBeforePromotions = RoundMoney(result.SubtotalBeforePromotions);
        result.SubtotalAfterPromotions = RoundMoney(result.Lines.Values.Sum(l => l.FinalLineTotal));
        result.TotalPromotionDiscount = RoundMoney(Math.Max(0m, result.SubtotalBeforePromotions - result.SubtotalAfterPromotions));

        return result;
    }

    private static void RecordFreeBundle(
        Promotion promo,
        List<UnitSlot> qualifyingUnits,
        List<UnitSlot> freeUnits,
        ref decimal promoDiscountTotal,
        ref int freeGranted)
    {
        foreach (var qUnit in qualifyingUnits)
        {
            qUnit.HasMonetaryBenefit = true;
            qUnit.Allocations.Add(new PromotionUnitAllocation
            {
                PromotionId = promo.Id,
                PromotionName = promo.Name,
                CustomerLabel = promo.CustomerLabel,
                PromotionType = promo.Type,
                Priority = promo.Priority,
                UnitIndex = qUnit.UnitIndex,
                OriginalUnitPrice = qUnit.OriginalPrice,
                AppliedDiscountPercentage = 0m,
                DiscountAmount = 0m,
                FinalUnitPriceAfterStep = qUnit.RemainingPayable,
                ParticipatedInPromotion = true,
                QualifiedForPromotion = true,
                IsFreeItem = false
            });
        }

        foreach (var fUnit in freeUnits)
        {
            var discount = RoundMoney(fUnit.RemainingPayable);
            fUnit.RemainingPayable = 0m;
            fUnit.IsFree = true;
            if (discount > 0m) fUnit.HasMonetaryBenefit = true;

            promoDiscountTotal += discount;
            freeGranted++;

            fUnit.Allocations.Add(new PromotionUnitAllocation
            {
                PromotionId = promo.Id,
                PromotionName = promo.Name,
                CustomerLabel = promo.CustomerLabel,
                PromotionType = promo.Type,
                Priority = promo.Priority,
                UnitIndex = fUnit.UnitIndex,
                OriginalUnitPrice = fUnit.OriginalPrice,
                AppliedDiscountPercentage = 100m,
                DiscountAmount = discount,
                FinalUnitPriceAfterStep = 0m,
                ParticipatedInPromotion = true,
                QualifiedForPromotion = true,
                IsFreeItem = true
            });
        }
    }

    private static bool IsProductEligible(Promotion promo, int productId)
    {
        var rules = promo.PromotionProducts;
        if (promo.ApplyToAllProducts)
        {
            return rules == null || !rules.Any(pp => pp.ProductId == productId && pp.IsExcluded);
        }

        return rules != null && rules.Any(pp => pp.ProductId == productId && !pp.IsExcluded);
    }

    private static decimal CalculateSequentialDiscount(decimal remainingPayable, decimal percentage)
    {
        if (remainingPayable <= 0m || percentage <= 0m) return 0m;
        var discount = RoundMoney(remainingPayable * (percentage / 100m));
        return Math.Min(remainingPayable, discount);
    }

    private static decimal RoundMoney(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);

    public async Task RecalculateCartAsync(CartViewModel cart, CancellationToken cancellationToken = default)
    {
        if (cart == null) return;

        if (cart.Items.Count == 0)
        {
            cart.PromotionDiscountAmount = 0m;
            cart.AppliedPromotions.Clear();
            cart.DiscountAmount = 0m;
            return;
        }

        var prodIds = cart.Items.Select(i => i.ProductId).Distinct().ToList();
        var products = await _context.Products
            .AsNoTracking()
            .Include(p => p.ProductSizes)
            .Where(p => prodIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, cancellationToken);

        bool isSpotlightActive = (await _context.HomeSettings
            .AsNoTracking()
            .Select(s => (bool?)s.SpotlightActive)
            .FirstOrDefaultAsync(cancellationToken)) ?? true;

        var activeHomeOffers = isSpotlightActive
            ? await _context.HomeOffers
                .AsNoTracking()
                .Where(o => o.IsActive && (prodIds.Contains(o.ProductId) ||
                                           (o.SecondProductId.HasValue && prodIds.Contains(o.SecondProductId.Value)) ||
                                           (o.ThirdProductId.HasValue && prodIds.Contains(o.ThirdProductId.Value))))
                .ToListAsync(cancellationToken)
            : new List<HomeOffer>();

        foreach (var item in cart.Items)
        {
            if (!products.TryGetValue(item.ProductId, out var prod)) continue;

            var matchedSize = item.ProductSizeId.HasValue
                ? prod.ProductSizes.FirstOrDefault(s => s.Id == item.ProductSizeId.Value)
                : prod.ProductSizes.OrderByDescending(s => s.IsDefault).ThenBy(s => s.DisplayOrder).FirstOrDefault();

            var catalogPrice = matchedSize?.SellingPrice ?? prod.Price;
            var hasHomeOfferForProduct = activeHomeOffers.Any(o =>
                o.ProductId == item.ProductId ||
                o.SecondProductId == item.ProductId ||
                o.ThirdProductId == item.ProductId);

            if (item.IsHomeOfferPriced || (hasHomeOfferForProduct && item.UnitPrice != catalogPrice))
            {
                item.IsHomeOfferPriced = true;
            }
            else
            {
                item.IsHomeOfferPriced = false;
                item.UnitPrice = catalogPrice;
            }
        }

        var calcResult = await CalculateAsync(new PromotionCalculationRequest
        {
            Lines = cart.Items.Select(i => new PromotionLineInput
            {
                LineKey = i.LineKey,
                ProductId = i.ProductId,
                ProductSizeId = i.ProductSizeId,
                UnitPrice = i.UnitPrice,
                Quantity = i.Quantity,
                IsHomeOfferPriced = i.IsHomeOfferPriced
            }).ToList()
        }, cancellationToken);

        foreach (var item in cart.Items)
        {
            if (calcResult.Lines.TryGetValue(item.LineKey, out var lineRes))
            {
                item.PromotionDiscountAmount = lineRes.TotalDiscountAmount;
                item.FreeUnitsCount = lineRes.FreeUnitsCount;
                item.AppliedPromotionLabels = lineRes.AppliedLabels;
            }
            else
            {
                item.PromotionDiscountAmount = 0m;
                item.FreeUnitsCount = 0;
                item.AppliedPromotionLabels = new List<string>();
            }
        }

        cart.PromotionDiscountAmount = calcResult.TotalPromotionDiscount;
        cart.AppliedPromotions = calcResult.AppliedPromotions.Select(ap => new CartAppliedPromotionViewModel
        {
            PromotionId = ap.PromotionId,
            PromotionName = ap.PromotionName,
            CustomerLabel = ap.CustomerLabel,
            TotalDiscountAmount = ap.TotalDiscountAmount,
            FreeUnitsGranted = ap.FreeUnitsGranted
        }).ToList();

        // Recompute any applied coupon against post-promotion subtotal
        if (!string.IsNullOrWhiteSpace(cart.AppliedCouponCode))
        {
            var codeClean = cart.AppliedCouponCode.Trim().ToUpper();
            var coupon = await _context.Coupons.AsNoTracking().FirstOrDefaultAsync(c => c.Code == codeClean, cancellationToken);
            var now = DateTime.UtcNow;

            bool isValid = coupon != null
                && coupon.IsActive
                && (!coupon.StartDate.HasValue || coupon.StartDate.Value <= now)
                && (!coupon.ExpiryDate.HasValue || coupon.ExpiryDate.Value.Date.AddDays(1).AddTicks(-1) >= now)
                && (!coupon.MaxUsageCount.HasValue || coupon.TimesUsed < coupon.MaxUsageCount.Value)
                && (!coupon.MinimumOrderAmount.HasValue || cart.SubtotalAfterPromotions >= coupon.MinimumOrderAmount.Value);

            if (!isValid || coupon == null)
            {
                cart.AppliedCouponCode = null;
                cart.DiscountAmount = 0m;
            }
            else if (coupon.DiscountType == CouponDiscountType.Percentage)
            {
                var couponDisc = RoundMoney((cart.SubtotalAfterPromotions * coupon.DiscountValue) / 100m);
                if (coupon.MaxDiscountAmount.HasValue && couponDisc > coupon.MaxDiscountAmount.Value)
                {
                    couponDisc = coupon.MaxDiscountAmount.Value;
                }
                cart.DiscountAmount = Math.Min(cart.SubtotalAfterPromotions, couponDisc);
            }
            else
            {
                cart.DiscountAmount = Math.Min(cart.SubtotalAfterPromotions, coupon.DiscountValue);
            }
        }
        else
        {
            cart.DiscountAmount = 0m;
        }
    }
}
