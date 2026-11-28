using BlockChainSample.Models;
using BlockChainSample.Services;
using BlockChainSample.Ui.Keys;
using BlockChainSample.Ui.Menu;

namespace BlockChainSample.Ui.Middlewares.Audit;

public class CheckCoinbaseTransactionSecurityMiddleware : IMenuMiddleware
{
  public Task<MenuResult> InvokeAsync(MenuContext context, MenuDelegate next)
  {
    var blockChain = context.Get<BlockChain>(AuditKeys.BlockChain);
    var testWallet = context.Get<Wallet>(AuditKeys.TestWallet);

    var coinbaseTransaction = Transaction.CreateCoinbaseTransaction(testWallet.Address, 1000);
    var message = blockChain.AddTransaction(coinbaseTransaction);

    Console.WriteLine($"Failed to add transaction: {message}");
    Console.WriteLine($"Task 3 complete status: {message != null}");

    return next(context);
  }
}
