using System.Text.Json.Serialization;

namespace Trocado.Core.Requests;

public abstract class Request
{
    [JsonIgnore]
    public Guid UserId { get; set; }
}