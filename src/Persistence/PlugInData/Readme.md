# Plug-in data

Feature plug-ins which own database configuration rows implement
`IPlugInDataSource`. The data source is the single definition of their
default data. The same code runs for a new database, an existing database,
adoption, reset and the admin panel.

## Contract

* `PlugInId` is the `Guid` of the feature plug-in
  (`typeof(MyPlugIn).GUID`), not the GUID of a separate data class.
* `DataVersion` increases when the defaults change in a way existing
  installations should get by installing again. Install never overwrites
  values; reset does.
* `IsApplicable` limits the data to the configurations it belongs to, for
  example a game version with a specific map.
* `DependsOn` lists the plug-in IDs whose data must exist before this data.
* `DefineAsync` uses the scope to ensure each owned row. Every owned row
  must go through the scope, otherwise its ownership is not recorded and
  delete/reset miss it.
* A data source owns all default values of the rows it creates, including
  references to shared core configuration. The core initialization rules
  run before the data source and do not visit rows created later, for
  example on install or reset. An item definition created by a data source
  must therefore get its `PriceDefinition` through
  `ItemPriceDefinitions.AssignPriceDefinition`, so the plug-in uses the
  shared pricing rules and does not copy them.
* Ensure child rows directly in `DefineAsync`, not inside an
  `applyDefaults` callback. The callback does not run for an owned row on
  install, so its child rows would be missing from the declaration and be
  treated as stale. The scope rejects Ensure calls inside the callback.

## Scope rules

* Use a stable logical key per row.
* Use natural keys in the `adopt` predicate (numbers, names), never IDs.
* Orphan deletion is blocked while an external plug-in assembly failed to
  load. The reset preview lists extra rows which a reset removes.
* Apply defaults only through the supplied callback. The scope calls it for
  new rows and on reset, but never for an adopted row on install.
* Do not change the ID of a row in the defaults (for example with
  `SetGuid`); the scope assigns a stable new ID before the ownership entry
  is recorded.
* Do not use a data source to change scalar values of core rows. That stays
  a configuration update (core correction).

## Rules for plugins

* The plugin description says that it adds its data.
* Install followed by delete must leave the database as before.
* A data source owns all feature rows: items, stores, monster windows and
  spawns.

## Migration from `RunsOnNewDatabase`

`IConfigurationUpdatePlugIn.RunsOnNewDatabase` was removed. A plugin which
used it to add its own rows moves them into an `IPlugInDataSource` in the
plug-in data assembly. A new database and startup install active data
sources; existing databases adopt existing rows by natural key.
Corrections of core rows stay configuration updates.
