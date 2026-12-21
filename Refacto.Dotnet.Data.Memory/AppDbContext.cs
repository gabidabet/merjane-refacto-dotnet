using Microsoft.EntityFrameworkCore;
using Refacto.Dotnet.Data.Entities;

namespace Refacto.Dotnet.Data.Memory
{
    internal class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }

        public AppDbContext() : base()
        {
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Configure many-to-many relationship between Order and Product
            _ = modelBuilder.Entity<Order>()
                .HasMany(order => order.Items)
                .WithMany(); // Since Product doesn't have a collection for Order

            _ = modelBuilder.Entity<Product>()
                .Property(product => product.Type)
                .HasConversion<ProductTypeConverter>();

        }


        public virtual DbSet<Order> Orders { get; set; }
        public virtual DbSet<Product> Products { get; set; }

    }
}
