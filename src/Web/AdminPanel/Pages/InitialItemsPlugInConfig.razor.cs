// <copyright file="InitialItemsPlugInConfig.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Pages;

using System.Globalization;
using System.Numerics;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.JSInterop;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.GameLogic.Administration;
using MUnique.OpenMU.GameLogic.PlugIns.InitialItems;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Web.AdminPanel.Properties;
using MUnique.OpenMU.Web.Shared.Components.Form.Modal;
using MUnique.OpenMU.Web.Shared.Components.Modal;
using MUnique.OpenMU.Web.Shared.Components.Toast;
using MUnique.OpenMU.Web.Shared.Models;
using MUnique.OpenMU.Web.Shared.Services;

/// <summary>
/// Page which edits the configuration of the <see cref="InitialItemsPlugIn"/>:
/// a table of the items with dialogs to edit each of them.
/// </summary>
public partial class InitialItemsPlugInConfig
{
    private const string AllFilter = "all";
    private const string AllClassesFilter = "any";

    private PlugInConfigurationViewItem? _plugIn;
    private InitialItemsConfiguration? _configuration;
    private IContext? _persistenceContext;
    private List<InitialItem> _items = [];
    private bool _hasChanges;
    private bool _isSaving;
    private bool _isNotFound;

    [Inject]
    private PlugInController PlugInController { get; set; } = null!;

    [Inject]
    private IModalService ModalService { get; set; } = null!;

    [Inject]
    private IToastService ToastService { get; set; } = null!;

    [Inject]
    private IJSRuntime JsRuntime { get; set; } = null!;

    private string ClassFilter { get; set; } = AllFilter;

    /// <summary>
    /// Gets the items which pass the class filter, together with their index in the list of all items.
    /// </summary>
    private IEnumerable<(InitialItem Item, int Index)> FilteredItems =>
        this._items.Select((item, index) => (item, index)).Where(entry => this.ClassFilter == AllFilter || GetFilterKey(entry.item) == this.ClassFilter);

    /// <summary>
    /// Gets the character classes which have items, for the class filter.
    /// </summary>
    private IEnumerable<(string Key, string Caption, int Count)> ClassGroups =>
        this._items.GroupBy(GetFilterKey)
            .Select(group => (group.Key, group.First().CharacterClass?.GetName() ?? Resources.InitialItemsAllClasses, group.Count()))
            .OrderBy(group => group.Key != AllClassesFilter)
            .ThenBy(group => group.Item2, StringComparer.CurrentCulture);

    /// <inheritdoc />
    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync().ConfigureAwait(true);
        await this.LoadAsync().ConfigureAwait(true);
    }

    private static string GetFilterKey(InitialItem item)
    {
        return item.CharacterClass?.Number.ToString(CultureInfo.InvariantCulture) ?? AllClassesFilter;
    }

    /// <summary>
    /// Determines whether the plug-in gives the item, the same way it checks it when a character is created.
    /// </summary>
    private static bool IsValid(InitialItem item)
    {
        if (item.Item is not { } definition)
        {
            return false;
        }

        var specification = new ItemSpecification(definition.Group, definition.Number, item.Level, item.Skill, item.Luck, item.OptionLevel, item.ExcellentOptions);
        return GameMasterItemFactory.IsValid(definition, specification);
    }

    private async Task LoadAsync()
    {
        this._plugIn = await this.PlugInController.GetByTypeIdAsync(typeof(InitialItemsPlugIn).GUID).ConfigureAwait(true);
        if (this._plugIn is null)
        {
            this._isNotFound = true;
            return;
        }

        this._persistenceContext = await this.PlugInController.GetPersistenceContextAsync().ConfigureAwait(true);
        this._configuration = (InitialItemsConfiguration)await this.PlugInController.LoadConfigurationAsync(this._plugIn).ConfigureAwait(true);
        this._items = this._configuration.Items.ToList();
        this._hasChanges = false;
    }

    private async Task OnSaveClickAsync()
    {
        if (this._plugIn is null || this._configuration is null)
        {
            return;
        }

        this._isSaving = true;
        try
        {
            this._configuration.Items = this._items.ToList();
            if (await this.PlugInController.SaveConfigurationAsync(this._plugIn, this._configuration).ConfigureAwait(true))
            {
                this._hasChanges = false;
                this.ToastService.ShowSuccess(Resources.SavedChanges);
            }
        }
        finally
        {
            this._isSaving = false;
        }
    }

    private async Task OnDiscardClickAsync()
    {
        if (await this.JsRuntime.InvokeAsync<bool>("confirm", Resources.UnsavedChangesQuestion).ConfigureAwait(true))
        {
            await this.LoadAsync().ConfigureAwait(true);
        }
    }

    private async Task OnBeforeInternalNavigationAsync(LocationChangingContext context)
    {
        if (this._hasChanges && !await this.JsRuntime.InvokeAsync<bool>("confirm", Resources.UnsavedChangesQuestion).ConfigureAwait(true))
        {
            context.PreventNavigation();
        }
    }

    private async Task OnAddClickAsync()
    {
        var item = new InitialItem();
        if (this.ClassFilter != AllFilter && this.ClassFilter != AllClassesFilter)
        {
            // When the table is filtered by a class, the new item is most likely meant for it, too.
            item.CharacterClass = this._items.FirstOrDefault(i => GetFilterKey(i) == this.ClassFilter)?.CharacterClass;
        }

        if (await this.ShowEditDialogAsync(item, Resources.AddNew).ConfigureAwait(true))
        {
            this._items.Add(item);
            this._hasChanges = true;
        }
    }

    private async Task OnEditClickAsync(int index)
    {
        var copy = this._items[index].Clone();
        if (await this.ShowEditDialogAsync(copy, this._items[index].Item?.GetName() ?? Resources.Edit).ConfigureAwait(true))
        {
            this._items[index] = copy;
            this._hasChanges = true;
        }
    }

    private async Task OnDuplicateClickAsync(int index)
    {
        var copy = this._items[index].Clone();
        if (await this.ShowEditDialogAsync(copy, Resources.InitialItemsDuplicate).ConfigureAwait(true))
        {
            this._items.Insert(index + 1, copy);
            this._hasChanges = true;
        }
    }

    private void OnRemoveClick(int index)
    {
        this._items.RemoveAt(index);
        this._hasChanges = true;
    }

    private void Move(int index, int offset)
    {
        var newIndex = index + offset;
        if (newIndex < 0 || newIndex >= this._items.Count)
        {
            return;
        }

        (this._items[index], this._items[newIndex]) = (this._items[newIndex], this._items[index]);
        this._hasChanges = true;
    }

    /// <summary>
    /// Shows the dialog which edits the item.
    /// </summary>
    /// <param name="item">The item, which should be a copy, because the dialog changes it even when it's cancelled.</param>
    /// <param name="title">The title of the dialog.</param>
    /// <returns><c>true</c>, if the changes were accepted.</returns>
    private async Task<bool> ShowEditDialogAsync(InitialItem item, string title)
    {
        var parameters = new ModalParameters();
        parameters.Add(nameof(ModalCreateNew<InitialItem>.Item), item);
        parameters.Add(nameof(ModalCreateNew<InitialItem>.PersistenceContext), this._persistenceContext!);
        var options = new ModalOptions
        {
            DisableBackgroundCancel = true,
        };

        var modal = this.ModalService.Show<ModalCreateNew<InitialItem>>(title, parameters, options);
        var result = await modal.Result.ConfigureAwait(true);
        return !result.Cancelled;
    }
}
