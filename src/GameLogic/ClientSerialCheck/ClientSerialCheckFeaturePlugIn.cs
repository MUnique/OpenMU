// <copyright file="ClientSerialCheckFeaturePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.ClientSerialCheck;

using System.Runtime.InteropServices;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Refuses the login of clients which don't send the configured serial, so that players
/// can only play with the current client release.
/// </summary>
/// <remarks>
/// The client shows the login result <see cref="Views.Login.LoginResult.WrongVersion"/> as
/// "A new version of the game is required". A launcher which updates the client can then
/// bring the player to the current release. The plugin is deactivated by default, because
/// it locks out every client with another serial.
/// </remarks>
[PlugIn]
[Display(Name = nameof(PlugInResources.ClientSerialCheckFeaturePlugIn_Name), Description = nameof(PlugInResources.ClientSerialCheckFeaturePlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("1A693968-2905-4853-ABF1-0FC62F795F43")]
public class ClientSerialCheckFeaturePlugIn : IFeaturePlugIn, IDisabledByDefault
{
    /// <summary>
    /// Determines whether the endpoint accepts the login of a client with the given serial.
    /// </summary>
    /// <param name="player">The connected player, with serial configuration from the endpoint.</param>
    /// <param name="clientSerial">The serial which the client sent at the login.</param>
    /// <returns><c>true</c>, if the check is deactivated, no serial is configured, or the serial matches.</returns>
    public static bool IsAccepted(Player player, ReadOnlySpan<byte> clientSerial)
    {
        const int SerialLength = 16;
        var expectedSerial = player.ExpectedClientSerial.Span;
        return player.GameContext.FeaturePlugIns.GetPlugIn<ClientSerialCheckFeaturePlugIn>() is null
               || expectedSerial.IsEmpty
               || (expectedSerial.Length == SerialLength && clientSerial.SequenceEqual(expectedSerial));
    }
}
