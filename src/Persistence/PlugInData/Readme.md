# Plug-in data

Feature plug-ins which own database configuration rows implement
`IPlugInDataSource`. The data source is the single definition of their
default data. The same code runs for a new database, an existing database,
adoption, reset and the admin panel.

## Contract

* `PlugInId` is the `Guid` of the feature plug-in
  (`typeof(MyPlugIn).GUID`), not the GUID of a separate data class.
* `DataVersion` increases when existing installations should get added rows
  or lose no longer defined rows by installing again. Install never
  overwrites values of existing rows; reset does. A changed default value on
  an existing row therefore needs a reset or a versioned data source.
* `IsApplicable` limits the data to the configurations it belongs to. Check
  `PlugInDataContext.InitializationKey` for the game version instead of
  inferring it from mutable configuration rows such as maps or monsters. The
  scope exposes the same resolved key to `DefineAsync` for data which only
  exists in some of the supported versions.
* `DependsOn` lists the plug-in IDs whose data must exist before this data.
  A missing dependency data source is an error.
* `DefineAsync` uses the scope to ensure each owned row. Every owned row
  must go through the scope, otherwise its ownership is not recorded and
  delete/reset miss it. Use a unique logical key per row. The scope rejects
  duplicate keys, ambiguous adopt matches and rows without an entity ID.
* A data source owns all default values of the rows it creates, including
  references to shared core configuration. The core initialization rules
  run before the data source and do not visit rows created later, for
  example on install or reset. An item definition created by a data source
  must therefore get its `PriceDefinition` through
  `ItemPriceDefinitions.AssignPriceDefinition`, so the plug-in uses the
  shared pricing rules and does not copy them.
* A row which already existed and was adopted by natural key is marked as
  adopted. Its values are not overwritten on install. When the data is
  removed, adopted rows are kept and only their ownership entry is removed.
  Created rows are deleted, unless player data or another configuration row
  still references them.
* Ensure child rows directly in `DefineAsync`, not inside an
  `applyDefaults` callback. The callback does not run for an owned row on
  install, so its child rows would be missing from the declaration and be
  treated as stale. The scope rejects Ensure calls inside the callback.

## Scope rules

* Use a stable logical key per row.
* Use natural keys in the `adopt` predicate (numbers, names), not arbitrary IDs.
  Rows whose ID is part of the contract, such as attribute definitions in
  `Stats`, use the fixed-identity overload of `EnsureIn` and adopt by that ID.
* Orphan deletion is blocked while an external plug-in assembly failed to
  load. The reset preview lists extra rows which a reset removes.
* The scope reports a read-only reset preview. Do not change existing rows
  outside `applyDefaults`; post-ensure work such as assigning price
  definitions must skip the preview.
* Apply defaults only through the supplied callback. The scope calls it for
  new rows and on reset, but never for an adopted row on install.
* Do not change the ID of a row in the defaults (for example with
  `SetGuid`); the scope assigns a stable new ID before the ownership entry
  is recorded.
* Do not use a data source to change scalar values of core rows. That stays
  a configuration update (core correction).
* A reset removes extra rows from collections owned by the plug-in, but it
  keeps rows owned by other plug-ins. Rows owned by another plug-in are
  never deleted, and a delete is refused while such a row references it.
* The reset preview is read-only: it applies no defaults and records no
  ownership.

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
