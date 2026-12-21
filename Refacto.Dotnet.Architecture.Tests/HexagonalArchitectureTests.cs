using ArchUnitNET.Domain;
using ArchUnitNET.Fluent;
using ArchUnitNET.Loader;
using ArchUnitNET.xUnit;
using Xunit;
using static ArchUnitNET.Fluent.ArchRuleDefinition;
using ArchModel = ArchUnitNET.Domain.Architecture;

namespace Refacto.Dotnet.Architecture.Tests
{
    /// <summary>
    /// Executable form of the hexagonal rules in agent.md: dependencies point inwards,
    /// ports are public interfaces, adapters are internal, the web layer only sees ports.
    /// </summary>
    public class HexagonalArchitectureTests
    {
        private static readonly ArchModel Arch = new ArchLoader()
            .LoadAssemblies(Layers.Entities, Layers.DataContracts, Layers.DataMemory,
                            Layers.ServicesContracts, Layers.Services, Layers.Web)
            .Build();

        private static readonly IObjectProvider<IType> EntitiesLayer = Types().That().ResideInAssembly(Layers.Entities).As("Entities");
        private static readonly IObjectProvider<IType> DataContractsLayer = Types().That().ResideInAssembly(Layers.DataContracts).As("Data contracts");
        private static readonly IObjectProvider<IType> DataMemoryLayer = Types().That().ResideInAssembly(Layers.DataMemory).As("Data adapter (EF)");
        private static readonly IObjectProvider<IType> ServicesContractsLayer = Types().That().ResideInAssembly(Layers.ServicesContracts).As("Service contracts");
        private static readonly IObjectProvider<IType> ServicesLayer = Types().That().ResideInAssembly(Layers.Services).As("Services");
        private static readonly IObjectProvider<IType> WebLayer = Types().That().ResideInAssembly(Layers.Web).As("Web");

        private static readonly IObjectProvider<IType> EfCore = Types().That().ResideInNamespace("Microsoft.EntityFrameworkCore", true).As("EF Core");
        private static readonly IObjectProvider<IType> AspNetCore = Types().That().ResideInNamespace("Microsoft.AspNetCore", true).As("ASP.NET Core");

        // ---------- dependency direction ----------

        [Fact]
        public void Entities_DependOnNoOtherLayer() =>
            Types().That().Are(EntitiesLayer).Should()
                .NotDependOnAny(DataContractsLayer).AndShould().NotDependOnAny(DataMemoryLayer)
                .AndShould().NotDependOnAny(ServicesContractsLayer).AndShould().NotDependOnAny(ServicesLayer)
                .AndShould().NotDependOnAny(WebLayer)
                .Check(Arch);

        [Fact]
        public void Contracts_DependOnlyOnEntities() =>
            Types().That().Are(DataContractsLayer).Or().Are(ServicesContractsLayer).Should()
                .NotDependOnAny(DataMemoryLayer).AndShould().NotDependOnAny(ServicesLayer)
                .AndShould().NotDependOnAny(WebLayer)
                .Check(Arch);

        [Fact]
        public void Services_DoNotDependOnTheDataAdapterOrTheWeb() =>
            Types().That().Are(ServicesLayer).Should()
                .NotDependOnAny(DataMemoryLayer).AndShould().NotDependOnAny(WebLayer)
                .Check(Arch);

        [Fact]
        public void DataAdapter_DoesNotDependOnServicesOrTheWeb() =>
            Types().That().Are(DataMemoryLayer).Should()
                .NotDependOnAny(ServicesContractsLayer).AndShould().NotDependOnAny(ServicesLayer)
                .AndShould().NotDependOnAny(WebLayer)
                .Check(Arch);

        [Theory]
        [InlineData("Refacto.Dotnet.Data.Entities")]
        [InlineData("Refacto.Dotnet.Data.Contracts", "Refacto.Dotnet.Data.Entities")]
        [InlineData("Refacto.Dotnet.Services.Contracts", "Refacto.Dotnet.Data.Entities")]
        [InlineData("Refacto.Dotnet.Data.Memory", "Refacto.Dotnet.Data.Entities", "Refacto.Dotnet.Data.Contracts")]
        [InlineData("Refacto.Dotnet.Services", "Refacto.Dotnet.Data.Entities", "Refacto.Dotnet.Data.Contracts", "Refacto.Dotnet.Services.Contracts")]
        public void Project_OnlyReferencesTheProjectsItIsAllowedToKnow(string assemblyName, params string[] allowed)
        {
            // Arrange
            System.Reflection.Assembly assembly = System.Reflection.Assembly.Load(assemblyName);

            // Act
            string[] unexpected = Layers.SolutionReferences(assembly).Except(allowed).ToArray();

            // Assert
            Assert.Empty(unexpected);
        }

        // ---------- frameworks stay outside ----------

        [Fact]
        public void Core_DoesNotDependOnEfCoreOrAspNetCore() =>
            Types().That().Are(EntitiesLayer).Or().Are(DataContractsLayer).Or().Are(ServicesContractsLayer).Or().Are(ServicesLayer)
                .Should().NotDependOnAny(EfCore).AndShould().NotDependOnAny(AspNetCore)
                .Check(Arch);

        [Fact]
        public void EfCore_IsOnlyUsedByTheDataAdapter() =>
            Types().That().Are(WebLayer).Should().NotDependOnAny(EfCore)
                .Check(Arch);

        // ---------- ports ----------

        [Fact]
        public void Contracts_ContainOnlyPublicInterfaces()
        {
            Interfaces().That().Are(DataContractsLayer).Or().Are(ServicesContractsLayer)
                .Should().BePublic()
                .Check(Arch);
            Classes().That().Are(DataContractsLayer).Or().Are(ServicesContractsLayer)
                .Should().NotExist()
                .Check(Arch);
        }

        // ---------- adapters (every class is internal, so every port implementation is too) ----------

        [Fact]
        public void ImplementationProjects_ExposeOnlyTheCompositionExtensions() =>
            Classes().That().Are(ServicesLayer).Or().Are(DataMemoryLayer)
                .And().DoNotHaveName("ServiceCollectionExtensions")
                .Should().NotBePublic()
                .Check(Arch);

        // ---------- driving side ----------

        [Fact]
        public void Controllers_DoNotDependOnDataOrImplementations() =>
            Classes().That().HaveNameEndingWith("Controller").Should()
                .NotDependOnAny(EntitiesLayer).AndShould().NotDependOnAny(DataContractsLayer)
                .AndShould().NotDependOnAny(DataMemoryLayer).AndShould().NotDependOnAny(ServicesLayer)
                .AndShould().NotDependOnAny(EfCore)
                .Check(Arch);
    }
}
