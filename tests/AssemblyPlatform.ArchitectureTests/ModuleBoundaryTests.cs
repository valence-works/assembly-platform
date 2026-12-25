using System.Reflection;
using AssemblyPlatform.Host;
using NetArchTest.Rules;

namespace AssemblyPlatform.ArchitectureTests;

public class ModuleBoundaryTests
{
    private const string Prefix = "AssemblyPlatform.";

    /// <summary>Everything the host uses except the shared projects, so a new module is covered automatically.</summary>
    public static TheoryData<Assembly> Modules =>
        [.. typeof(PlatformShell).Assembly.GetReferencedAssemblies()
            .Where(reference => reference.Name!.StartsWith(Prefix, StringComparison.Ordinal))
            .Where(reference => !IsShared(reference.Name!))
            .Select(Assembly.Load)];

    [Theory]
    [MemberData(nameof(Modules))]
    public void A_module_reaches_another_module_only_through_its_contracts(Assembly module)
    {
        var forbidden = module.GetReferencedAssemblies()
            .Select(reference => reference.Name!)
            .Where(name => name.StartsWith(Prefix, StringComparison.Ordinal))
            .Where(name => !IsShared(name));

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

    private static bool IsShared(string name) =>
        name == "AssemblyPlatform.Data" || name.EndsWith(".Contracts", StringComparison.Ordinal);
}
