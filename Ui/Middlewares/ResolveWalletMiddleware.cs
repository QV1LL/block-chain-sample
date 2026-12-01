using BlockChainSample.Services;
using BlockChainSample.Ui.Keys;
using BlockChainSample.Ui.Menu;

namespace BlockChainSample.UI.Middlewares;

public class ResolveWalletMiddleware(WalletService walletService) : IMenuMiddleware
{
  public Task<MenuResult> InvokeAsync(MenuContext context, MenuDelegate next)
  {
    var alias = context.Get<string>(WalletKeys.TargetName);
    var wallet = walletService.FindByName(alias);

    if (wallet == null)
      return Task.FromResult(MenuResult.Fail($"Wallet with alias '{alias}' does not exist. Create or insert it first."));

    context.Set(WalletKeys.ResolvedWallet, wallet);

    return next(context);
  }
}
