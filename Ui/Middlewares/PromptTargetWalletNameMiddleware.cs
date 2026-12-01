using BlockChainSample.Ui.Keys;
using BlockChainSample.Ui.Menu;

namespace BlockChainSample.UI.Middlewares;

public class PromptTargetWalletNameMiddleware : IMenuMiddleware
{
  public Task<MenuResult> InvokeAsync(MenuContext context, MenuDelegate next)
  {
    Console.Write("\nWallet alias: ");
    var name = Console.ReadLine()?.Trim() ?? string.Empty;

    if (string.IsNullOrEmpty(name))
      return Task.FromResult(MenuResult.Fail("Wallet alias cannot be empty"));

    context.Set(WalletKeys.TargetName, name);
    return next(context);
  }
}

