using KingsKitchen.Api.Helpers;
using KingsKitchen.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace KingsKitchen.Api.Data.Seed;

public static class DataSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<AppDbContext>();
        var config = services.GetRequiredService<IConfiguration>();
        var log = services.GetRequiredService<ILoggerFactory>().CreateLogger("DataSeeder");

        try
        {
            await SeedAdminAsync(db, config, log);
            await SeedCatalogAsync(db, log);
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Seeding skipped. Has Update-Database been run yet?");
        }
    }

    private static async Task SeedAdminAsync(AppDbContext db, IConfiguration config, ILogger log)
    {
        var email = config["Seed:AdminEmail"]?.Trim().ToLowerInvariant();
        var password = config["Seed:AdminPassword"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password)) return;

        if (await db.Users.AnyAsync(u => u.Email == email)) return;

        db.Users.Add(new User
        {
            Email = email,
            FullName = config["Seed:AdminName"] ?? "King's Kitchen Admin",
            PasswordHash = PasswordHasher.Hash(password),
            Role = Roles.Admin,
        });
        await db.SaveChangesAsync();
        log.LogInformation("Seeded admin user {Email}", email);
    }

    // ---------------- Starter catalog (sample data: replace with the real range) ----------------

    private static async Task SeedCatalogAsync(AppDbContext db, ILogger log)
    {
        if (await db.Categories.AnyAsync()) return;     // never touches a catalog that already has data

        db.Categories.AddRange(
            Cat("Kitchen Electronics", "Blenders, kettles, toasters and everyday countertop appliances.", 1),
            Cat("Appliances", "Cookers, ovens and larger kitchen appliances.", 2),
            Cat("Cookware", "Pots, pans, skillets and complete cookware sets.", 3),
            Cat("Equipment", "Knives, bowls and the tools every kitchen needs.", 4),
            Cat("Kitchen Wear", "Aprons, mitts and wearables for the cook.", 5),
            Cat("Accessories", "Boards, utensils and handy extras.", 6));

        db.Products.AddRange(
            Prod("Vitapro Vortex 1500W Blender", "Vitapro", "kitchen-electronics", 1850m, 2150m, 14, true, "Best seller",
                "A powerful 1,500 W blender for smoothies, soups, sauces and crushed ice.",
                new[] { Spec("Motor", "1,500 W"), Spec("Speeds", "10 + pulse"), Spec("Jar", "BPA-free Tritan") },
                new[] { Var("Capacity", ("1.5 L", 0m, 9), ("2.0 L", 250m, 4)) }),

            Prod("Homebase Electric Kettle 1.8 L", "Homebase", "kitchen-electronics", 210m, null, 0, false, null,
                "Fast-boil stainless steel kettle with auto shut-off.",
                new[] { Spec("Capacity", "1.8 L"), Spec("Power", "2,000 W") }),

            Prod("Homebase 4-Slice Toaster", "Homebase", "kitchen-electronics", 320m, 380m, 25, false, "Sale",
                "Four wide slots, seven browning levels and a removable crumb tray.",
                new[] { Spec("Slots", "4"), Spec("Power", "1,600 W") }),

            Prod("Chefline 2-Burner Gas Cooker", "Chefline", "appliances", 1250m, null, 7, false, null,
                "Tempered-glass top gas cooker with automatic ignition.",
                new[] { Spec("Burners", "2"), Spec("Top", "Tempered glass") }),

            Prod("Chefline Non-Stick Cookware Set (5 pcs)", "Chefline", "cookware", 890m, 1050m, 12, true, "Popular",
                "Five-piece non-stick set with glass lids and heat-resistant handles.",
                new[] { Spec("Pieces", "5"), Spec("Coating", "Non-stick") },
                new[] { Var("Colour", ("Black", 0m, 8), ("Red", 40m, 4)) }),

            Prod("Chefline Cast Iron Skillet 26 cm", "Chefline", "cookware", 420m, null, 9, false, null,
                "Pre-seasoned cast iron skillet that goes from stovetop to oven.",
                new[] { Spec("Diameter", "26 cm"), Spec("Material", "Cast iron") }),

            Prod("Homebase Stainless Mixing Bowls (Set of 3)", "Homebase", "equipment", 145m, null, 30, false, null,
                "Nesting stainless steel bowls with non-slip bases.",
                new[] { Spec("Sizes", "1.5 / 3 / 5 L"), Spec("Material", "Stainless steel") }),

            Prod("Atelier Professional Chef's Knife 8\"", "Atelier", "equipment", 275m, 320m, 16, true, "New",
                "Forged high-carbon steel blade with a balanced full-tang handle.",
                new[] { Spec("Blade", "8 in / 20 cm"), Spec("Steel", "High-carbon stainless") }),

            Prod("Atelier Waxed Canvas Apron", "Atelier", "kitchen-wear", 180m, null, 18, false, null,
                "Hard-wearing waxed canvas apron with adjustable strap and deep pockets.",
                new[] { Spec("Material", "Waxed canvas") },
                new[] { Var("Colour", ("Charcoal", 0m, 10), ("Olive", 0m, 8)) }),

            Prod("Atelier Oven Mitt Pair", "Atelier", "kitchen-wear", 65m, null, 40, false, null,
                "Heat-resistant quilted mitts, safe to 250 °C.",
                new[] { Spec("Heat rating", "250 °C") }),

            Prod("Homebase Bamboo Cutting Board", "Homebase", "accessories", 95m, null, 22, false, null,
                "Large reversible bamboo board with a juice groove.",
                new[] { Spec("Size", "40 x 30 cm") }),

            Prod("Chefline Silicone Utensil Set (6 pcs)", "Chefline", "accessories", 120m, 150m, 3, false, "Low stock",
                "Six heat-safe silicone utensils on a stainless steel holder.",
                new[] { Spec("Pieces", "6"), Spec("Heat rating", "230 °C") }));

        await db.SaveChangesAsync();
        log.LogInformation("Seeded starter catalog: 6 categories, 12 products");
    }

    private static Category Cat(string name, string description, int sortOrder)
    {
        var slug = SlugHelper.Slugify(name);
        return new Category
        {
            Name = name,
            Slug = slug,
            Description = description,
            ImageUrl = $"https://picsum.photos/seed/cat-{slug}/800/600",
            SortOrder = sortOrder,
        };
    }

    private static Product Prod(string name, string brand, string categorySlug, decimal price, decimal? compareAt,
        int stock, bool featured, string? badge, string description,
        ProductSpec[] specs, ProductVariation[]? variations = null)
    {
        var slug = SlugHelper.Slugify(name);
        return new Product
        {
            Name = name,
            Brand = brand,
            Slug = slug,
            CategorySlug = categorySlug,
            Price = price,
            CompareAtPrice = compareAt,
            Stock = stock,
            Featured = featured,
            Badge = badge,
            Description = description,
            Images = new List<string>
            {
                $"https://picsum.photos/seed/{slug}/800/800",
                $"https://picsum.photos/seed/{slug}-2/800/800",
            },
            Specs = specs.ToList(),
            Variations = variations?.ToList() ?? new List<ProductVariation>(),
        };
    }

    private static ProductSpec Spec(string label, string value) => new() { Label = label, Value = value };

    private static ProductVariation Var(string name, params (string Label, decimal Delta, int Stock)[] options) => new()
    {
        Name = name,
        Options = options.Select(o => new VariationOption { Label = o.Label, PriceDelta = o.Delta, Stock = o.Stock }).ToList(),
    };
}