using BlockChainSample.Ui.Keys;
using BlockChainSample.Ui.Menu;

namespace BlockChainSample.UI.Middlewares;

public class PromptPortMiddleware : IMenuMiddleware
{
  public Task<MenuResult> InvokeAsync(MenuContext context, MenuDelegate next)
  {
    Console.Write("\nPort: ");

    var input = Console.ReadLine()?.Trim();

    if (!int.TryParse(input, out var port) || port < 1 || port > 65535)
      return Task.FromResult(MenuResult.Fail("Port must be a number between 1 and 65535"));

    context.Set(NetworkKeys.Port, port);

    return next(context);
  }
}
