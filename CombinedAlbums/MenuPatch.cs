using System.Collections.Generic;
using EnhancedPrefabLoader.Core.Components;
using UnityEngine.Events;

namespace CombinedAlbums;

/// <summary>
/// Harmony postfixes that inject the two combined-album buttons into the expansion menus produced
/// by Enhanced Prefab Loader's binder and Quick Fill screens.
/// </summary>
internal static class MenuPatch
{
    /// <summary>
    /// Postfix for the binder service's menu population: injects the two buttons that open the
    /// combined modded-cards and base-game-cards albums.
    /// </summary>
    /// <param name="__result">The menu entries produced by the original method, mutated in place.</param>
    internal static void BinderPostfix(List<NestedMenu.MenuEntry> __result) =>
        Inject(__result, () => CombinedAlbum.Enter(CombinedAlbum.Scope.Modded), () => CombinedAlbum.Enter(CombinedAlbum.Scope.BaseGame));

    /// <summary>
    /// Postfix for the Quick Fill expansion picker's menu population: injects the two buttons that
    /// select the combined modded-cards and base-game-cards Quick Fill groups.
    /// </summary>
    /// <param name="__result">The menu entries produced by the original method, mutated in place.</param>
    internal static void QuickFillScreenPostfix(List<NestedMenu.MenuEntry> __result) =>
        Inject(__result, () => QuickFill.Select(CombinedAlbum.Scope.Modded), () => QuickFill.Select(CombinedAlbum.Scope.BaseGame));

    /// <summary>Injects the modded-cards and base-game-cards buttons into a menu entry list.</summary>
    /// <param name="result">The menu entry list to mutate.</param>
    /// <param name="onPokemon">The click handler for the modded-cards button.</param>
    /// <param name="onTetramon">The click handler for the base-game-cards button.</param>
    /// <remarks>
    /// Each button is added only when its visibility config entry is enabled. Buttons are prepended
    /// when <see cref="Plugin.InsertAtTop"/> is <see langword="true"/>, otherwise appended.
    /// </remarks>
    private static void Inject(List<NestedMenu.MenuEntry> result, UnityAction onPokemon, UnityAction onTetramon)
    {
        var buttons = new List<NestedMenu.MenuEntry>();
        if (Plugin.ShowPokemonButton)
            buttons.Add(new NestedMenu.MenuEntry { Label = Plugin.PokemonLabel, OnClick = onPokemon });
        if (Plugin.ShowTetramonButton)
            buttons.Add(new NestedMenu.MenuEntry { Label = Plugin.TetramonLabel, OnClick = onTetramon });

        if (Plugin.InsertAtTop.Value)
            result.InsertRange(0, buttons);
        else
            result.AddRange(buttons);
    }
}
