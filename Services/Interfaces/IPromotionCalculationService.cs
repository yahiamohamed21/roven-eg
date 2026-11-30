using Stockify.Models.Entities;
using Stockify.Models.Enums;
using Stockify.ViewModels.Store;

namespace Stockify.Services.Interfaces;

public class PromotionLineInput
{
    public string LineKey { get; set; } = string.Empty;
    public int ProductId { get; set; }
    public int? ProductSizeId { get; set; }
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public bool IsHomeOfferPriced { get; set; } = false;
}

public class PromotionCalculationRequest
{
    public List<PromotionLineInput> Lines { get; set; } = new();
    public DateTime? AsOfUtc { get; set; }
}

public class PromotionUnitAllocation
{
    public int PromotionId { get; set; }
    public string PromotionName { get; set; } = string.Empty;
    public string CustomerLabel { get; set; } = string.Empty;
    public PromotionType PromotionType { get; set; }
    public int Priority { get; set; }
    public int UnitIndex { get; set; }
    public decimal OriginalUnitPrice { get; set; }
    public decimal AppliedDiscountPercentage { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal FinalUnitPriceAfterStep { get; set; }
    public bool ParticipatedInPromotion { get; set; } = true;
    public bool QualifiedForPromotion { get; set; } = true;
    public bool IsFreeItem { get; set; } = false;
}

public class PromotionUnitResult
{
    public string LineKey { get; set; } = string.Empty;
    public int ProductId { get; set; }
    public int UnitIndex { get; set; }
    public decimal OriginalPrice { get; set; }
    public decimal FinalPrice { get; set; }
    public decimal TotalDiscount { get; set; }
    public bool IsFree { get; set; }
    public List<PromotionUnitAllocation> Allocations { get; set; } = new();
}

public class PromotionLineResult
{
    public string LineKey { get; set; } = string.Empty;
    public int ProductId { get; set; }
    public int Quantity { get; set; }
    public decimal OriginalUnitPrice { get; set; }
    public decimal OriginalLineTotal { get; set; }
    public decimal TotalDiscountAmount { get; set; }
    public decimal FinalLineTotal { get; set; }
    public int FreeUnitsCount { get; set; }
    public bool IsHomeOfferPriced { get; set; }
    public List<string> AppliedLabels { get; set; } = new();
    public List<PromotionUnitResult> Units { get; set; } = new();
}

public class AppliedPromotionSummary
{
    public int PromotionId { get; set; }
    public string PromotionName { get; set; } = string.Empty;
    public string CustomerLabel { get; set; } = string.Empty;
    public PromotionType PromotionType { get; set; }
    public decimal DiscountPercentage { get; set; }
    public int Priority { get; set; }
    public decimal TotalDiscountAmount { get; set; }
    public int FreeUnitsGranted { get; set; }
    public int QualifiedGroupsCount { get; set; }
}

public class PromotionCalculationResult
{
    public decimal SubtotalBeforePromotions { get; set; }
    public decimal TotalPromotionDiscount { get; set; }
    public decimal SubtotalAfterPromotions { get; set; }
    public Dictionary<string, PromotionLineResult> Lines { get; set; } = new(StringComparer.Ordinal);
    public List<AppliedPromotionSummary> AppliedPromotions { get; set; } = new();
}

public interface IPromotionCalculationService
{
    Task<PromotionCalculationResult> CalculateAsync(PromotionCalculationRequest request, CancellationToken cancellationToken = default);
    PromotionCalculationResult CalculateFromPromotions(PromotionCalculationRequest request, IReadOnlyCollection<Promotion> promotions);
    Task RecalculateCartAsync(CartViewModel cart, CancellationToken cancellationToken = default);
}
