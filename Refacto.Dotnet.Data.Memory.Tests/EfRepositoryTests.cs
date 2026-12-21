using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Refacto.Dotnet.Data.Contracts;
using Refacto.Dotnet.Data.Entities;
using Refacto.Dotnet.Data.Memory;

namespace Refacto.Dotnet.Data.Memory.Tests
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
            _orders = new EfOrderRepository(_context, NullLogger<EfOrderRepository>.Instance);
            _products = new EfProductRepository(_context, NullLogger<EfProductRepository>.Instance);
        }

        public void Dispose()
        {
            _context.Dispose();
            GC.SuppressFinalize(this);
        }

        [Theory]
        [InlineData(ProductType.Normal, "NORMAL")]
        [InlineData(ProductType.Seasonal, "SEASONAL")]
        [InlineData(ProductType.Expirable, "EXPIRABLE")]
        public void ProductType_IsStoredAsUpperCaseText(ProductType type, string expectedText)
        {
            // Arrange
            ProductTypeConverter converter = new();

            // Act
            object? stored = converter.ConvertToProvider(type);

            // Assert
            Assert.Equal(expectedText, stored);
        }

        [Theory]
        [InlineData("NORMAL", ProductType.Normal)]
        [InlineData("seasonal", ProductType.Seasonal)]
        [InlineData("EXPIRABLE", ProductType.Expirable)]
        [InlineData("OTHER", ProductType.Unknown)]
        [InlineData("", ProductType.Unknown)]
        public void ProductType_ReadsTextBackAndTreatsUnrecognisedAsUnknown(string text, ProductType expected)
        {
            // Arrange
            ProductTypeConverter converter = new();

            // Act
            object? read = converter.ConvertFromProvider(text);

            // Assert
            Assert.Equal(expected, read);
        }

        [Fact]
        public void GetWithItems_WhenOrderExists_ReturnsItWithItsProducts()
        {
            // Arrange
            _ = _context.Orders.Add(new Order
            {
                Items = new List<Product> { new() { Name = "A", Type = ProductType.Normal }, new() { Name = "B", Type = ProductType.Normal } }
            });
            _ = _context.SaveChanges();
            long id = _context.Orders.Single().Id;

            // Act
            Order? order = _orders.GetWithItems(id);

            // Assert
            Assert.NotNull(order);
            Assert.Equal(new[] { "A", "B" }, order!.Items!.Select(product => product.Name).OrderBy(name => name));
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
            Product product = new() { Name = "A", Type = ProductType.Normal, Available = 5 };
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
            _ = _context.Products.Add(new Product { Name = "A", Type = ProductType.Normal, Available = 5 });
            _ = _context.SaveChanges();
            _context.ChangeTracker.Clear();
            Product detached = new() { Id = _context.Products.AsNoTracking().Single().Id, Name = "A", Type = ProductType.Normal, Available = 3 };

            // Act
            _products.Save(detached);

            // Assert
            _context.ChangeTracker.Clear();
            Assert.Equal(3, _context.Products.Single().Available);
        }
    }
}
