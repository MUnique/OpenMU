// <copyright file="AttributeValueExtensionsTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.GameServer.RemoteView;

/// <summary>
/// Tests for <see cref="AttributeValueExtensions"/>.
/// </summary>
[TestFixture]
public class AttributeValueExtensionsTest
{
    /// <summary>
    /// Tests that attribute values are clamped to the range of <see cref="ushort"/> instead of wrapping around.
    /// </summary>
    /// <param name="value">The attribute value.</param>
    /// <param name="expected">The expected packet value.</param>
    [TestCase(-5f, (ushort)0)]
    [TestCase(0f, (ushort)0)]
    [TestCase(47505f, (ushort)47505)]
    [TestCase(65535f, ushort.MaxValue)]
    [TestCase(290505f, ushort.MaxValue)]
    public void ToUInt16Clamped(float value, ushort expected)
    {
        Assert.That(value.ToUInt16Clamped(), Is.EqualTo(expected));
    }

    /// <summary>
    /// Tests that refunded balances remain visible to clients without wrapping.
    /// </summary>
    /// <param name="balance">The full balance stored on the server.</param>
    /// <param name="expected">The amount representable in the packet.</param>
    [TestCase(-1, (ushort)0)]
    [TestCase(4000, (ushort)4000)]
    [TestCase(65535, ushort.MaxValue)]
    [TestCase(65536, ushort.MaxValue)]
    [TestCase(int.MaxValue, ushort.MaxValue)]
    public void ClampsPointBalances(int balance, ushort expected)
    {
        Assert.That(balance.ToUInt16Clamped(), Is.EqualTo(expected));
    }
}
