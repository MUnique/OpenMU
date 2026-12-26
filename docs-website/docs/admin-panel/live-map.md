---
title: Live map
sidebar_position: 11
description: Watch players and monsters on a map in real time and moderate from there.
---

# Live map

**Navigation:** the map icon in the [server list](servers.md), or
`/gameServer/{id}/` for the map overview of a game server.

The live map is a graphical, real-time representation of what happens on a game
map. It is implemented in WebGL (three.js) and updated through Blazor's
JavaScript interop as the server publishes events.

## Map overview of a server

Clicking the map icon of a game server opens a card per map which the server
hosts, each with its current player count. Clicking a card opens the live map of
that map.

![The maps of a game server](/img/admin-panel/live-map-overview.png)

If the server hosts no maps yet — because it is not started — the page says so.

## What you see

![The live map of the dungeon with its monsters and players](/img/admin-panel/live-map.png)

* **Players and NPCs** as objects on the terrain of the map
* **Movements** as they happen
* **Attacks and skills**, including area skill animations
* **Damage numbers** for the selected player: each hit they land shows the
  damage above the victim. The damage of their pets and summoned monsters
  counts as theirs. Critical hits are yellow, excellent hits orange, poison
  damage green and pure shield damage blue.
* **Kills** — objects disappearing when they die

Clicking an object shows its details: name, id, position and, for players, the
character level. The selected object is highlighted, and its damage numbers are
shown while it stays selected. That's also the case for the player you follow
in the player list.

## Zooming and panning

The map starts with the whole map in view. To spectate a player more closely:

1. Turn the mouse wheel (or use the touchpad) over the map to zoom in, up to
   eight times. It zooms towards the mouse cursor.
2. While zoomed in, drag the map with the right mouse button (the middle button
   works too) to move it. The map can't be dragged out of view.
3. Click the button in the top right corner of the map to reset the view.

Zooming only changes the view in the browser; the server keeps sending the same
objects. Name labels and damage numbers keep their size on the screen, so they
stay readable at every zoom level.

## The player list

Next to the map is the list of the players who are currently on it, with these
actions per player:

| Action | Effect |
|---|---|
| **Select** (click the row) | Highlights the player on the map and shows their details |
| **Disconnect** | Closes the connection of that player |
| **Temporarily ban** | Sets the account state to `TemporarilyBanned` and disconnects the player |
| **Follow** | The map view follows this player while they move; click again to stop |

This makes the live map the fastest way to deal with a player who is behaving
suspiciously: watch them, follow them, and ban them from the same screen.

:::note[Bans made here]
A temporary ban set from the live map changes the state of the account. Review
and lift it on the [Accounts page](accounts.md).
:::

## Searching monsters and players

A busy map shows hundreds of monsters. To find some of them — for example the
golden monsters of an invasion — or a specific player, use the search field above
the player list. It's the same kind of search field as on the other pages of the
admin panel:

1. Type a part of the name. The comparison ignores the case.
2. The map immediately shows only the monsters and players whose name contains
   the text.

Merchants, guards and the other NPCs are always shown. Monsters which spawn
later, and players who enter the map later, are filtered as well.

Below the search field is the list of the matching monsters and players with
their position, which is refreshed every second. Players are marked with a person
icon. Clicking a row selects the object, like a click on the map. Clear the text
to show everything again.

For example, `dragon` finds Budge Dragon, Red Dragon and Golden Dragon, and
`golden` finds the monsters of a Golden Invasion.

## Slow or lost connections

The game never waits for the browser of an admin who watches the live map. While
the connection to the browser is lost, or when the browser falls far behind, the
updates are dropped, and the map is rebuilt with the current state as soon as the
browser can keep up again. Watching a map from a slow connection therefore can't
slow down the game for the players.

## Availability

| Deployment | Live map |
|---|---|
| All-in-one (and from source) | Rendered by the admin panel itself |
| Distributed | The link leads to the reverse-proxied map application of the game server container |

## Planned

Some ideas which are not implemented yet: display of all skill animations and of
active magic effects, health status, an overview of several maps on one page, a
view of public chats, and game master actions such as dropping items or starting
automated events.
