using System.Net.Http.Json;
using System.Text.Json;
using Trocado.Core.Responses;

namespace Trocado.Web.Handlers;

// Toda chamada à Api passa por aqui, e SEMPRE volta um Response<T> (nunca exceção para a tela).
// A Api responde em 3 formatos, e este é o lugar que entende os três:
//   1. O envelope Response<T> / PagedResponse<T> de sempre (sucesso, 404, 409, 401, 429, 500...)
//   2. ValidationProblem (400 do AddValidation): { "errors": { "Campo": ["mensagem"] } }
//   3. Nada: a Api está fora do ar (HttpRequestException)
public class ApiClient(HttpClient http)
{
    private const string Offline = "Não foi possível conectar ao servidor. Verifique sua internet e tente de novo.";
    private const string Unexpected = "Ocorreu um erro inesperado. Tente novamente.";

    public Task<Response<T>> GetAsync<T>(string url)
        => SendAsync(() => http.GetAsync(url), (status, message) => new Response<T>(default, status, message));

    public Task<Response<T>> PostAsync<T>(string url, object body)
        => SendAsync(() => http.PostAsJsonAsync(url, body), (status, message) => new Response<T>(default, status, message));

    public Task<Response<T>> PutAsync<T>(string url, object body)
        => SendAsync(() => http.PutAsJsonAsync(url, body), (status, message) => new Response<T>(default, status, message));

    public Task<Response<T>> DeleteAsync<T>(string url)
        => SendAsync(() => http.DeleteAsync(url), (status, message) => new Response<T>(default, status, message));

    // A Api está de pé (e falando com o banco)? Usado pelo aviso "acordando o servidor"
    public async Task<bool> IsHealthyAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await http.GetAsync("health", cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException)
        {
            return false;
        }
    }

    // Listas paginadas: o mesmo envelope, com TotalCount/CurrentPage/PageSize a mais
    public Task<PagedResponse<T>> GetPagedAsync<T>(string url)
        => SendAsync(() => http.GetAsync(url),
            (status, message) => new PagedResponse<T>(default, 0, statusCode: status, message: message));

    // Arquivos (relatório): no sucesso vem o ARQUIVO, não o envelope; no erro, o formato de sempre
    public async Task<Response<FileDownload?>> GetFileAsync(string url)
    {
        HttpResponseMessage response;
        try
        {
            response = await http.GetAsync(url);
        }
        catch (HttpRequestException)
        {
            return new Response<FileDownload?>(null, 503, Offline);
        }

        if (!response.IsSuccessStatusCode)
            return await ReadEnvelopeAsync(response,
                (status, message) => new Response<FileDownload?>(null, status, message));

        var file = new FileDownload(
            await response.Content.ReadAsByteArrayAsync(),
            response.Content.Headers.ContentDisposition?.FileNameStar
                ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"')
                ?? "relatorio",
            response.Content.Headers.ContentType?.MediaType ?? "application/octet-stream");

        return new Response<FileDownload?>(file, (int)response.StatusCode);
    }

    // TEnvelope = Response<T> ou PagedResponse<T>; "error" monta o envelope quando não há um no corpo
    private static async Task<TEnvelope> SendAsync<TEnvelope>(Func<Task<HttpResponseMessage>> send,
        Func<int, string, TEnvelope> error) where TEnvelope : class
    {
        HttpResponseMessage response;
        try
        {
            response = await send();
        }
        catch (HttpRequestException)
        {
            return error(503, Offline);
        }

        return await ReadEnvelopeAsync(response, error);
    }

    private static async Task<TEnvelope> ReadEnvelopeAsync<TEnvelope>(HttpResponseMessage response,
        Func<int, string, TEnvelope> error) where TEnvelope : class
    {
        var status = (int)response.StatusCode;
        var json = await response.Content.ReadAsStringAsync();

        if (response.Content.Headers.ContentType?.MediaType == "application/problem+json")
            return error(status, ReadProblemMessage(json));

        try
        {
            var envelope = JsonSerializer.Deserialize<TEnvelope>(json, JsonSerializerOptions.Web);
            if (envelope is not null)
                return envelope;
        }
        catch (JsonException)
        {
            // corpo fora do padrão: cai na mensagem genérica abaixo
        }

        return error(status, Unexpected);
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
