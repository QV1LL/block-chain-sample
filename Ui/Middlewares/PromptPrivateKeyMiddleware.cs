using BlockChainSample.Ui.Keys;
using BlockChainSample.Ui.Menu;

namespace BlockChainSample.UI.Middlewares;

public class PromptPrivateKeyMiddleware : IMenuMiddleware
{
  public Task<MenuResult> InvokeAsync(MenuContext context, MenuDelegate next)
  {
    Console.Write("Private key (Base64, optional, press Enter to skip): ");
    var privateKey = Console.ReadLine()?.Trim() ?? string.Empty;

    context.Set(WalletKeys.PrivateKey, privateKey);

    return next(context);
  }
}
