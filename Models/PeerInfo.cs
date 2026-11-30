using System.Net;

namespace BlockChainSample.Models;

public sealed record PeerInfo(string Address, int Port)
{
  public IPEndPoint ToEndPoint() => new(IPAddress.Parse(Address), Port);

  public static PeerInfo FromEndPoint(IPEndPoint endpoint) =>
    new(endpoint.Address.ToString(), endpoint.Port);

  public override string ToString() => $"{Address}:{Port}";
}
