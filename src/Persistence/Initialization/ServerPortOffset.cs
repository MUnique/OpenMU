// <copyright file="ServerPortOffset.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization;

/// <summary>
/// Moves the network ports of all connect, game and chat servers by an offset,
/// so that a second instance (e.g. a <c>-demo</c> server) can run on the same machine.
/// </summary>
public static class ServerPortOffset
{
    /// <summary>
    /// The name of the start parameter, e.g. <c>-portOffset:100</c>.
    /// </summary>
    private const string ParameterName = "portOffset";

    /// <summary>
    /// Adds the offset to the network ports of all connect, game and chat server definitions of the context.
    /// </summary>
    /// <param name="context">The context which contains the server definitions.</param>
    /// <param name="offset">The offset which is added to every port.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a port would be outside the range of valid ports.</exception>
    public static async ValueTask ApplyAsync(IContext context, int offset)
    {
        if (offset == 0)
        {
            return;
        }

        var connectServers = (await context.GetAsync<ConnectServerDefinition>().ConfigureAwait(false)).ToList();
        var gameServerEndpoints = (await context.GetAsync<GameServerDefinition>().ConfigureAwait(false)).SelectMany(s => s.Endpoints).ToList();
        var chatServerEndpoints = (await context.GetAsync<ChatServerDefinition>().ConfigureAwait(false)).SelectMany(s => s.Endpoints).ToList();

        var ports = connectServers.Select(s => s.ClientListenerPort)
            .Concat(gameServerEndpoints.Select(e => e.NetworkPort))
            .Concat(gameServerEndpoints.Where(e => e.AlternativePublishedPort != 0).Select(e => e.AlternativePublishedPort))
            .Concat(chatServerEndpoints.Select(e => e.NetworkPort));
        if (ports.Any(port => port + offset is < 1 or > ushort.MaxValue))
        {
            throw new ArgumentOutOfRangeException(nameof(offset), offset, $"The port offset moves at least one server port outside the range of 1 to {ushort.MaxValue}.");
        }

        connectServers.ForEach(s => s.ClientListenerPort += offset);
        foreach (var endpoint in gameServerEndpoints)
        {
            endpoint.NetworkPort += offset;
            if (endpoint.AlternativePublishedPort != 0)
            {
                endpoint.AlternativePublishedPort += offset;
            }
        }

        chatServerEndpoints.ForEach(e => e.NetworkPort += offset);
        await context.SaveChangesAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Applies the offset again whenever the data is created again through the <paramref name="setupService"/>,
    /// e.g. on the setup page of the admin panel, so that the servers don't fall back to the default ports.
    /// </summary>
    /// <param name="setupService">The setup service which (re-)creates the data.</param>
    /// <param name="contextProvider">The context provider of the (re-)created data.</param>
    /// <param name="offset">The offset which is added to every port.</param>
    /// <remarks>
    /// Subscribe before the server containers, which restart the servers when the data got initialized.
    /// Restored backups and snapshots keep their ports: a backup of an instance with an offset
    /// already contains the moved ports, so adding the offset again would move them twice.
    /// </remarks>
    public static void ApplyAfterReinitialization(SetupService setupService, IPersistenceContextProvider contextProvider, int offset)
    {
        if (offset == 0)
        {
            return;
        }

        setupService.DatabaseInitialized += async () =>
        {
            if (setupService.IsDataRestoredFromBackup)
            {
                return;
            }

            using var context = contextProvider.CreateNewConfigurationContext();
            await ApplyAsync(context, offset).ConfigureAwait(false);
        };
    }

    /// <summary>
    /// Determines the port offset of the start parameters, e.g. <c>-portOffset:100</c>.
    /// </summary>
    /// <param name="args">The start parameters.</param>
    /// <returns>The port offset, or <c>0</c> if the parameter is missing.</returns>
    /// <exception cref="ArgumentException">Thrown when the value of the parameter is not a number.</exception>
    public static int Parse(IEnumerable<string> args)
    {
        var prefix = $"-{ParameterName}:";
        var parameter = args.FirstOrDefault(a => a.StartsWith(prefix, StringComparison.InvariantCultureIgnoreCase));
        if (parameter is null)
        {
            return 0;
        }

        if (int.TryParse(parameter.AsSpan(prefix.Length), System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out var offset))
        {
            return offset;
        }

        throw new ArgumentException($"The value of the start parameter '{parameter}' is not a number.", nameof(args));
    }
}
