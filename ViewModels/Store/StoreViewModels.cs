using System.ComponentModel.DataAnnotations;
using Stockify.Models.Entities;
using Stockify.Models.Enums;

namespace Stockify.ViewModels.Store;

public class StoreHomeViewModel
{
    public List<StoreProductCardViewModel> FeaturedProducts { get; set; } = new();
    public List<StoreProductCardViewModel> LatestProducts { get; set; } = new();
    public List<StoreProductCardViewModel> BestSellers { get; set; } = new();
    public StoreProductCardViewModel? DealOfTheDay { get; set; }
    public List<HomeOfferItemViewModel> SpecialOffers { get; set; } = new();
    public List<HeroBanner> HeroBanners { get; set; } = new();
    public List<StoreCategoryViewModel> Categories { get; set; } = new();
    public List<HomeFaqItem> FaqItems { get; set; } = new();
    public List<ProductReview> FeaturedReviews { get; set; } = new();
    public int TotalCatalogCount { get; set; }
    public int TotalCustomersCount { get; set; }
    public int TotalOrdersCompleted { get; set; }
    public HomeSetting? Settings { get; set; }
    public string DefaultFragranceTagline => Settings?.DefaultFragranceTagline ?? "Extrait de Parfum • 30% Pure Oil";
}

public class HomeOfferItemViewModel
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }
    public string? Description { get; set; }
    public decimal FirstProductPrice { get; set; }

    // Second Product Support for Duo / 2 Perfumes Bundle Offers
    public int? SecondProductId { get; set; }
    public string? SecondProductName { get; set; }
    public string? SecondProductSku { get; set; }
    public string? SecondProductCategoryName { get; set; }
    public string? SecondProductImageUrl { get; set; }
    public decimal? SecondProductPrice { get; set; }

    // Third Product Support for Trio / 3 Perfumes Bundle Offers
    public int? ThirdProductId { get; set; }
    public string? ThirdProductName { get; set; }
    public string? ThirdProductSku { get; set; }
    public string? ThirdProductCategoryName { get; set; }
    public string? ThirdProductImageUrl { get; set; }
    public decimal? ThirdProductPrice { get; set; }

    public string? Title { get; set; }
    public string? CustomImageUrl { get; set; }
    public string? CustomDescription { get; set; }
    public string? ButtonText { get; set; }
    public string? FeaturePills { get; set; }
    public decimal? OriginalPriceOverride { get; set; }

    public bool IsTrioOffer => SecondProductId.HasValue && SecondProductId.Value > 0 && ThirdProductId.HasValue && ThirdProductId.Value > 0 && !string.IsNullOrWhiteSpace(ThirdProductName);
    public bool IsDuoOffer => SecondProductId.HasValue && SecondProductId.Value > 0 && !string.IsNullOrWhiteSpace(SecondProductName) && (!ThirdProductId.HasValue || ThirdProductId.Value <= 0);
    public bool IsMultiOffer => IsDuoOffer || IsTrioOffer;
    public string DisplayTitle => !string.IsNullOrWhiteSpace(Title) ? Title : (IsTrioOffer ? $"{ProductName} + {SecondProductName} + {ThirdProductName}" : (IsDuoOffer ? $"{ProductName} + {SecondProductName}" : ProductName));
    public string EffectiveImageUrl => !string.IsNullOrWhiteSpace(CustomImageUrl) ? CustomImageUrl : (ImageUrl ?? string.Empty);
    public string EffectiveDescription => !string.IsNullOrWhiteSpace(CustomDescription) ? CustomDescription : (Description ?? string.Empty);
    public string EffectiveButtonText => !string.IsNullOrWhiteSpace(ButtonText) ? ButtonText : (IsMultiOffer ? "SHOP THE BUNDLE" : "SHOP THE SET");

    public List<string> FeaturePillsList
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(FeaturePills))
            {
                return FeaturePills.Split(new[] { ',', '،' }, StringSplitOptions.RemoveEmptyEntries)
                                   .Select(p => p.Trim())
                                   .Where(p => !string.IsNullOrWhiteSpace(p))
                                   .ToList();
            }
            return new List<string>();
        }
    }

    public decimal OriginalPrice => OriginalPriceOverride.HasValue && OriginalPriceOverride.Value > 0 ? OriginalPriceOverride.Value : (FirstProductPrice + (SecondProductPrice ?? 0m) + (ThirdProductPrice ?? 0m));
    public decimal OfferPrice { get; set; }
    public int DiscountPercent => (OriginalPrice > 0 && OfferPrice < OriginalPrice) ? (int)Math.Round(((OriginalPrice - OfferPrice) / OriginalPrice) * 100m) : 0;
    public string? BadgeText { get; set; }
    public DateTime? EndTime { get; set; }
    public int AllocatedPercent { get; set; } = 82;
    public int RemainingCount { get; set; } = 15;
    public bool IsActive { get; set; } = true;
    public bool IsOutOfStock { get; set; }
}

