namespace Stockify.Models.Entities;

public class PromotionProduct
{
    public int Id { get; set; }

    public int PromotionId { get; set; }
    public Promotion? Promotion { get; set; }

    public int ProductId { get; set; }
    public Product? Product { get; set; }

    /// <summary>
    /// When Promotion.ApplyToAllProducts is true, IsExcluded = true excludes this product.
    /// When Promotion.ApplyToAllProducts is false, IsExcluded = false includes this product.
    /// </summary>
    public bool IsExcluded { get; set; } = false;
}
