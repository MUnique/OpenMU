// <copyright file="AppearanceSerializerTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Moq;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameServer.RemoteView;

/// <summary>
/// Tests the <see cref="AppearanceSerializer"/>.
/// </summary>
[TestFixture]
public class AppearanceSerializerTest
{
    /// <summary>
    /// Tests if a new (naked) dark knight with small axe would be serialized correctly.
    /// </summary>
    [Test]
    public void NewDarkKnightWithSmallAxe()
    {
        var serializer = new AppearanceSerializer();
        var appearanceData = new Mock<IAppearanceData>();
        appearanceData.Setup(a => a.CharacterClass).Returns(new CharacterClass { Number = 0x20 >> 3 }); // Dark Knight;
        appearanceData.Setup(a => a.EquippedItems).Returns(this.GetSmallAxeEquipped());
        var data = new byte[serializer.NeededSpace];
        serializer.WriteAppearanceData(data, appearanceData.Object, false);
        var expected = new byte[] { 0x20, 0x00, 0xFF, 0xFF, 0xFF, 0xF3, 0x00, 0x00, 0x00, 0xF8, 0x00, 0x00, 0x20, 0xFF, 0xFF, 0xFF, 0x00, 0x00 };
        Assert.That(data, Is.EquivalentTo(expected));
    }

    /// <summary>
    /// Tests that the 0.95 serializer writes items with a number above 15, like the armors of the second classes and the Celestial Bow.
    /// </summary>
    [Test]
    public void ItemNumbersAbove15AreWrittenFor095()
    {
        var serializer = new AppearanceSerializer095();
        var appearanceData = new Mock<IAppearanceData>();
        appearanceData.Setup(a => a.CharacterClass).Returns(new CharacterClass { Number = 0x50 >> 3 }); // Muse Elf
        appearanceData.Setup(a => a.EquippedItems).Returns(
        [
            CreateItemAppearance(InventoryConstants.LeftHandSlot, 4, 17),
            CreateItemAppearance(InventoryConstants.ArmorSlot, 8, 18),
        ]);
        var data = new byte[serializer.NeededSpace];
        serializer.WriteAppearanceData(data, appearanceData.Object, false);

        Assert.That(data[1], Is.EqualTo((4 << 5) | 17), "left hand");
        Assert.That(data[3] & 0x0F, Is.EqualTo(18 & 0x0F), "armor, lower bits");
        Assert.That(data[9] & 0x40, Is.EqualTo(0x40), "armor, fifth bit");
    }

    private static ItemAppearance CreateItemAppearance(byte itemSlot, byte group, short number)
    {
        var appearance = new Mock<ItemAppearance> { CallBase = true };
        appearance.Setup(a => a.VisibleOptions).Returns(new List<ItemOptionType>());
        appearance.Object.ItemSlot = itemSlot;
        appearance.Object.Definition = new ItemDefinition { Group = group, Number = number };
        return appearance.Object;
    }

    private IEnumerable<ItemAppearance> GetSmallAxeEquipped()
    {
        yield return new ItemAppearance { Definition = new ItemDefinition { Group = 1 } };
    }
}