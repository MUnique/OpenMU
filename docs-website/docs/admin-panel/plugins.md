---
title: Plugins
sidebar_position: 8
description: Activate, deactivate and configure the plugins which implement the game features.
---

# Plugins

**Navigation:** *Plugins and commands → Plugins* — route `/plugins`

Large parts of OpenMU are implemented as plugins: packet handlers, view plugins,
chat commands, periodic tasks, item crafting, quest logic, and much more. Each
plugin implements an **extension point** (a plugin interface), and the server
picks the plugins which are active for the client version it is serving.

This page has three tabs: **Plugins** for the list, **Plugin data** for
installed data sources, and **Orphaned** for data and rows whose plugin is no
longer present. The Plugins tab is shown first.

## Plugins tab

### The list

![The list of the plugins](/img/admin-panel/plugins.png)

| Column | Meaning |
|---|---|
| Extension point | The interface this plugin implements. Hover for its description. |
| Plugin name / Help | The display name. Hover over the name or expand Help to read the description. |
| Plugin type | The .NET type. Hover for its type id (a GUID). |
| Action | Activate/Deactivate and, if the plugin has one, its configuration |

Above the list you can filter by extension point, by name or description, and by
type. The name search highlights matching words in the expanded help text.

## Activating and deactivating

**Deactivate** disables a plugin, **Activate** enables it again. This is how you

* switch off a feature you do not want on your server,
* replace a built-in behaviour by your own plugin: deactivate the original,
  activate your extended or modified version.

:::warning[Deactivate carefully]
Many plugins are not optional features but the implementation of a game
mechanic — a packet handler or a view plugin. Deactivating one can make the
client behave strangely or disconnect. If in doubt, note the type name before you
change anything, so you can turn it back on.
:::

## Plugin configuration

Plugins with their own configuration have a ⚙ button which opens it. The
configuration is stored per plugin and, where applicable, per client version, so
the same plugin can behave differently for different clients.

The custom plugin configuration can also contain a *custom plugin source*, which
is how a plugin can be adapted without rebuilding the server.

## Plugin data tab

Some feature plugins own configuration data, for example a merchant with its
shop items and spawn. Their plugins declare a data source which creates missing
rows, adopts rows of existing databases by their natural key, and never
overwrites values on install.

The **Plugin data** tab shows each installed data source with its data
version and the number of owned rows by entity type.
**Reset to defaults** applies the defaults to the owned rows, keeps their
identifiers, and resets the settings of the plugin to their defaults. It also
removes extra rows from collections which belong to a row owned by the plugin,
for example an extra item in its merchant shop. It keeps rows which another
plugin owns. Extra rows in collections of core rows, such as the spawns of a
map, are kept because those collections may also contain data of other plugins
or of the server owner. There is no delete button for installed plugin data,
because a later install creates new rows with new identifiers and gives the old
rows no way back. When the data of a removed plugin is deleted, rows which the
plugin adopted from an existing database are kept; only the rows it created are
deleted.

Activating a plugin installs its missing data in the same save as the
activation, including the data of plugins it depends on. Deactivating it keeps
the data. After activating a plugin or resetting or deleting plugin data, the
page shows a restart hint; restart the game servers to apply the changes to
running servers.

## Orphaned tab

The **Orphaned** tab lists data and rows whose plugin is no longer present:

* registry entries of removed plugins with their row counts, which can be
deleted (blocked when another installed plugin depends on the data, with the
dependent named),
* plugin configurations which belong to no loaded plugin type,
* configuration updates of removed update plugins.

## Periodic event server scope

Periodic tasks — invasions, Happy Hour, Blood Castle, Devil Square and the
like — run on every game server by default, each with its own copy of the
event. Their configuration has an **Active on servers** list: leave it empty
to keep the default, or tick selected servers to run the event only there.
Restricting an open-world event to selected servers keeps it contested —
players can't clear it on one server and farm it again on another, and a
no-PvP server doesn't become a risk-free farm.

A few semantics worth knowing:

* A forced start (game master command or admin action) starts the event on the
  server where it was requested — every game server runs its own copy, so a
  force never crosses servers. A game master on an excluded server only gets a
  note that the event isn't available there; nothing starts.
* Removing a server from the list stops new runs there, but a running event
  always finishes and cleans up. Open mini-game lobbies stay joinable until
  they end.
* An explicit selection pins today's servers: servers added later don't run
  the event until ticked. Leave the list empty to include future servers.
  Make sure the event server has headroom (`MaximumPlayers`) for players
  coming over from other servers.

## When do changes take effect?

Activation state is stored in the configuration. Depending on the extension
point, the change is picked up by the running server or requires a reload — use
**Reload configuration and restart all game servers** on the
[Servers page](servers.md) if you don't see an effect.

## Feature plugins

Some plugins are not a single mechanic but a whole feature with its own
configuration, grouped in the *Feature Plugins* extension point. They are
documented separately:

