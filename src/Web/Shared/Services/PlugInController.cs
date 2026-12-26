// <copyright file="PlugInController.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Shared.Services;

using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Reflection;
using Microsoft.AspNetCore.Components;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.PlugIns;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.Shared.Components.Form.Modal;
using MUnique.OpenMU.Web.Shared.Components.Modal;
using MUnique.OpenMU.Web.Shared.Components.Toast;
using MUnique.OpenMU.Web.Shared.Models;
using MUnique.OpenMU.Web.Shared.Properties;

/// <summary>
/// A scoped controller to manage plugins.
/// </summary>
public class PlugInController : IDataService<PlugInConfigurationViewItem>, ISupportDataChangedNotification
{
    private readonly IDataSource<GameConfiguration> _dataSource;
    private readonly IModalService _modalService;
    private readonly IPersistenceContextProvider _persistenceContextProvider;
    private readonly PluginWriteOperations _operations;
    private readonly IToastService _toast;
    private readonly NavigationManager _navigationManager;
    private readonly LoadingOverlayService _loadingService;

    private Guid _pointFilter;
    private string _nameFilter = string.Empty;
    private string _typeFilter = string.Empty;
    private PlugInActiveFilter _activeFilter;

    /// <summary>
    /// Initializes a new instance of the <see cref="PlugInController" /> class.
    /// </summary>
    /// <param name="dataSource">The data source.</param>
    /// <param name="modalService">The modal service.</param>
    /// <param name="persistenceContextProvider">The persistence context provider.</param>
    /// <param name="operations">The shared authorized plugin operations.</param>
    /// <param name="toast">The error presentation service.</param>
    /// <param name="navigationManager">The navigation manager.</param>
    /// <param name="loadingService">The loading overlay service.</param>
    public PlugInController(IDataSource<GameConfiguration> dataSource, IModalService modalService, IPersistenceContextProvider persistenceContextProvider, PluginWriteOperations operations, IToastService toast, NavigationManager navigationManager, LoadingOverlayService loadingService)
    {
        this._navigationManager = navigationManager;
        this._loadingService = loadingService;
        this._dataSource = dataSource;
        this._modalService = modalService;
        this._persistenceContextProvider = persistenceContextProvider;
        this._operations = operations;
        this._toast = toast;
    }

    /// <inheritdoc />
    public event EventHandler? DataChanged;

    /// <summary>
    /// Gets a value indicating whether a restart is required to apply the activation change to running game servers.
    /// </summary>
    public bool RequiresRestart { get; private set; }

