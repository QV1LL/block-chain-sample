using BlockChainSample.Services;
using BlockChainSample.Ui.Menu;

namespace BlockChainSample.Ui.Middlewares.Handlers;

public class SyncChainMiddleware(P2PService p2pService) : IMenuMiddleware
{
  public async Task<MenuResult> InvokeAsync(MenuContext context, MenuDelegate next)
  {
    await p2pService.SyncChainAsync();

    return await next(context);
  }
}

