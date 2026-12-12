using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows;
using System.Windows.Media;
using Color = System.Drawing.Color;
using SystemColors = System.Drawing.SystemColors;
using Forms = System.Windows.Forms;

namespace MiuDesktop;

internal sealed class PetTrayMenu : Forms.ContextMenuStrip
{
    private readonly Func<SettingsThemeMode> selectedTheme;
    private bool? darkPalette;

    public PetTrayMenu(Func<SettingsThemeMode> selectedTheme)
    {
        this.selectedTheme = selectedTheme;
        ShowImageMargin = false;
    }

    protected override void OnOpening(CancelEventArgs e)
    {
        ApplyTheme();
        base.OnOpening(e);
    }

    private void ApplyTheme()
    {
        if (Forms.SystemInformation.HighContrast)
        {
            darkPalette = null;
            RenderMode = Forms.ToolStripRenderMode.System;
            BackColor = SystemColors.Menu;
            ForeColor = SystemColors.MenuText;
            return;
        }

        bool dark = SettingsAppearance.UsesDarkPalette(selectedTheme());
        if (dark == darkPalette)
            return;

        var colors = new MenuColors(SettingsAppearance.LoadPalette(dark));
        Renderer = new Forms.ToolStripProfessionalRenderer(colors) { RoundedEdges = false };
        BackColor = colors.ToolStripDropDownBackground;
        ForeColor = colors.Text;
        darkPalette = dark;
    }

    private sealed class MenuColors(ResourceDictionary palette) : Forms.ProfessionalColorTable
    {
        private readonly Color surface = Read(palette, "Surface");
        private readonly Color highlight = Read(palette, "Hovered");
        private readonly Color line = Read(palette, "Line");
        public Color Text { get; } = Read(palette, "Text");

        public override Color ToolStripDropDownBackground => surface;
        public override Color MenuBorder => line;
        public override Color MenuItemSelected => highlight;
        public override Color MenuItemBorder => line;
        public override Color SeparatorDark => line;
        public override Color SeparatorLight => line;

        private static Color Read(ResourceDictionary palette, string key)
        {
            var color = ((SolidColorBrush)palette[key]).Color;
            return Color.FromArgb(color.R, color.G, color.B);
        }
    }
}
