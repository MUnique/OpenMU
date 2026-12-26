---
title: Online accounts
sidebar_position: 6
description: See who is playing, disconnect players and stop offline sessions.
---

# Online accounts

**Navigation:** *Online accounts* — route `/logged-in`

This page answers the question "who is on my server right now?" and lets you kick
somebody.

The page has a tab for each kind of player. *Off-level players* and *Bot players*
are only shown when the plugin of the feature is active and the game servers run
in the same process as the admin panel.

![The bots which are online](/img/admin-panel/online-accounts.png)

## Players

This tab lists every account which is currently logged in:

| Column | Meaning |
|---|---|
| Login name | The account which is logged in |
| Character | The character which is played. Click it to open its page |
| Server id | The game server the account is playing on |
| Guild | The guild of the character. Click it to open its page |
| Party | The leader and the size of the party. Each party has its own color |
| Action | **Disconnect** — closes the connection of that account. **Network analyzer** — shows its traffic, if the analyzer is available |

**Disconnect** is the tool of choice for a player who is misbehaving right now.
Combine it with a ban on the [Accounts page](accounts.md) if the player should not
come back.

## Off-level players

This tab lists the **offline sessions** — players who left their character in the
game world without being connected, for example to keep a personal store open. It
additionally shows when the session started (UTC).

**Stop** ends an offline session. This removes the character from the game world,
which also closes its store.

## Bot players

This tab lists the [server-side bots](../server-features/bots.md) which are
online, with their character, guild, party and start time.

:::tip[Player counts]
The total number of connections per server is shown on the
[Servers page](servers.md), including a total over all game servers.
:::
