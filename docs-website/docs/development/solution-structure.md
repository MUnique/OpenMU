---
title: Solution structure
sidebar_position: 2
description: What lives in which project of the OpenMU solution.
---

# Solution structure

The solution is at `src/MUnique.OpenMU.slnx`. Each project has a `Readme.md` next
to its code with the details; this page is the map.

## Servers and game logic

| Project | Contents |
|---|---|
| `Startup` | The console program which glues everything together and starts the server as a single process — see [Startup parameters](../deployment/startup-parameters.md) |
| `GameServer` | The game server: packet handlers (`MessageHandler`) and the remote views (`RemoteView`) |
| `GameLogic` | The actual game: players, items, skills, maps, attacks, quests, mini games, player actions |
| `ConnectServer` | Serves the server list and redirects clients to a game server |
| `LoginServer` | Keeps track of which account is logged in on which server |
| `ChatServer` | The chat rooms used by the in-game messenger |
| `FriendServer` | Friend lists and the messenger |
| `GuildServer` | Guilds |
| `Interfaces` | The interfaces between the subsystems, so they can run in one or many processes |
| `Dapr` | The glue for the distributed deployment |

## Foundations

| Project | Contents |
|---|---|
| `Network` | The MU Online network protocol, connections, encryption — [Readme](https://github.com/MUnique/OpenMU/blob/master/src/Network/Readme.md) |
| `Network/Packets` | The packet definitions; the packet markdown documentation is generated from their XML |
| `AttributeSystem` | The attribute/power-up system used for damage and stat calculation — [Readme](https://github.com/MUnique/OpenMU/blob/master/src/AttributeSystem/Readme.md) |
| `Pathfinding` | Pathfinding for monsters and NPCs — [Readme](https://github.com/MUnique/OpenMU/blob/master/src/Pathfinding/Readme.md) |
| `PlugIns` | The plugin infrastructure — [Readme](https://github.com/MUnique/OpenMU/blob/master/src/PlugIns/Readme.md) |
| `Annotations` / `SourceGenerators` | Attributes and source generators used across the solution |

## Data

| Project | Contents |
|---|---|
| `DataModel` | The entities and the configuration classes — this is what the admin panel edits |
| `Persistence` | The persistence abstractions (contexts, repositories) — [Readme](https://github.com/MUnique/OpenMU/blob/master/src/Persistence/Readme.md) |
| `Persistence/EntityFramework` | The EF Core + PostgreSQL implementation — [Readme](https://github.com/MUnique/OpenMU/blob/master/src/Persistence/EntityFramework/Readme.md) |
| `Persistence.Generators` | Source generators for the persistent data classes, e.g. the json converters which load the data of the EF Core implementation |
| `Persistence/Initialization` | The data initialization per game version — [Readme](https://github.com/MUnique/OpenMU/blob/master/src/Persistence/Initialization/Readme.md) |

## Web

| Project | Contents |
|---|---|
| `Web/AdminPanel` | The [admin panel](../admin-panel/overview.md) |
| `Web/Map` | The [live map](../admin-panel/live-map.md) |
| `Web/ItemEditor` | The graphical item and item storage editor |
| `Web/Shared` | Components shared by the web projects: forms, modals, the map editor, the theme and culture selectors |

## Tools

| Project | Contents |
|---|---|
| `ClientLauncher` | The launcher which starts the game client with your server's address |
| `Network/Analyzer` | The platform independent part of the network analysis: captured connections and their packet analysis — [Readme](https://github.com/MUnique/OpenMU/blob/master/src/Network/Analyzer/Readme.md) |
| `Network/Analyzer.WinForms` | The tool which captures the traffic between client and server by acting as a proxy — [Readme](https://github.com/MUnique/OpenMU/blob/master/src/Network/Analyzer.WinForms/Readme.md) |
| `ClientErrorLogDecryptor` | Decrypts the client's error logs — [Readme](https://github.com/MUnique/OpenMU/blob/master/src/ClientErrorLogDecryptor/Readme.md) |
| `SimpleModulusKeyGenerator` | Generates keys for the SimpleModulus encryption |
| `ChatServer/ExDbConnector` | Connector for the ExDB protocol — [Readme](https://github.com/MUnique/OpenMU/blob/master/src/ChatServer/ExDbConnector/Readme.md) |

## Tests

The tests are in the `tests/` folder, one project per area
(`MUnique.OpenMU.GameLogic.Benchmarks`, `MUnique.OpenMU.Network.Tests`,
`MUnique.OpenMU.Persistence.Initialization.Tests`, …). Run them with:

```bash
dotnet test
```

`dotnet test` builds before it runs the tests. If you run several test projects
or filters without changing code, build once with
`dotnet build src/MUnique.OpenMU.slnx` and add `--no-build` to the later runs,
keeping the same `-c` configuration.

Some tests need a PostgreSQL server, e.g. the ones of the database migrations.
They are skipped, unless the environment variable `OPENMU_TEST_POSTGRES` contains
the connection string of a server, with a user which may create databases and
roles. Use a disposable server for them, not the one with your game data:

```bash
docker run --rm -d --name openmu-tests -e POSTGRES_PASSWORD=admin -p 5433:5432 postgres:18
export OPENMU_TEST_POSTGRES="Host=localhost;Port=5433;Username=postgres;Password=admin;Database=postgres"
dotnet test tests/MUnique.OpenMU.Persistence.Initialization.Tests
```

The CI runs them with every push.

`MUnique.OpenMU.Server.Tests` starts the whole server like `-demo` does, on free
ports of the local machine, and plays with scripted clients over the network:
they log in, create characters, walk, chat and trade. It needs no game client.
The same tests run a second time with a PostgreSQL database, if there is a test
server (see above). Basic flows run with the clients of version 0.75, 0.95d and
0.97k, too. Use it for things which only show up when all parts work together.
If a test fails, the log of the server is in the `logs` folder next to the test
assembly.

See also
[Packet structure tests](https://github.com/MUnique/OpenMU/blob/master/docs/PacketStructureTests.md).

## This documentation

The site you are reading is built with [Docusaurus](https://docusaurus.io/) from
the `docs-website/` folder — see its
[README](https://github.com/MUnique/OpenMU/blob/master/docs-website/README.md)
for how to run it locally and how it is deployed.
