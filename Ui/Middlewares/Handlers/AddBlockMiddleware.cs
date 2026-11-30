using BlockChainSample.Models;
using BlockChainSample.Services;
using BlockChainSample.Ui.Keys;
using BlockChainSample.Ui.Menu;

namespace BlockChainSample.Ui.Middlewares.Handlers;

public class AddBlockMiddleware(BlockChain blockChain, P2PService p2pService) : IMenuMiddleware
{
  public async Task<MenuResult> InvokeAsync(MenuContext context, MenuDelegate next)
  {
    var rewardWallet = context.Get<Wallet>(WalletKeys.ResolvedWallet);

    var message = blockChain.MinePending(rewardWallet.Address);

    if (message != null)
      return MenuResult.Fail(message);

    await p2pService.BroadcastBlockChainElement(blockChain.Chain.Last(), "BLOCK");

    return MenuResult.Ok("\nBlock added and pending transactions cleared.");
  }
}

