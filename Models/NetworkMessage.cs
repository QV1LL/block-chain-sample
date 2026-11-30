
using System.Text.Json;

namespace BlockChainSample.Models;

public class NetworkMessage(string type, JsonElement data = default)
{
  public string Type { get; } = type;
  public JsonElement Data { get; set; } = data.ValueKind == JsonValueKind.Undefined
                                        ? JsonSerializer.SerializeToElement(new { })
                                        : data;
}
