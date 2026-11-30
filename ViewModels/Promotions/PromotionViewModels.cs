using System.ComponentModel.DataAnnotations;
using Stockify.Models.Enums;

namespace Stockify.ViewModels.Promotions;

public enum PromotionLifecycleStatus
{
    Active = 1,
    Scheduled = 2,
    Expired = 3,
    Disabled = 4
}

public class PromotionListItemViewModel
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string CustomerLabel { get; set; } = string.Empty;
    public PromotionType Type { get; set; }
    public decimal DiscountPercentage { get; set; }
    public bool ApplyToAllProducts { get; set; }
    public int ProductRuleCount { get; set; }
    public bool IsRepeatable { get; set; }
    public bool IsStackable { get; set; }
    public int Priority { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public bool IsActive { get; set; }
    public PromotionLifecycleStatus LifecycleStatus { get; set; }
    public int OrdersAppliedCount { get; set; }
    public decimal TotalDiscountGiven { get; set; }
}

public class PromotionIndexViewModel
{
    public string StatusFilter { get; set; } = "all";
    public int ActiveCount { get; set; }
    public int ScheduledCount { get; set; }
    public int ExpiredCount { get; set; }
    public int DisabledCount { get; set; }
    public List<PromotionListItemViewModel> Promotions { get; set; } = new();
}

public class PromotionProductOptionViewModel
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public bool IsActive { get; set; }
}

public class PromotionFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Promotion name is required.")]
    [StringLength(150)]
    public string Name { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }

    [Required(ErrorMessage = "Customer-facing label is required.")]
    [StringLength(120)]
    public string CustomerLabel { get; set; } = string.Empty;

    [Required]
    public PromotionType Type { get; set; } = PromotionType.SingleProductPercentage;

    [Range(0, 100, ErrorMessage = "Discount percentage must be between 0 and 100.")]
    public decimal DiscountPercentage { get; set; } = 10m;

    public bool ApplyToAllProducts { get; set; } = true;

    public bool IsRepeatable { get; set; } = true;

    public bool IsStackable { get; set; } = true;

    [Range(1, 9999)]
    public int Priority { get; set; } = 1;

    public DateTime? StartDate { get; set; }

    public DateTime? EndDate { get; set; }

    public bool IsActive { get; set; } = true;

    public List<int> SelectedProductIds { get; set; } = new();
    public List<int> ExcludedProductIds { get; set; } = new();
    public List<PromotionProductOptionViewModel> AvailableProducts { get; set; } = new();
}