* [Server-side AI bots](../server-features/bots.md)

## Game event publisher

The *Game Event Publisher* plugin publishes notable events of the game to the
whole server, so that external systems can react on them, for example a Discord
integration (see [Discord](../server-features/discord.md)). It's
disabled by default; activate it when such a system is connected.

It publishes:

* the opening, start and end of mini games, like Blood Castle, with the winner,
* the start and end of invasions, with the invaded maps,
* the state changes of the castle siege, with the owner of the castle,
* excellent and ancient items which are dropped by monsters,
* the kills of boss monsters,
* characters which reach a level or master level milestone,
* global notices which game masters send with the `!` chat prefix.

Each kind of event can be switched off in the plugin configuration. There you
also define which monsters are bosses, by their monster numbers (e.g. 275 for
Kundun), and which levels and master levels are milestones (by default, level
400).

## Game event webhook

The *Game Event Webhook* plugin forwards the events of the *Game Event
Publisher* (which has to be active, too) as JSON to a URL of your choice, for
example to a news feed on the server's website. It's disabled by default.

In its configuration you set:

* the **URL**, e.g. `https://example.com/api/realm-events`. Use HTTPS when the
  receiver runs on another machine.
* the **secret**, which the receiver knows too. Nothing is sent without one.
* which kinds of events are forwarded: boss kills, level milestones, item drops,
  mini game results (and, off by default, their openings and starts),
  invasions, castle siege state changes and global notices.
* for item drops, the item names to forward (all, when the list is empty) and
  the minimum item level.

Chat messages, letters, logins and account links are never forwarded.

Each event is posted on its own:

```http
POST <URL>
Content-Type: application/json
X-OpenMU-Timestamp: 1763380800
X-OpenMU-Signature: sha256=<hex>

{"id":"<guid>","event":{"$type":"BossKilledEvent","killerName":"…","monsterName":"…","mapName":"…","serverId":0,"timestampUtc":"…"}}
```

The signature is the HMAC-SHA256, with the secret as key, of the timestamp, a
dot and the body. The receiver should compute it the same way, compare it in
constant time, and refuse requests whose timestamp is more than a few minutes
off. The `id` stays the same when a post is retried, so the receiver can drop
duplicates.

The game never waits for the receiver: events wait in a queue of up to 1000,
and when it's full the oldest one is dropped. A failed post is retried up to
five times, with a doubling delay from 2 seconds; a refusal (a 4xx answer other
than 408 or 429) is not retried.

The plugin runs where the game events are received: in the all-in-one server,
or in the host of the Discord integration in the distributed deployment, which
has to run for it, even without a Discord bot.

## Discord integration of the client

