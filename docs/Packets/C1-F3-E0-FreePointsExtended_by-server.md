# C1 F3 E0 - FreePointsExtended (by server)

## Is sent when

The available level up points are updated.

## Causes the following actions on the client side

The full point balance is displayed by the client.

## Structure

| Index | Length | Data Type | Value | Description |
|-------|--------|-----------|-------|-------------|
| 0 | 1 |   Byte   | 0xC1  | [Packet type](PacketTypes.md) |
| 1 | 1 |    Byte   |   8   | Packet header - length of the packet |
| 2 | 1 |    Byte   | 0xF3  | Packet header - packet type identifier |
| 3 | 1 |    Byte   | 0xE0  | Packet header - sub packet type identifier |
| 4 | 4 | IntegerLittleEndian |  | LevelUpPoints |