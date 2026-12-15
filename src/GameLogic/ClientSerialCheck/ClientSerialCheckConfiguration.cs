// <copyright file="ClientSerialCheckConfiguration.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.ClientSerialCheck;

/// <summary>
/// The configuration of the <see cref="ClientSerialCheckFeaturePlugIn"/>.
/// </summary>
public class ClientSerialCheckConfiguration
{
    /// <summary>
    /// Gets or sets the serial which a client has to send at the login, e.g. <c>k1Pk2jcET48mxL3b</c>.
    /// When it's empty, every serial is accepted.
    /// </summary>
    /// <remarks>
    /// The serial is built into the client. To make players update their client, build each
    /// client release with a new serial and set it here when the release is published.
    /// Any printable ASCII character is allowed, e.g. the 0.75 client sends <c>sudv(*40ds7lkN2n</c>.
    /// </remarks>
    [RegularExpression("^([\\x20-\\x7E]{16})?$")]
    public string RequiredSerial { get; set; } = string.Empty;

    /// <summary>
    /// Determines whether the serial which a client sent at the login is accepted.
    /// </summary>
    /// <param name="clientSerial">The serial which the client sent at the login.</param>
    /// <returns><c>true</c>, if no serial is required or the client sent the required one.</returns>
    public bool Accepts(ReadOnlySpan<byte> clientSerial)
    {
        var requiredSerial = this.RequiredSerial;
        if (string.IsNullOrEmpty(requiredSerial))
        {
            return true;
        }

        if (clientSerial.Length != requiredSerial.Length)
        {
            return false;
        }

        for (var i = 0; i < clientSerial.Length; i++)
        {
            if (clientSerial[i] != requiredSerial[i])
            {
                return false;
            }
        }

        return true;
    }
}
