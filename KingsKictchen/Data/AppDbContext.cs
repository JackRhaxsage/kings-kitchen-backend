using KingsKitchen.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace KingsKitchen.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<OrderTracking> OrderTracking => Set<OrderTracking>();
    public DbSet<OrderMessage> OrderMessages => Set<OrderMessage>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<CartItem> CartItems => Set<CartItem>();
    public DbSet<ContactInquiry> ContactInquiries => Set<ContactInquiry>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        // Money everywhere is GHS with two decimals.
        builder.Properties<decimal>().HavePrecision(18, 2);
        // MySQL cannot index unlimited text, so every string defaults to varchar(255).
        // Long text columns opt out explicitly below with HasColumnType("text").
        builder.Properties<string>().HaveMaxLength(255);
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        b.Entity<User>(e =>
        {
            e.HasIndex(u => u.Email).IsUnique();
            e.Property(u => u.Role).HasMaxLength(20);
            e.Property(u => u.PasswordHash).HasMaxLength(100);
            e.Property(u => u.SavedAddresses).HasColumnType("json");
        });

        b.Entity<RefreshToken>(e =>
        {
            e.Property(t => t.TokenHash).HasMaxLength(64);
            e.HasIndex(t => t.TokenHash).IsUnique();
            e.HasIndex(t => t.FamilyId);
            e.HasOne(t => t.User).WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<PasswordResetToken>(e =>
        {
            e.Property(t => t.TokenHash).HasMaxLength(64);
            e.HasIndex(t => t.TokenHash);
            e.HasOne(t => t.User).WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Category>(e =>
        {
            e.Property(c => c.Slug).HasMaxLength(100);
            e.HasAlternateKey(c => c.Slug);          // unique, and lets products reference the slug
            e.Property(c => c.Description).HasColumnType("text");
        });

        b.Entity<Product>(e =>
        {
            e.Property(p => p.Slug).HasMaxLength(150);
            e.HasIndex(p => p.Slug).IsUnique();
            e.Property(p => p.CategorySlug).HasMaxLength(100);
            e.Property(p => p.Description).HasColumnType("text");
            e.Property(p => p.Images).HasJsonConversion();
            e.Property(p => p.Specs).HasJsonConversion();
            e.Property(p => p.Variations).HasJsonConversion();
            e.HasIndex(p => new { p.CategorySlug, p.Featured });

            // Plan: Products.category_slug is a foreign key to Categories.slug.
            e.HasOne(p => p.Category).WithMany(c => c.Products)
                .HasForeignKey(p => p.CategorySlug)
                .HasPrincipalKey(c => c.Slug)
                .OnDelete(DeleteBehavior.Restrict);
            e.Property(p => p.UpdatedDate).IsConcurrencyToken();   // two checkouts racing for the last unit: one wins, one is told to retry
        });

        b.Entity<AuditLog>(e =>
        {
            e.Property(a => a.Category).HasMaxLength(20);
            e.Property(a => a.Action).HasMaxLength(120);
            e.Property(a => a.EntityType).HasMaxLength(60);
            e.Property(a => a.EntityId).HasMaxLength(64);
            e.Property(a => a.Summary).HasMaxLength(500);
            e.Property(a => a.Details).HasColumnType("text");
            e.Property(a => a.UserAgent).HasMaxLength(300);
            e.Property(a => a.IpAddress).HasMaxLength(45);
            e.HasIndex(a => a.Timestamp);
            e.HasIndex(a => new { a.ActorId, a.Timestamp });
            e.HasIndex(a => new { a.Action, a.Timestamp });
            e.HasIndex(a => new { a.EntityType, a.EntityId });
        });

        b.Entity<Order>(e =>
        {
            e.Property(o => o.OrderNumber).HasMaxLength(32);
            e.HasIndex(o => o.OrderNumber).IsUnique();
            e.Property(o => o.OrderNote).HasColumnType("text");
            e.Property(o => o.PaystackReference).HasMaxLength(100);
            e.HasIndex(o => o.PaystackReference).IsUnique();   // several NULLs are allowed
            e.HasIndex(o => new { o.CreatedById, o.CreatedDate });
            e.Property(o => o.PaymentStatus).IsConcurrencyToken();   // webhook and verify arriving together: only one can mark it paid

            e.HasOne(o => o.CreatedBy).WithMany(u => u.Orders)
                .HasForeignKey(o => o.CreatedById).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(o => o.Items).WithOne(i => i.Order)
                .HasForeignKey(i => i.OrderId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(o => o.Tracking).WithOne(t => t.Order)
                .HasForeignKey(t => t.OrderId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(o => o.Messages).WithOne(m => m.Order)
                .HasForeignKey(m => m.OrderId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<OrderItem>(e =>
        {
            e.HasOne(i => i.Product).WithMany()
                .HasForeignKey(i => i.ProductId).OnDelete(DeleteBehavior.Restrict);
            e.Property(i => i.ImageUrl).HasMaxLength(500);
            e.Property(i => i.SelectionsJson).HasColumnType("json");
        });

        b.Entity<OrderTracking>(e =>
        {
            e.Property(t => t.Note).HasColumnType("text");
            e.HasIndex(t => new { t.OrderId, t.Timestamp });
        });

        b.Entity<OrderMessage>(e =>
        {
            e.Property(m => m.Body).HasColumnType("text");
            e.HasIndex(m => new { m.OrderId, m.CreatedDate });
            e.HasOne(m => m.Sender).WithMany()
                .HasForeignKey(m => m.SenderId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Notification>(e =>
        {
            e.Property(n => n.Body).HasColumnType("text");
            e.HasIndex(n => new { n.UserId, n.IsRead, n.CreatedDate });
            e.HasOne(n => n.User).WithMany(u => u.Notifications)
                .HasForeignKey(n => n.UserId).IsRequired(false).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<CartItem>(e =>
        {
            e.HasIndex(c => new { c.UserId, c.ProductId, c.Variation }).IsUnique();
            e.HasOne(c => c.User).WithMany(u => u.CartItems)
                .HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(c => c.Product).WithMany()
                .HasForeignKey(c => c.ProductId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<ContactInquiry>(e =>
        {
            e.Property(c => c.Message).HasColumnType("text");
            e.HasIndex(c => c.CreatedDate);
        });
    }

    // Keep CreatedDate / UpdatedDate correct without every controller remembering to.
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        StampDates();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        StampDates();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void StampDates()
    {
        var utc = DateTime.UtcNow;
        var now = new DateTime(utc.Ticks - utc.Ticks % 10, DateTimeKind.Utc);   // MySQL keeps microseconds; match it exactly
        foreach (var entry in ChangeTracker.Entries<IAuditable>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedDate = now;
                entry.Entity.UpdatedDate = now;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedDate = now;
            }
        }
    }
}