using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Stockify.Models.Entities;
using Stockify.Models.Entities.Sync;
using Stockify.Services.Sync;

namespace Stockify.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<InventoryTransaction> InventoryTransactions => Set<InventoryTransaction>();
    public DbSet<ContactMessage> ContactMessages => Set<ContactMessage>();
    public DbSet<HomeSetting> HomeSettings => Set<HomeSetting>();
    public DbSet<Coupon> Coupons => Set<Coupon>();
    public DbSet<SiteVisit> SiteVisits => Set<SiteVisit>();
    public DbSet<AbandonedCheckout> AbandonedCheckouts => Set<AbandonedCheckout>();
    public DbSet<Governorate> Governorates => Set<Governorate>();
    public DbSet<HomeOffer> HomeOffers => Set<HomeOffer>();
    public DbSet<HeroBanner> HeroBanners => Set<HeroBanner>();
    public DbSet<ProductReview> ProductReviews => Set<ProductReview>();
    public DbSet<MediaDeletionJob> MediaDeletionJobs => Set<MediaDeletionJob>();
    public DbSet<HomeFaqItem> HomeFaqItems => Set<HomeFaqItem>();

    // Advanced Promotions & Offers Engine
    public DbSet<Promotion> Promotions => Set<Promotion>();
    public DbSet<PromotionProduct> PromotionProducts => Set<PromotionProduct>();
    public DbSet<OrderPromotion> OrderPromotions => Set<OrderPromotion>();
    public DbSet<OrderItemPromotion> OrderItemPromotions => Set<OrderItemPromotion>();

    // Fragrance Discovery (Find Your Scent)
    public DbSet<FragranceNote> FragranceNotes => Set<FragranceNote>();
    public DbSet<FragranceNoteQuickPick> FragranceNoteQuickPicks => Set<FragranceNoteQuickPick>();
    public DbSet<ProductTargetAudience> ProductTargetAudiences => Set<ProductTargetAudience>();
    public DbSet<ProductSeason> ProductSeasons => Set<ProductSeason>();
    public DbSet<ProductFragranceNote> ProductFragranceNotes => Set<ProductFragranceNote>();
    public DbSet<ProductCategory> ProductCategories => Set<ProductCategory>();
    public DbSet<ProductSize> ProductSizes => Set<ProductSize>();
    public DbSet<ProductTesterOption> ProductTesterOptions => Set<ProductTesterOption>();

    // Bidirectional Catalog Synchronization (Phase 7)
    public DbSet<SyncOutboxEvent> SyncOutboxEvents => Set<SyncOutboxEvent>();

    // Web Push Notifications (PWA / iOS Home Screen)
    public DbSet<PushSubscription> PushSubscriptions => Set<PushSubscription>();
    public DbSet<PushVapidSetting> PushVapidSettings => Set<PushVapidSetting>();
    public DbSet<SyncConflict> SyncConflicts => Set<SyncConflict>();
    public DbSet<SyncStateRecord> SyncStateRecords => Set<SyncStateRecord>();
    public DbSet<SyncHistoryLog> SyncHistoryLogs => Set<SyncHistoryLog>();
    public DbSet<SyncChangeFeedEvent> SyncChangeFeedEvents => Set<SyncChangeFeedEvent>();

    /// <summary>
    /// When true, changes saved in this context instance will not generate SyncOutboxEvents.
    /// Useful when pulling changes from remote to prevent echo loops.
    /// </summary>
    public bool SuppressSyncOutbox { get; set; } = false;

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ProductReview>(b =>
        {
            b.HasOne(r => r.Product)
             .WithMany(p => p.Reviews)
             .HasForeignKey(r => r.ProductId)
             .OnDelete(DeleteBehavior.Cascade);

            b.HasIndex(r => r.ProductId);
            b.HasIndex(r => r.IsApproved);
            b.HasIndex(r => r.ShowOnHome);
            b.HasIndex(r => r.CreatedAt);
        });

        builder.Entity<HeroBanner>(b =>
        {
            b.HasIndex(x => x.DisplayOrder);
            b.HasIndex(x => x.IsActive);
        });

        builder.Entity<HomeOffer>(b =>
        {
            b.HasOne(o => o.Product)
             .WithMany()
             .HasForeignKey(o => o.ProductId)
             .OnDelete(DeleteBehavior.Restrict);

            b.HasOne(o => o.SecondProduct)
             .WithMany()
             .HasForeignKey(o => o.SecondProductId)
             .OnDelete(DeleteBehavior.Restrict);

            b.HasOne(o => o.ThirdProduct)
             .WithMany()
             .HasForeignKey(o => o.ThirdProductId)
             .OnDelete(DeleteBehavior.Restrict);

            b.HasIndex(o => o.IsActive);
            b.HasIndex(o => o.DisplayOrder);
        });

        builder.Entity<AbandonedCheckout>(b =>
        {
            b.Property(a => a.TotalAmount).HasPrecision(18, 2);
            b.HasOne(a => a.RecoveredOrder)
             .WithMany()
             .HasForeignKey(a => a.RecoveredOrderId)
             .OnDelete(DeleteBehavior.SetNull);
            b.HasIndex(a => a.IsRecovered);
            b.HasIndex(a => a.CustomerPhone);
        });

        builder.Entity<SiteVisit>(b =>
        {
            b.HasIndex(v => v.VisitedAt);
            b.HasIndex(v => v.SessionId);
        });

        // Fragrance Discovery (Find Your Scent)
        builder.Entity<FragranceNote>(b =>
        {
            b.HasIndex(n => n.Name).IsUnique();
            b.HasIndex(n => n.Category);
            b.HasIndex(n => n.IsActive);
            b.HasIndex(n => n.DisplayOrder);
        });

        builder.Entity<FragranceNoteQuickPick>(b =>
        {
            b.HasKey(qp => new { qp.FragranceNoteId, qp.Context });
            b.HasOne(qp => qp.FragranceNote)
             .WithMany(fn => fn.QuickPicks)
             .HasForeignKey(qp => qp.FragranceNoteId)
             .OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(qp => qp.Context);
            b.HasIndex(qp => qp.DisplayOrder);
        });

        builder.Entity<ProductTargetAudience>(b =>
        {
            b.HasKey(pta => new { pta.ProductId, pta.Audience });
            b.HasOne(pta => pta.Product)
             .WithMany(p => p.TargetAudiences)
             .HasForeignKey(pta => pta.ProductId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ProductSeason>(b =>
        {
            b.HasKey(ps => new { ps.ProductId, ps.Season });
            b.HasOne(ps => ps.Product)
             .WithMany(p => p.Seasons)
             .HasForeignKey(ps => ps.ProductId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ProductFragranceNote>(b =>
        {
            b.HasKey(pfn => new { pfn.ProductId, pfn.FragranceNoteId });
            b.HasOne(pfn => pfn.Product)
             .WithMany(p => p.ProductFragranceNotes)
             .HasForeignKey(pfn => pfn.ProductId)
             .OnDelete(DeleteBehavior.Cascade);
            b.HasOne(pfn => pfn.FragranceNote)
             .WithMany(fn => fn.ProductFragranceNotes)
             .HasForeignKey(pfn => pfn.FragranceNoteId)
             .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<ProductCategory>(b =>
        {
            b.HasKey(pc => new { pc.ProductId, pc.CategoryId });
            b.HasOne(pc => pc.Product)
             .WithMany(p => p.ProductCategories)
             .HasForeignKey(pc => pc.ProductId)
             .OnDelete(DeleteBehavior.Cascade);
            b.HasOne(pc => pc.Category)
             .WithMany(c => c.ProductCategories)
             .HasForeignKey(pc => pc.CategoryId)
             .OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(pc => pc.CategoryId);
        });

        builder.Entity<Product>(b =>
        {
            b.HasIndex(p => p.IsFragranceProfileApproved);
            b.Property(p => p.CostPrice).HasPrecision(18, 2);
            b.Property(p => p.ProfitAmount).HasPrecision(18, 2);
        });

        builder.Entity<ProductSize>(b =>
        {
            b.Property(ps => ps.CostPrice).HasPrecision(18, 2);
            b.Property(ps => ps.ProfitAmount).HasPrecision(18, 2);
            b.Property(ps => ps.SellingPrice).HasPrecision(18, 2);
            b.HasOne(ps => ps.Product)
             .WithMany(p => p.ProductSizes)
             .HasForeignKey(ps => ps.ProductId)
             .OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(ps => ps.ProductId);
        });

        builder.Entity<ProductTesterOption>(b =>
        {
            b.HasKey(to => new { to.TesterProductId, to.FragranceProductId });
            b.HasOne(to => to.TesterProduct)
             .WithMany(p => p.TesterOptions)
             .HasForeignKey(to => to.TesterProductId)
             .OnDelete(DeleteBehavior.Cascade);
            b.HasOne(to => to.FragranceProduct)
             .WithMany()
             .HasForeignKey(to => to.FragranceProductId)
             .OnDelete(DeleteBehavior.NoAction);
            b.HasIndex(to => to.FragranceProductId);
        });

        builder.Entity<OrderItem>(b =>
        {
            b.Property(oi => oi.UnitCost).HasPrecision(18, 2);
            b.Property(oi => oi.UnitProfit).HasPrecision(18, 2);
            b.Property(oi => oi.UnitPrice).HasPrecision(18, 2);
        });

        // Catalog Sync Configurations
        builder.Entity<SyncOutboxEvent>(b =>
        {
            b.HasIndex(e => e.State);
            b.HasIndex(e => new { e.EntityType, e.EntitySyncKey });
            b.HasIndex(e => e.CreatedAtUtc);
        });

        builder.Entity<SyncConflict>(b =>
        {
            b.HasIndex(c => c.Status);
            b.HasIndex(c => new { c.EntityType, c.EntitySyncKey });
            b.HasIndex(c => c.DetectedAtUtc);
        });

        builder.Entity<SyncChangeFeedEvent>(b =>
        {
            b.HasIndex(e => e.Cursor);
            b.HasIndex(e => e.TimestampUtc);
            b.HasIndex(e => new { e.EntityType, e.EntitySyncKey });
        });

        builder.Entity<Promotion>(b =>
        {
            b.Property(p => p.DiscountPercentage).HasPrecision(5, 2);
            b.HasIndex(p => new { p.IsActive, p.Priority });
            b.HasIndex(p => new { p.StartDate, p.EndDate });
        });

        builder.Entity<PromotionProduct>(b =>
        {
            b.HasOne(pp => pp.Promotion)
             .WithMany(p => p.PromotionProducts)
             .HasForeignKey(pp => pp.PromotionId)
             .OnDelete(DeleteBehavior.Cascade);

            b.HasOne(pp => pp.Product)
             .WithMany()
             .HasForeignKey(pp => pp.ProductId)
             .OnDelete(DeleteBehavior.Cascade);

            b.HasIndex(pp => new { pp.PromotionId, pp.ProductId }).IsUnique();
        });

        builder.Entity<OrderPromotion>(b =>
        {
            b.Property(op => op.DiscountPercentage).HasPrecision(5, 2);
            b.Property(op => op.TotalDiscountAmount).HasPrecision(18, 2);

            b.HasOne(op => op.Order)
             .WithMany(o => o.OrderPromotions)
             .HasForeignKey(op => op.OrderId)
             .OnDelete(DeleteBehavior.Cascade);

            b.HasOne(op => op.Promotion)
             .WithMany(p => p.OrderPromotions)
             .HasForeignKey(op => op.PromotionId)
             .OnDelete(DeleteBehavior.SetNull);

            b.HasIndex(op => op.OrderId);
        });

        builder.Entity<OrderItemPromotion>(b =>
        {
            b.Property(oip => oip.OriginalUnitPrice).HasPrecision(18, 2);
            b.Property(oip => oip.AppliedDiscountPercentage).HasPrecision(5, 2);
            b.Property(oip => oip.DiscountAmount).HasPrecision(18, 2);
            b.Property(oip => oip.FinalUnitPrice).HasPrecision(18, 2);

            b.HasOne(oip => oip.OrderItem)
             .WithMany(oi => oi.ItemPromotions)
             .HasForeignKey(oip => oip.OrderItemId)
             .OnDelete(DeleteBehavior.Cascade);

            b.HasIndex(oip => oip.OrderItemId);
        });

        // Discovers and applies all IEntityTypeConfiguration classes
        builder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
    }

    public override int SaveChanges()
    {
        ProcessSyncOutbox();
        return base.SaveChanges();
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ProcessSyncOutbox();
        try
        {
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }
        catch (Microsoft.Data.SqlClient.SqlException ex) when (ex.Message.Contains("SyncOutboxEvents", StringComparison.OrdinalIgnoreCase))
        {
            DetachSyncOutboxEntries();
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        ProcessSyncOutbox();
        try
        {
            return await base.SaveChangesAsync(cancellationToken);
        }
        catch (Microsoft.Data.SqlClient.SqlException ex) when (ex.Message.Contains("SyncOutboxEvents", StringComparison.OrdinalIgnoreCase))
        {
            DetachSyncOutboxEntries();
            return await base.SaveChangesAsync(cancellationToken);
        }
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ProcessSyncOutbox();
        try
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
        catch (Microsoft.Data.SqlClient.SqlException ex) when (ex.Message.Contains("SyncOutboxEvents", StringComparison.OrdinalIgnoreCase))
        {
            DetachSyncOutboxEntries();
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
    }

    private void DetachSyncOutboxEntries()
    {
        foreach (var entry in ChangeTracker.Entries<Stockify.Models.Entities.Sync.SyncOutboxEvent>().ToList())
        {
            entry.State = EntityState.Detached;
        }
    }

    private void ProcessSyncOutbox()
    {
        if (SuppressSyncOutbox || SyncOutboxHelper.SuppressOutboxScope.Value)
        {
            return;
        }

        try
        {
            var events = SyncOutboxHelper.GenerateOutboxEvents(ChangeTracker, this);
            if (events.Count > 0)
            {
                SyncOutboxEvents.AddRange(events);
            }
        }
        catch
        {
            // Fail open to avoid blocking core business operations
        }
    }
}
