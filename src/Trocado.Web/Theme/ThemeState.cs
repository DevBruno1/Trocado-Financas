namespace Trocado.Web.Theme;

// Decide se o app está claro ou escuro, e avisa quem estiver ouvindo (App.razor) quando muda.
//
// Regra: a ESCOLHA do usuário (botão) vence; sem escolha, vale a preferência do SISTEMA
// (Windows/celular), e o app acompanha se o sistema mudar com ele aberto.
public class ThemeState(IThemeStorage storage)
{
    private const string Dark = "dark";
    private const string Light = "light";

    private bool _userChose;

    public bool IsDarkMode { get; private set; }

    public event Action? Changed;

    // Chamado uma vez, quando o MudThemeProvider já sabe a preferência do sistema
    public async Task InitializeAsync(bool systemPrefersDark)
    {
        var saved = await storage.GetAsync();
        _userChose = saved is Dark or Light;
        Set(_userChose ? saved == Dark : systemPrefersDark);
    }

    // O sistema mudou (ex.: o Windows passou para escuro à noite): só obedece se o usuário não escolheu
    public void OnSystemChanged(bool systemPrefersDark)
    {
        if (!_userChose)
            Set(systemPrefersDark);
    }

    // O botão da barra: alterna e guarda. A partir daqui, a escolha do usuário manda.
    public async Task ToggleAsync()
    {
        _userChose = true;
        Set(!IsDarkMode);
        await storage.SetAsync(IsDarkMode ? Dark : Light);
    }

    private void Set(bool isDark)
    {
        if (IsDarkMode == isDark)
            return;

        IsDarkMode = isDark;
        Changed?.Invoke();
    }
}
