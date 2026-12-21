namespace Refacto.Dotnet.Data.Entities
{
    /// <summary>Kind of product; decides which availability rules apply.</summary>
    public enum ProductType
    {
        /// <summary>Missing or unrecognised type: no rule applies and the product is left untouched.</summary>
        Unknown = 0,
        Normal,
        Seasonal,
        Expirable
    }
}
