using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Stockify.Models.Enums;

namespace Stockify.Models.Entities;

public class OrderPromotion
{
    public int Id { get; set; }

    public int OrderId { get; set; }
    public Order? Order { get; set; }

    public int? PromotionId { get; set; }
    public Promotion? Promotion { get; set; }

    [Required]
    [StringLength(150)]
    public string PromotionName { get; set; } = string.Empty;

    [Required]
    [StringLength(120)]
    public string CustomerLabel { get; set; } = string.Empty;

    public PromotionType PromotionType { get; set; }

    [Column(TypeName = "decimal(5,2)")]
    public decimal DiscountPercentage { get; set; }

    public int Priority { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal TotalDiscountAmount { get; set; }

    public int FreeUnitsGranted { get; set; }

    public int QualifiedGroupsCount { get; set; }

    public DateTime AppliedAt { get; set; } = DateTime.UtcNow;
}