The feature plugin *Discord integration of the client* tells game clients which
ask for it how the server is connected to Discord: the invite link, the Discord
application of the Rich Presence, the link of the account and which chats are
mirrored. It also lets players link their account from the client, and sends
them the messages written in Discord as such. See
[Discord](../server-features/discord.md#the-game-client).

## Server announcements

The *Server announcements* plugin shows a list of announcements to all players,
one after another, so that a game master doesn't have to type recurring ones
like rule reminders or a link to the community. It's disabled by default.

Its configuration has:

* the *Interval* between one announcement and the next (at least 10 seconds),
* the *Announcements*, each with its text and its message type, e.g. the golden
  message in the centre of the screen or a blue system message.

The announcements are shown in their order; after the last one, it starts over
with the first one. Each game server has its own rotation. The text can be translated:
players see the translation for their language, if there is one.

## Client serial check

The feature plugin *Client serial check* refuses the login of game clients
which don't send the serial of your current client release. Players with an
outdated client then see that a new version of the game is required (login
result *wrong version*), so they have to update before they can play. It's
disabled by default.

When enabled, the plugin compares the serial sent at login against the
serial of the game client definition configured for that endpoint. Endpoints
for different client versions can therefore accept different serials on the
same game server. An endpoint without a configured serial does not enforce
a serial check. If a serial is configured, it must be exactly 16 bytes and
is compared byte for byte; punctuation is allowed. A nonempty invalid serial
or a mismatch results in *wrong version*. Verify the endpoints that should
enforce the check before enabling it.

To require an update, set the serial on the corresponding client definition
when publishing the new client release. The check applies to both password
and ticket login.

## Initial items

The *Initial items* plugin puts items into the inventory of every new character.
By default, these are the weapons, shields and arrows of the classes which start
with some, and the *Rings of Warrior* which every character gets, as far as they
exist in the game version. Its ⚙ button opens a page with the list of the items,
where they can be added, edited, duplicated, reordered and removed.

![The items of new characters](/img/admin-panel/initial-items.png)

| Field | Meaning |
|---|---|
| Character class | The class which gets the item. Empty means every class. |
| Slot | The inventory slot; 0 to 11 are the equipment slots. Empty means the first free place, after the items with a slot were added. |
| Durability | The durability, or the quantity of stackable items. 0 uses the default of the item. |
| Duration | How long the item is usable after the character was created. 0 means that it doesn't expire. |

An item whose slot is occupied, which finds no free place, or whose options
don't fit to it is skipped and logged. The initial **skills** of the classes are
separate plugins.

Older versions had one plugin per initial item. The update *Move initial items
into the plug-in configuration* replaces them: it adds the items of the active
ones to the list and keeps the items which are already configured.

## Jewels and refine stones

The handlers which upgrade an item option — the *Jewel of Life*, the *Jewel of
Harmony* and the refine stones — share one configuration type, so their
behaviour can be changed without a rebuild. Each of them has its own default
values; the configuration contains:

| Field | Meaning |
|---|---|
| Option type | The item option type which is upgraded: the normal item option for the Jewel of Life, the harmony option for the Harmony jewel and the refine stones. |
| Adds the option | Whether an item without the option can get it by consuming the source item. |
| Increases the option | Whether the level of an existing option can be increased. |
| Success chance | The chance between 0 and 1 that an attempt succeeds. The Jewel of Life uses `0.5`. |
| Behaviour on failure | `None` keeps the option level as it is, `SetOptionToBaseLevel` resets it to its lowest level, and `RemoveOption` removes the option. |
| Boost option type | An option of the target item which increases the success chance, e.g. luck. |
| Success chance boost | The additional chance when the target item has the boost option. |

The value is not limited by the game client: it doesn't display a success chance
for these jewels, so a server owner can use any value between 0 and 1.

## Writing your own plugin

Implementing a plugin is documented next to the code, in the
[MUnique.OpenMU.PlugIns readme](https://github.com/MUnique/OpenMU/blob/master/src/PlugIns/Readme.md).

## Auto Reset

The optional **Auto Reset** feature lets regular players opt in to automatic
character resets, without moving home or leaving the game. It is disabled by
default. The standard **Reset** feature remains the source of the required level
(including level tiers), Zen and item costs, point rewards, reset limit, and
stat-reset policy. Existing bots use their own reset behavior.

### Configure the feature

1. Back up the database and try the change on a test server.
2. In **Plugins**, enable and configure the existing **Reset** feature. Set the
   required level or level tiers, costs, point rewards and reset limit as desired.
   Set the post-reset level below the required level and turn off **Move home**
   and **Log out**. Automatic resetting does not support these two options.
3. Enable **Auto Reset** under Feature Plugins. Its retry interval defaults to
   60 seconds (clamped to 10–3600 seconds). Enable offline reset only if you want
   a player who explicitly opted in to continue resetting with offline leveling.
4. Make sure the **Auto Reset command** and **Auto Reset checks** plugins are active.
   A character does not reset automatically until the player opts in.

### Player commands

| Command | Effect |
| --- | --- |
| /autoreset on | Keep resetting whenever eligible, until the configured reset limit. |
| /autoreset on 20 | Stop when the total reset count reaches 20, not 20 additional resets. |
| /autoreset status | Show the current plan. |
| /autoreset off or /autoreset master | Stop automation, e.g. to train master levels. |
| /autoreset preset 400 300 100 200 | Allocate 1,000 earned points after each successful reset (STR, AGI, VIT, ENE). |
| /autoreset preset 400 300 100 200 100 | Add an optional leadership allocation, for a class that supports it. |
| /autoreset preset | Show the allocation. |
| /autoreset preset clear | Remove the allocation. |

Preset values are **increments above the class's initial base attributes**, not
absolute attribute totals. A preset requires **Reset stats** and **Replace
points per reset** to be enabled, and must fit within the reward pool and attribute
limits for the next reset; remaining points are left unallocated. A preset is also
applied on a manual reset while the feature is enabled. New level-up points and
master progress are unchanged. Turning off automation does not clear the preset.

Insufficient costs are retried only after the configured delay. Automation does
not run during NPC dialogs, trading, mini-games, duels, while the character is
dead, or in other non-world states. It resumes when eligible again. If persistence
fails after a reset may have changed fees or stats, automation stops and marks
the plan as pending rather than automatically trying to pay again. The client
is still updated with level and base stats to reflect the completed in-memory
reset. The extended client's reset count is refreshed when re-entering the
game, not by resending the world-entry packet mid-game. A subsequent
successful progress save (including a periodic save) clears the pending flag;
automation stays off until explicitly enabled again. Check the server log and
actual character state before retrying. A validation failure before any change
does not require save reconciliation.

Plans and presets are process-local, not database fields. They may be lost after
a server restart or switching server processes. Recheck the status after
reconnecting. No database migration is required. Disabling the Auto Reset feature
restores standard manual reset behavior without altering the native Reset
configuration. The feature has no dependency on a custom resource bank.
