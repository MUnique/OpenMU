---
title: Accounts
sidebar_position: 5
description: Search, create, ban and edit player accounts.
---

# Accounts

**Navigation:** *Accounts* — route `/accounts`

The account list shows all accounts ordered by login name, with their state and
e-mail address.

## Searching

The search box above the list filters by login name. The list is paged and
loaded on demand, so it stays usable with a large number of accounts.

## Creating an account

The **Create** button at the bottom opens a dialog which asks for the login name,
the password and (optionally) an e-mail address. The password is hashed by the
server — you never store it in plain text.

This is mainly useful for creating a game master account or a test account on a
server which does not offer registration.

## Account states

The state of an account decides how it is treated when it logs in:

| State | Meaning |
|---|---|
| `Normal` | A normal player account |
| `Spectator` | Invisible to players and monsters |
| `GameMaster` | A game master account — this is what unlocks the game master [chat commands](chat-commands.md) |
| `GameMasterInvisible` | Game master, invisible to players and monsters |
| `Banned` | Permanently banned; the account cannot log in |
| `TemporarilyBanned` | Banned until the end of the ban, or until somebody lifts it when it has no end |

## Banning a player

**Ban** at the bottom of the edit page of an account opens its ban page. Choose
a **duration** — 1, 6 or 24 hours, 3, 7 or 30 days, a custom end (in UTC) or
**permanent** — enter the **reason** and confirm. A player who is online or
offline leveling gets disconnected first, so the ban can't be overwritten by the
running game session.

![Ban page of an account](/img/admin-panel/account-ban.png)

A temporary ban ends on its own: the first login after its end succeeds and sets
the state back to `Normal`. **Unban** lifts a ban earlier; it needs a reason,
too.

The ban page and the edit page of the account show the end, the reason and who
banned the account. **Banned accounts** above the account list shows all bans:
first the temporary ones by their end, then the permanent ones.

![Banned accounts](/img/admin-panel/banned-accounts.png)

Bans by the chat commands `/banacc` and `/banchar` and by the speed hack
detection have no end. They also record who issued them.

## Editing an account

**Edit** opens the generic edit page of the account. From there you reach
everything that belongs to it: the characters with their stats, inventory and
skills, the vault, and the account's settings.

The item editor of a worn item has **Time-limited** and **Expires at (UTC)**: a
time-limited item stops working at that time, like a pet rented in the cash shop
(see [time-limited items](../server-features/cash-shop.md#time-limited-items)).
Switching it on lets the item expire in one day. An item which can't be dropped
or sold to an NPC once it expired can't be made time-limited, because the player
couldn't get rid of it.

:::warning[Technical view]
This is the [generic edit page](game-configuration.md#the-generic-edit-pages),
i.e. a direct view of the data model. It is powerful and it is easy to create
inconsistent data with it.
:::

### Accounts which are online

A game server keeps the account of a player in memory and saves it as a whole,
so it would overwrite changes of the saved data without a warning. That's why
the edit pages of an account and its characters show who holds the account:

![An offline account can be edited](/img/admin-panel/account-offline.png)

* **Offline** — the account can be edited. While your changes are being saved,
  the player can't log in.
* **Online** or **offline leveling** — the form is locked. **Disconnect** sends
  the player out of the game, and then loads the data which the game server
  saved.
* **Not available** — somebody else is saving the account at this moment, or its
  login state is unknown. In a distributed deployment, a new account has to log
  in once before it can be edited.

If the player was in the game between opening the page and saving, nothing is
saved. **Reload** the page and repeat your changes on the current data. Every
saved edit appears in the audit history as `accounts_edit`.

### Creating a character

**Create** below the characters of an account asks only for the **name** and the
**character class**. The character is then set up with the same data as one which
a player creates in the game:

* it gets the stat attributes of its class (level, strength, agility, …) with
  their start values,
* it starts on the home map of its class, at a random spawn position,
* it gets an inventory and the default key configuration,
* it takes the first free character slot of the account,
* the active *Character created* [plugins](plugins.md) run, which give it e.g.
  the initial items and skills of its class, like a weapon or the arrows of an
  elf. These are the same plugins with the same configuration as in the game,
  so deactivating one on the plugins page affects both. The items can be
  [configured](plugins.md#initial-items).

The name has to match the **character name regex** of the
[game configuration](game-configuration.md). The admin panel can create
characters of every class, including the ones which can't be created in the game
(e.g. a second class or a locked class). An account which already has the
maximum number of characters can't get another one.

Everything else, e.g. the level, the stats or more items, can be edited on the
edit page of the character afterwards.

### Editing skills and the master skill tree

The **Learned Skills** of a character are split into two parts:

* The **regular skills** are listed with a **Remove** button each. **Add Skill**
  offers the skills which the character class can learn.
* The **master skill tree** looks like the one in the game: one column per master
  skill root and one row per rank. Enter the level of a master skill in its
  field — `0` removes it. A level is limited to the range the skill allows.

Below each master skill name you see the skills it requires (`↑`). Like in the
game, a master skill needs its required skills and a skill of the previous rank
at level 10 or higher. A required skill which the character's class can't learn
is ignored, so one master skill can be shared by several classes even when only
one of them needs the prerequisite. Skills whose requirements are not met yet
are dimmed; a skill which has a level although its requirements are not met gets
a red dashed border. The admin panel doesn't prevent this, so you can fix
inconsistent data in any order.

Changing a level by hand does not change the character's **Master Level Up
Points**. **Reset Master Skill Tree** removes all master skills after a
confirmation and adds the spent points (the sum of all master skill levels) back
to the master level up points, so the player can distribute them again.

All changes are stored when you save the page.

### Granting cash shop coins

**Coins** at the bottom of the edit page of an account opens its [cash shop](../server-features/cash-shop.md)
coins: the balances of **WCoin (C)**, **WCoin (P)** and **Goblin Points**, and the
latest grants. Below the balances you grant coins to the account; a negative
amount takes coins again, but never below zero. It needs the administrator role.
API keys with the cash shop role grant coins through the
[API](authentication.md#granting-cash-shop-coins) instead.

A grant doesn't change the balance right away, it's *pending* until the game
server applies it — the next time the player opens the cash shop, even when the
player is online. That's why the balances can't be edited directly: the game
server keeps the account of an online player in memory and would overwrite such a
change.

### Granting attributes for a limited time (e.g. VIP)

The **Attribute Grants** of an account add a value to an attribute, optionally
until a point in time (**Valid Until**, in UTC; empty means forever). Use them
for things like a VIP status which a player bought for 30 days:

* While a grant is valid, its value is added to the attribute of every character
  of the account. If the attribute is used by the
  [game configuration](game-configuration.md), e.g. as an experience or drop
  bonus, the bonus applies. Several grants of the same attribute add up.
* Grants count for the
  [join requirements](servers.md#restricting-who-can-join-a-game-server) of game
  servers, e.g. of a VIP server.
* When a grant expires while the character is in the game, its value is removed
  at that moment.

To extend a VIP status, set a later **Valid Until**. The grants can only be
changed while the player is [offline](#accounts-which-are-online).

The **Attributes** of the account, in contrast, are permanent values and
can't expire.

### Changing a password

Passwords are stored as a hash, so they cannot be read back. To give a player a
new password, use the account edit page and set a new password there.

## Deleting accounts

Accounts can be deleted from the generic edit page. Consider banning instead —
a banned account keeps the character names reserved and keeps the history of what
happened on your server.
