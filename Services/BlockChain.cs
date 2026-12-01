using BlockChainSample.Models;
using BlockChainSample.Services.Display;

namespace BlockChainSample.Services;

public class BlockChain
{
  public List<Block> Chain { get; set; } = [];
  private int Difficulty { get; set; } = 1;
  private readonly HashingService _hashingService;
  private readonly MiningService _miningService;
  private readonly BalanceService _balanceService;

  private readonly MemPool _memPool;
  private readonly int _maxTransactionsPerBlock = 8;

  private readonly BlockChainStore? _store;
  private bool _persistenceEnabled;

  private readonly int _adjustmentInterval = 3;
  private readonly int _targetBlockTime = 1;

  private readonly int _rewardCount = 50;
  private readonly int _halvingInterval = 5;

  private readonly List<Transaction> _existingTransactions = [];

  public BlockChain(
      HashingService hashingService,
      MiningService miningService,
      BalanceService balanceService,
      MemPool memPool,
      BlockChainStore? store = null)
  {
    _hashingService = hashingService;
    _miningService = miningService;
    _balanceService = balanceService;
    _memPool = memPool;
    _store = store;

    AddGenesysBlock();
  }

  public void LoadFromDisk()
  {
    if (_store == null) return;

    var state = _store.Load();
    var valid = state is { Chain.Count: > 0 }
                && state.Chain[0].Index == 0
                && IsChainValid(state.Chain);

    if (valid)
    {
      Chain = [.. state!.Chain];
      Difficulty = state.Difficulty > 0
        ? state.Difficulty
        : Chain[^1].DifficultyAtMining;
      RebuildExistingTransactions();
      Console.WriteLine($"Blockchain restored from disk: {Chain.Count} blocks");
    }
    else
    {
      if (_store.Exists) _store.BackupCorrupt();
      Console.WriteLine("No valid blockchain file found; starting from genesis.");
    }

    _persistenceEnabled = true;
    Persist();
  }

  public void Persist()
  {
    if (!_persistenceEnabled || _store == null) return;
    _store.Save(new BlockChainState { Difficulty = Difficulty, Chain = [.. Chain] });
  }

  public string? AddTransaction(Transaction transaction)
  {
    if (transaction.IsCoinBase || transaction.From.Contains("COINBASE"))
      return "Cannot directly add coinbase transaction";

    var result = ValidateTransaction(transaction, _memPool.Pending);

    if (result != null) return result;

    result = _memPool.AddTransaction(transaction);

    if (result != null) return result;

    return null;
  }

  public bool TryAddBlock(Block block)
  {
    var lastBlock = Chain.LastOrDefault();

    if (block.Index != lastBlock?.Index + 1 || block.PreviousHash != lastBlock?.Hash)
      return false;

    if (ValidateBlockTransactions(block, Chain) != null)
      return false;

    Chain.Add(block);
    _memPool.RemoveTransaction(block.Transactions);

    return true;
  }

  public bool TryReplaceChain(List<Block> newChain)
  {
    if (newChain.Count <= Chain.Count) return false;

    if (!IsChainValid(newChain)) return false;

    if (newChain.Sum(x => x.DifficultyAtMining) < Chain.Sum(x => x.DifficultyAtMining))
      return false;

    var newIds = newChain
      .SelectMany(b => b.Transactions)
      .Select(t => t.Id)
      .ToHashSet();

    var droppedTransactions = Chain
      .SelectMany(b => b.Transactions)
      .Where(t => !t.IsCoinBase && !newIds.Contains(t.Id))
      .ToList();

    Chain = [.. newChain];
    RebuildExistingTransactions();

    _memPool.RemoveTransaction(newChain.SelectMany(b => b.Transactions));

    foreach (var transaction in droppedTransactions)
      _memPool.ReAddTransaction(transaction);

    return true;
  }

