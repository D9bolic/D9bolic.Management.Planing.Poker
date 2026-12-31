using D9bolic.UI.Blazor.Controls.Themes;
using MudBlazor;

namespace D9bolic.PlanningPoker.UI.Blazor.Client.Themes;

/// <summary>
/// Builds the PlanningPoker-domain <see cref="MudTheme"/> using the shared
/// <see cref="AccentThemeBuilder"/> over <see cref="ObsidianTheme"/> base,
/// with the PlanningPokerOrange (#ff7043) accent triple.
/// </summary>
public static class PlanningPokerAccentTheme
{
    public static MudTheme Theme { get; } = AccentThemeBuilder.Build(
        primary: AccentColors.PlanningPokerOrange,
        primaryDarken: AccentColors.PlanningPokerOrangeDark,
        primaryLighten: AccentColors.PlanningPokerOrangeLight);
}
