using BlockChainSample.Services;
using BlockChainSample.Services.Display;
using BlockChainSample.Ui.Keys;
using BlockChainSample.Ui.Menu;

namespace BlockChainSample.Ui.Middlewares.Handlers;

public class InsertWalletMiddleware(WalletService walletService) : IMenuMiddleware
{
  public Task<MenuResult> InvokeAsync(MenuContext context, MenuDelegate next)
  {
    var alias = context.Get<string>(WalletKeys.TargetName);
    var publicKeyText = context.Get<string>(WalletKeys.PublicKey);
    var privateKeyText = context.Get<string>(WalletKeys.PrivateKey);

    if (!TryDecode(publicKeyText, out var publicKey))
      return Task.FromResult(MenuResult.Fail("Public key must be a valid Base64 string."));

    byte[]? privateKey = null;

    if (!string.IsNullOrWhiteSpace(privateKeyText))
    {
      if (!TryDecode(privateKeyText, out var decodedPrivateKey))
        return Task.FromResult(MenuResult.Fail("Private key must be a valid Base64 string."));

      privateKey = decodedPrivateKey;
    }

    var (wallet, error) = walletService.InsertWallet(alias, publicKey, privateKey);

    if (wallet == null)
      return Task.FromResult(MenuResult.Fail(error ?? "Cannot insert wallet."));

    WalletsDisplayService.DisplayWallet(wallet, includePrivateKey: true);

    return Task.FromResult(MenuResult.Ok(
      privateKey == null
        ? "\nWatch-only wallet inserted (no private key)."
        : "\nWallet inserted with private key. It can sign transactions."));
  }

  private static bool TryDecode(string text, out byte[] bytes)
  {
    if (string.IsNullOrWhiteSpace(text))
    {
      bytes = [];
      return false;
    }

    try
    {
      bytes = Convert.FromBase64String(text.Trim());
      return bytes.Length > 0;
    }
    catch
    {
      bytes = [];
      return false;
    }
  }
}