public class StoreCategoryViewModel
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? ImageUrl { get; set; }
    public int ProductsCount { get; set; }
}

public class StoreTesterOptionViewModel
{
    public int FragranceProductId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }
}

public class StoreProductCardViewModel
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public int StockQuantity { get; set; }
    public string? ImageUrl { get; set; }
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public List<int> CategoryIds { get; set; } = new();
    public List<string> CategoryNames { get; set; } = new();
    public string? FragranceTagline { get; set; }
    public bool IsFeatured { get; set; }
    public bool IsTester { get; set; }
    public int TesterRequiredCount { get; set; } = 4;
    public int DisplayOrder { get; set; } = 0;
    public bool IsOutOfStock => StockQuantity <= 0;
    public bool IsLowStock => StockQuantity > 0 && StockQuantity <= 5;
    public List<StoreProductSizeViewModel> Sizes { get; set; } = new();
    public List<StoreTesterOptionViewModel> AvailableTesterFragrances { get; set; } = new();
    public int? DefaultSizeId => Sizes.FirstOrDefault(s => s.IsDefault)?.Id ?? Sizes.FirstOrDefault()?.Id;
    public string? DefaultSizeLabel => Sizes.FirstOrDefault(s => s.IsDefault)?.SizeLabel ?? Sizes.FirstOrDefault()?.SizeLabel;
}

public class StoreCatalogViewModel
{
    public List<StoreProductCardViewModel> Products { get; set; } = new();
    public List<StoreProductCardViewModel> AllProducts { get; set; } = new();
    public List<StoreCategoryViewModel> Categories { get; set; } = new();
    public int? SelectedCategoryId { get; set; }
    public string? SelectedCategoryName { get; set; }
    public string? SearchTerm { get; set; }
    public string? SearchCorrectionNotice { get; set; }
    public string CurrentSort { get; set; } = "newest";
    public bool InStockOnly { get; set; }
    public string DefaultFragranceTagline { get; set; } = "Extrait de Parfum • 30% Pure Oil";
    public int TotalCount { get; set; }
}

public class StoreProductDetailsViewModel
{
    public StoreProductCardViewModel Product { get; set; } = new();
    public List<StoreProductCardViewModel> RelatedProducts { get; set; } = new();
    public List<ProductReviewViewModel> Reviews { get; set; } = new();
    public string DefaultFragranceTagline { get; set; } = "Extrait de Parfum • 30% Pure Oil";
    public string WhatsAppNumber { get; set; } = string.Empty;
    public string NormalizedWhatsAppNumber => Stockify.Models.Entities.HomeSetting.NormalizeWhatsAppNumber(WhatsAppNumber);
    public double AverageRating => Reviews.Any() ? Math.Round(Reviews.Average(r => r.Rating), 1) : 5.0;
    public int ReviewsCount => Reviews.Count;
}

