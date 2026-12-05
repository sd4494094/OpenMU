// <copyright file="RemotePlayer.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameServer.RemoteView;

using System.Buffers;
using System.Buffers.Binary;
using System.Net;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Views;
using MUnique.OpenMU.GameLogic.Views.World;
using MUnique.OpenMU.GameServer.MessageHandler;
using MUnique.OpenMU.GameServer.MessageHandler.Login;
using MUnique.OpenMU.Network;
using MUnique.OpenMU.Network.Packets.ServerToClient;
using MUnique.OpenMU.Network.PlugIns;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// A player that is playing through a remote connection.
/// </summary>
public class RemotePlayer : Player, IClientVersionProvider, IHasIpAddress
{
    private readonly byte[] _packetBuffer = new byte[0xFF];

    private readonly string? _ipAddress;

    private ClientVersion _clientVersion;

    /// <summary>
    /// Initializes a new instance of the <see cref="RemotePlayer"/> class.
    /// </summary>
    /// <param name="gameContext">The game context.</param>
    /// <param name="connection">The remote connection.</param>
    /// <param name="clientVersion">The expected client version of the connected player.</param>
    public RemotePlayer(IGameServerContext gameContext, IConnection connection, ClientVersion clientVersion)
        : base(gameContext)
    {
        this.Connection = connection;
        this._clientVersion = clientVersion;
        this._ipAddress = connection.EndPoint is System.Net.IPEndPoint ipEndPoint
            ? (ipEndPoint.Address.IsIPv4MappedToIPv6 ? ipEndPoint.Address.MapToIPv4() : ipEndPoint.Address).ToString()
            : null;
        this.MainPacketHandler = new MainPacketHandlerPlugInContainer(this, gameContext.PlugInManager, gameContext.LoggerFactory);
        this.MainPacketHandler.Initialize();
        this.Connection!.PacketReceived += this.PacketReceivedAsync;
        this.Connection!.Disconnected += this.DisconnectAsync;
    }

    /// <inheritdoc />
    public event EventHandler? ClientVersionChanged;

    /// <inheritdoc />
    public string? IpAddress => this._ipAddress;

    /// <summary>
    /// Gets the game server context.
    /// </summary>
    public IGameServerContext GameServerContext => (IGameServerContext)this.GameContext;

