---
title: Economy
sidebar_position: 6.6
description: The zen and jewels of all players, who has an item, and which items could have been duplicated.
---

# Economy

**Navigation:** *Economy* — route `/economy`

These reports read the database, so they include offline players. A character
which is in the game counts with the state of its last save. Accounts of bots
and templates are left out. Nothing is changed.

## Zen and jewels

![The zen and jewels of all players, and their trend](/img/admin-panel/economy.png)

- **Zen** is the money in all inventories and vaults. The money which waits in
  inboxes counts as money in inventories.
- **Jewels** count as single pieces: a packed jewel counts as 10, 20 or 30.
  Items which wait for space in the inventory or in an
  [inbox](../server-features/inbox.md) are included.
- The **trend** shows the total zen or one of the jewels. The server counts once
  a day (UTC) while the admin panel is running, so a day on which it was off has
  no value. The last value is always the shown count.

Counting reads all items, so a count is kept for up to an hour. The page shows
its time (UTC). *Refresh* counts again, unless the last count is less than five
minutes old. That limits the load of the database.

## Who has this item?

Search an item by its name, and optionally set a minimum level. The list shows
the options, the character or account, and whether the item is in the inventory,
the vault or the inbox. The highest levels come first. For stackable items, the
total number of pieces is shown as well.

## Duplicates

![Groups of identical rare items](/img/admin-panel/economy-duplicates.png)

The search looks for two things:

- **Items in more than one place**: the same item, for example, in an inventory
  and in the list of waiting items of another character. The database already
  prevents that an item is in two inventories or vaults, so this list should
  always be empty. At most 100 items are shown, each one with all of its places,
  and a note tells if there are more.
- **Identical rare items**: excellent, ancient, socket or harmony items with
  identical options, no matter if they belong to different players or to the same
  one. The item level can differ, because one of the copies could have been
  upgraded.

Identical options are a hint, not a proof. Players who got an item from the same
event or shop have identical ones as well. With few options, it's often just
chance, so raise the *minimum number of options* if there are too many results.
The options include luck and the normal option. The first 100 groups are shown,
starting with the ones with the most options.

The result is kept for five minutes, so searching again earlier shows the same
one. All items are read at the same moment. An item which is traded during the search
is therefore neither missing nor found twice.

## Incomplete reports

A warning says when some items couldn't be evaluated:

- Items which belong to no character or vault. They are remains in the database
  which no player can use.
- Items without a definition, or with an option which doesn't exist anymore,
  for example after the game configuration was changed.
