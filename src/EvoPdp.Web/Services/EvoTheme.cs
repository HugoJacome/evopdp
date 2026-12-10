using MudBlazor;

namespace EvoPdp.Web.Services;

/// <summary>EvoWeb tokens (manual, Anexo A). Dials: experimentation 2, density compact/comfortable, motion 1.</summary>
public static class EvoTheme
{
    public static readonly MudTheme Theme = new()
    {
        PaletteLight = new PaletteLight
        {
            Primary = "#0F4C3A",
            PrimaryDarken = "#003D2C",
            Secondary = "#7FAE32",
            Tertiary = "#2F6FA8",
            Info = "#2F6FA8",
            Success = "#4E9A3A",
            Warning = "#E9B949",
            Error = "#C93C3C",
            Background = "#F4F6F3",
            Surface = "#FFFFFF",
            AppbarBackground = "#FFFFFF",
            AppbarText = "#1B2420",
            DrawerBackground = "#003D2C",
            DrawerText = "#FFFFFF",
            TextPrimary = "#1B2420",
            TextSecondary = "#5C6B63",
            LinesDefault = "#E2E8E3",
            TableLines = "#EDF1EE",
            Divider = "#E2E8E3",
        },
        Typography = new Typography
        {
            Default = new DefaultTypography { FontFamily = ["Manrope", "system-ui", "sans-serif"], FontSize = "0.875rem" },
            H4 = new H4Typography { FontFamily = ["Manrope", "sans-serif"], FontWeight = "800", FontSize = "1.75rem" },
            H5 = new H5Typography { FontFamily = ["Manrope", "sans-serif"], FontWeight = "800", FontSize = "1.35rem" },
            H6 = new H6Typography { FontFamily = ["Manrope", "sans-serif"], FontWeight = "700", FontSize = "1.05rem" },
            Button = new ButtonTypography { FontFamily = ["Manrope", "sans-serif"], FontWeight = "700", TextTransform = "none" },
        },
        LayoutProperties = new LayoutProperties { DefaultBorderRadius = "9px" },
    };
}
