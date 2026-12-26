# C1 86 - ChaosMachineMixRequestExtended (by client)

## Is sent when

The player has the dialog of the chaos machine open and decided to mix (craft) the items which he put into the chaos machine dialog. It's sent instead of ChaosMachineMixRequest by clients which know crafting numbers above 255.

## Causes the following actions on the server side

Based on the type of mix and it's corresponding success rate, the mix succeeds or fails. The client gets a corresponding response with the created, changed or lost items.

## Structure

| Index | Length | Data Type | Value | Description |
|-------|--------|-----------|-------|-------------|
| 0 | 1 |   Byte   | 0xC1  | [Packet type](PacketTypes.md) |
| 1 | 1 |    Byte   |   7   | Packet header - length of the packet |
| 2 | 1 |    Byte   | 0x86  | Packet header - packet type identifier |
| 3 | 2 | ShortLittleEndian |  | MixNumber; The number of the crafting which should be executed. |
| 5 | 1 | Byte |  | SocketSlot; The 0-based slot index of the socket at which a seed sphere should be mounted or removed. May only be available for the corresponding mixes. |
| 6 | 1 | Byte | 1 | RunCount; How many times the crafting should be executed with the items of the dialog. |