  public string? MinePending(string minerAddress)
  {
    var batch = _memPool.Peek(_maxTransactionsPerBlock - 1);
    var errorMessage = ValidateTransactions(batch);

    if (errorMessage != null)
      return $"There is an error in transaction while adding block: {errorMessage}";

    var coinbaseTransaction = Transaction.CreateCoinbaseTransaction(minerAddress, GetCurrentReward(Chain.Count));

    var lastBlock = Chain[^1];
    var newBlock = new Block
    {
      Index = lastBlock.Index + 1,
      TimeStamp = DateTime.UtcNow,
      Transactions = [coinbaseTransaction, .. batch],
      TransactionHashesAtAdd = [_hashingService.ComputeHash(coinbaseTransaction.ToRaw()),
                                  .. batch.Select(t => _hashingService.ComputeHash(t.ToRaw()))],
      PreviousHash = lastBlock.Hash,
      DifficultyAtMining = Difficulty
    };

    var result = ValidateBlockTransactions(newBlock, Chain);

    if (result != null)
      return result.Value.Message;

    newBlock.MerkleRoot = _hashingService.ComputeMerkleRoot(newBlock.Transactions);
    _miningService.MineBlock(newBlock, Difficulty);
    Chain.Add(newBlock);

    _existingTransactions.AddRange([.. batch]);
    _memPool.RemoveTransaction(batch);

    if (newBlock.Index % _adjustmentInterval == 0)
      AdjustDifficulty();

    return null;
  }

  public List<(string Hash, bool IsLeft)>? GetMerkleProof(Guid transactionId)
  {
    var result = FindTransactionById(transactionId);

    if (result == null) return null;

    var block = FindBlockByIndex(result.Value.blockIndex);

    if (block == null) return null;

    return _hashingService.GetMerkleProof(block.TransactionHashesAtAdd, result.Value.transaction);
  }

  public bool VerifyMerkleProof(Transaction transaction, int blockIndex, List<(string Hash, bool IsLeft)> proof)
  {
    var block = FindBlockByIndex(blockIndex);

    if (block == null) return false;

    var currentHash = _hashingService.ComputeHash(transaction.ToRaw());

    foreach (var (hash, isLeft) in proof)
      currentHash = _hashingService.ComputeHash(isLeft ? hash + currentHash : currentHash + hash);

    return block.MerkleRoot == currentHash;
  }

  public void FindCorruptedTransactions()
  {
    bool foundCorrupted = false;

    foreach (var block in Chain)
    {
      if (block.TransactionHashesAtAdd == null || block.TransactionHashesAtAdd.Count != block.Transactions.Count)
      {
        BlockChainDisplayService.DisplayInfo($"Block with index {block.Index} is corrupted");
        foundCorrupted = true;
        continue;
      }

      for (int i = 0; i < block.Transactions.Count; i++)
      {
        var transaction = block.Transactions[i];
        var hashAtAdd = block.TransactionHashesAtAdd[i];
        var currentHash = _hashingService.ComputeHash(transaction.ToRaw());

        if (hashAtAdd != currentHash)
        {
          foundCorrupted = true;
          BlockChainDisplayService.DisplayCorruptedTransaction(
              transaction.Id,
              i,
              hashAtAdd,
              currentHash);
        }
      }
    }

    if (!foundCorrupted)
      BlockChainDisplayService.DisplayInfo("No corrupted transactions found.");
  }

  public decimal GetCurrentReward(int chainCount)
  {
    int halvings = chainCount / _halvingInterval;

    return (decimal)(_rewardCount * Math.Pow(0.5, halvings));
  }

  public bool IsChainValid(List<Block>? ownChain = null)
  {
    var chain = ownChain ?? Chain;

    for (int i = 1; i < chain.Count; i++)
    {
      var currentBlock = chain[i];
      var previousBlock = chain[i - 1];

      if (currentBlock.Index == 0)
        continue;

      if (currentBlock.Hash != _hashingService.ComputeHash(currentBlock))
        return false;

      if (currentBlock.PreviousHash != previousBlock.Hash)
        return false;

      if (currentBlock.Hash[..currentBlock.DifficultyAtMining] != new string('0', currentBlock.DifficultyAtMining))
        return false;

      if (currentBlock.MerkleRoot != _hashingService.ComputeMerkleRoot(currentBlock.Transactions))
        return false;

      if (i == 0 && (currentBlock.Transactions.Count != 0 || currentBlock.DifficultyAtMining != 1))
        return false;

      if (ValidateBlockTransactions(currentBlock, [.. chain.Take(i)]) != null)
        return false;
    }
    return true;
  }