    /// <inheritdoc />
    public ClientVersion ClientVersion
    {
        get => this._clientVersion;

        set
        {
            if (value == this.ClientVersion)
            {
                return;
            }

            this._clientVersion = value;
            this.ClientVersionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// Gets the connection.
    /// </summary>
    internal IConnection? Connection { get; private set; }

    /// <summary>
    /// Gets the currently effective appearance serializer.
    /// </summary>
    internal IAppearanceSerializer AppearanceSerializer => this.ViewPlugIns.GetPlugIn<IAppearanceSerializer>() ?? throw new Exception("No appearance serializer available.");

    /// <summary>
    /// Gets the currently effective item serializer.
    /// </summary>
    internal IItemSerializer ItemSerializer => this.ViewPlugIns.GetPlugIn<IItemSerializer>() ?? throw new Exception("No item serializer available.");

    /// <summary>
    /// Gets the main packet handler.
    /// </summary>
    /// <value>
    /// The main packet handler.
    /// </value>
    internal MainPacketHandlerPlugInContainer MainPacketHandler { get; }

    /// <inheritdoc />
    protected override bool IsPlayerStoreOpeningAfterEnterSupported => this.ClientVersion.Season > 100;

    /// <inheritdoc />
    public override bool CanRepresentItem(Item item)
        => item.Definition is not { Group: >= 16 }
           || this.ViewPlugIns.GetPlugIn<IItemSerializer>() is ItemSerializerExtendedGroups;

    /// <inheritdoc />
    public override bool SupportsAdditionalEquipmentSlots => this.ClientVersion == AdditionalEquipmentNetworkEncryptionFactoryPlugIn.Version;

    /// <inheritdoc />
    protected override ICustomPlugInContainer<IViewPlugIn> CreateViewPlugInContainer()
    {
        return new ViewPlugInContainer(this, this.ClientVersion, this.GameContext.PlugInManager);
    }

    /// <inheritdoc />
    protected override async ValueTask<bool> TrySwitchGameServerAsync(ExitGate gate, int chargedZen)
    {
        if (this.GameServerContext is not GameServerContext { MapTransferDirectory: { } directory } gameServerContext
            || gate.Map is not { } map
            || !this.ClientVersion.IsPlugInSuitable(typeof(MapTransferAuthenticationHandlerPlugIn))
            || this.PlayerState.CurrentState != GameLogic.PlayerState.EnteredWorld)
        {
            return false;
        }

        var mapNumber = checked((ushort)map.Number);
        var isSiegeMap = this.GameContext.Configuration.CastleSiegeConfiguration is { Enabled: true, CastleSiegeMapDefinition: { } siegeMap }
            && siegeMap.Number == map.Number;
        if (isSiegeMap && gameServerContext.MapOwnershipLocator is { } ownershipLocator)
        {
            var ownerServerId = await ownershipLocator.GetOwnerServerIdAsync(gameServerContext, mapNumber).ConfigureAwait(false);
            if (ownerServerId == gameServerContext.Id)
            {
                return false;
            }

            if (ownerServerId is { } targetServerId
                && await directory.FindDestinationOnServerAsync(gameServerContext, targetServerId, mapNumber, this.ClientVersion).ConfigureAwait(false) is { } siegeDestination
                && await this.TransferToServerAsync(gate, siegeDestination.ServerId, chargedZen,
                    credential => this.SendMapTransferAsync(siegeDestination.ServerId, siegeDestination.EndPoint, credential)).ConfigureAwait(false))
            {
                return true;
            }

            this.Money += chargedZen;
            await this.InvokeViewPlugInAsync<IMapChangePlugIn>(view => view.MapChangeFailedAsync()).ConfigureAwait(false);
            return true;
        }

        if (await this.GameContext.GetMapAsync(mapNumber).ConfigureAwait(false) is not null)
        {
            return false;
        }

        if (await directory.FindDestinationAsync(this.GameServerContext, mapNumber, this.ClientVersion).ConfigureAwait(false) is { } destination
            && await this.TransferToServerAsync(gate, destination.ServerId, chargedZen,
                credential => this.SendMapTransferAsync(destination.ServerId, destination.EndPoint, credential)).ConfigureAwait(false))
        {
            return true;
        }

        this.Money += chargedZen;
        await this.InvokeViewPlugInAsync<IMapChangePlugIn>(view => view.MapChangeFailedAsync()).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    protected override async ValueTask InternalDisconnectAsync()
    {
        await base.InternalDisconnectAsync().ConfigureAwait(false);
        if (this.Connection is { Connected: true })
        {
            await this.Connection.DisconnectAsync().ConfigureAwait(false);
            this.Connection.Dispose();
            this.Connection = null;
        }
    }

    /// <inheritdoc/>
    protected override async ValueTask DisposeAsyncCore()
    {
        // The teardown above only reaches the connection when the base teardown succeeded - a throw
        // out of it (which DisconnectAsync catches and continues from) would otherwise leave the
        // player disposed while its socket stays open with the packet handler still subscribed,
        // feeding client packets into the disposed player until the client gives up. And once the
        // player state advanced to Finished, the connection's own Disconnected -> DisconnectAsync
        // callback can no longer run the teardown either - so the disposal is the last place which
        // can still close it.
        if (this.Connection is { } connection)
        {
            this.Connection = null;
            connection.PacketReceived -= this.PacketReceivedAsync;
            connection.Disconnected -= this.DisconnectAsync;
            try
            {
                if (connection.Connected)
                {
                    await connection.DisconnectAsync().ConfigureAwait(false);
                }
            }
            catch (Exception ex)
            {
                this.Logger.LogError(ex, "Error while disconnecting the connection of player {Player} during disposal.", this);
            }
            finally
            {
                connection.Dispose();
            }
        }

        try
        {
            await base.DisposeAsyncCore().ConfigureAwait(false);
        }
        finally
        {
            // The packet handlers are subscribed to the server-wide plugin manager; without this, every
            // connection ever accepted stays reachable from it, even one which never logged in.
            this.MainPacketHandler.Dispose();
        }
    }

    private ValueTask SendMapTransferAsync(byte serverId, IPEndPoint endpoint, Guid credential)
    {
        if (this.Connection is not { Connected: true } connection)
        {
            throw new InvalidOperationException("The source game connection is already closed.");
        }

        Span<byte> bytes = stackalloc byte[16];
        credential.TryWriteBytes(bytes);
        return connection.SendMapServerChangeInfoAsync(endpoint.Address.ToString(), (ushort)endpoint.Port, serverId,
            BinaryPrimitives.ReadUInt32LittleEndian(bytes),
            BinaryPrimitives.ReadUInt32LittleEndian(bytes[4..]),
            BinaryPrimitives.ReadUInt32LittleEndian(bytes[8..]),
            BinaryPrimitives.ReadUInt32LittleEndian(bytes[12..]));
    }

    /// <summary>
    /// Is getting called when a packet got received from the connection of the player.
    /// </summary>
    /// <param name="sequence">The packet.</param>
    private async ValueTask PacketReceivedAsync(ReadOnlySequence<byte> sequence)
    {
        using var loggingScope = this.Logger.BeginScope(
            ("GameServer", this.GameServerContext.Id),
            ("Connection", this.Connection!),
            ("Account", this.GetAccountName()),
            ("Character", this.GetSelectedCharacterName()));

        Memory<byte> buffer = Memory<byte>.Empty;
        try
        {
            IMemoryOwner<byte>? owner = null;
            if (sequence.Length <= this._packetBuffer.Length)
            {
                sequence.CopyTo(this._packetBuffer);
                buffer = this._packetBuffer.AsMemory(0, this._packetBuffer.GetPacketSize());
            }
            else
            {
                owner = MemoryPool<byte>.Shared.Rent((int)sequence.Length);
                buffer = owner.Memory[..(int)sequence.Length];
                sequence.CopyTo(buffer.Span);
            }

            try
            {
                if (this.Logger.IsEnabled(LogLevel.Debug))
                {
                    this.Logger.LogDebug("[C->S] {0}", buffer.ToArray().AsString());
                }

                await this.MainPacketHandler.HandlePacketAsync(this, buffer).ConfigureAwait(false);
            }
            finally
            {
                owner?.Dispose();
            }
        }
        catch (Exception ex)
        {
            this.Logger.LogError(ex, $"Error while processing the message: {buffer.ToArray().AsString()}");
        }
    }

    private string GetAccountName()
    {
        var account = this.Account;
        if (account != null)
        {
            return account.LoginName;
        }

        return string.Empty;
    }

    private string GetSelectedCharacterName()
    {
        var character = this.SelectedCharacter;
        if (character != null)
        {
            return character.Name;
        }

        return string.Empty;
    }
}