    /// <summary>
    /// Gets or sets the name filter.
    /// </summary>
    public string NameFilter
    {
        get
        {
            return this._nameFilter;
        }
        set
        {
            this._nameFilter = value;
            this.DataChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// Gets or sets the type filter.
    /// </summary>
    public string TypeFilter
    {
        get
        {
            return this._typeFilter;
        }
        set
        {
            this._typeFilter = value;
            this.DataChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// Gets or sets the extension point filter.
    /// </summary>
    public Guid PointFilter
    {
        get
        {
            return this._pointFilter;
        }
        set
        {
            this._pointFilter = value;
            this.DataChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// Gets or sets the filter for the active state of the plugins.
    /// </summary>
    public PlugInActiveFilter ActiveFilter
    {
        get
        {
            return this._activeFilter;
        }
        set
        {
            this._activeFilter = value;
            this.DataChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// Gets the extension points.
    /// </summary>
    public List<PlugInPointViewItem> ExtensionPoints
    {
        get
        {
            var groupedPlugIns = GetPluginTypes().GroupBy(GetPlugInExtensionPointType);

            var result = groupedPlugIns.Select(group =>
            {
                var dto = new PlugInPointViewItem
                {
                    PlugInCount = group.Count(),
                    Id = group.Key?.GUID ?? default,
                };

                var plugInPoint = group.Key?.GetCustomAttribute<PlugInPointAttribute>();
                var customContainer = group.Key?.GetCustomAttribute<CustomPlugInContainerAttribute>();
                if (plugInPoint != null)
                {
                    dto.Name = PlugInPointCaption.Get(plugInPoint.Name);
                }
                else if (customContainer != null)
                {
                    dto.Name = PlugInPointCaption.Get(customContainer.Name);
                }
                else
                {
                    dto.Name = "N/A";
                }

                return dto;
            }).ToList();

            return result;
        }
    }

    /// <inheritdoc />
    public async Task<List<PlugInConfigurationViewItem>> GetAsync(int offset, int count)
    {
        var result = new List<PlugInConfigurationViewItem>();

        try
        {
            var gameConfiguration = await this._dataSource.GetOwnerAsync(Guid.Empty).ConfigureAwait(true);
            var allPlugIns = GetPluginTypes().ToDictionary(t => t.GUID, t => t);

            var rest = count - result.Count;

            result.AddRange(this.GetPluginsOfConfig(offset, allPlugIns, gameConfiguration, rest));
        }
        catch (NotImplementedException)
        {
            // Ignored.
        }

        return result;
    }

    /// <summary>
    /// Gets the plug-in by identifier.
    /// </summary>
    /// <param name="id">The identifier.</param>
    /// <returns>The plug-in view item, if found.</returns>
    public async Task<PlugInConfigurationViewItem?> GetByIdAsync(Guid id)
    {
        try
        {
            var gameConfiguration = await this._dataSource.GetOwnerAsync(Guid.Empty).ConfigureAwait(true);
            var allPlugIns = GetPluginTypes().ToDictionary(t => t.GUID, t => t);

            var config = gameConfiguration.PlugInConfigurations.FirstOrDefault(c => c.GetId() == id);
            if (config != null && allPlugIns.TryGetValue(config.TypeId, out var plugInType))
            {
                return BuildConfigurationDto(plugInType, gameConfiguration, config);
            }
        }
        catch (NotImplementedException)
        {
            // Ignored.
        }

        return null;
    }

    /// <summary>
    /// Activates the plugin of the specified view item.
    /// </summary>
    /// <param name="item">The item.</param>
    public ValueTask ActivateAsync(PlugInConfigurationViewItem item)
    {
        return this.ChangeActiveFlagAsync(item, true);
    }

    /// <summary>
    /// Deactivates the plugin of the specified view item.
    /// </summary>
    /// <param name="item">The item.</param>
    public ValueTask DeactivateAsync(PlugInConfigurationViewItem item)
    {
        return this.ChangeActiveFlagAsync(item, false);
    }

    /// <summary>
    /// Shows the custom plugin configuration in a modal dialog, or navigates to the dedicated page of the plugin, if it has one.
    /// </summary>
    /// <param name="item">The item.</param>
    public async Task ShowPlugInConfigAsync(PlugInConfigurationViewItem item)
    {
        if (item.ConfigurationType is null)
        {
            throw new ArgumentException($"{nameof(item.ConfigurationType)} must not be null.", nameof(item));
        }

        if (PlugInConfigurationPages.TryGetPage(item.TypeId, out var page))
        {
            this._navigationManager.NavigateTo(page);
            return;
        }

        var configuration = await this.LoadConfigurationAsync(item).ConfigureAwait(true);
        var parameters = new ModalParameters();
        parameters.Add(nameof(ModalCreateNew<object>.Item), configuration);
        parameters.Add(nameof(ModalCreateNew<object>.PersistenceContext), await this.GetPersistenceContextAsync().ConfigureAwait(true));
        var options = new ModalOptions
        {
            DisableBackgroundCancel = true,
            Size = ModalSize.Large,
        };

        var modal = this._modalService.Show(
            typeof(ModalCreateNew<>).MakeGenericType(item.ConfigurationType),
            item.PlugInName ?? string.Empty,
            parameters,
            options);

        var result = await modal.Result.ConfigureAwait(false);
        if (!result.Cancelled)
        {
            await this.SaveConfigurationAsync(item, configuration).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Gets the plug-in of the specified plug-in type.
    /// </summary>
    /// <param name="typeId">The identifier of the plug-in type, which is its <see cref="Type.GUID"/>.</param>
    /// <returns>The plug-in view item, if the game configuration contains the plug-in.</returns>
    public async Task<PlugInConfigurationViewItem?> GetByTypeIdAsync(Guid typeId)
    {
        try
        {
            var gameConfiguration = await this._dataSource.GetOwnerAsync(Guid.Empty).ConfigureAwait(true);
            var plugInType = GetPluginTypes().FirstOrDefault(t => t.GUID == typeId);
            var config = gameConfiguration.PlugInConfigurations.FirstOrDefault(c => c.TypeId == typeId);
            if (config is not null && plugInType is not null)
            {
                return BuildConfigurationDto(plugInType, gameConfiguration, config);
            }
        }
        catch (NotImplementedException)
        {
            // Ignored.
        }

        return null;
    }

    /// <summary>
    /// Gets the persistence context of the game configuration, which is required for lookups of referenced objects.
    /// </summary>
    /// <returns>The persistence context.</returns>
    public async Task<IContext> GetPersistenceContextAsync()
    {
        return await this._dataSource.GetContextAsync().ConfigureAwait(true);
    }

    /// <summary>
    /// Loads the persisted custom configuration of the plugin.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <returns>The deserialized configuration, or a new instance, if none was saved yet.</returns>
    public async Task<object> LoadConfigurationAsync(PlugInConfigurationViewItem item)
    {
        if (item.ConfigurationType is null)
        {
            throw new ArgumentException($"{nameof(item.ConfigurationType)} must not be null.", nameof(item));
        }

        var persisted = await this.GetPersistedConfigurationAsync(item).ConfigureAwait(true);
        var referenceResolver = new ByDataSourceReferenceHandler(this._dataSource);
        return persisted.GetConfiguration(item.ConfigurationType, referenceResolver)
               ?? Activator.CreateInstance(item.ConfigurationType)!;
    }

    /// <summary>
    /// Saves the custom configuration of the plugin.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="configuration">The configuration.</param>
    /// <returns><c>true</c>, if it was saved; otherwise, <c>false</c>. The error is shown as toast.</returns>
    public async Task<bool> SaveConfigurationAsync(PlugInConfigurationViewItem item, object configuration)
    {
        try
        {
            using var loading = this._loadingService.ShowLoadingIndicator();
            var referenceResolver = new ByDataSourceReferenceHandler(this._dataSource);
            var serialized = new PlugInConfiguration();
            serialized.SetConfiguration(configuration, referenceResolver);
            var json = serialized.CustomConfiguration ?? "{}";
            var preview = await this._operations.ReplaceFromPanelAsync(item.TypeId, configuration, json, false, null, default).ConfigureAwait(false);
            await this._operations.ReplaceFromPanelAsync(item.TypeId, configuration, json, true, preview["confirmationToken"]!.GetValue<string>(), default).ConfigureAwait(false);
            this.DataChanged?.Invoke(this, EventArgs.Empty);
            return true;
        }
        catch (AdminOperationException exception)
        {
            this._toast.ShowError(exception.Message);
            return false;
        }
    }

    /// <summary>
    /// Builds the view item of a plugin configuration.
    /// </summary>
    /// <param name="plugInType">Type of the plugin.</param>
    /// <param name="gameConfiguration">The game configuration to which the plugin configuration belongs.</param>
    /// <param name="plugInConfiguration">The plugin configuration.</param>
    /// <returns>The view item of the plugin configuration.</returns>
    internal static PlugInConfigurationViewItem BuildConfigurationDto(Type plugInType, GameConfiguration gameConfiguration, PlugInConfiguration plugInConfiguration)
    {
        var plugInAttribute = plugInType.GetCustomAttribute<DisplayAttribute>();
        var plugInPoint = plugInType.GetInterfaces().FirstOrDefault(i => i.GetCustomAttribute<PlugInPointAttribute>() != null)?.GetCustomAttribute<PlugInPointAttribute>();
        var customPlugInContainer = plugInType.GetInterfaces().FirstOrDefault(i => i.GetCustomAttribute<CustomPlugInContainerAttribute>() != null)?.GetCustomAttribute<CustomPlugInContainerAttribute>();

        var viewItem = new PlugInConfigurationViewItem(plugInConfiguration)
        {
            Id = plugInConfiguration.GetId(),
            GameConfigurationId = gameConfiguration.GetId(),
            CustomPlugInSource = plugInConfiguration.CustomPlugInSource,
            ExternalAssemblyName = plugInConfiguration.ExternalAssemblyName,
            IsActive = plugInConfiguration.IsActive,
            ConfigurationType = plugInType.GetCustomConfigurationType(),
            TypeId = plugInConfiguration.TypeId,
            TypeName = plugInType.FullName,
            PlugInName = plugInAttribute?.GetName(),
            PlugInDescription = plugInAttribute?.GetDescription(),
        };

        if (plugInPoint != null)
        {
            viewItem.PlugInPointName = PlugInPointCaption.Get(plugInPoint.Name);
            viewItem.PlugInPointDescription = PlugInPointCaption.Get(plugInPoint.Description);
        }
        else if (customPlugInContainer != null)
        {
            var customPlugInInterface = plugInType.GetInterfaces().FirstOrDefault(intf => intf.GetInterfaces().Any(i => i.GetCustomAttribute<CustomPlugInContainerAttribute>() != null));
            viewItem.PlugInPointName = customPlugInInterface is null ? PlugInPointCaption.Get(customPlugInContainer.Name) : $"{PlugInPointCaption.Get(customPlugInContainer.Name)} - {customPlugInInterface.Name}";
            viewItem.PlugInPointDescription = PlugInPointCaption.Get(customPlugInContainer.Description);
        }
        else
        {
            viewItem.PlugInPointName = "N/A";
            viewItem.PlugInPointDescription = "N/A";
        }

        return viewItem;
    }

    private static IEnumerable<Type> GetPluginTypes()
    {
        return AppDomain.CurrentDomain.GetAssemblies().SelectMany(assembly =>
        {
            try
            {
                return assembly.DefinedTypes.Where(type => type.GetCustomAttribute<PlugInAttribute>() != null);
            }
            catch (ReflectionTypeLoadException)
            {
                return Enumerable.Empty<Type>();
            }
        });
    }

    private static string GetPlugInName(Type plugInType)
    {
        return plugInType.GetCustomAttribute<DisplayAttribute>()?.GetName() ?? plugInType.Name;
    }

    private static Type? GetPlugInExtensionPointType(Type plugInType)
    {
        var plugInPoint = plugInType.GetInterfaces().FirstOrDefault(i => i.GetCustomAttribute<PlugInPointAttribute>() != null);
        var customPlugInContainer = plugInType.GetInterfaces().FirstOrDefault(i => i.GetCustomAttribute<CustomPlugInContainerAttribute>() != null);
        return plugInPoint ?? customPlugInContainer;
    }

    private IEnumerable<PlugInConfigurationViewItem> GetPluginsOfConfig(int offset, Dictionary<Guid, Type> allPlugIns, GameConfiguration gameConfig, int rest)
    {
        IEnumerable<PlugInConfigurationViewItem> GetRange(IEnumerable<PlugInConfiguration> plugInConfigurations, int actualOffset, int count)
        {
            foreach (var plugInConfiguration in plugInConfigurations.Skip(actualOffset).Take(count))
            {
                if (!allPlugIns.TryGetValue(plugInConfiguration.TypeId, out var plugInType))
                {
                    continue;
                }

                yield return BuildConfigurationDto(plugInType, gameConfig, plugInConfiguration);
            }
        }

        var configurations = this.GetConfigurations(allPlugIns, gameConfig);
        return GetRange(configurations, offset, rest);
    }

    private IEnumerable<PlugInConfiguration> GetConfigurations(Dictionary<Guid, Type> allPlugIns, GameConfiguration gameConfig)
    {
        return gameConfig.PlugInConfigurations.Where(c => allPlugIns.TryGetValue(c.TypeId, out var plugInType)
                                                          && this.FilterByPoint(plugInType)
                                                          && this.FilterByName(plugInType)
                                                          && this.FilterByTypeName(plugInType)
                                                          && this.FilterByActiveState(c))
            .OrderBy(p => p.CustomConfiguration is null); // First the ones which can be configured
    }

    private async ValueTask ChangeActiveFlagAsync(PlugInConfigurationViewItem item, bool value)
    {
        try
        {
            var preview = await this._operations.SetActiveAsync(item.TypeId, value, false, null, default).ConfigureAwait(false);
            var plugInName = string.IsNullOrWhiteSpace(item.PlugInName) ? item.TypeName ?? item.TypeId.ToString() : item.PlugInName;
            var title = value ? Resources.ActivatePlugInTitle : Resources.DeactivatePlugInTitle;
            var question = string.Format(CultureInfo.CurrentCulture, value ? Resources.ActivatePlugInQuestion : Resources.DeactivatePlugInQuestion, plugInName);
            if (!await this._modalService.ShowQuestionAsync(title, question).ConfigureAwait(false))
            {
                return;
            }

            await this._operations.SetActiveAsync(item.TypeId, value, true, preview["confirmationToken"]!.GetValue<string>(), default).ConfigureAwait(false);
            this.DataChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (AdminOperationException exception)
        {
            this._toast.ShowError(exception.Message);
        }
    }

    /// <summary>
    /// Loads the persisted plugin settings without modifying the shared graphical editor context.
    /// </summary>
    /// <remarks>
    /// The data source keeps the configuration which it loaded first, but a plugin may change its own
    /// configuration on the game server, e.g. the bot feature clears its "Reset bots" flag after a reset.
    /// Without refreshing, the dialog would show the outdated values, and saving it would write them back.
    /// </remarks>
    /// <param name="item">The item.</param>
    /// <returns>The detached persisted configuration, or the supplied configuration for unsupported providers.</returns>
    private async ValueTask<PlugInConfiguration> GetPersistedConfigurationAsync(PlugInConfigurationViewItem item)
    {
        try
        {
            using var context = this._persistenceContextProvider.CreateNewTypedContext(typeof(PlugInConfiguration), false);
            if (await context.GetByIdAsync<PlugInConfiguration>(item.Id).ConfigureAwait(true) is { } persisted)
            {
                return persisted;
            }
        }
        catch (NotImplementedException)
        {
            // Ignored.
        }

        return item.Configuration;
    }

    private bool FilterByTypeName(Type plugInType)
    {
        return string.IsNullOrWhiteSpace(this.TypeFilter) || (plugInType.FullName ?? plugInType.Name).Contains(this.TypeFilter, StringComparison.InvariantCultureIgnoreCase);
    }

    private bool FilterByName(Type plugInType)
    {
        if (string.IsNullOrWhiteSpace(this.NameFilter))
        {
            return true;
        }

        var description = plugInType.GetCustomAttribute<DisplayAttribute>()?.GetDescription();
        return GetPlugInName(plugInType).Contains(this.NameFilter, StringComparison.InvariantCultureIgnoreCase)
            || (description?.Contains(this.NameFilter, StringComparison.InvariantCultureIgnoreCase) ?? false);
    }

    private bool FilterByActiveState(PlugInConfiguration configuration)
    {
        return this.ActiveFilter switch
        {
            PlugInActiveFilter.Active => configuration.IsActive,
            PlugInActiveFilter.Inactive => !configuration.IsActive,
            _ => true,
        };
    }

    private bool FilterByPoint(Type plugInType)
    {
        return this.PointFilter == Guid.Empty || this.PointFilter == GetPlugInExtensionPointType(plugInType)?.GUID;
    }
}
