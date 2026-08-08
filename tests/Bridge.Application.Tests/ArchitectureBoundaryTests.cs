using System.Reflection;
using FluentAssertions;

namespace Bridge.Application.Tests;

/// <summary>
/// The core must stay platform-agnostic: swapping Zalo/Viber automation for the official APIs in
/// Phase 11 is only cheap if nothing above the connector boundary knows how messages are fetched.
/// This test fails the build the moment that leaks.
/// </summary>
public class ArchitectureBoundaryTests
{
    private static readonly string[] ForbiddenReferenceFragments =
    [
        "FlaUI",
        "UIAutomation",
        "Bridge.Connectors.Zalo",
        "Bridge.Connectors.Viber",
        "Bridge.Connectors.Fake"
    ];

    [Theory]
    [InlineData("Bridge.Domain")]
    [InlineData("Bridge.Application")]
    [InlineData("Bridge.Connectors.Abstractions")]
    public void Core_assemblies_do_not_reference_any_platform_specific_assembly(string assemblyName)
    {
        var path = Path.Combine(AppContext.BaseDirectory, $"{assemblyName}.dll");
        File.Exists(path).Should().BeTrue($"{assemblyName}.dll should be copied to the test output");

        var referenced = Assembly.LoadFrom(path)
            .GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty)
            .ToArray();

        foreach (var fragment in ForbiddenReferenceFragments)
        {
            referenced.Should().NotContain(
                name => name.Contains(fragment, StringComparison.OrdinalIgnoreCase),
                $"{assemblyName} must not depend on {fragment}");
        }
    }
}
