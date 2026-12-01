using BlockChainSample.Ui.Keys;
using BlockChainSample.Ui.Menu;

namespace BlockChainSample.UI.Middlewares;

public class PromptPublicKeyMiddleware : IMenuMiddleware
{
  public Task<MenuResult> InvokeAsync(MenuContext context, MenuDelegate next)
  {
    Console.Write("Public key (Base64): ");
    var publicKey = Console.ReadLine()?.Trim() ?? string.Empty;

    if (string.IsNullOrWhiteSpace(publicKey))
      return Task.FromResult(MenuResult.Fail("Public key cannot be empty."));

    context.Set(WalletKeys.PublicKey, publicKey);

    return next(context);
  }
}
