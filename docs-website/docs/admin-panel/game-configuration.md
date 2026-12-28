---
title: Game configuration
sidebar_position: 7
description: Edit rates, items, monsters, maps, drops and everything else about the game world.
---

# Game configuration

**Navigation:** the groups of the *Game* section

Everything about the game world is stored in the database as configuration data,
and all of it can be edited here. The most-used parts of the configuration have
their own pages, grouped by topic. You always have the full configuration tree
as a fallback, at *General and system → Full Configuration*.

:::warning[Changes need a reload]
Most configuration data is loaded when a game server starts. After a change, use
**Reload configuration and restart all game servers** on the
[Servers page](servers.md), or restart the server process.
:::

## System

Route `edit-config/…SystemConfiguration/`

The system settings are **not** part of the game configuration — they apply to
the server process itself.

| Setting | Meaning |
|---|---|
| IP resolver | How the server determines the address it reports to the game client: `Auto`, `Public`, `Local`, `Loopback` or `Custom`. See [Connect a game client](../getting-started/game-client.md#disconnects-after-selecting-a-server). |
| IP resolver parameter | The fixed IP or host name, when the resolver is `Custom` |
| Auto start | Start the listeners of all servers when the process starts. Only applies to the all-in-one startup — distributed processes always start their listeners. |
| Auto update schema | Update the database schema, and apply the mandatory [configuration updates](configuration-updates.md#at-startup), automatically at startup. Only applies to the all-in-one startup; in a distributed deployment the updates are started manually on the [Setup page](setup.md) and the [Configuration updates page](configuration-updates.md). |
| Read console input | Whether the all-in-one process reacts to commands typed in its console |
| Time zone id | The time zone used to interpret the time-of-day entries of periodic event schedules (invasions, Blood Castle, Devil Square, …) and of the Castle Siege schedule. IANA ids such as `Europe/Warsaw` are recommended; when empty or unresolvable, UTC is used. |

These settings can also be given as
[start parameters or environment variables](../deployment/startup-parameters.md),
which take precedence over what is configured here.

## Rates and game rules

Route `/game-rules`

This page collects the settings which are changed most often: the experience,
master experience and Zen rates, the experience rate of each game server, and
simple rules like the maximum level, the party size or the drop duration of
items.

![Rates and game rules](/img/admin-panel/game-rules.png)

**Save** first shows the old and new values. Nothing is stored before you select
**Apply**. Every change is recorded in the
[audit history](logs-and-monitoring.md#audit-history), where you can revert it.

![Review of the old and new values](/img/admin-panel/review-change.png)

The experience rate of a player is the global rate multiplied by the rate of the
game server.

## Game clients

Route `edit-config-grid/…GameClientDefinition/`

The client versions your server knows: version bytes, description, and the
protocol/serializer which is used for them. A connect server and the endpoints of
a game server each reference one of these definitions, which is how one server
can serve several client versions on different ports.

## General

Route `edit-config/…GameConfiguration/{id}/hide-collections`

The settings of the game configuration itself, without its (huge) collections.
This is where the values live which most server operators want to change:

* **Rates** — experience rate, master experience rate
* **Levels** — maximum level, maximum master level, minimum monster level for
  master experience
* **Money and items** — maximum inventory/vault money, whether monsters drop
  money, item drop duration, maximum item option level on drop, excellent item
  drop level delta
* **Characters** — maximum characters per account, character name regex,
  maximum password length, maximum party size
* **Formulas** — the experience formula and master experience formula, the
  excellent and ancient drop level bonuses of the
  [item formulas](#item-stat-profiles)
* **Misc** — info range, recovery interval, letter settings, durability
  consumption
* **Monsters** — whether the random moves of monsters are limited to the area
  around their spawn, see [Monster wandering](#monster-wandering)
* **Items** — whether the level requirement of items counts the master level,
  see [Level requirement of items](#level-requirement-of-items)

### Level requirement of items

With *Item Level Requirement Counts Master Level* (on by default), the level
requirement of an item is held against the total level, the level plus the
master level. A character with master levels may use items which ask for more
than the maximum level. On servers with resets, a character keeps its master
level after a reset, so with this setting it may use items above its level after
the reset, too. Turn the setting off to hold the level requirement against the
level alone. The game client always counts the master level, so with the setting
off it may show an item as usable which the server refuses. The setting covers
items only: the level requirements of skills, e.g. when learning a skill from a
scroll, still compare the plain level.

### Monster wandering

By default, monsters wander freely like in the original game: their random
moves add up, so they can drift away from their spawn area, and players can
lure them away. Over a long time, e.g. during offline leveling, a spawn area can
empty this way.

With *Limit Monster Random Moves To Spawn Area*, a randomly moving monster stays
within the *Move Range* of its monster definition around its spawn area. A
monster which is already further away, e.g. because it chased a player, only
moves back or sideways, so it finds its way around obstacles. It applies to
the monsters and guards of the maps and to the monsters of invasions. Summoned
monsters and the monsters of mini games and other events aren't limited. The
setting applies to monsters which spawn after the configuration was loaded, so
reload the configuration after changing it.

### Party experience bonus

A party gets more experience than its members would get alone. The experience of
a party with *n* members is multiplied by `Party Experience Multiplier`^(*n* − 1),
so every additional member multiplies it once more. The value is configured
through the *Global base attribute values* of the game configuration, which you
reach through the full configuration tree.

The default is `1.05`, which is the party experience of all game versions
(0.75, 0.95d and Season 6):

| Members | 2 | 3 | 4 | 5 |
|---|---|---|---|---|
| Experience bonus | 5% | 10.25% | 15.76% | 21.55% |

A value of `0` or less (or an attribute which isn't configured) means no bonus,
and a single player never gets a bonus.

A party can additionally get a `Set Party Experience Bonus`, which is added to
the multiplier (`0.02` adds 2%). It defaults to `0`, so it's disabled until you
configure it. Zero or negative values are ignored. A **set party** is a party of
at least three members in which every member belongs to a different class line,
for example a Dark Wizard (or Soul Master, Grand Master, …), a Dark Knight and a
Fairy Elf.

The same attributes can also be defined per map, account or character, for
example for an event; the first member of the party decides.

## Monsters

Route `edit-config-grid/…MonsterDefinition/`

All monsters and NPCs with their attributes (health, defense, damage, movement
speed, attack range), the attribute set used for battle, their drops, their
intelligence (AI) and their merchant/quest role.

### Monster skills

Many monsters have special skills which the game client shows with their own
animation. In *Skills*, you define which of them a monster uses instead of its
normal attack:

![Skills of Nightmare](/img/admin-panel/monster-skills.png)

Each skill has these settings:

* **Number** — the number of the monster skill in the game client. It isn't the
  number of a player skill. The client knows the numbers for each monster and
  shows the normal attack for other ones.
* **Chance (%)** — how often the skill replaces the normal attack. The chances
  of several skills add up.
* **Radius** — the area in which the skill hits, around the target or the
  monster (*Is Around Monster*). With 0, it only hits the target.
* **Magic Effect** — an optional effect for the hit targets, like a stun, with
  its own chance and duration.
* **Push Distance** and **Push Chance (%)** — whether hit players are pushed
  away.

![Editor of a monster skill](/img/admin-panel/monster-skill.png)

A skill hits with the damage of a normal attack. By default, some
monsters of Aida, Kanturu, Raklion and the Swamp of Calmness use each of their
skills in 30 % of their attacks, Nightmare in 20 %.
The original chances and effects are unknown.

The skills are used by the default intelligence and the ones based on it. The
monsters of some events, e.g. Crywolf, have their skills in the configuration
of the event plug-in.

## Merchant stores

Route `merchants`

A more comfortable editor for NPC merchants: pick a merchant and edit the items
it offers with the graphical item storage editor instead of the generic form.

**Export shop** downloads the items of the selected merchant as a JSON file,
**Import shop** reads such a file back in. The file contains the full state of
each item: slot, definition, level, durability, skill, sockets, pet experience,
all options and the ancient sets. Items are referenced by their definition
group and number, so a file can be applied to another configuration. The import
is all-or-nothing: if the configuration doesn't know an item, an option or an
ancient set of the file, or if the items don't fit into the shop, nothing is
imported and the problems are listed, so the file can be adjusted.

The file contains only the items and no merchant name, so it can be imported
into any merchant to duplicate a shop. Import replaces all items of the shop;
the money of the storage is not touched. Like other changes on this page, the
import is only applied after you save; use "Discard changes" to undo it.
Export first if you want to keep the previous shop.

## Character classes

Route `edit-config-grid/…CharacterClass/`

Stat attributes and their growth per level, level requirements, the evolution
path from one class to the next, the home map, and the stat point gain per level.

### Maximum of the base stats

A player can't add points to a stat above the *Maximum Value* of its attribute
(game configuration, *Attributes*). The base strength, agility, vitality, energy
and leadership have a maximum of 65000, because the clients keep them as
unsigned 16-bit numbers: above 65535 they wrap around and the client shows and
calculates with a small value. The mandatory update *Limit the base stats to
65000* sets it in existing databases and keeps a lower maximum. It lowers a
character's stat which is above 65000 to 65000 and gives the difference back
as level up points, so no invested point is lost. A stat which is above a
lower maximum of your own keeps its value, but takes no more points. A fruit
isn't used up on a stat at its maximum, and adds at most the points up to it.
The full unspent balance stays on the server. Clients using a 16-bit point
balance field display at most 65535 on character and level updates.

## Skills

Route `edit-config-grid/…Skill/`

Damage, mana and ability cost, range, target restrictions, the classes which can
learn a skill, the master skill definitions and their dependencies.

### Explosion settings

An area skill with *Explosion Settings* lets a hit target explode and damage the
attackables around it, like Fire Scream does. Players are only hit by it in a
duel or a guild war.

| Field | Meaning |
|---|---|
| Chance | Chance that a hit explodes, between 0 (never) and 1 (always). Fire Scream: 0.3. |
| Damage share | Share of the hit's total damage which each attackable around the target gets, e.g. 0.1 for a tenth. |
| Radius | Radius around the hit target, in tiles. |
| Delay | Time between the hit and the explosion's damage. |
| Skill | Skill which the attacker shows on each exploded target, so clients play its animation. Fire Scream: *Explosion* (79). Empty: damage only. |

Fire Scream's explosion used to be the *Fire Scream* plugin. The plugin is gone;
the configuration update *Skill behaviour as data* moved its effect into these
settings and keeps a deactivated plugin switched off, with a chance of 0.

### Rage settings

A rage attack like Dark Side hits the explicit target and the nearest monsters
around it. *Rage Settings* define it:

| Field | Meaning |
|---|---|
| Maximum number of targets | 0 means no limit. |
| Number of hits per target | How often each target gets hit. |
| Delay between hits | Time before each hit. |

A skill without rage settings hits up to five targets twice, 200 ms apart. The
season 6 client shows at most five targets of a rage attack: with a higher or no
limit, the further targets get hit, but the client doesn't show them as targets.

### Master skills

A master skill without its own explosion or rage settings uses the ones of the
nearest skill it replaces which has them. For example, Rageful Blow Mastery
uses the settings of Rageful Blow Strengthener, if that has some, else the ones
of Rageful Blow. To switch an inherited explosion off, give the master skill
its own explosion settings with a chance of 0.

## Items

Route `edit-config-grid/…ItemDefinition/`

Item definitions with their requirements, level tables, possible options, sockets
and the classes which may equip them. Items use a dedicated editor with a
graphical representation instead of the plain generic form.

### Socket count of dropped items

A socket item can have up to its **maximum sockets**. How many sockets a dropped
instance gets is decided by its **socket count table**, a *weighted value table*
(`WeightedValueTables` of the game configuration, in the full configuration tree):
a list of values with relative weights, where a value with a weight of 0 never
drops. Season 6 has two tables, one for one-handed weapons, shields and armor
(one socket is common, three are rare, four and five never drop) and one for
two-handed weapons (up to five, very rare). Without a table, the number is
selected with the same chance between 1 and the maximum sockets. A drop group
can override the table for the items it drops, see
[Item drops](item-drops.md#map-drop-groups).

### Excellent options and sockets of crafted items

The crafting settings of an NPC crafting can have two more weighted value tables
for their result items. The **result item excellent option count table**
decides how many excellent options a result item gets, once the
*result item excellent option chance* hits; without it, each option is added by
that chance, up to the maximum options per item. The **result item socket count
table** decides how many sockets a socket result item gets, and such a socket
result item gets no excellent options, as for drops; without the table, result
items get no sockets. A result item can also have its own **excellent option
chance**, instead of the one of the crafting, so that a crafting gives some of
its results as excellent items and others as normal items. The Lord's Mix of the
castle siege uses the excellent option count table and the chance per result
item, see [Castle Siege](../server-features/castle-siege.md#lords-mix).

The **result item level table** decides the level of a result item, within the
random minimum and maximum level of that result item; without the table, every
level of that range is equally likely. The Season 6 fruit crafting uses it for
fruits of level 0 to 4, where the higher levels are less likely.

### Item prices

The price of an item is used by the NPC merchants (buying, selling, repairing)
and by the success rate of some crafting recipes. By default, an item gets the
price of usual equipment: a base price from its drop level, increased by its
skill and options. Items with a different price reference a *price definition*
(the `PriceDefinition` of the item). The price definitions are in the full
configuration tree (`ItemPriceDefinitions` of the game configuration), and one
can be shared by several items.

| Setting | Meaning |
|---|---|
| Base price formula | The price of one unit, for example `9000000`, or `(level + 1) * 200000`. Without a formula, the equipment price is used. |
| Price per level | Fixed prices for specific item levels. They take precedence over the formula. |
| Quantity scaling | `PerPiece` multiplies the price by the number of pieces (potions), `ByFillRatio` by the fill ratio (arrows). |
| Modifiers | Which options increase the price, like for equipment: skill, luck, option, wing option, excellent. |
| Selling price rounding | `Tens` rounds the selling price to tens and ignores the durability, like for potions. |
| Crafting reference price | A different price for the success rate of crafting (e.g. the jewels). |

The formula can use the variables `level`, `durability`, `maxDurability`,
`value` (the value of the item), `dropLevel`, `optionLevel`, `optionCount`,
`healthRecoveryOptionLevel` and `automaticPrice` (the equipment price). When some
item levels have a fixed price, the formula field names these levels, because
the formula isn't used for them. `dropLevel` is the drop level of the item, plus
3 per item level, and for excellent items plus the *excellent drop level bonus*
of the game configuration. The equipment price uses the same drop level.

:::note
The game client calculates the prices in the merchant window by itself. A
changed price therefore only shows up correctly in clients which calculate it
the same way, while the server charges the configured price.
:::

The **price preview** below the settings shows what the server really charges
for each item level, what a player gets when selling the item, and whether the
base price comes from a fixed price, the formula or the equipment price. It
includes unsaved changes, so you can check a formula before you save it. Choose
one of the items which use the price definition, and for stackable items and
ammunition also the quantity. Item options and the castle siege tax of the
merchants aren't considered. The server refuses a purchase when the price is
negative or higher than 2,147,483,647 Zen.

![Price preview of a price definition](/img/admin-panel/item-price-preview.png)

### Item stat profiles

The item formulas decide how the stat requirements of an item grow with its drop
level, item level and option, and what excellent and ancient items get on top of
their base values. They are kept in named *stat profiles* (`ItemStatProfiles` of
the game configuration, in the full configuration tree), and each item names the
profile of its kind (the `StatProfile` of the item). The profile `default` holds
every formula. Another profile only holds what differs and takes the rest from
`default`: for example, `armor` only says that each option level adds 5 to the
strength requirement instead of 4. An item without a profile has the formulas of
`default`, and a change to a profile applies to every item which uses it. A new
item doesn't get a profile by itself: give it the profile of its kind, e.g.
`armor`, `shield` or `book`, or it lacks the formulas of that kind, like the
ancient defense of shields. A game server lists the items which can be worn but
have no profile in a warning when it starts.

| Setting | Meaning |
|---|---|
| Requirement formulas | One per stat requirement: `add + base × (drop level + item level × level weight) × percent ÷ 100`. A base of 0 stays 0. *Keep base* keeps the value of the item; *level requirement basis* takes the stored level requirement of the item (without its growth per item level and the excellent addition, as in the client) instead of the drop level and the item level. |
| Level per item level | What each item level adds to the level requirement. |
| Excellent level add | What an excellent item adds to the level requirement, unless *Excellent raises level* of the item is off. |
| Strength per option level | What each option level adds to the strength requirement. |
| Stat terms | One per stat: defense, defense rate and defense of shields, physical damage (the minimum, which also applies to the maximum), and the rises of staffs, sceptres and books. The excellent part and the ancient part are each `value × times ÷ drop level + add + drop level ÷ drop level divisor`; a divisor of 0 leaves out the last term. A part is *not written* (the part of `default` applies), *none* (the item gets nothing more) or has values. *After level bonus* lets the ancient part start from the value with the level bonus. |

For an excellent item, the formulas add the *excellent drop level bonus* (25) of
the game configuration to the drop level of its requirements. The [item
prices](#item-prices) use the same bonus. For an ancient item, the formulas add
the *ancient drop level bonus* (30) to the drop level of its requirements and of
its ancient part; it doesn't change the price. An item with an *Excellent bonus*
gets this fixed value on its damage and magic power instead of the excellent
part.

The level bonus of these stats still comes from the level table of the item's
base power-up. The table which a profile names for a stat, and *per level after
halving* of the rises, aren't used by the game for now. Which kinds of items get
which part and the halving of the magic power stay part of the game logic.

A game server doesn't start without the profile `default` (see
[Configuration updates](configuration-updates.md)). The game client calculates
the values it shows by itself, so changed formulas only show up correctly in
clients which calculate them the same way.

## Item options, option types and item sets

The game configuration menu provides separate entries for these lists:

* **Item options** (`edit-config-grid/…ItemOptionDefinition/`): available item
  bonuses, their effects and level-dependent values.
* **Item option types** (`edit-config-grid/…ItemOptionType/`): categories such as
  excellent or ancient options.
* **Item set groups** (`edit-config-grid/…ItemSetGroup/`): item set names, member
  items and set bonuses.

Each entry opens the existing configuration grid, where entries can be inspected
and edited without navigating through the full configuration.

## Item drops

Route `edit-item-drops`

All drops on one page: the drop item groups of maps, monsters, quests and boxes,
the drop chances per monster, the randomly dropped items and the item option
chances. See [Item drops](item-drops.md).

## Drop item groups

Route `edit-config-grid/…DropItemGroup/`

Which items drop with which chance, as generic grid. Groups can be assigned to a
map or to a monster, which is how the drop tables are composed. The
[Item drops](item-drops.md) page is usually more comfortable.

:::tip[Changing drop rates]
The chance of a group is a value between 0 and 1. The chances of all groups which
apply to a monster are added up, and one of them is selected per drop — so
increasing one group's chance lowers the chance that nothing drops, and once the
sum exceeds 1, it lowers the share of all other groups. See
[How drops are determined](item-drops.md#how-drops-are-determined).
:::

## Game maps

Route `edit-config-grid/…GameMapDefinition/`

Maps with their number, name, terrain, safe zone, level requirements, monster
spawn areas, enter and exit gates, and the battle zone of event maps.

The spawn areas and gates are much easier to edit graphically — an edit page of a
map links to the [map editor](map-editor.md).

## Mini games

Route `edit-config-grid/…MiniGameDefinition/`

Blood Castle, Devil Square, Chaos Castle, Illusion Temple and the other events:
entry requirements, ticket items, the spawn waves, rewards and the schedule at
which they start. The time-of-day entries are interpreted in the time zone
configured under [System](#system).

A reward applies to a rank, or to a range of ranks with a *maximum rank*. It can
be limited to a range of ranked players and to a range of rank percentages
(rank × 100 / ranked players, rounded down). The Devil Square uses them for its
four reward tiers: up to six players by rank, with more players by rank
percentage, so that every ranked player gets a reward.

## Crafting recipes

**Navigation:** *Items → Crafting recipes* — route `/recipes`

All crafting recipes of the NPCs with their price and success rate.
Administrators can change both after a review. The other settings of a recipe,
like the required items, are part of its NPC.

![Crafting recipes](/img/admin-panel/recipes.png)

The page also plans how many attempts a recipe needs. **Average attempts** is the
average until the first success. For the number of attempts which succeed at
least once with a certain probability, enter the **target probability**; the
page shows the Zen for these attempts, too. It uses the base success rate,
without items which increase it. For recipes whose rate depends on the price of
the items, there is no plan.

:::note[One percent more than configured]
The game accepts rolls from 0 up to *and including* the success rate. So the real
chance of a recipe with 50 % is 51 %, and 99 % always succeeds. The plan considers
that.
:::

## Warp list

**Navigation:** *World and monsters → Warp list* — route `/warps`

The price and the required level of each warp of the in-game warp list, which
administrators can change after a review. **All settings** opens the generic
pages (`edit-config-grid/…WarpInfo/`), where you can also change the index, name,
target gate and requirements, and add new warps.

The [open source client](https://github.com/sven-n/MuMain) gets this list when a
character enters the game and shows it in its warp window, so changes show up
there after the next character selection. The original client shows the warp
list of its data files; a warp which isn't in there can't be selected with it.

![The warp list](/img/admin-panel/warps.png)

*Warpable* only restricts players, and only when it's off: then the warp isn't
in the list of the open source client, and the server refuses it when a player
asks for it, e.g. with the move chat command. Game masters can still use it.
A new season 6 configuration has it off for the warps which the original client
doesn't offer in its warp window: Crywolf (reached by walking), Loren Market
(reached through an NPC) and the second LaCleon warp. For an existing
configuration, the optional update *Restrict warps outside of the original warp
window* does the same.

*Requirements* are attribute requirements on top of the level requirement, like
the *Map Requirements* of a map: e.g. a minimum *Master Level* or a minimum
number of *Resets*. A player who doesn't meet one of them can't use the warp and
is told which requirement is missing, e.g. "Missing requirement for this warp:
Master Level 50"; the costs are only paid
when all requirements are met. They apply to the move chat command, too, and bots
don't pick such warps. The open source client learns the minimum master level
and resets of each warp (in the `WarpRequirementsExtended` message, right after
the warp list) and greys out the warps whose minimum the character doesn't reach
yet. Requirements of other attributes are only checked by the server. A new
season 6 configuration has no warp requirements.

## Jewel mixes

Route `edit-config-grid/…JewelMix/`

The jewel stacking (mix/unmix) definitions.

## Content activation

Route `content-activation`

![The content of the game with its versions](/img/admin-panel/content-activation.png)

Maps, character classes, monsters, items, mini games, skills and quests can be
deactivated without deleting them from the configuration. This is how a server
can be restricted to the content of a certain season: deactivate everything
which was introduced later, and activate it again when you want to offer it.
Characters keep the inactive skills they learned, but can't use them or the
master skills which build on them; master points spent on them stay there.
A quest which was started before it was deactivated can still be
completed, unless it rewards a skill which is inactive. The versions of the
skills and quests are *Unknown* for now, so set them on their edit pages or
change them with the list.

Each entry knows in which version of the original game it was introduced, from
the early version numbers before Season 1 (like 0.34, 0.95k or 0.99G+, as listed
by [MuHistory](https://github.com/AlighieriDemiurgs/MuHistory)) up to Season 6
Episode 3. The later versions follow the
[MU Online history](https://github.com/Khdoop/mu-online-history). Content of
patches without a known version number counts as introduced in the next version
with a known number.
Select a version at the top and click **Restrict to game version** to activate
all content up to this version and to deactivate everything which was
introduced later — for example *Season 2* for a server without Summoners,
Raklion, socket items and the other later content. Entries with an unknown
version are left unchanged, so check them afterwards with the version column.
The page shows how many entries will be activated and deactivated, and changes
them after you confirm.

:::note[The versions are best effort]
The versions were compiled from the original patch notes and OpenMU's data of
the older versions. Some entries, like a few event items, are *Unknown*. You can
correct the version of an entry with *Introduced In* on its edit page.
:::

Pick the kind of content in the second row. The list can be narrowed down
by its active state and by a search text (which also matches the version),
and **Activate all shown** / **Deactivate all shown** change all entries of
the narrowed list at once — for example, search for `Kanturu` and deactivate
all shown entries. The changes are only stored after **Save changes** and the
confirmation; **Discard changes** drops them. Save or discard them before
restricting to a game version.

Both actions are recorded in the
[audit history](mcp.md#operational-safety-and-audit-history), and they are
the same operations which agents use through the
[MCP tools](mcp.md#configuration-and-offline-character-changes)
`content_restrict_to_version` and `content_set_active`. Like other configuration
changes, they require the *Administrator* role.

What an inactive entry means in the game:

| Content | Effect when inactive |
|---|---|
| Map | It can't be entered by warps or gates, no instance of it is created, and invasions skip it. A character which logs in on an inactive map is moved to the safezone map of it, or to the home map of its class. |
| Character class | No new character of this class can be created, and its creation isn't unlocked on the character selection screen. Quests which would evolve a character into it aren't offered and can't be completed. Existing characters stay playable. |
| Monster / NPC | It isn't spawned on the maps, also not by invasions. Monsters which are already spawned remain until the game server is restarted. |
| Item | Monsters and item boxes don't drop it, and merchants don't offer it. Existing items stay usable. |
| Mini game | It can't be entered, and its periodic start doesn't open it. |

Entries are active by default, also after updating an existing installation;
the configuration update *Set the game versions of the content* adds the versions
to an existing installation. The settings are also available as *Is Active* and
*Introduced In* on the edit page of each entry.

:::tip[Deactivate the plugins, too]
Invasions and the periodic starts of the mini games skip inactive content and
don't announce an event when nothing of it is active. Other features are
implemented as plugins without such content, for example the chat commands or
the custom gameplay plugins. Deactivate them on the [Plugins](plugins.md) page
if they don't fit the season of your server.
:::

Which magic effects show players their remaining time is set on the
[Effect times](#effect-times) page; the page links to it.

## Effect times

Route `effect-times`

Whether players see how long a buff or debuff lasts is game design: knowing it
changes their decisions. So each magic effect has a switch, *Send Duration*,
which decides whether the server sends its remaining time to the client. The
Season 6 data switches it on only for the effects of consumed items: the
original game shows no time for skill effects, also in later seasons. The open
source client (MuMain) shows a time bar for every effect which sends it. The
original clients only get the time of consumed items which change the attack
speed, damage, defense, maximum health or maximum mana. Switching it off for
such an item doesn't hide its time in MuMain: it gets 0 seconds and then shows
the duration from its own item data instead.

![The effects which send their time](/img/admin-panel/effect-times.png)

The page lists all magic effects with this switch and, in the last column, the
value of the data which the configuration was created from, e.g. Season 6 or
0.75, for comparison. Several effects can have the same number and name, e.g.
each ice skill has its own *Iced* effect with its own duration, so the list also
shows the skills which cause each effect. The list can be narrowed down by a
search text, which also finds the skills. **All on**
and **All off** switch all shown effects, and the defaults button (e.g.
**Season 6 defaults**) sets each shown effect as in that data (effects which it
doesn't know stay unchanged). The changes are only stored after **Save changes**
and the confirmation, which names the changed effects; **Discard changes** drops
them.

The first time the page is opened, that data is created in memory to read its
defaults, which takes a few seconds; the column fills in afterwards. The list of
the agents shows these defaults, too. The change is recorded in the
[audit history](mcp.md#operational-safety-and-audit-history), and agents use the
same operation through the [MCP tools](mcp.md#configuration-and-offline-character-changes)
`effect_times_list` and `effect_times_set`. It requires the *Administrator*
role. The switch is also available as *Send Duration* on the edit page of each
magic effect.

## Plugins, chat commands, map editor

The lower part of the drop-down leads to [Content activation](#content-activation),
[Plugins](plugins.md), [Chat commands](chat-commands.md) and the
[Map editor](map-editor.md).

## Full configuration

Route `edit-config/…GameConfiguration/`

The complete game configuration as one editable tree, including all collections
which the *General* page hides. Everything that has no dedicated page can be
reached from here — item options, item sets, quests, attributes, magic effects,
crafting definitions, and so on.

## The generic edit pages

Most configuration pages are generated automatically from the data model by
reflection. There are two of them:

### The grid (`edit-config-grid/{type}`)

A sortable, searchable and paged list of all objects of one type, with these
actions per row:

* **Edit** — open the object in the form
* **Duplicate** — create a copy, which is the fastest way to add a variant of an
  existing monster or item. What belongs to the object is copied as well, e.g.
  the attributes, shop and quests of a monster, so changing the copy doesn't
  affect the original
* **Delete** — remove the object

…and an **Add new** button at the bottom.

### The form (`edit-config/{type}/{id}`)

A form with one input per property of the object. On a wide screen, up to three
inputs are shown side by side; on a phone, they are below each other. Fields
which belong together can have a common heading. Tables and nested objects use
the full width and follow after the simple fields.

![The form of the system configuration, with headings for the IP resolving and the network analyzer](/img/admin-panel/edit-form.png)

Referenced objects are shown as drop-downs, collections as editable sub-lists
which lead deeper into the tree. The breadcrumb at the top is how you find your
way back. The sub-lists of items, monsters, skills and maps additionally show
their number (and the group of an item) next to the name, so that entries with
similar names are easy to tell apart.

Some types have a specialized editor instead of (or in addition to) the generic
form — items, item storages and maps.

:::warning[It is a direct view of the data model]
The generic pages are a technical view of the data. They do not know the game
rules, so it is possible to create inconsistent or invalid configurations with
them. Some fields also can't be edited or created yet, because not every type has
a corresponding component.

Change one thing at a time and test it, and take a database backup before larger
edits.
:::

## Configuration search

The search box at the top also searches the whole configuration by name
and jumps directly to the edit page of a result. It is usually much faster than
walking the tree — if you know an item, monster or skill by name, search for it.
