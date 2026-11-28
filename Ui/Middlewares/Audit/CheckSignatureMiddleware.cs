using BlockChainSample.Models;
using BlockChainSample.Services;
using BlockChainSample.Ui.Keys;
using BlockChainSample.Ui.Menu;

namespace BlockChainSample.Ui.Middlewares.Audit;

public class CheckSignatureMiddleware : IMenuMiddleware
{
  public Task<MenuResult> InvokeAsync(MenuContext context, MenuDelegate next)
  {
    var blockChain = context.Get<BlockChain>(AuditKeys.BlockChain);
    var testWallet = context.Get<Wallet>(AuditKeys.TestWallet);
    var anotherTestWallet = context.Get<Wallet>(AuditKeys.AnotherTestWallet);

    var (_, transaction) = TransactionService.CreateTransaction(
        testWallet,
        testWallet.Address,
        anotherTestWallet.Address,
        100
    );
    transaction!.SenderPublicKey = anotherTestWallet.PublicKey;
    transaction!.Signature = anotherTestWallet.Sign(transaction.GetDataToSign());


    var message = blockChain.AddTransaction(transaction!);
    Console.WriteLine($"Failed to add transaction: {message}");
    Console.WriteLine($"Task 4 complete status: {message != null}");

    return next(context);
  }
}
