// <copyright file="HostConfigurationDialog.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.ClientLauncher;

using System.Runtime.Versioning;
using System.Windows.Forms;

/// <summary>
/// Dialog for connection settings of a server.
/// </summary>
[SupportedOSPlatform("windows")]
public partial class HostConfigurationDialog : Form
{
    /// <summary>
    /// Initializes a new instance of the <see cref="HostConfigurationDialog"/> class.
    /// </summary>
    public HostConfigurationDialog()
    {
        this.InitializeComponent();
    }

    /// <summary>
    /// Creates new settings from the current input of the dialog.
    /// </summary>
    /// <returns>The created settings.</returns>
    public ServerHostSettings CreateSettings()
    {
        return new ServerHostSettings
        {
            Description = this._descriptionTextBox.Text,
            Address = this._serverAddressTextBox.Text,
            Port = (int)this._serverPortControl.Value,
        };
    }

    /// <summary>
    /// Shows the specified settings in the dialog.
    /// </summary>
    /// <param name="settings">The settings.</param>
    public void ShowSettings(ServerHostSettings settings)
    {
        this._descriptionTextBox.Text = settings.Description;
        this._serverAddressTextBox.Text = settings.Address;
        this._serverPortControl.Value = settings.Port;
    }
}
