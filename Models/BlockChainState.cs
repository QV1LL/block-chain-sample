namespace BlockChainSample.Models;

public sealed class BlockChainState
{
  public int Difficulty { get; set; } = 1;
  public List<Block> Chain { get; set; } = [];
}
