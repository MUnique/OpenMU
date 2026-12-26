---
title: Configuration updates
sidebar_position: 3
description: Apply the configuration data updates which ship with new OpenMU versions.
---

# Configuration updates

**Navigation:** *Setup and updates → Updates* — route `/config-updates`

OpenMU is under active development, and new versions regularly bring changes to
the **game configuration data**: a corrected monster stat, a new drop item group,
a new plugin configuration, a fixed quest.

Your database keeps the configuration you initialized (and possibly customized),
so those changes cannot simply be applied by updating the software. Instead they
come as *configuration updates*, which you apply here.

The navigation menu shows a badge with the number of available updates, so you
notice them after an upgrade. While the *Setup and updates* group is collapsed,
the badge is shown beside its title.

## Applying updates

![An available update](/img/admin-panel/configuration-updates.png)

The page lists every update which has not been applied to your database yet, with
its description. An update can also reappear with a new version (shown as
`v1 → v2`) when a previously installed update was extended — applying it brings
your database to the current state without duplicating anything.

The updates are listed in two sections:

* **Required** updates are always applied and cannot be deselected — the server
  needs them.
* **Optional** updates change defaults, for example monster stats, drops or
  which items can be traded, or add content, for example items of the cash shop.
  You decide about each of them, so you can keep your own customizations.

Some updates need another one. The needed update shows *Needed by* with the
names of the updates which need it. Selecting an update also selects the ones it
needs, and clearing the check box of a needed update also clears the ones which
need it.

![Updates which are needed by others](/img/admin-panel/configuration-updates-needed.png)

### See what an update changes

*Show changes* lists what the update would change in *your* configuration: the
changed fields with their current and new values, and the added and removed
objects. Nothing is saved for that. If your configuration already matches, it
says so.

Each update only lists its own changes. The current values are the ones after
the required updates which are applied before it, and after other updates it
needs.

![The changes of an optional update, with values to keep](/img/admin-panel/configuration-update-changes.png)

### Keep single values

In the changes of an optional update, clear the check box of each value you want
to keep. The update then changes everything else. If another selected update
changes the same value, that change still applies. An update runs only once, so
a kept value isn't offered again until the update has a new version.

Values without a check box can't be kept. These are for example the values of an
object which is added by another pending update. Apply that one first, then you
can keep them. A reference to an object which the update removes can't be kept
either.

### Skip an update

If you don't want an optional update at all, *Skip* it. It's not counted in the
menu anymore and moves to the list of skipped updates at the end of the page,
where *Offer again* brings it back. It also comes back by itself when it has a new
version, or when another available update needs it. An update which is still
needed by another available one can't be skipped: skip the other one first.

### Apply

*Apply selected updates* installs the selected ones in the order of their
dependencies.

Afterwards, the page tells how many were applied and lists the remaining ones.
When something goes wrong, the failed update is marked, and the ones before it
stay applied.

:::warning[A restart is required]
The updates take effect after a restart of the server process. Until then, the
running server still works with the configuration it loaded at startup.
:::

Some updates are required before the game servers can run. For example, a game
server doesn't start without the item price definitions, which the update *Add
item price definitions* adds to databases from before they existed. Otherwise
it would sell special items like jewels at the price of equipment. The same goes
for the item stat profiles with the item formulas, which the update *Add item
stat profiles* adds. The game server logs the reason and stays stopped, while
the admin panel keeps running, so you can apply the update here. Then use
**Reload configuration and restart all game servers** on the
[Servers page](servers.md), or restart the server process.

## Excellent wizardry damage repair

Version 2 repairs the excellent wizardry damage option.
It is part of the item options and attack speed update.
This applies to 0.95d and Season 6 configurations.
Version 1 could make this option increase physical damage.
The correct target is wizardry damage.
The repair changes only the affected damage target.
The earlier attack-speed and item changes are not reapplied.
Fresh databases already contain the correct option.

## Second classes for 0.95d

The 0.95d client already supports the second classes, although they weren't
available on the official servers of that version. The optional update *Add the
second classes* adds them to existing 0.95d configurations:

* the Soul Master, Blade Knight and Muse Elf,
* the quests of Sevina the Priestess in Devias, which change a character to its
  second class from level 150 on,
* the Storm Crow, Black Dragon, Dark Phoenix, Grand Soul, Divine and Thunder
  Hawk sets, the Celestial Bow and the Dragon Soul Staff,
* the Summon Soldier skill of the Fairy Elf, which the Orb of Summoning +6
  teaches.

A second class can use every item and skill of its first class. Fresh 0.95d
databases already contain all of this. If you don't want it on your server,
deactivate the content on the *Content activation* page.

## At startup

The all-in-one server applies the pending mandatory updates itself when it
starts, right after the database schema update, so the game servers don't start
without the data they require. It lists the updates in the console and handles
them like the schema update:

* With *Auto update schema* enabled in the
  [System configuration](game-configuration.md#system), it applies them
  automatically.
* Otherwise, it asks whether to apply them. If you decline, or the console can't
  be read, the server doesn't start.

The start leaves out the optional updates, so they never prevent it; they stay
listed here for you to decide. It also leaves out a mandatory update which
depends on an optional update you haven't applied, or on an update which isn't
available, e.g. a disabled one. In a distributed deployment, the processes don't
apply updates; apply them here.

## On a new database

A new database already contains the changes of OpenMU's own updates, because the
initialization creates the current configuration. It therefore marks them as
applied, and this page starts empty.

Plugins with their own configuration data do not use configuration updates.
Instead, they implement a plugin data source (`IPlugInDataSource`). A new
database, and an existing database at startup, installs the data of active
data sources right away, in dependency order. You can reset that data
on the [Plugins page](plugins.md#plugin-data-tab).

Configuration updates stay the place for corrections of core data, and for
extending already released updates with a new version.

## Preconditions

If the database is not installed yet, or a schema update is pending, this page
refers you to the [Setup page](setup.md) first — configuration updates are
applied on top of a current schema.

## Good practice

* Take a backup of your PostgreSQL database before applying updates to a server
  which has players on it.
* Look at the changes of the optional updates. If one touches something you
  customized (drop rates, monster stats), keep these values.
* Apply updates during a maintenance window, since a restart is needed anyway.
