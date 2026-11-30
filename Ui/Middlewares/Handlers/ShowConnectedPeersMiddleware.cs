using System.Net;
using BlockChainSample.Services;
using BlockChainSample.Ui.Keys;
using BlockChainSample.Ui.Menu;

namespace BlockChainSample.Ui.Middlewares.Handlers;

public class ShowConnectedPeersMiddleware(P2PService p2pService) : IMenuMiddleware
{
  public async Task<MenuResult> InvokeAsync(MenuContext context, MenuDelegate next)
  {
    Console.WriteLine("Connected peers: ");

    foreach (var peer in p2pService.ConnectedPeers)
      Console.WriteLine(peer);

    return await next(context);
  }
}
