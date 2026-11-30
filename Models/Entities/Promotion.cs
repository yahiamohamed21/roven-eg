using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Stockify.Models.Enums;

namespace Stockify.Models.Entities;

public class Promotion
{
    public int Id { get; set; }

    [Required]
    [StringLength(150)]
    public string Name { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }

    [Required]
    [StringLength(120)]
    public string CustomerLabel { get; set; } = string.Empty;

    public PromotionType Type { get; set; } = PromotionType.SingleProductPercentage;

    [Column(TypeName = "decimal(5,2)")]
    [Range(0, 100)]
    public decimal DiscountPercentage { get; set; } = 0m;

    public bool ApplyToAllProducts { get; set; } = true;

    public bool IsRepeatable { get; set; } = true;

    public bool IsStackable { get; set; } = true;

    public int Priority { get; set; } = 1;

    public DateTime? StartDate { get; set; }

    public DateTime? EndDate { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }

    public ICollection<PromotionProduct> PromotionProducts { get; set; } = new List<PromotionProduct>();
    public ICollection<OrderPromotion> OrderPromotions { get; set; } = new List<OrderPromotion>();
}