public class ProductReviewViewModel
{
    public int Id { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public int Rating { get; set; } = 5;
    public string Comment { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

public class StoreProductSizeViewModel
{
    public int Id { get; set; }
    public string SizeLabel { get; set; } = string.Empty;
    public decimal SellingPrice { get; set; }
    public bool IsDefault { get; set; }
}

public class CartAppliedPromotionViewModel
{
    public int PromotionId { get; set; }
    public string PromotionName { get; set; } = string.Empty;
    public string CustomerLabel { get; set; } = string.Empty;
    public decimal TotalDiscountAmount { get; set; }
    public int FreeUnitsGranted { get; set; }
}

public class CartItemViewModel
{
    public int ProductId { get; set; }
    public int? ProductSizeId { get; set; }
    public string? SizeLabel { get; set; }
    public List<int> SelectedTesterProductIds { get; set; } = new();
    public string? SelectedTestersSummary { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public int StockAvailable { get; set; }
    public string? ImageUrl { get; set; }
    public bool IsHomeOfferPriced { get; set; } = false;
    public decimal PromotionDiscountAmount { get; set; } = 0m;
    public int FreeUnitsCount { get; set; } = 0;
    public List<string> AppliedPromotionLabels { get; set; } = new();
    public string LineKey => SelectedTesterProductIds != null && SelectedTesterProductIds.Any()
        ? $"{ProductId}_{ProductSizeId ?? 0}_{string.Join("-", SelectedTesterProductIds)}"
        : $"{ProductId}_{ProductSizeId ?? 0}";
    public decimal LineTotal => UnitPrice * Quantity;
    public decimal EffectiveLineTotal => Math.Max(0m, LineTotal - PromotionDiscountAmount);
}

public class CartViewModel
{
    public List<CartItemViewModel> Items { get; set; } = new();
    public decimal Subtotal => Items.Sum(i => i.LineTotal);
    public decimal PromotionDiscountAmount { get; set; } = 0m;
    public decimal SubtotalAfterPromotions => Math.Max(0m, Subtotal - PromotionDiscountAmount);
    public List<CartAppliedPromotionViewModel> AppliedPromotions { get; set; } = new();
    public string? AppliedCouponCode { get; set; }
    public decimal DiscountAmount { get; set; } = 0m;
    public decimal Tax => 0m; // Zero VAT policy across store
    public decimal ShippingFee { get; set; } = 0m;
    public decimal GrandTotal => Math.Max(0m, SubtotalAfterPromotions - DiscountAmount + ShippingFee);
    public int TotalItemCount => Items.Sum(i => i.Quantity);
}

public class CheckoutViewModel
{
    public string? CouponCode { get; set; }
    public decimal DiscountAmount { get; set; } = 0m;
    public decimal ShippingFee { get; set; } = 0m;
    public List<Stockify.Models.Entities.Governorate> AvailableGovernorates { get; set; } = new();

    [Required(ErrorMessage = "Full Name is required.")]
    [StringLength(150, ErrorMessage = "Name cannot exceed 150 characters.")]
    [Display(Name = "Full Name")]
    public string CustomerName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Mobile phone number is required.")]
    [Phone(ErrorMessage = "Please provide a valid Egyptian phone number.")]
    [StringLength(30, ErrorMessage = "Phone number cannot exceed 30 characters.")]
    [Display(Name = "Phone Number")]
    public string CustomerPhone { get; set; } = string.Empty;

    [EmailAddress(ErrorMessage = "Please provide a valid email address.")]
    [StringLength(150, ErrorMessage = "Email cannot exceed 150 characters.")]
    [Display(Name = "Email Address (Optional)")]
    public string? CustomerEmail { get; set; }

    [Required(ErrorMessage = "Shipping address is required.")]
    [StringLength(300, ErrorMessage = "Address cannot exceed 300 characters.")]
    [Display(Name = "Street Address, Building & Flat #")]
    public string ShippingAddress { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please specify your City/Governorate.")]
    [StringLength(100, ErrorMessage = "City cannot exceed 100 characters.")]
    [Display(Name = "City / Governorate")]
    public string City { get; set; } = "Cairo";

    [StringLength(500, ErrorMessage = "Order notes cannot exceed 500 characters.")]
    [Display(Name = "Delivery Instructions / Notes (Optional)")]
    public string? OrderNotes { get; set; }

    public string PaymentMethod { get; set; } = "Cash on Delivery";

    public CartViewModel Cart { get; set; } = new();
}

public class OrderTrackingViewModel
{
    public string? QueryOrderNumber { get; set; }
    public string? QueryPhone { get; set; }
    public Order? Order { get; set; }
    public string WhatsAppNumber { get; set; } = string.Empty;
    public bool HasSearched { get; set; }
    public bool NotFound => HasSearched && Order == null;
}

