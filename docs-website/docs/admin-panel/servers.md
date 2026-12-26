---
title: Servers
sidebar_position: 4
description: Start and stop the sub-servers, add game and connect servers, send global messages.
---

# Servers

**Navigation:** *Servers* — route `/servers`

This page lists every sub-server of your OpenMU installation — connect servers,
game servers and the chat server — and is where you start and stop them.

## The server list

![The list of the servers](/img/admin-panel/servers.png)

| Column | Meaning |
|---|---|
| (icon) | For game servers: a link which opens the [live map](live-map.md) of that server |
| Server name | The description of the server. Clicking it opens the server's configuration |
| Player count | Current connections / maximum connections (`∞` when unlimited). For game servers, these are the logged in players and the *Maximum Players* of the server configuration |
| Current state | `Stopped`, `Starting`, `Started`, `Stopping`, … |
| Action | Start, stop and remove buttons. Game servers have a menu with [more actions](#maintaining-a-single-game-server) |

The footer of the table shows the **total** number of online players over all
game servers.

A game server counts a player once it has logged in, until it disconnects.
Clients which are still at the login screen don't take a place, so they can't
fill up the server. When all places are taken, a login is refused with the
"server is full" message, and the game server logs that at the *Information*
level. The server list of the clients shows the same number as the load of the
server.

Clients which didn't log in yet are limited to the same number: when as many
connections wait for their login as players may log in, the game server refuses
further connections right away, and logs that at the *Information* level, too.
This way, connections which never log in can't use up the memory of the server.
To disconnect clients which stay at the login screen for too long, activate the
*Login Timeout* [plugin](plugins.md); it's disabled by default, and its timeout
can be configured.

### Starting and stopping

* ▶ **Start** — starts the TCP listener of that server. Players can connect from
  this moment.
* ⏸ **Stop** — stops the listener and disconnects the players of this server.
  For a game server, you see a review with the number of its players first.

A freshly installed server does not start its listeners automatically. On a
minimal setup, start **both connect servers and at least one game server**;
otherwise the client cannot even reach the server selection.

:::tip[Start the listeners automatically]
Enable *Auto Start* in the [System configuration](game-configuration.md#system),
or use the `-autostart`
[start parameter](../deployment/startup-parameters.md). In a distributed
deployment the listeners always start automatically.
:::

### Maintaining a single game server

The **…** menu of a game server has actions which only affect this one. The
players on the other game servers continue to play.

![The menu of a game server](/img/admin-panel/servers-channel-menu.png)

| Action | What it does | Disconnects players |
|---|---|---|
| Restart | Stops the game server and starts it again with the configuration it has already loaded | Yes |
| Reload configuration | Replaces the game server by a new one which uses the saved configuration | Yes |
| Reload drop rules | Applies the saved drop groups, which maps, monsters and items use them, and the drop levels of the items | No |
| Pause logins | Refuses new logins. The clients get the "server is full" message. Players who are logged in can continue to play | No |

Each action shows a review first and is recorded in the
[audit history](logs-and-monitoring.md#audit-history). If somebody is online, the review shows how many
players and offline leveling characters are disconnected when you apply it.

To disconnect as few players as possible, pause the logins, wait until the game
server is empty, and restart or reload it then. Logins are allowed again as soon
as the game server is started.

When the configuration can't be loaded, the game server continues to run as
before.

:::note[Game servers which share their configuration]
In the all-in-one deployment, the game servers share the loaded configuration
until you reload the one of a single game server. So when you reload the drop
rules, the other game servers which still share it get them as well. In a
distributed deployment, only the selected game server gets them.

Players can enter a map which is only hosted by another game server, e.g. for an
event. That's not possible between game servers with a different configuration,
so reload and restart all game servers later if you use such maps.

In a distributed deployment, *Reload configuration* ends the process of the game
server. Its container needs a restart policy, so that it's started again. That's
why it's refused there while the game server is stopped.
:::

### Removing a server

Game servers and connect servers can be removed with the 🗑 button, which is
only enabled while the server is stopped. You are asked to confirm, and then both
the running instance **and its configuration** are deleted.

### Reload configuration and restart all game servers

The button at the bottom of the table reloads the game configuration from the
database and restarts all game servers with it. Use it after you changed
configuration data (rates, drops, monsters) and want it to take effect without
restarting the whole process.

:::warning[This disconnects the players]
Restarting the game servers disconnects everyone who is playing on them, so you
are asked to confirm it. To reload just one of them, see
[Maintaining a single game server](#maintaining-a-single-game-server).
:::

## Editing a server

Clicking the name of a server opens its configuration:

* **Game server** → the generic edit page of its `GameServerDefinition`:
  experience rate, PvP, the game maps it hosts, its endpoints (port and expected
  client), the maximum number of players, the
  [join requirements](#restricting-who-can-join-a-game-server), and so on.
* **Connect server** → the connect server configuration: the client it serves,
  its port, timeouts, the maximum number of connections, and the limits which
  protect it against connection floods.
* **Chat server** → its endpoints and settings.

### Restricting who can join a game server

The **Join Requirements** of a game server restrict it to accounts which have a
certain attribute, e.g. a *VIP* or *Gold* server. Each requirement names an
attribute and its minimum value. Without requirements, every account can join.

The requirements are checked when the player logs in, before a character is
selected. That's why only the attributes of the **account** count: its permanent
**Attributes** and its valid **Attribute Grants** (see
[Accounts](accounts.md#granting-attributes-for-a-limited-time-eg-vip)). Attributes
of characters, like the level, don't count.

* An account which never had the attribute gets the message that there is no
  payment information.
* An account whose grant of the attribute has expired gets the message that its
  subscription term is over.
* Game master accounts can join every game server.

The connect server still lists the server for everyone; the check happens when
the player logs in. A player who is already in the game stays on the server when
the grant expires, but can't log in there again. Like the experience rate, the
requirements are loaded when the game server starts.

## Adding a server

### Add a game server

The **+ Game server** button opens a small form:

| Field | Meaning |
|---|---|
| Server id | The numeric id of the new server. It must be unique. |
| Description | The name shown in the panel |
| Experience rate | The experience multiplier of this server |
| PvP enabled | Whether players can attack each other on this server. When it's disabled, monsters still attack, and duels, guild wars, the castle siege, battle zones and events with player fights (e.g. Chaos Castle) still work |
| Server configuration | Which `GameServerConfiguration` to use — this defines the maps the server hosts |
| Client | The `GameClientDefinition` which is expected to connect |
| Network port | The TCP port of the listener, e.g. 45907 |

After saving, the new server appears in the list, stopped, and can be started
right away.

### Share a map between game servers

A map can be shared by several game servers, so that their players meet on the
same map — for example for an event which takes place for all of them at once.
A map is shared when only some game servers host it:

1. Give the game servers which should **not** host the map a server configuration
   whose maps don't include it.
2. Keep the map in the server configuration of the game server which should host
   it.

A player whose game server doesn't host the map then enters it on a game server
which does. When several game servers host it, the one with the lowest server id
is used. The player stays connected to its own game server: the game client
doesn't reconnect, and the player still counts towards its own game server.

When the hosting game server is stopped, its guests are warped to their safezone.
When no started game server hosts the map, players are warped to the home map of
their character class instead.

:::note[Only in the all-in-one deployment]
Sharing maps currently only works when all game servers run in the same process.
In a distributed deployment, the game client would have to switch to the hosting
game server, which is not supported yet.
:::

### Add a connect server

The **+ Connect server** button asks for the server id, a description, the
expected client and the network port. A connect server serves the server list to
the game client and then redirects it to the chosen game server.

:::note[Open the port]
A new listener only helps if the port is reachable — open it in your firewall and
forward it in your router or docker compose file. See [Ports](../reference/ports.md).
:::

## Global messages

The card at the top of the page sends a message to the players.

1. Type the text.
2. Choose the message type:
   * *Golden (center)*: the golden message in the centre of the screen, like
     `/goldnotice`.
   * *Blue (system)*: a blue system message in the chat.
   * *Slide (top band)*: a notice which scrolls once through the band at the
     top of the screen, like `/slidenotice`. Clients older than season 1 don't
     have this band and get the golden message instead.
3. Choose the target: *All game servers*, or one specific started game server.
4. Click **Send**.

Only started game servers can be targeted. If the target stopped in the meantime,
the panel keeps your text so you can pick another target and retry.

:::note[Not available in every deployment]
The global message card is only shown when the panel runs in the same process as
the game servers, i.e. in the all-in-one deployment.
:::
