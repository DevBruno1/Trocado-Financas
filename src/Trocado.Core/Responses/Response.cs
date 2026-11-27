namespace Trocado.Core.Responses;

public class Response<TData>
{
    public Response(TData? data, int statusCode = Configuration.DefaultStatusCode, string? message = null)
    {
        Data = data;
        Message = message;
        StatusCode = statusCode;
    }

    public TData? Data { get; set; }
    public string? Message { get; set; }
    public int StatusCode { get; set; }

    public bool IsSuccess => StatusCode >= 200 && StatusCode <= 299;
}