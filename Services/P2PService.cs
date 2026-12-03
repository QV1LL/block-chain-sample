using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using BlockChainSample.Models;

namespace BlockChainSample.Services;

public class P2PService(BlockChain blockChain, MemPool memPool, TcpListener listener)
{
  private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(5);

  public int Port => ((IPEndPoint)listener.LocalEndpoint).Port;
  public IReadOnlyCollection<IPEndPoint> ConnectedPeers
  {
    get
    {
      lock (_peersLock) return [.. _connectedPeers];
    }
  }

  private readonly List<IPEndPoint> _connectedPeers = [];
  private readonly Lock _peersLock = new();

  public async Task BroadcastBlockChainElement<T>(T element, string type)
  {
    var message = new NetworkMessage(type, JsonSerializer.SerializeToElement(element));
    var jsonMessage = JsonSerializer.Serialize(message);

    foreach (var peer in SnapshotPeers())
    {
      Console.WriteLine($"Broadcasting to: {peer}");

      try
      {
        using var cts = CreateTimeout();
        using var tcpClient = new TcpClient();
        await tcpClient.ConnectAsync(peer.Address, peer.Port, cts.Token);

        using var writer = new StreamWriter(tcpClient.GetStream());
        await writer.WriteLineAsync(jsonMessage.AsMemory(), cts.Token);
        await writer.FlushAsync(cts.Token);
      }
      catch (Exception ex)
      {
        Console.WriteLine($"Error while broadcast to {peer}: {ex.Message}");
      }
    }
  }

  public async Task SyncChainAsync()
  {
    foreach (var peer in SnapshotPeers())
      await SyncChainFromPeerAsync(peer);
  }

  public async Task SyncMemPoolAsync()
  {
    foreach (var peer in SnapshotPeers())
      await SyncMemPoolFromPeerAsync(peer);
  }

  public async Task SyncPeersAsync()
  {
    foreach (var peer in SnapshotPeers())
    {
      try
      {
        var responseMessage = await RequestAsync(peer, new NetworkMessage("GET_KNOWN_PEERS"));

        if (responseMessage?.Type != "KNOWN_PEERS") continue;

        var peers = responseMessage.Data.Deserialize<List<PeerInfo>>() ?? [];

        foreach (var fetchedPeer in peers)
        {
          var endpoint = ResolvePeer(fetchedPeer, peer);
          if (!RegisterPeer(endpoint)) continue;

          Console.WriteLine($"Discovered peer: {endpoint}");
          await AnnounceSelfAsync(endpoint);
        }

        Console.WriteLine($"Peers synchronized with peer {peer}");
      }
      catch (Exception ex)
      {
        Console.WriteLine($"Error while syncing peers with {peer}: {ex.Message}");
      }
    }
  }

  public async Task ListenAsync()
  {
    listener.Start();

    while (true)
    {
      var tcpClient = await listener.AcceptTcpClientAsync();
      _ = HandleClientAsync(tcpClient);
    }
  }

  public async Task AddPeer(IPEndPoint endpoint)
  {
    bool firstPeer;

    lock (_peersLock)
    {
      if (IsSelf(endpoint) || _connectedPeers.Exists(p => Equals(p, endpoint)))
        return;

      _connectedPeers.Add(endpoint);
      firstPeer = _connectedPeers.Count == 1;
    }

    Console.WriteLine($"Added new peer: {endpoint}");

    if (!firstPeer)
      return;

    await AnnounceSelfAsync(endpoint);
    await SyncChainAsync();
    await SyncMemPoolAsync();
    await SyncPeersAsync();
  }

  private async Task HandleClientAsync(TcpClient tcpClient)
  {
    using (tcpClient)
    {
      try
      {
        using var reader = new StreamReader(tcpClient.GetStream());
        var jsonMessage = await reader.ReadLineAsync();

        if (jsonMessage == null) return;

        var message = JsonSerializer.Deserialize<NetworkMessage>(jsonMessage);
        if (message == null) return;

        var remoteEndpoint = (IPEndPoint)tcpClient.Client.RemoteEndPoint!;
        await ProcessMessage(message, tcpClient.GetStream(), remoteEndpoint);
      }
      catch (Exception ex)
      {
        Console.WriteLine($"Error while listen to peer: {ex.Message}");
      }
    }
  }

