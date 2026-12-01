using BlockChainSample.Services;
using BlockChainSample.Services.Display;
using BlockChainSample.Ui.Keys;
using BlockChainSample.Ui.Menu;

namespace BlockChainSample.Ui.Middlewares.Handlers;

public class CreateWalletMiddleware(WalletService walletService) : IMenuMiddleware
{
  public Task<MenuResult> InvokeAsync(MenuContext context, MenuDelegate next)
  {
    var alias = context.Get<string>(WalletKeys.TargetName);

    if (walletService.FindByName(alias) != null)
      return Task.FromResult(MenuResult.Fail($"Wallet with alias '{alias}' already exists."));

    var wallet = walletService.CreateWallet(alias);

    if (wallet == null)
      return Task.FromResult(MenuResult.Fail("Cannot create wallet. Wallet alias cannot be empty."));

    WalletsDisplayService.DisplayWallet(wallet, includePrivateKey: true);

    return Task.FromResult(MenuResult.Ok(
      "\nWallet created. Save the public and private keys: you will need them to insert this wallet after restart."));
  }
}
