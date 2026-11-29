using Trocado.Core.Requests.Account;

namespace Trocado.Tests.Web;

// O handler do Blazor só repassa para a Api: confere a rota e que o link (userId + token) vai no corpo
public class WebPasswordResetHandlerTests
{
    [Fact]
    public async Task Forgot_PostsTheEmail_ToForgotPassword()
    {
        var api = new RecordingApi("""{"data":null,"statusCode":200,"message":"Se houver uma conta..."}""");

        var result = await new Trocado.Web.Handlers.AccountHandler(api.Client())
            .ForgotPasswordAsync(new ForgotPasswordRequest { Email = "ana@teste.com" });

        Assert.Equal(HttpMethod.Post, api.Request!.Method);
        Assert.EndsWith("/v1/account/forgot-password", api.Request.RequestUri!.AbsolutePath);
        Assert.Contains("ana@teste.com", api.Body);
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Reset_PostsTheLinkAndTheNewPassword_ToResetPassword()
    {
        var api = new RecordingApi();

        await new Trocado.Web.Handlers.AccountHandler(api.Client()).ResetPasswordAsync(new ResetPasswordRequest
        {
            UserId = "01a2252e-b6c4-71c3-bfea-5a7a1c6e2289", Token = "abc", Password = "nova-senha-2", ConfirmPassword = "nova-senha-2",
        });

        Assert.EndsWith("/v1/account/reset-password", api.Request!.RequestUri!.AbsolutePath);
        Assert.Contains("01a2252e-b6c4-71c3-bfea-5a7a1c6e2289", api.Body);
        Assert.Contains("\"token\":\"abc\"", api.Body);
    }
}
