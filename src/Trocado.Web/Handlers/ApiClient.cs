using System.Net.Http.Json;
using System.Text.Json;
using Trocado.Core.Responses;

namespace Trocado.Web.Handlers;

// Toda chamada à Api passa por aqui, e SEMPRE volta um Response<T> (nunca exceção para a tela).
// A Api responde em 3 formatos, e este é o lugar que entende os três:
//   1. O envelope Response<T> de sempre (sucesso, 404, 409, 401, 429, 500...)
//   2. ValidationProblem (400 do AddValidation): { "errors": { "Campo": ["mensagem"] } }
//   3. Nada: a Api está fora do ar (HttpRequestException)
public class ApiClient(HttpClient http)
{
    public const string Name = "api";
    private const string Offline = "Não foi possível conectar ao servidor. Verifique sua internet e tente de novo.";

    public Task<Response<T>> GetAsync<T>(string url) => SendAsync<T>(() => http.GetAsync(url));
    public Task<Response<T>> PostAsync<T>(string url, object body) => SendAsync<T>(() => http.PostAsJsonAsync(url, body));
    public Task<Response<T>> PutAsync<T>(string url, object body) => SendAsync<T>(() => http.PutAsJsonAsync(url, body));
    public Task<Response<T>> DeleteAsync<T>(string url) => SendAsync<T>(() => http.DeleteAsync(url));

    private static async Task<Response<T>> SendAsync<T>(Func<Task<HttpResponseMessage>> send)
    {
        HttpResponseMessage response;
        try
        {
            response = await send();
        }
        catch (HttpRequestException)
        {
            return new Response<T>(default, 503, Offline);
        }

        var status = (int)response.StatusCode;
        var json = await response.Content.ReadAsStringAsync();

        if (response.Content.Headers.ContentType?.MediaType == "application/problem+json")
            return new Response<T>(default, status, ReadProblemMessage(json));

        try
        {
            var envelope = JsonSerializer.Deserialize<Response<T>>(json, JsonSerializerOptions.Web);
            if (envelope is not null)
                return envelope;
        }
        catch (JsonException)
        {
            // corpo fora do padrão: cai na mensagem genérica abaixo
        }

        return new Response<T>(default, status, "Ocorreu um erro inesperado. Tente novamente.");
    }

    // Junta as mensagens de validação numa frase só ("Informe o e-mail. A senha precisa...")
    private static string ReadProblemMessage(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("errors", out var errors))
                return string.Join(" ", errors.EnumerateObject()
                    .SelectMany(field => field.Value.EnumerateArray().Select(m => m.GetString())));
        }
        catch (JsonException)
        {
        }

        return "Confira os dados enviados.";
    }
}
