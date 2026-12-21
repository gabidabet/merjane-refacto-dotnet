using Microsoft.EntityFrameworkCore;
using Refacto.DotNet.Controllers.Database.Context;
using Refacto.DotNet.Controllers.Entities;
using Refacto.DotNet.Controllers.Repositories;
using Refacto.DotNet.Controllers.Repositories.Impl;

namespace Refacto.DotNet.Controllers.Tests.Repositories
{
    /// <summary>Tests of the EF adapters behind the repository ports (real EF InMemory context).</summary>
    public class EfRepositoryTests : IDisposable
    {
        private readonly AppDbContext _context;
        private readonly IOrderRepository _orders;
        private readonly IProductRepository _products;

        public EfRepositoryTests()
        {
            DbContextOptions<AppDbContext> options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"EfRepositoryTests-{Guid.NewGuid()}")
                .Options;
            _context = new AppDbContext(options);
            _orders = new EfOrderRepository(_context);
            _products = new EfProductRepository(_context);
        }

        public void Dispose() => _context.Dispose();

        [Fact]
        public void GetWithItems_WhenOrderExists_ReturnsItWithItsProducts()
        {
            // Arrange
            _ = _context.Orders.Add(new Order
            {
                Items = new List<Product> { new() { Name = "A", Type = "NORMAL" }, new() { Name = "B", Type = "NORMAL" } }
            });
            _ = _context.SaveChanges();
            long id = _context.Orders.Single().Id;

            // Act
            Order? order = _orders.GetWithItems(id);

            // Assert
            Assert.NotNull(order);
            Assert.Equal(new[] { "A", "B" }, order!.Items!.Select(p => p.Name).OrderBy(n => n));
        }

        [Fact]
        public void GetWithItems_WhenOrderDoesNotExist_ReturnsNull()
        {
            // Arrange / Act
            Order? order = _orders.GetWithItems(42);

            // Assert
            Assert.Null(order);
        }

        [Fact]
        public void Save_PersistsProductChanges()
        {
            // Arrange
            Product product = new() { Name = "A", Type = "NORMAL", Available = 5 };
            _ = _context.Products.Add(product);
            _ = _context.SaveChanges();
            product.Available = 4;

            // Act
            _products.Save(product);

            // Assert
            _context.ChangeTracker.Clear();
            Assert.Equal(4, _context.Products.Single().Available);
        }

        [Fact]
        public void Save_WhenProductIsNotTracked_PersistsItsChanges()
        {
            // Arrange
            _ = _context.Products.Add(new Product { Name = "A", Type = "NORMAL", Available = 5 });
            _ = _context.SaveChanges();
            _context.ChangeTracker.Clear();
            Product detached = new() { Id = _context.Products.AsNoTracking().Single().Id, Name = "A", Type = "NORMAL", Available = 3 };

            // Act
            _products.Save(detached);

            // Assert
            _context.ChangeTracker.Clear();
            Assert.Equal(3, _context.Products.Single().Available);
        }
    }
}
