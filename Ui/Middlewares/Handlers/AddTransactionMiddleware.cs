using BlockChainSample.Models;
using BlockChainSample.Services;
using BlockChainSample.Ui.Keys;
using BlockChainSample.Ui.Menu;

namespace BlockChainSample.Ui.Middlewares.Handlers;

public class AddTransactionMiddleware(BlockChain blockChain, P2PService p2pService) : IMenuMiddleware
{
  public async Task<MenuResult> InvokeAsync(MenuContext context, MenuDelegate next)
  {
    var fromWallet = context.Get<Wallet>(WalletKeys.FromWallet);
    var toWallet = context.Get<Wallet>(WalletKeys.ToWallet);
    var amount = context.Get<decimal>(TransactionKeys.Amount);

    var (errorMessage, transaction) = TransactionService.CreateTransaction(
      fromWallet,
      fromWallet.Address,
      toWallet.Address.ToString(),
      amount
    );

    if (errorMessage != null)
      return MenuResult.Fail($"Error while adding transaction: {errorMessage}");

    var result = blockChain.AddTransaction(transaction!);

    if (result != null)
      return MenuResult.Fail($"Error while adding transaction: {result}");

    await p2pService.BroadcastBlockChainElement(transaction, "TRANSACTION");

    return MenuResult.Ok("Transaction added to pending list.");
  }
}

