// <copyright file="ManageableServerListTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Servers;

using Moq;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Web.Shared;

/// <summary>Tests for <see cref="ManageableServerList"/>.</summary>
[TestFixture]
public class ManageableServerListTests
{
    /// <summary>The list can be changed while it's enumerated, and a replacement takes the place of the previous server.</summary>
    [Test]
    public void ChangesDontDisturbEnumerations()
    {
        var (first, second, replacement) = (Mock.Of<IManageableServer>(), Mock.Of<IManageableServer>(), Mock.Of<IManageableServer>());
        var list = new ManageableServerList { first, second };
        var enumerated = new List<IManageableServer>();
        foreach (var server in list)
        {
            enumerated.Add(server);
            if (server == first)
            {
                list.Replace(first, replacement);
                list.Remove(second);
            }
        }

        Assert.That(enumerated, Is.EqualTo(new[] { first, second }));
        Assert.That(list, Is.EqualTo(new[] { replacement }));
    }
}
