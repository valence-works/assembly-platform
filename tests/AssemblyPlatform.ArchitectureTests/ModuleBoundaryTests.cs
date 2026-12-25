using System.Reflection;
using AssemblyPlatform.Organizations;
using AssemblyPlatform.Work;
using NetArchTest.Rules;

namespace AssemblyPlatform.ArchitectureTests;

public class ModuleBoundaryTests
{
    private const string Prefix = "AssemblyPlatform.";

    public static TheoryData<Assembly> Modules =>
        [typeof(OrganizationsFeature).Assembly, typeof(WorkFeature).Assembly];

    [Theory]
    [MemberData(nameof(Modules))]
    public void A_module_reaches_another_module_only_through_its_contracts(Assembly module)
    {
        var forbidden = module.GetReferencedAssemblies()
            .Select(reference => reference.Name!)
            .Where(name => name.StartsWith(Prefix, StringComparison.Ordinal))
            .Where(name => name != "AssemblyPlatform.Data" && !name.EndsWith(".Contracts", StringComparison.Ordinal));

        Assert.Empty(forbidden);
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Only_the_feature_class_knows_about_CShells(Assembly module)
    {
        var result = Types.InAssembly(module)
            .That().DoNotHaveNameEndingWith("Feature", StringComparison.Ordinal)
            .ShouldNot().HaveDependencyOn("CShells")
            .GetResult();

        Assert.True(result.IsSuccessful, string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Only_the_feature_class_is_public(Assembly module)
    {
        var exposed = module.GetExportedTypes()
            .Where(type => !type.Name.EndsWith("Feature", StringComparison.Ordinal))
            .Where(type => type.Namespace?.EndsWith(".Migrations", StringComparison.Ordinal) != true);

        Assert.Empty(exposed);
    }
}