  public (int BlockIndex, string Message, Guid? TransactionId)? GetFirstOrDefaultInvalidBlock()
  {
    for (int i = 1; i < Chain.Count; i++)
    {
      var currentBlock = Chain[i];
      var previousBlock = Chain[i - 1];

      if (currentBlock.Index == 0)
        continue;

      if (currentBlock.Hash != _hashingService.ComputeHash(currentBlock))
        return (currentBlock.Index, "Invalid block hash", null);

      if (currentBlock.PreviousHash != previousBlock.Hash)
        return (currentBlock.Index, "Invalid block previous hash", null);

      if (currentBlock.Hash[..currentBlock.DifficultyAtMining] != new string('0', currentBlock.DifficultyAtMining))
        return (currentBlock.Index, "Invalid block hash difficulty", null);

      if (currentBlock.MerkleRoot != _hashingService.ComputeMerkleRoot(currentBlock.Transactions))
        return (currentBlock.Index, "Invalid block merkle root", null);

      var result = ValidateBlockTransactions(currentBlock, [.. Chain.Take(i)]);
      if (result != null)
        return (currentBlock.Index, result.Value.Message, result.Value.Transaction?.Id);
    }
    return null;
  }

  public bool IsTransactionInChain(Guid id)
  {
    return _existingTransactions.Any(et => et.Id == id);
  }

  public (Block, string)? FindFirstInvalidBlock()
  {
    for (int i = 1; i < Chain.Count; i++)
    {
      var currentBlock = Chain[i];
      var previousBlock = Chain[i - 1];

      if (currentBlock.Transactions.Count != 0)
        continue;

      if (currentBlock.Hash != _hashingService.ComputeHash(currentBlock))
        return (currentBlock, "Invalid hash");

      if (currentBlock.PreviousHash != previousBlock.Hash)
        return (currentBlock, "Incorrect previous hash");

      if (currentBlock.Hash[..currentBlock.DifficultyAtMining] != new string('0', currentBlock.DifficultyAtMining))
        return (currentBlock, "Incorrect difficulty");
    }

    return null;
  }

  public (bool isSuccess, int? countOfTries, int? counfOfRepainedBlocks) RepairChain(int startIndex)
  {
    if (startIndex >= Chain.Count || startIndex < 0) return (false, null, null);

    var chainToRepair = Chain[startIndex..];
    string? previousHash = null;
    int countOfRepaired = 0;
    int countOfTries = 0;

    foreach (var block in chainToRepair)
    {
      previousHash ??= startIndex == 0 ? Chain[0].PreviousHash : Chain[startIndex - 1].Hash;
      block.PreviousHash = previousHash;

      _miningService.MineBlock(block, block.DifficultyAtMining);
      previousHash = block.Hash;
      countOfTries += block.Nonce;
      countOfRepaired++;
    }

    return (true, countOfTries, countOfRepaired);
  }

  public Block? FindBlockByIndex(int index)
  {
    if (index < 0 || Chain.Count <= index)
    {
      return null;
    }

    return Chain[index];
  }

  public (Transaction transaction, int blockIndex)? FindTransactionById(Guid id)
  {
    foreach (var block in Chain)
      foreach (var transaction in block.Transactions)
        if (transaction.Id == id) return (transaction, block.Index);

    return null;
  }

  public List<Transaction> GetAllUserTransactions(string user, string? filterBy = "")
  {
    var userTransactions = new List<Transaction>();

    foreach (var block in Chain)
    {
      foreach (var transaction in block.Transactions)
      {
        bool isFromMatch = transaction.From == user && (filterBy == "" || filterBy == "from");
        bool isToMatch = transaction.To == user && (filterBy == "" || filterBy == "to");

        if (isFromMatch || isToMatch)
        {
          userTransactions.Add(transaction);
        }
      }
    }

    return userTransactions;
  }

