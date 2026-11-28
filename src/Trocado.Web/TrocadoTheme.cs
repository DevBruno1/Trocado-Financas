using MudBlazor;

namespace Trocado.Web;

// Direção visual: editorial e minimalista.
// - Neutros quentes (fundo "papel", texto grafite) e UM acento: verde-pinho escuro, sóbrio.
//   Latão aparece só em detalhes (Secondary).
// - Tipografia em dupla: Instrument Serif nos títulos (sofisticação de revista) e
//   Manrope na interface (sans geométrica, ótima para números).
// - Sem sombras: profundidade com bordas de 1px (ver app.css). Cantos de 12px.
public static class TrocadoTheme
{
    private static readonly string[] Sans = ["Manrope", "system-ui", "-apple-system", "Segoe UI", "sans-serif"];
    private static readonly string[] Serif = ["Instrument Serif", "Georgia", "serif"];

    public static readonly MudTheme Theme = new()
    {
        PaletteLight = new PaletteLight
        {
            Primary = "#1F3D36",          // verde-pinho escuro
            PrimaryContrastText = "#F7F6F2",
            Secondary = "#B08D57",        // latão, para detalhes
            Tertiary = "#3D5A80",
            Success = "#2F6B4F",
            Warning = "#B7791F",
            Error = "#A33A2B",            // tijolo, menos agressivo que o vermelho puro
            Info = "#3D5A80",

            Background = "#F7F6F2",       // papel
            Surface = "#FFFFFF",
            AppbarBackground = "rgba(247, 246, 242, 0.82)", // translúcida (blur no app.css)
            AppbarText = "#1C1B19",
            DrawerBackground = "#F7F6F2",
            DrawerText = "#1C1B19",
            DrawerIcon = "#6B6862",

            TextPrimary = "#1C1B19",      // grafite, quase preto
            TextSecondary = "#6B6862",
            ActionDefault = "#6B6862",
            Divider = "#E7E4DC",
            LinesDefault = "#E7E4DC",
            LinesInputs = "#D6D2C8",
            TableLines = "#EFECE6",
        },

        // Escuro na mesma linguagem: neutros QUENTES (não preto puro + cinza azulado genérico).
        // O pinho escuro sumiria no fundo escuro, então o acento clareia para um verde-sálvia;
        // o latão e o tijolo também clareiam para manter o contraste de leitura.
        PaletteDark = new PaletteDark
        {
            Primary = "#8CC5B0",          // sálvia: o pinho "aceso" para fundo escuro
            PrimaryContrastText = "#10201B",
            Secondary = "#CDAE7A",        // latão claro
            Tertiary = "#8FA9CC",
            Success = "#7FC49B",
            Warning = "#E0B15C",
            Error = "#E0796A",            // tijolo claro
            Info = "#8FA9CC",

            Black = "#0E0E0D",
            Background = "#141413",       // carvão quente
            BackgroundGray = "#1A1918",
            Surface = "#1C1B19",
            AppbarBackground = "rgba(20, 20, 19, 0.82)",
            AppbarText = "#ECEAE4",
            DrawerBackground = "#141413",
            DrawerText = "#ECEAE4",
            DrawerIcon = "#A19D94",

            TextPrimary = "#ECEAE4",      // papel, invertido
            TextSecondary = "#A19D94",
            TextDisabled = "#6B6862",
            ActionDefault = "#A19D94",
            ActionDisabled = "#5A5751",
            ActionDisabledBackground = "#2A2926",
            Divider = "#2E2C28",
            LinesDefault = "#2E2C28",
            LinesInputs = "#45423D",
            TableLines = "#262522",
            TableHover = "rgba(236, 234, 228, 0.04)",
            OverlayDark = "rgba(0, 0, 0, 0.6)",
        },

        Typography = new Typography
        {
            Default = new DefaultTypography { FontFamily = Sans, FontSize = ".9375rem", LineHeight = "1.6", LetterSpacing = "0" },
            H1 = new H1Typography { FontFamily = Serif, FontSize = "3.5rem", FontWeight = "400", LineHeight = "1.05", LetterSpacing = "-.01em" },
            H2 = new H2Typography { FontFamily = Serif, FontSize = "2.75rem", FontWeight = "400", LineHeight = "1.1", LetterSpacing = "-.01em" },
            H3 = new H3Typography { FontFamily = Serif, FontSize = "2.25rem", FontWeight = "400", LineHeight = "1.15", LetterSpacing = "0" },
            H4 = new H4Typography { FontFamily = Serif, FontSize = "1.875rem", FontWeight = "400", LineHeight = "1.2", LetterSpacing = "0" },
            H5 = new H5Typography { FontFamily = Sans, FontSize = "1.25rem", FontWeight = "600", LineHeight = "1.4", LetterSpacing = "-.01em" },
            H6 = new H6Typography { FontFamily = Sans, FontSize = "1rem", FontWeight = "600", LineHeight = "1.5", LetterSpacing = "0" },
            Subtitle1 = new Subtitle1Typography { FontFamily = Sans, FontWeight = "500" },
            Body1 = new Body1Typography { FontFamily = Sans, FontSize = ".9375rem", LineHeight = "1.6" },
            Body2 = new Body2Typography { FontFamily = Sans, FontSize = ".875rem", LineHeight = "1.55" },
            Button = new ButtonTypography { FontFamily = Sans, FontWeight = "600", TextTransform = "none", LetterSpacing = "0" },
            Caption = new CaptionTypography { FontFamily = Sans, FontSize = ".75rem", LetterSpacing = ".02em" },
            Overline = new OverlineTypography { FontFamily = Sans, FontSize = ".6875rem", FontWeight = "600", LetterSpacing = ".14em" },
        },

        LayoutProperties = new LayoutProperties
        {
            DefaultBorderRadius = "12px",
            AppbarHeight = "64px",
            DrawerWidthLeft = "248px",
        },
    };
}
