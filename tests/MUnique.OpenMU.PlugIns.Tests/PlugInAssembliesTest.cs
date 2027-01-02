// <copyright file="PlugInAssembliesTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.PlugIns.Tests;

/// <summary>
/// Tests for the <see cref="PlugInAssemblies"/>.
/// </summary>
[TestFixture]
public class PlugInAssembliesTest
{
    /// <summary>
    /// Tests that an assembly with plugins is accepted, and that an assembly without them is refused.
    /// </summary>
    [Test]
    public void OnlyAcceptsAssembliesWithPlugIns()
    {
        Assert.That(() => PlugInAssemblies.EnsureLoaded(typeof(PlugInAssembliesTest)), Throws.Nothing);
        Assert.That(() => PlugInAssemblies.EnsureLoaded(typeof(PlugInAssembliesTest), typeof(PlugInManager)), Throws.ArgumentException.With.Message.Contains("MUnique.OpenMU.PlugIns"));
    }

    /// <summary>
    /// Tests that the plugins of the loaded assemblies are found by their type.
    /// </summary>
    [Test]
    public void FindsPlugInsByType()
    {
        Assert.That(PlugInAssemblies.ContainPlugInOf<IExamplePlugIn>(), Is.True);
        Assert.That(PlugInAssemblies.ContainPlugInOf<INotImplemented>(), Is.False);
    }

    private interface INotImplemented;
}
