# C1 88 - ItemCraftingPreviewExtended (by server)

## Is sent when

After the items of the crafting dialog changed, e.g. at the chaos machine.

## Causes the following actions on the client side

The game client shows the success rate and the price of the crafting which matches the items, as they are calculated by the server, instead of calculating them by itself.

## Structure

| Index | Length | Data Type | Value | Description |
|-------|--------|-----------|-------|-------------|
| 0 | 1 |   Byte   | 0xC1  | [Packet type](PacketTypes.md) |
| 1 | 1 |    Byte   |   15   | Packet header - length of the packet |
| 2 | 1 |    Byte   | 0x88  | Packet header - packet type identifier |
| 3 | 1 | Byte |  | MixType; The number of the crafting which matches the items, which is also sent by the client to execute it. 0, if the items don't match any crafting, or if its number is above 255 (see MixNumber). |
| 4 | 1 | Byte |  | SuccessRate; The lowest success rate in percent of the runs, including the crafting bonus of the character. |
| 8 | 4 | IntegerLittleEndian |  | Price; The price in zen of all runs, without the tax of the chaos machine. |
| 12 | 2 | ShortLittleEndian |  | MixNumber; The 16-bit number of the crafting which matches the items. 0, if the items don't match any crafting. |
| 14 | 1 | Byte |  | RunCount; How many times the crafting can be executed with the items. The price is the one of all runs. 0, if the items don't match any crafting. |