  private async Task ProcessMessage(NetworkMessage message, NetworkStream networkStream, IPEndPoint remoteEndpoint)
  {
    switch (message.Type)
    {
      case "BLOCK":
        {
          var block = JsonSerializer.Deserialize<Block>(message.Data);

          if (block != null && blockChain.TryAddBlock(block))
          {
            Console.WriteLine($"New block added to the chain: {block.Index}");
            await BroadcastBlockChainElement(block, "BLOCK");
          }

          break;
        }

      case "TRANSACTION":
        {
          var transaction = JsonSerializer.Deserialize<Transaction>(message.Data);

          if (transaction == null) return;

          var result = blockChain.AddTransaction(transaction);

          if (result != null) Console.WriteLine(result);

          await BroadcastBlockChainElement(transaction, "TRANSACTION");

          break;
        }

      case "PEER":
        {
          var info = JsonSerializer.Deserialize<PeerInfo>(message.Data);
          if (info == null) break;

          var endpoint = new IPEndPoint(remoteEndpoint.Address, info.Port);

          if (!RegisterPeer(endpoint)) break;

          Console.WriteLine($"Peer announced itself: {endpoint}");

          await SyncChainFromPeerAsync(endpoint);
          await SyncMemPoolFromPeerAsync(endpoint);

          break;
        }

      case "KNOWN_PEERS":
        {
          var peers = JsonSerializer.Deserialize<List<PeerInfo>>(message.Data) ?? [];

          foreach (var fetchedPeer in peers)
          {
            var endpoint = ResolvePeer(fetchedPeer, remoteEndpoint);
            if (!RegisterPeer(endpoint)) continue;

            Console.WriteLine($"Discovered peer: {endpoint}");
            await AnnounceSelfAsync(endpoint);
          }

          break;
        }

      case "GET_CHAIN":
        {
          NetworkMessage chainMessage;

          lock (blockChain)
          {
            chainMessage = new NetworkMessage("CHAIN", JsonSerializer.SerializeToElement(blockChain.Chain));
          }

          using var writer = new StreamWriter(networkStream);
          await writer.WriteLineAsync(JsonSerializer.Serialize(chainMessage));
          await writer.FlushAsync();

          break;
        }

      case "GET_PENDING_TRANSACTIONS":
        {
          NetworkMessage pendingMessage;

          lock (blockChain)
          {
            pendingMessage = new NetworkMessage("PENDING_TRANSACTIONS", JsonSerializer.SerializeToElement(memPool.Pending));
          }

          using var writer = new StreamWriter(networkStream);
          await writer.WriteLineAsync(JsonSerializer.Serialize(pendingMessage));
          await writer.FlushAsync();

          break;
        }

      case "GET_KNOWN_PEERS":
        {
          List<PeerInfo> peers;

          lock (_peersLock)
          {
            peers = _connectedPeers
              .Append((IPEndPoint)listener.LocalEndpoint)
              .Distinct()
              .Select(PeerInfo.FromEndPoint)
              .ToList();
          }

          var peersMessage = new NetworkMessage("KNOWN_PEERS", JsonSerializer.SerializeToElement(peers));
          using var writer = new StreamWriter(networkStream);
          await writer.WriteLineAsync(JsonSerializer.Serialize(peersMessage));
          await writer.FlushAsync();

          break;
        }

      default:
        Console.WriteLine($"Unknown message type: {message.Type}");

        break;
    }
  }

  private async Task SyncChainFromPeerAsync(IPEndPoint peer)
  {
    try
    {
      var responseMessage = await RequestAsync(peer, new NetworkMessage("GET_CHAIN"));

      if (responseMessage?.Type != "CHAIN") return;

      var receivedChain = responseMessage.Data.Deserialize<List<Block>>();
      if (receivedChain == null) return;

      lock (blockChain)
      {
        var replaced = blockChain.TryReplaceChain(receivedChain);
        Console.WriteLine(replaced
          ? $"Chain synchronized with peer {peer}"
          : $"Chain from peer {peer} not adopted");
      }
    }
    catch (Exception ex)
    {
      Console.WriteLine($"Error while syncing chain with {peer}: {ex.Message}");
    }
  }

