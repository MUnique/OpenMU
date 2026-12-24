---
title: Item drops
sidebar_position: 7.5
description: Configure all item drops on one page — drop groups of maps, monsters and boxes, and the drop chances per monster.
---

# Item drops

**Navigation:** *Configuration → Item drops* — route `/edit-item-drops`

Drops are spread over many places of the configuration: drop item groups on maps
and monsters, the drops of boxes on the item definitions, the drop levels of the
items, the option chances and a few general settings. This page brings all of
them together, so you don't have to walk through the
[generic edit pages](game-configuration.md#the-generic-edit-pages).

Each part of the page is a section which can be expanded and collapsed. The
search box at the top filters all sections at once — by the name of a map,
monster, item or drop group. **Save changes** and **Discard changes** are at the
top and at the bottom of the page; if you try to leave the page with unsaved
changes, you are asked to confirm.

When you save changed drop groups, you first see everything they affect: the
monsters, maps, boxes, quests and events which use them. Many groups are shared
by several maps, so a change for one map can affect monsters on others, too. The
details of a group (▾) show the same.

![What the changes affect](/img/admin-panel/drop-change-review.png)

:::warning[Changes need a reload]
Like all configuration data, the drops are loaded when a game server starts.
After saving, use **Reload drop rules** of a game server on the
[Servers page](servers.md#maintaining-a-single-game-server). Nobody is
disconnected by that. The *drop money* and *item drop duration* settings need
**Reload configuration** instead.
:::

## How drops are determined

When a monster is killed, the server collects the drop item groups which apply
to it:

* the groups of the **monster** itself,
* the groups of the **map** it was killed on, but only those whose monster level
  range includes the level of the monster, and whose *only for monster*
  restriction (if set) matches,
* the groups of active **quests** of the killer (or the party).

Destructible objects only use their own groups. Monsters with *drops no zen*,
e.g. the bosses of the Imperial Guardian, skip the groups of type `Money`; the
other groups still apply. The maps of the Devil Square and the Illusion Temple
have no money group, because their monsters give no zen.

A monster then rolls up to its **maximum item drops** times:

1. Groups with a chance of **100 %** drop always; each of them uses up one roll.
2. For the remaining rolls, **one** of the other groups is selected by its
   chance. The chances are added up: with 50 % money, 30 % random items and
   0.01 % excellent items, a roll results in money half of the time, and in
   nothing 19.99 % of the time. If the chances add up to more than 100 %, they
   are scaled down proportionally, and there is no chance of dropping nothing.

What exactly drops for a selected group depends on its *possible items* and its
*type*: if the group has possible items, one of them drops. Otherwise, it's a
random item which fits to the monster level, a random excellent or ancient item,
or money — the amount of money is the experience the monster gave, plus 7.

The possible items of a group drop at every monster level from their *drop
level* up to their *maximum drop level*. A random item, on the other hand, is
only one whose drop level is less than 12 levels below the monster level, so
that strong monsters don't drop items of the beginner maps.

## Sections

### General settings

The settings of the game configuration which affect all drops:

| Setting | Meaning |
|---|---|
| Drop money | Whether monsters drop money on the ground, or add it to the inventory of the killer directly. It applies to the mini games, too. |
| Item drop duration | How many seconds a dropped item stays on the ground |
| Maximum item option level | The highest item option level (+4, +8, +12, +16) a dropped item can get |
| Excellent item drop level delta | How many levels a monster must be above the drop level of an item, so that it can drop as excellent item |

### Drop chance overview per monster

A read-only overview which shows, for each map, the monsters which spawn there
(taken from the monster spawn areas), and which drop groups apply to them,
following the rules [above](#how-drops-are-determined):

| Column | Meaning |
|---|---|
| Level | The level of the monster, which decides which map groups apply |
| Maximum item drops | How many rolls the monster has |
| Drop item groups | The number of groups which apply — hover over it to see their names and chances |
| Guaranteed drops | The number of groups with a chance of 100 % |
| Total chance | The sum of the chances of all other groups, per roll. It's shown in red when it exceeds 100 %. |
| No drop | The chance that a roll results in nothing |

Quest item drops are not included, because they depend on the player.

![Drop chance overview per monster](/img/admin-panel/drop-chance-overview.png)

### Map drop groups

The drop groups which apply to the monsters of the maps they are assigned to,
including the common money, random item and excellent item groups.

Each group is one row, where you can edit:

| Field | Meaning |
|---|---|
| Description | The name of the group |
| Type | What drops: `Money`, `RandomItem`, `Excellent`, `Ancient`, `SocketItem`, `Jewel`, or `None` for one of the possible items |
| Chance (%) | The chance of the group to be selected in a roll, from 0 to 100 % |
| Item level | The level of the dropped item. When empty, random items get a level which fits to the monster level, and the possible items drop at +0. |
| Max. item level | When it's higher than the item level, the level of the dropped item is random between both. Quests and events only use the item level. |
| Min./Max. monster level | The level range of monsters this group applies to. Empty means no limit. |

The possible items are listed in a second row below each group. The ▾ button
opens the details, where you can select the **possible items**, the **assigned
maps** (with buttons to assign the group to all maps or remove it from all maps),
and restrict the group to a single monster (**only for monster**). If no items
are selected, random items are dropped depending on the type and the monster
level. The possible items of a map group are additionally filtered by the
monster level, so that e.g. a high level item doesn't drop from a low level
monster.

The details of an excellent item group also offer the chance and the maximum
number of excellent options. For the other groups, except money, you can select
a **socket count table**. It decides how many sockets the socket items of this
group get, and overrides the socket count table of the item definition, so that
for example a boss or a box drops socket items with more sockets than a normal
drop. A socket count table is a *weighted value table*: a list of values with
relative weights, which you edit in the game configuration. A value with a weight
of 0 never drops, and a value above the maximum sockets of the item neither.
Without any table, the number of sockets is selected with the same chance
between 1 and the maximum sockets of the item.

A group which isn't assigned to any map doesn't drop anywhere; such a group is
marked with **Not assigned to any map** in the list. **Add drop item group**
creates a new one and assigns it to all maps, so that it takes effect right away;
remove the maps it shouldn't apply to in its details. The 🗑 button deletes a
group. **Delete unused groups** deletes all groups which no map, monster, quest,
event or plugin uses. If such a group is assigned to a single character, the
character loses it.

### Monster drops

The drop groups of specific monsters — for example bosses or golden monsters.
Each monster is shown with its **maximum item drops** and its groups, which are
edited like the [map drop groups](#map-drop-groups). They apply in addition to the
map drop groups.

To add drops to a monster which has none yet, select it at the bottom of the
section and click **Add drop item group**. Removing a group from a monster
deletes the group, if nothing else uses it.

![Monster drops](/img/admin-panel/monster-drops.png)

### Quest and event drop groups

Drop groups which are used by quest item requirements or as mini game rewards.
The *Used by* column shows where. They can be edited here, but not deleted, as
long as they are used.

### Item box drops

What drops when a player drops an item like a *Box of Luck* or a
*Box of Kundun*. For each such item, one of its groups with the matching
**source item level** is selected by its chance. In addition to the fields of the
map drop groups, a group has:

| Field | Meaning |
|---|---|
| Real chance | The chance of the group per opened box. It's lower than the configured one, if the chances of all groups for the same source item level add up to more than 100 %. |
| Source item level | The level of the box this group applies to, e.g. *Box of Kundun +3* |
| Min./Max. item level | The level range of the dropped item |
| Money amount | The amount of money, for groups of type `Money` |
| Required character level | The minimum level of the character who drops the box. If the character is below the required level of any of the matching groups, the box can't be dropped at all. |
| Drop effect | The effect which is shown in the game client, e.g. fireworks |

![Item box drops](/img/admin-panel/item-box-drops.png)

A group of type `Excellent` can override how many excellent options an item gets
and the chance for each additional one:

| Field | Meaning |
|---|---|
| Excellent option chance | The chance per excellent option. Empty uses the chance of the excellent option definition of the item. |
| Maximum excellent options per item | How many excellent options an item can get at most. Empty uses the value of the item's excellent option definition. The first option is always added without a chance. |

This is how a server can make only e.g. *Box of Kundun +5* drop items with up to
six excellent options, while the lower boxes and the normal drops stay as they
are. The same fields exist on map and monster drop groups.

To add drops to an item which has none yet, select it at the bottom of the
section and click **Add drop item group**.

### Randomly dropped items

Which items can drop as random items (by the groups of type `RandomItem`,
`Excellent` and so on), and at which monster levels:

| Field | Meaning |
|---|---|
| Drops from monsters | Whether the item is dropped randomly at all |
| Drop level | The minimum monster level at which the item drops |
| Maximum drop level | The maximum monster level at which the item drops. Empty means no limit. |

Use *Show only items which drop from monsters* to hide all others.

### Item option chances

The chances that options are added to a dropped item — luck, the normal item
option and the excellent options:

| Field | Meaning |
|---|---|
| Adds randomly | Whether the option is added randomly to dropped items at all. Excellent options are only added to excellent items. |
| Add chance (%) | The chance that the option is added |
| Maximum options per item | For options with several possibilities, like the excellent options: how many of them an item can get at most |

## Item sources

**Navigation:** *Configuration → Item sources* — route `/item-sources`

Answers two questions:

* **By item:** where does an item come from? The page lists the monsters which
  drop it, the boxes which contain it, merchants, the cash shop, crafting
  recipes, ancient sets, quests and events. Each entry has a link to the page
  where you edit it.
* **By source:** what does a monster on a map, a box, a merchant or an event
  provide? For a monster, you also see the real chance of each drop group.

![The sources of an item](/img/admin-panel/item-sources.png)

The **real chance** is the chance that at least one of the item drops per kill,
opened box or given reward. It follows the [rules above](#how-drops-are-determined):
it considers how many rolls a monster has, which groups use them up, and how many
items a group selects from. A chance which isn't certain is never shown as 100 %.

:::note[What isn't included]
The chances are the ones of the saved configuration. Drops which depend on the
player are not included: the drops of active quests, drop groups of a character,
and bonuses on the item drop rate. Monsters which don't spawn on a map by
themselves, e.g. the ones of an invasion, are only listed with their own groups.
:::
