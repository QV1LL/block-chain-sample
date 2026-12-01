using System.Security.Cryptography;

namespace BlockChainSample.Models;

public class Wallet(string address, byte[] publicKey, byte[]? privateKey = null, string? name = null)
{
  public string Name { get; set; } = name ?? string.Empty;
  public string Address { get; set; } = address;
  public byte[] PublicKey { get; set; } = publicKey;
  public byte[]? PrivateKey { get; set; } = privateKey;

  public bool HasPrivateKey => PrivateKey is { Length: > 0 };

  public byte[] Sign(byte[] data)
  {
    var privateKey = PrivateKey;

    if (privateKey is not { Length: > 0 })
      throw new InvalidOperationException($"Wallet '{Name}' does not have a private key.");

    using var ecdsa = ECDsa.Create();
    ecdsa.ImportECPrivateKey(privateKey, out _);

    return ecdsa.SignData(data, HashAlgorithmName.SHA256);
  }

  public override string ToString()
  {
    return $"""
    Name: {Name}
    Address: {Address}
    Public key: {PublicKey}
    """;
  }
}
