using System.Text.Json.Serialization;

namespace ExampleRagDotNet.Models;
public class ChatResponse
{
    [JsonPropertyName("message")]
    public Message Message { get; set; }
}