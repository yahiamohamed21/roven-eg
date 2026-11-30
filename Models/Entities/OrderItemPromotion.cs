using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Stockify.Models.Enums;

namespace Stockify.Models.Entities;

public class OrderItemPromotion
{
    public int Id { get; set; }

    public int OrderItemId { get; set; }
    public OrderItem? OrderItem { get; set; }

    public int? PromotionId { get; set; }

    [Required]
    [StringLength(150)]
    public string PromotionName { get; set; } = string.Empty;

    [Required]
    [StringLength(120)]
    public string CustomerLabel { get; set; } = string.Empty;

    public PromotionType PromotionType { get; set; }

    public int Priority { get; set; }

    public int UnitIndex { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal OriginalUnitPrice { get; set; }

    [Column(TypeName = "decimal(5,2)")]
    public decimal AppliedDiscountPercentage { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal DiscountAmount { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal FinalUnitPrice { get; set; }

    public bool ParticipatedInPromotion { get; set; } = true;

    public bool QualifiedForPromotion { get; set; } = true;

    public bool IsFreeItem { get; set; } = false;
}
