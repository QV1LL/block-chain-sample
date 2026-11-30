using System.Diagnostics;
using BlockChainSample.Models;

namespace BlockChainSample.Services;

public class MiningService(HashingService hashingService)
{
  private readonly Lock _lock = new();

  public void MineBlockSingleThread(Block block, int difficulty)
  {
    var target = new string('0', difficulty);
    var stopwatch = Stopwatch.StartNew();
    int nonce = 0;

    while (true)
    {
      var possibleHash = hashingService.ComputeHash(block, nonce);

      if (possibleHash.StartsWith(target))
      {
        stopwatch.Stop();

        block.Nonce = nonce;
        block.Hash = possibleHash;
        block.MiningDuration = stopwatch.Elapsed.TotalSeconds;

        return;
      }

      nonce++;
    }
  }

  public void MineBlock(Block block, int difficulty)
  {
    var target = new string('0', difficulty);
    var stopwatch = Stopwatch.StartNew();
    int workerCount = Environment.ProcessorCount;

    var cts = new CancellationTokenSource();
    var options = new ParallelOptions
    {
      MaxDegreeOfParallelism = Environment.ProcessorCount,
      CancellationToken = cts.Token
    };

    try
    {
      Parallel.For(0, workerCount, options, workerId =>
        {
          int nonce = workerId;

          while (!options.CancellationToken.IsCancellationRequested)
          {
            var possibleHash = hashingService.ComputeHash(block, nonce);

            if (possibleHash.StartsWith(target))
            {
              lock (_lock)
              {
                if (!cts.IsCancellationRequested)
                {
                  stopwatch.Stop();

                  block.Nonce = nonce;
                  block.Hash = possibleHash;
                  block.MiningDuration = stopwatch.Elapsed.TotalSeconds;

                  cts.Cancel();
                }
              }

              return;
            }

            nonce += workerCount;
          }
        });
    }
    catch (OperationCanceledException)
    {
      // Hash found
    }
  }
}
