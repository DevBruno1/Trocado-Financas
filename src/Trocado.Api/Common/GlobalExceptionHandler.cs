using Microsoft.AspNetCore.Diagnostics;
using Trocado.Core.Responses;

namespace Trocado.Api.Common;

// Rede de segurança da Api: pega QUALQUER exceção que ninguém tratou
// (banco fora do ar, bug, null inesperado...) e transforma em uma resposta 500 padronizada.
//
// - IExceptionHandler: o contrato que o ASP.NET chama quando uma exceção "escapa" do endpoint.
// - ILogger: recebido pela DI (a classe USA um logger, não É um logger).
public class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        // 0. Erro de QUEM CHAMOU, não do servidor: o ASP.NET não conseguiu ler o request
        //    (JSON quebrado, data em formato errado, parâmetro obrigatório faltando na URL).
        //    Vira 400, e só um aviso no log: não é bug nosso.
        if (exception is BadHttpRequestException badRequest)
        {
            logger.LogWarning("Requisição inválida em {Method} {Path}: {Reason}",
                httpContext.Request.Method, httpContext.Request.Path, badRequest.Message);

            httpContext.Response.StatusCode = badRequest.StatusCode;
            await httpContext.Response.WriteAsJsonAsync(
                new Response<object>(null, badRequest.StatusCode, "Requisição inválida. Confira os dados enviados."),
                cancellationToken);
            return true;
        }

        // 1. O erro de verdade vai para o LOG (só o desenvolvedor vê): tipo, mensagem e stack trace
        logger.LogError(exception, "Erro inesperado em {Method} {Path}",
            httpContext.Request.Method, httpContext.Request.Path);

        // 2. O cliente recebe uma mensagem genérica, no mesmo envelope Response de sempre.
        //    NUNCA exception.Message: pode conter nome de tabela, connection string, caminho de arquivo...
        var response = new Response<object>(
            null, StatusCodes.Status500InternalServerError, "Ocorreu um erro inesperado. Tente novamente.");

        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await httpContext.Response.WriteAsJsonAsync(response, cancellationToken);

        // 3. true = "tratei"; o ASP.NET não precisa fazer mais nada com essa exceção
        return true;
    }
}
