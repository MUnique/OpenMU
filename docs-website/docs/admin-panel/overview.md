---
title: Overview
sidebar_position: 1
description: What the OpenMU admin panel is, how to open it and how it is structured.
---

# The admin panel

The admin panel is the user interface of the server. It is used to operate the
running server (start and stop listeners, watch and disconnect players, read
logs) and to configure the game itself (items, monsters, maps, drops, rates,
plugins, chat commands).

It is implemented with ASP.NET Core Blazor Server and hosted by the server
process itself on an embedded Kestrel web server — there is no separate
installation.

## Opening the panel

| Deployment | URL |
|---|---|
| [From source](../getting-started/from-source.md) | [http://localhost/](http://localhost/) |
| [All-in-one docker](../deployment/all-in-one.md) | [http://localhost/](http://localhost/) |
| [All-in-one with Traefik](../deployment/all-in-one-traefik.md) | [http://admin.docker.localhost/](http://admin.docker.localhost/) (locally) |
| [Distributed](../deployment/distributed.md) | [http://localhost/admin](http://localhost/admin) |

The panel asks for a login of its own, in every deployment. See
[Signing in](authentication.md) for the login, the optional second factor and
the roles.

:::danger[Secure the panel before exposing it]
Whoever reaches the admin panel controls your server and can read and modify all
account data. Before your server is reachable from the internet:

* create your first user on the [Users page](users.md), so the panel leaves
  its initial setup mode in which it is reachable without a login,
* set up HTTPS, so the session is not sent in plain text
  ([all-in-one](../deployment/all-in-one.md#option-b--with-https),
  [Traefik](../deployment/all-in-one-traefik.md#option-b--with-https)).

When you run the server from source, there is no reverse proxy and therefore
**no authentication at all** — keep that setup on your local machine, or start it
with `-adminpanel:disabled`.
:::

## What you find where

| Page | Purpose |
|---|---|
| [Dashboard](#dashboard) | The start page: statistics about the servers, players, accounts and guilds |
| [Setup](setup.md) | Create, reinstall and update the database; choose the game version |
| [Configuration updates](configuration-updates.md) | Apply configuration data updates which come with new OpenMU versions |
| [Servers](servers.md) | Start/stop listeners, player counts, add servers, global messages |
| [Accounts](accounts.md) | Search, create, ban and edit accounts, and [support tasks for characters](accounts.md#character-page) |
| [Online accounts](online-accounts.md) | Who is logged in, disconnect players, offline sessions |
| [Guilds](guilds.md) | See and change guilds: notice, members, alliances and rivalries |
| [Economy](economy.md) | The zen and jewels of all players and their trend, who has an item, possible duplicates |
| [Compensation](compensation.md) | Send zen, an item or coins to many players at once, but never twice |
| [Leaderboards](#leaderboards) | The best characters of Blood Castle, Devil Square, Chaos Castle and the other mini games |
| [Game configuration](game-configuration.md) | Everything about the game world: system settings, items, monsters, skills, maps, drops, … |
| [Plugins](plugins.md) | Activate, deactivate and configure plugins |
| [Chat commands](chat-commands.md) | Which in-game commands exist and who may use them |
| [Map editor](map-editor.md) | Edit monster spawn areas, gates and the [terrain](map-editor.md#terrain-editor) graphically |
| [Live map](live-map.md) | Watch what happens on a map in real time |
| [Logs and monitoring](logs-and-monitoring.md) | Log files, log search, audit history, Grafana with logs, metrics and traces |
| [Discord](../server-features/discord.md#setting-up) | Set up the Discord bot and notifications, step by step |
| [Users](users.md) | The users which may log into the admin panel |
| [API keys](authentication.md#api-keys-for-external-applications) | The keys with which external applications use the public API |

Server features which are configured through the panel have their own pages, for
example the [server-side AI bots](../server-features/bots.md).

## Layout

* **Navigation menu** (left) — the pages listed above, in the sections
  *Overview*, *Players*, *Game* and *System*. The pages of the game
  configuration, the setup, the access and the logs are in groups. Click a group
  to open or close it. Only one group is open at a time, and the group of the
  current page opens by itself.

  ![The navigation menu with the open group of the drops and shops](/img/admin-panel/navigation.png)

* **Search** (top, `Ctrl`+`K`) — finds pages, accounts, characters, guilds, item
  definitions and configuration properties by a part of their name. Upper and
  lower case and accents don't matter, and names which start with the text come
  first. Choose a result with the arrow keys and `Enter`. You only get results
  which your role can open.

  ![The search finds pages, items and configuration objects](/img/admin-panel/global-search.png)

* **Breadcrumb** (top) — the generic edit pages can nest deeply into the
  configuration; the breadcrumb is how you get back out.
* **Configuration search** — a search box which finds configuration objects by
  name and jumps directly to their edit page.
* **Theme selector** — light, dark or automatic theme. The automatic theme
  follows the color scheme of the operating system and is the default. The
  choice is applied immediately, without reloading the page, and is remembered
  in a cookie.
* **Language selector** — the panel is available in English, German, Spanish,
  Portuguese and Chinese, and partly in Danish. A text without a translation is
  shown in English. The texts come from resource files, so further languages can
  be added as satellite resource files and appear in this selector
  automatically.

## Dashboard

![The dashboard](/img/admin-panel/dashboard.png)

The start page shows the state of the server at a glance, as cards:

* **Players online** — the players on the running game servers, and how many
  can be online on them.
* **Servers running** — how many of the servers are started. Servers which
  aren't are highlighted.
* **Accounts** — the number of accounts, how many were registered in the last
  7 days and how many are banned. Bot and template accounts are not counted.
* **Guilds** — the number of guilds and alliances, and the number of characters.
* **Players online in the last 24 hours** — a chart which is updated every
  5 minutes. The history is kept in memory, so it starts over when the admin
  panel is restarted.
* **Servers** — every server with its player count and state. The page
  updates itself when a server starts or stops or players log in or out.
* **Quick actions** — send a [global message](servers.md#global-messages) and
  links to frequently used pages.

Administrators additionally see the state of the castle siege,
the uptime and memory usage of the process, the version, whether the database is
reachable, and the number of available [configuration updates](configuration-updates.md).

The numbers of accounts, guilds and characters are counted when the page is
opened; reload the page to update them.

## Leaderboards

![The leaderboard of the Devil Square](/img/admin-panel/leaderboards.png)

The *Leaderboards* page ranks the characters by their results in the mini games,
like Blood Castle, Devil Square and Chaos Castle. There is a tab for each mini
game type. All levels of a type (e.g. Blood Castle 1 to 8) are combined, unless
one of them is selected.

For each character it shows the sum of the scores, the best score of a single
game and the number of played games, ordered by the sum of the scores. The
period can be limited to the last 7 or 30 days. The 100 best characters are
shown; characters of bots and template accounts are not ranked.

A mini game only has a leaderboard when it saves its results: enable
*Save Ranking Statistics* of the mini game definition in the
[game configuration](game-configuration.md). In a freshly initialized database,
this is the case for Blood Castle, Devil Square and Chaos Castle. Agents read
the same leaderboards with the `minigames_leaderboard` [MCP tool](mcp.md).

## A note about the edit pages

To be able to edit most of the data without writing SQL, there are **generic edit
pages** which are generated automatically by reflection from the data model.

Keep in mind that these pages are a very technical and generic view of the data,
so you need to know what you are doing. Some fields can't be edited or created
yet, because not every type has a corresponding component. More user-friendly
editors — like the [map editor](map-editor.md) and the item editor — are added
step by step.

See [Game configuration](game-configuration.md#the-generic-edit-pages) for how
they work.

## Differences between the deployments

Some parts of the panel depend on how the server is hosted:

| | All-in-one | Distributed |
|---|---|---|
| Logs | [Log files page](logs-and-monitoring.md#log-files-all-in-one) inside the panel | Links to Grafana for logs, metrics and traces |
| Live map | Rendered by the panel itself | Reverse-proxied from the game server container |
| Dashboard | Shows the castle siege and the global message | Without the castle siege and the global message; uptime and memory are the ones of the admin panel container |
| Auto start / auto schema update | Applies | Ignored — listeners always start, schema and mandatory configuration updates are started manually |
| After an installation | Ready immediately | The connect server and game server containers have to be restarted |

## Planned

The panel grows with the server. Ideas which are not implemented yet:

* More user-friendly configuration editors which know the game rules instead of
  showing the raw data model
* Expanding a server in the list to see the players who are playing on it
* More game master functions on the [live map](live-map.md)
