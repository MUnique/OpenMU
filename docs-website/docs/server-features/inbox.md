---
title: Inbox
sidebar_label: Inbox
sidebar_position: 7
description: Gifts which a character can't get right away wait in its inbox, until the player takes them with /claim.
---

Each character has an inbox for items and Zen which were sent to it. They stay
there until the player takes them, so the inventory doesn't need space when they
are sent, and it doesn't matter if the character is in the game.

At the moment, only the [compensation page](../admin-panel/compensation.md) of
the admin panel uses it, when a gift can't be put into the inventory right away.

## The letter

A letter announces each entry. Its subject starts with the number of the entry,
e.g. *#3 Gift: Maintenance December*. The text contains the reason, the items
with their options, the Zen, and the command to take them. It's written in the
language of the player's account.

A character in the game gets the letter immediately, otherwise it's there at the
next login. The letter is only a message: deleting it doesn't delete the gift.

## Taking the gifts

| Command | Effect |
|---|---|
| `/claim` | Lists what waits in the inbox, e.g. *#3 Dragon Armor +13 +Luck, from Admin* |
| `/claim 3` | Moves entry #3 to the inventory |
| `/claim all` | Moves everything to the inventory |

* What doesn't fit stays in the inbox and keeps its number. This also applies to
  Zen over the limit of the inventory.
* It only works while no window like a trade, a merchant or the vault is open.
* The numbers are counted per character and never used again. So an old letter
  can't point to a newer gift.
* Players only see and take the gifts of the character which they are playing.

The command is a plugin, **Claim chat command**. Its setting **Listed gifts**
limits how many gifts `/claim` lists, by default 10. When it's deactivated,
players can't take anything, and the compensation page doesn't put new gifts
into inboxes. What's there already is kept.

## Deleting a character

A character can't be deleted by the player while gifts wait in its inbox. The
player is asked to take them first. When an administrator deletes an account,
the inboxes of its characters are deleted, too.
