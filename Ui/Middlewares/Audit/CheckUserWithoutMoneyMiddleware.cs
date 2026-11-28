using BlockChainSample.Services;
using BlockChainSample.Ui.Keys;
using BlockChainSample.Ui.Menu;

namespace BlockChainSample.Ui.Middlewares.Audit;

public class CheckUserWithoutMoney : IMenuMiddleware
{
  public Task<MenuResult> InvokeAsync(MenuContext context, MenuDelegate next)
  {
    var blockChain = context.Get<BlockChain>(AuditKeys.BlockChain);
    var walletService = new WalletService();

    var testWallet = walletService.CreateWallet("Test")!;
    var anotherTestWallet = walletService.CreateWallet("Another test")!;

    context.Set(AuditKeys.TestWallet, testWallet);
    context.Set(AuditKeys.AnotherTestWallet, anotherTestWallet);

    var (_, transaction) = TransactionService.CreateTransaction(
        testWallet,
        testWallet.Address,
        anotherTestWallet.Address,
        100
    );

    var message = blockChain.AddTransaction(transaction!);
    Console.WriteLine($"Failed to add transaction: {message}");
    Console.WriteLine($"Task 1 complete status: {message != null}");

    return next(context);
  }
}