  public Block? FindByEvent(string text)
  {
    foreach (Block block in Chain)
      if (block.Transactions.Any(t => t.From.Contains(text) || t.To.Contains(text)))
        return block;

    return null;
  }

  public string? ValidateTransactions(IEnumerable<Transaction> transactions)
  {
    foreach (var transaction in transactions)
    {
      var errorMessage = ValidateTransaction(transaction, transactions);

      if (errorMessage != null) return errorMessage;
    }

    return null;
  }

  public (string Message, Transaction? Transaction)? ValidateBlockTransactions(Block block, List<Block> chain)
  {
    if (block.Transactions == null || block.Transactions.Count > _maxTransactionsPerBlock || block.Transactions.Count <= 0)
      return ("Invalid block transactions count", null);

    var rewardTransaction = block.Transactions.FirstOrDefault();

    if (rewardTransaction == null ||
        !rewardTransaction.IsCoinBase ||
        rewardTransaction.Ammount != GetCurrentReward(chain.Count) ||
        rewardTransaction.From != "COINBASE" ||
        string.IsNullOrWhiteSpace(rewardTransaction.To))
      return ("Invalid reward transaction", rewardTransaction);

    var ids = chain.SelectMany(b => b.Transactions).Select(t => t.Id).ToHashSet();
    var accepted = new List<Transaction>();

    foreach (var tx in block.Transactions)
    {
      if (tx == rewardTransaction) continue;

      if (tx.IsCoinBase || ids.Contains(tx.Id))
        return ("Block cannot contain more that one coinbase transaction", tx);

      var (isValid, _) = TransactionService.ValidateTransaction(tx);

      if (!isValid) return ("Transaction is invalid", tx);

      if (!_balanceService.HasSufficientBalance(tx.From, tx.Ammount, chain, accepted))
        return ("Transaction has not sufficient balance", tx);

      accepted.Add(tx);
    }

    return null;
  }
  public string? ValidateTransaction(Transaction transaction, IEnumerable<Transaction> transactions)
  {
    var (isValid, errorMessage) = TransactionService.ValidateTransaction(transaction);

    if (!isValid)
      return errorMessage;

    if (IsTransactionInChain(transaction.Id))
      return $"Transaction with id {transaction.Id} is already exists";

    if (_existingTransactions.Contains(transaction))
      return "Transaction is already in block chain";

    if (!_balanceService.HasSufficientBalance(
          transaction.From,
          transaction.Ammount,
          Chain,
          transactions.Where(t => t.Id != transaction.Id)))
      return "Transaction have not enough ammount of coin";

    return null;
  }

  private void AdjustDifficulty()
  {
    var recent = Chain.Where(b => b.Index > 0).TakeLast(_adjustmentInterval).ToList();

    if (recent.Count == 0) return;

    var avgTime = recent.Average(b => b.MiningDuration);

    if (avgTime < _targetBlockTime)
    {
      Difficulty++;
    }
    else if (avgTime > _targetBlockTime)
    {
      Difficulty = Math.Max(1, Difficulty - 1);
    }
  }



  private void RebuildExistingTransactions()
  {
    _existingTransactions.Clear();
    _existingTransactions.AddRange(Chain.SelectMany(b => b.Transactions));
  }

  private void AddGenesysBlock()
  {
    var genesysBlock = new Block
    {
      Index = 0,
      TimeStamp = DateTime.UnixEpoch,
      Transactions = [],
      TransactionHashesAtAdd = [],
      PreviousHash = "0",
      DifficultyAtMining = Difficulty
    };

    genesysBlock.MerkleRoot = _hashingService.ComputeMerkleRoot(genesysBlock.Transactions);
    _miningService.MineBlockSingleThread(genesysBlock, Difficulty);
    Chain.Add(genesysBlock);
  }
}
