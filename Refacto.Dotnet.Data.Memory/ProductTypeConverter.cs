using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Refacto.Dotnet.Data.Entities;

namespace Refacto.Dotnet.Data.Memory
{
    /// <summary>
    /// Keeps the stored representation of <see cref="ProductType"/> as the upper-case text used so far
    /// ("NORMAL", "SEASONAL", "EXPIRABLE"); unrecognised text reads back as <see cref="ProductType.Unknown"/>.
    /// </summary>
    internal class ProductTypeConverter : ValueConverter<ProductType, string>
    {
        public ProductTypeConverter()
            : base(type => type.ToString().ToUpperInvariant(), text => FromText(text))
        {
        }

        private static ProductType FromText(string? text) =>
            Enum.TryParse(text, ignoreCase: true, out ProductType type) && Enum.IsDefined(type)
                ? type
                : ProductType.Unknown;
    }
}
