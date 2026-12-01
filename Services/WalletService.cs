using System.Security.Cryptography;
using System.Text;
using BlockChainSample.Models;

namespace BlockChainSample.Services;

public class WalletService
{
  private List<Wallet> Wallets { get; set; } = [];

  public Wallet? CreateWallet(string name)
  {
    name = name?.Trim() ?? string.Empty;

    if (string.IsNullOrWhiteSpace(name) || FindByName(name) != null)
      return null;

    using var ecdsa = ECDsa.Create();
    var privateKey = ecdsa.ExportECPrivateKey();
    var publicKey = ecdsa.ExportSubjectPublicKeyInfo();
    var address = ComputeAddress(publicKey);

    var wallet = new Wallet(address, publicKey, privateKey, name);
    Wallets.Add(wallet);

    return wallet;
  }

  public (Wallet? wallet, string? error) InsertWallet(string name, byte[] publicKey, byte[]? privateKey = null)
  {
    name = name?.Trim() ?? string.Empty;

    if (string.IsNullOrWhiteSpace(name))
      return (null, "Wallet alias cannot be empty.");

    if (FindByName(name) is { } existingName)
      return (null, $"Wallet with alias '{existingName.Name}' already exists.");

    if (publicKey is not { Length: > 0 })
      return (null, "Public key cannot be empty.");

    if (!IsValidPublicKey(publicKey))
      return (null, "Public key is not a valid ECDSA public key.");

    var address = ComputeAddress(publicKey);

    if (FindByAddress(address) is { } existingKey)
      return (null, $"A wallet with this public key already exists as '{existingKey.Name}'.");

    if (privateKey is { Length: > 0 } && !PrivateKeyMatchesPublicKey(privateKey, publicKey))
      return (null, "Private key is invalid or does not match the public key.");

    var wallet = new Wallet(address, publicKey, privateKey is { Length: > 0 } ? privateKey : null, name);
    Wallets.Add(wallet);

    return (wallet, null);
  }

  public IEnumerable<Wallet> GetWallets() => [.. Wallets];

  public Wallet? FindByName(string name) =>
    Wallets.FirstOrDefault(w => string.Equals(w.Name, name, StringComparison.OrdinalIgnoreCase));

  public Wallet? FindByAddress(string address) => Wallets.FirstOrDefault(w => w.Address == address);

  public static bool VerifySignature(byte[] publicKey, byte[] data, byte[] signature)
  {
    using var ecdsa = ECDsa.Create();
    ecdsa.ImportSubjectPublicKeyInfo(publicKey, out _);

    return ecdsa.VerifyData(data, signature, HashAlgorithmName.SHA256);
  }

  private static string ComputeAddress(byte[] publicKey) =>
    string.Concat(Convert.ToBase64String(publicKey).TakeLast(10));

  private static bool IsValidPublicKey(byte[] publicKey)
  {
    try
    {
      using var ecdsa = ECDsa.Create();
      ecdsa.ImportSubjectPublicKeyInfo(publicKey, out _);

      return true;
    }
    catch
    {
      return false;
    }
  }

  private static bool PrivateKeyMatchesPublicKey(byte[] privateKey, byte[] publicKey)
  {
    try
    {
      var data = Encoding.UTF8.GetBytes("wallet-key-validation");

      using var privateEcdsa = ECDsa.Create();
      privateEcdsa.ImportECPrivateKey(privateKey, out _);
      var signature = privateEcdsa.SignData(data, HashAlgorithmName.SHA256);

      using var publicEcdsa = ECDsa.Create();
      publicEcdsa.ImportSubjectPublicKeyInfo(publicKey, out _);

      return publicEcdsa.VerifyData(data, signature, HashAlgorithmName.SHA256);
    }
    catch
    {
      return false;
    }
  }
}
