using System.ComponentModel.DataAnnotations;

namespace Stockify.ViewModels.Orders;

public class OrderViewModel
{
    public int Id { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public string Status { get; set; } = string.Empty;
}

public class OrderEditViewModel
{
    public int Id { get; set; }
    public string OrderNumber { get; set; } = string.Empty;

    [Required(ErrorMessage = "اسم العميل مطلوب")]
    [StringLength(150)]
    public string CustomerName { get; set; } = string.Empty;

    [Required(ErrorMessage = "رقم الهاتف مطلوب")]
    [StringLength(30)]
    public string CustomerPhone { get; set; } = string.Empty;

    [EmailAddress]
    [StringLength(150)]
    public string? CustomerEmail { get; set; }

    [StringLength(300)]
    public string? ShippingAddress { get; set; }

    [StringLength(100)]
    public string? City { get; set; }

    [StringLength(500)]
    public string? OrderNotes { get; set; }

    [StringLength(60)]
    public string PaymentMethod { get; set; } = "Cash on Delivery";

    [Range(0, 100000)]
    public decimal ShippingFee { get; set; }

    [Range(0, 100000)]
    public decimal DiscountAmount { get; set; }

    public decimal ItemsSubtotal { get; set; }
    public decimal PromotionDiscountAmount { get; set; }

    public List<OrderEditItemViewModel> Items { get; set; } = new();
    public List<OrderEditProductOptionViewModel> AvailableProducts { get; set; } = new();
}

public class OrderEditItemViewModel
{
    public int ProductId { get; set; }
    public int? ProductSizeId { get; set; }

    [Range(1, 10000)]
    public int Quantity { get; set; } = 1;

    [Range(0, 1000000)]
    public decimal UnitPrice { get; set; }
}

public class OrderEditProductSizeOptionViewModel
{
    public int Id { get; set; }
    public string SizeLabel { get; set; } = string.Empty;
    public decimal SellingPrice { get; set; }
    public bool IsDefault { get; set; }
}

public class OrderEditProductOptionViewModel
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public int StockQuantity { get; set; }
    public List<OrderEditProductSizeOptionViewModel> Sizes { get; set; } = new();
}

