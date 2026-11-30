using System.Text.Json;
using BlockChainSample.Models;

namespace BlockChainSample.Services;

public sealed class BlockChainStore(string path)
{
  private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
  private readonly string _path = path;
  private readonly Lock _lock = new();

  public BlockChainStore()
    : this(Path.Combine(AppContext.BaseDirectory, "blockchain.json")) { }

  public bool Exists => File.Exists(_path);

  public BlockChainState? Load()
  {
    lock (_lock)
    {
      if (!File.Exists(_path)) return null;
      try
      {
        return JsonSerializer.Deserialize<BlockChainState>(File.ReadAllText(_path), Options);
      }
      catch (Exception ex)
      {
        Console.WriteLine($"Failed to load blockchain: {ex.Message}");
        return null;
      }
    }
  }

  public void Save(BlockChainState state)
  {
    lock (_lock)
    {
      try
      {
        var temp = _path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(state, Options));
        File.Move(temp, _path, overwrite: true);
      }
      catch (Exception ex)
      {
        Console.WriteLine($"Failed to save blockchain: {ex.Message}");
      }
    }
  }

  public void BackupCorrupt()
  {
    lock (_lock)
    {
      if (!File.Exists(_path)) return;
      File.Move(_path, _path + ".corrupt", overwrite: true);
    }
  }
}