  private async Task SyncMemPoolFromPeerAsync(IPEndPoint peer)
  {
    try
    {
      var responseMessage = await RequestAsync(peer, new NetworkMessage("GET_PENDING_TRANSACTIONS"));

      if (responseMessage?.Type != "PENDING_TRANSACTIONS") return;

      var pending = responseMessage.Data.Deserialize<List<Transaction>>() ?? [];

      lock (blockChain)
      {
        foreach (var transaction in pending)
          blockChain.AddTransaction(transaction);
      }

      Console.WriteLine($"MemPool synchronized with peer {peer}");
    }
    catch (Exception ex)
    {
      Console.WriteLine($"Error while syncing mempool with {peer}: {ex.Message}");
    }
  }

  private static async Task<NetworkMessage?> RequestAsync(IPEndPoint peer, NetworkMessage request)
  {
    using var cts = CreateTimeout();
    using var tcpClient = new TcpClient();
    await tcpClient.ConnectAsync(peer.Address, peer.Port, cts.Token);

    var stream = tcpClient.GetStream();

    using (var writer = new StreamWriter(stream, leaveOpen: true))
    {
      await writer.WriteLineAsync(JsonSerializer.Serialize(request).AsMemory(), cts.Token);
      await writer.FlushAsync(cts.Token);
    }

    using var reader = new StreamReader(stream, leaveOpen: true);
    var jsonResponse = await reader.ReadLineAsync(cts.Token);

    return string.IsNullOrWhiteSpace(jsonResponse)
      ? null
      : JsonSerializer.Deserialize<NetworkMessage>(jsonResponse);
  }

  private static async Task SendMessageAsync(IPEndPoint target, NetworkMessage message)
  {
    using var cts = CreateTimeout();
    using var tcpClient = new TcpClient();
    await tcpClient.ConnectAsync(target.Address, target.Port, cts.Token);

    using var writer = new StreamWriter(tcpClient.GetStream());
    await writer.WriteLineAsync(JsonSerializer.Serialize(message).AsMemory(), cts.Token);
    await writer.FlushAsync(cts.Token);
  }

  private Task AnnounceSelfAsync(IPEndPoint target)
  {
    var self = PeerInfo.FromEndPoint((IPEndPoint)listener.LocalEndpoint);
    return SendMessageAsync(target, new NetworkMessage("PEER", JsonSerializer.SerializeToElement(self)));
  }

  private bool RegisterPeer(IPEndPoint endpoint)
  {
    lock (_peersLock)
    {
      if (IsSelf(endpoint) || _connectedPeers.Exists(p => Equals(p, endpoint)))
        return false;

      _connectedPeers.Add(endpoint);
      return true;
    }
  }

  private bool IsSelf(IPEndPoint endpoint)
  {
    var self = (IPEndPoint)listener.LocalEndpoint;

    if (endpoint.Port != self.Port)
      return false;

    if (endpoint.Address.Equals(self.Address))
      return true;

    return IsLocal(self.Address) && IsLocal(endpoint.Address);
  }

  private static bool IsLocal(IPAddress address) =>
    address.Equals(IPAddress.Any)
    || address.Equals(IPAddress.IPv6Any)
    || IPAddress.IsLoopback(address);

  private static IPEndPoint ResolvePeer(PeerInfo info, IPEndPoint fallback)
  {
    if (IPAddress.TryParse(info.Address, out var address)
        && !address.Equals(IPAddress.Any)
        && !address.Equals(IPAddress.IPv6Any))
      return new IPEndPoint(address, info.Port);

    return new IPEndPoint(fallback.Address, info.Port);
  }

  private static CancellationTokenSource CreateTimeout()
  {
    var cts = new CancellationTokenSource();
    cts.CancelAfter(RequestTimeout);
    return cts;
  }

  private IPEndPoint[] SnapshotPeers()
  {
    lock (_peersLock) return [.. _connectedPeers];
  }
}
