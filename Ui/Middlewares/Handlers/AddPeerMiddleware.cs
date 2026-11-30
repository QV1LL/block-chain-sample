using System.Net;
using BlockChainSample.Services;
using BlockChainSample.Ui.Keys;
using BlockChainSample.Ui.Menu;

namespace BlockChainSample.Ui.Middlewares.Handlers;

public class AddPeerMiddleware(P2PService p2pService) : IMenuMiddleware
{
  public async Task<MenuResult> InvokeAsync(MenuContext context, MenuDelegate next)
  {
    var port = context.Get<int>(NetworkKeys.Port);

    await p2pService.AddPeer(new IPEndPoint(IPAddress.Loopback, port));
    await p2pService.SyncPeersAsync();

    return await next(context);
  }
}
