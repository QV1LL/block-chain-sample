using BlockChainSample.Models;
using BlockChainSample.Services;
using BlockChainSample.Ui.Keys;
using BlockChainSample.Ui.Menu;

namespace BlockChainSample.Ui.Middlewares.Audit;

public class DynamicDifficultyValidationMiddleware : IMenuMiddleware
{
  public Task<MenuResult> InvokeAsync(MenuContext context, MenuDelegate next)
  {
    var blockChain = context.Get<BlockChain>(AuditKeys.BlockChain);
    var testWallet = context.Get<Wallet>(AuditKeys.TestWallet);

    for (int i = 0; i < 4; i++)
      blockChain.MinePending(testWallet.Address);

    Console.WriteLine($"Task 6 complete status: {blockChain.IsChainValid()}");

    return next(context);
  }
}
