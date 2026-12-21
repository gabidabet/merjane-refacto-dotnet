using System.Reflection;
using System.Runtime.CompilerServices;

namespace Refacto.Dotnet.Architecture.Tests
{
    /// <summary>The solution's projects, grouped by hexagonal role.</summary>
    internal static class Layers
    {
        public static readonly Assembly Entities = Load("Refacto.Dotnet.Data.Entities");
        public static readonly Assembly DataContracts = Load("Refacto.Dotnet.Data.Contracts");
        public static readonly Assembly DataMemory = Load("Refacto.Dotnet.Data.Memory");
        public static readonly Assembly ServicesContracts = Load("Refacto.Dotnet.Services.Contracts");
        public static readonly Assembly Services = Load("Refacto.Dotnet.Services");
        public static readonly Assembly Web = Load("Refacto.DotNet.Controllers");

        /// <summary>Ports: assemblies that may contain nothing but public interfaces.</summary>
        public static IEnumerable<Assembly> Contracts => new[] { DataContracts, ServicesContracts };

        /// <summary>Adapters and use cases: assemblies whose implementations must stay hidden.</summary>
        public static IEnumerable<Assembly> Implementations => new[] { DataMemory, Services };

        /// <summary>Top-level types written by hand (no compiler-generated closures, enumerators, ...).</summary>
        public static IEnumerable<Type> OwnTypes(Assembly assembly) =>
            assembly.GetTypes().Where(type => !type.IsNested && !Attribute.IsDefined(type, typeof(CompilerGeneratedAttribute)));

        /// <summary>Names of the other solution projects this assembly references.</summary>
        public static IEnumerable<string> SolutionReferences(Assembly assembly) =>
            assembly.GetReferencedAssemblies()
                .Select(referencedAssembly => referencedAssembly.Name!)
                .Where(assemblyName => assemblyName.StartsWith("Refacto.", StringComparison.OrdinalIgnoreCase));

        private static Assembly Load(string name) => Assembly.Load(name);
    }
}
