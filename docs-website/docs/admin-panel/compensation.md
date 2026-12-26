---
title: Compensation
sidebar_position: 6.7
description: Send zen, an item or coins to many characters or accounts, but never twice.
---

# Compensation

**Navigation:** *Compensation* — route `/compensation` (administrators only)

After an outage or an event, this page sends the same gift to many players at
once: zen, an item, WCoin or goblin points.

![The review of a gift for five characters](/img/admin-panel/compensation.png)

1. Enter a name for the **campaign**, e.g. "Maintenance December".
2. Choose the **gift**.
3. Paste the names of up to 1,000 characters or accounts, or insert all
   characters which are in the game. Upper and lower case don't matter, and
   duplicates are ignored.
4. **Check recipients** shows who gets the gift, and which names don't exist.
   Nothing is sent yet.
5. **Send** delivers it to exactly the recipients of the review and shows the
   result for each of them.

## Who gets the gift

* Zen and items go to the inventory of the character. With login names, it's the
  character which is in the game, otherwise the one with the most experience.
* WCoin and goblin points go to the account, once per account.
* A character in the game gets the gift from its game server right away. For an
  offline account, the saved data is changed.
* A gift can't contain more zen than an inventory can hold.
* Bots and template accounts never get a gift. They are reported as not found.

## When the gift can't be delivered directly

The inventory can be full, the character can be trading, or the player can be in
the game with another character. Then, zen and items are put into the
[inbox](../server-features/inbox.md) of the character. A letter tells the player
about it, and the player takes the gift with the chat command `/claim`. The
result shows **In the inbox** for these recipients, and they count as delivered.

![A result with gifts in the inbox](/img/admin-panel/compensation-inbox.png)

When the plugin **Claim chat command** is deactivated, such a gift fails
instead. It also fails when a server or the database isn't available. Send the
same campaign again later.

## Campaigns

The server stores each delivery **before** the gift is sent. So nobody gets the
gift of a campaign twice, no matter if you repeat it, or if a second
administrator sends it at the same time. Repeating a campaign only serves the
recipients who didn't get the gift yet. The name of a campaign can't be used for
another gift.

![The recipients of a campaign with an unclear delivery](/img/admin-panel/compensation-campaign.png)

A delivery is **unclear** when the server stopped or a game server didn't answer
in the middle of it. It isn't repeated automatically. Check whether the player
has the gift, and then choose **Has the gift** or **Allow retry**. This is
possible five minutes after the attempt. It's also unclear when the connection to
the database is lost while the delivery is prepared; nothing was sent then.

Each batch gets an entry in the [audit history](logs-and-monitoring.md).

:::note

A character in the game keeps the gift in the memory of its game server until the
next save, like everything else it earns. If the game server crashes before, the
gift is lost although the delivery is stored.

:::
