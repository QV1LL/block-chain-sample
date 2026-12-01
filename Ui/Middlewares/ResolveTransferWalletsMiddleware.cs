using BlockChainSample.Services;
using BlockChainSample.Ui.Keys;
using BlockChainSample.Ui.Menu;

namespace BlockChainSample.UI.Middlewares;

public class ResolveTransferWalletsMiddleware(WalletService walletService) : IMenuMiddleware
{
  public Task<MenuResult> InvokeAsync(MenuContext context, MenuDelegate next)
  {
    var fromAlias = context.Get<string>(TransactionKeys.FromName);
    var toAlias = context.Get<string>(TransactionKeys.ToName);

    var fromWallet = walletService.FindByName(fromAlias);

    if (fromWallet == null)
      return Task.FromResult(MenuResult.Fail($"Wallet with alias '{fromAlias}' does not exist. Create or insert it first."));

    var toWallet = walletService.FindByName(toAlias);

    if (toWallet == null)
      return Task.FromResult(MenuResult.Fail($"Wallet with alias '{toAlias}' does not exist. Create or insert it first."));

    if (!fromWallet.HasPrivateKey)
      return Task.FromResult(MenuResult.Fail($"Wallet '{fromWallet.Name}' does not have a private key and cannot send transactions."));

    context.Set(WalletKeys.FromWallet, fromWallet);
    context.Set(WalletKeys.ToWallet, toWallet);

    return next(context);
  }
}
