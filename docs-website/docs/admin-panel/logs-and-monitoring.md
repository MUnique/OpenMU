---
title: Logs and monitoring
sidebar_position: 12
description: Read the server logs and reach the metrics and tracing tools.
---

# Logs and monitoring

Where the logs are depends on how the server is hosted. The navigation menu shows
the entries which fit your deployment.

## Log files (all-in-one)

**Navigation:** *Inspect → Log files* — route `/logfiles`

In the all-in-one deployment (and when running from source), the admin panel
shows the log files of the server process itself.

### The file list

The left column lists the log files with their last change time and size, newest
first, and offers:

* a **reload** button to refresh the list,
* a **download** button per file, to get the whole file for a bug report.

### The viewer

Selecting a file opens a terminal-style viewer on the right:

| Control | Effect |
|---|---|
| **Live** switch | Keeps appending new log entries as they are written |
| **Refresh** | Re-reads the file now |
| **Filter** | Shows only the lines which contain your text |
| **Scroll to bottom** | Jumps to the newest entry |
| **Close** | Closes the viewer and shows the full file list again |

Log levels are colour-coded, and the footer shows how many lines are displayed
out of how many were read — the viewer reads the tail of the file, not the whole
file, so a very large log stays fast.

### Searching all log files

**Navigation:** *Inspect → Log search* — route `/log-search`
(administrators only)

The search covers the latest 20 log files at once and shows the newest entries
first. Filter by a text — e.g. the name of a character or an account — a log
level and a time range of up to 30 days.

![Log search](/img/admin-panel/log-search.png)

* **Follow live** repeats the search every few seconds, so new matches appear on
  top.
* **Export** downloads up to 5000 matching entries as a text file.

IP addresses and lines which contain credentials are hidden, in the list as well
as in the export. The log files themselves still contain them.

### Configuring what is logged

**Navigation:** *Inspect → Logging Configuration* — route
`/logging-configuration`
(administrators only)

Logging is configured in `appsettings.json` with
[Serilog](https://github.com/serilog/serilog-settings-configuration). In the
all-in-one deployment, you can edit it in the admin panel instead of editing the
file. The page shows the path of the file it edits, and offers two tabs:

| Tab | Effect |
|---|---|
| **Log Levels** | The default minimum level, and a table of levels per source. A source is the name of a logger — usually the full name of a class, like `MUnique.OpenMU.ConnectServer.ClientListener` — or a namespace like `MUnique.OpenMU.GameLogic`, which covers all loggers in it. The most specific source wins. |
| **Advanced (JSON)** | The whole `Serilog` section of the file, for everything the table doesn't cover, like sinks, output templates or filters. Invalid JSON is rejected. |

![Log levels of the logging configuration](/img/admin-panel/logging-configuration-levels.png)

![Advanced JSON editor of the logging configuration](/img/admin-panel/logging-configuration-json.png)

**Save** writes the file; the rest of `appsettings.json` stays as it is (comments
in it are lost, though). The server watches the file, so a changed level of the
default or of an existing source applies at once — no restart needed. A newly
added or removed source and everything else in the `Serilog` section take effect
after the next restart. Settings from environment variables or an
`appsettings.<Environment>.json` file override the file, so changing them here
has no effect.

In a docker container, the file lives inside the container: mount it as a
volume, if a change should survive recreating the container.

The server makes good use of log scopes, so you can configure it to log only the
actions of certain players, of a certain server, or of a certain logger. See
[Startup parameters](../deployment/startup-parameters.md#logging).

### Grafana (all-in-one, optional)

When the all-in-one deployment runs with its optional monitoring stack (with
[nginx](../deployment/all-in-one.md#optional-monitoring-with-grafana) or
[Traefik](../deployment/all-in-one-traefik.md#optional-monitoring-with-grafana)),
the server additionally exports its logs, metrics and traces, and the navigation
menu shows the Grafana entries described below next to the log files.

## Distributed deployment

In a [distributed deployment](../deployment/distributed.md), the subsystems run
in their own containers and their logs are collected centrally. The navigation
menu therefore links to the tools instead of showing a log file page:

| Menu entry | Tool | What it is for |
|---|---|---|
| **Logs** | Grafana / Loki | Search the log entries of all containers |
| **Metrics** | Grafana dashboards (Prometheus) | Player counts, resource usage, throughput |
| **Tracing** | Grafana / Tempo | Follow one request through the subsystems |

All subsystems send their logs, metrics and traces with
[OpenTelemetry](https://opentelemetry.io/) (OTLP) to one backend container, which
is part of the distributed docker compose file. Grafana is served by the same
reverse proxy as the admin panel, under `/grafana/`.

Grafana uses the admin panel login: without being signed in to the admin panel,
you're sent to its login page first, and signing out of the admin panel signs you
out of Grafana, too. The role of the admin panel user decides what you may do in
Grafana:

| Admin panel role | Grafana role |
|---|---|
| Administrator | Admin |
| Operator | Editor |
| Viewer | Viewer — can still search logs and traces |

This applies to the optional Grafana of the all-in-one deployment as well.
Like the admin panel itself, Grafana is reachable without a login until the
[first user](authentication.md#the-first-user) exists.

## Audit history

**Navigation:** *Audit history* — route `/audit`
(administrators only)

Every change which is made through the operations of the admin panel, the API or
an [AI agent](mcp.md) leaves an entry: who did what and when, with which
arguments and with which outcome.

![Audit history](/img/admin-panel/audit-history.png)

Filter the entries by a part of the operation or the principal, the outcome and
the date. **Export CSV** downloads up to 10,000 entries which match the filter.

**Details** shows everything about an entry, including the values before and
after a change:

![Details of an audit entry](/img/admin-panel/audit-details.png)

* **Revert** restores the values from before a successful configuration change.
  You see what will change first. It's refused when the object was changed again
  since then.
* An entry stays **Pending** when the server stopped during the operation, or
  when its outcome couldn't be saved. Nobody knows whether the change happened,
  so check the actual state, write down what you found, and use **Close entry**.
  That's possible five minutes after the operation started. The note stays in
  the entry.

![Closing a pending entry](/img/admin-panel/audit-pending.png)

## What to include in a bug report

If you report a problem in
[an issue](https://github.com/MUnique/OpenMU/issues) or on
[Discord](https://discord.gg/2u5Agkd), the useful parts are:

* the OpenMU version or docker image tag, and the deployment you use,
* the game version the database was initialized with,
* the log around the time of the problem — download the file rather than
  copying a screenshot of it,
* what you did in the client or panel right before it happened.
