---
title: Guilds
sidebar_position: 6.5
description: Edit guild notices, members, alliances and rivalries, and disband guilds.
---

# Guilds

**Navigation:** *Guilds* — route `/guilds`

The list shows all guilds with their score, members and alliance. A click on a
guild opens its page.

![The list of the guilds](/img/admin-panel/guilds.png)

## Guild page

![The page of a guild](/img/admin-panel/guild.png)

Viewers see the guild and its members. Operators can also change it:

* **Notice** — a single line of at most 100 characters. The server stores it,
  but doesn't show it in the game yet.
* **Alliance** — add a guild by its name, which founds the alliance if there is
  none yet, or leave or dissolve the alliance. An alliance is also dissolved when
  only one guild would remain.
* **Rival** — start or end the rivalry with another guild. A guild has at most
  one rival, and it can't be a guild of the same alliance.
* **Members** — add a character by its name, change a position, or remove a
  member.
* **Make guild master** — transfer the leadership to a member. The previous
  guild master becomes a normal member.

**Disband guild** is reserved for administrators and can't be undone.

Each change is shown for review before it's applied, and gets an entry in the
[audit history](logs-and-monitoring.md).

![The review of a leadership transfer](/img/admin-panel/guild-leadership.png)

## Rules

The rules of the game apply here, too:

* A character needs level 6 to join a guild, and level 100 to lead one.
* A guild has one assistant master. The combined normal and master level of the
  guild master limits the battle masters: one, plus one for each 200 levels.
* The size of an alliance is limited by the *Maximum Alliance Size* of the game
  configuration.
* If the gens plugin requires it, new members and allied guilds have to be in
  the same gens.

## Online members

The guild server makes the changes, so it doesn't matter whether the members are
online. Players in the game get their new position immediately, and lose their
guild immediately when they are removed or the guild is disbanded.

Agents can do the same with the [MCP tools](mcp.md) `guilds_*`.
