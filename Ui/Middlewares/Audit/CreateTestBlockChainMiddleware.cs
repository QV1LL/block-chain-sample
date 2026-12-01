using BlockChainSample.Models;
using BlockChainSample.Services;
using BlockChainSample.Ui.Keys;
using BlockChainSample.Ui.Menu;

namespace BlockChainSample.Ui.Middlewares.Audit;

public class CreateTestBlockChainMiddleware : IMenuMiddleware
{
  public Task<MenuResult> InvokeAsync(MenuContext context, MenuDelegate next)
  {
    var hashingService = new HashingService();
    var miningService = new MiningService(hashingService);
    var memPool = new MemPool();
    var balanceService = new BalanceService(memPool);

    var blockChain = new BlockChain(
        hashingService,
        miningService,
        balanceService,
        memPool
    );

    context.Set(AuditKeys.BlockChain, blockChain);
    Console.WriteLine("Created test block chain");

    return next(context);
  }
}
