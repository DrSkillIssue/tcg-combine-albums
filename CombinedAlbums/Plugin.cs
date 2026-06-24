using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;

namespace CombinedAlbums;

/// <summary>
/// The BepInEx plugin entry point. Binds configuration and applies the Harmony patches that
/// splice the combined-album buttons into the collection binder and Quick Fill screens.
/// </summary>
[BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
[BepInDependency(EplPluginGuid)]
public sealed class Plugin : BaseUnityPlugin
{
    /// <summary>The GUID of the Enhanced Prefab Loader plugin, declared as a hard dependency.</summary>
    private const string EplPluginGuid = "EnhancedPrefabLoader";

    /// <summary>The fully-qualified EPL service type that populates the collection binder's expansion menu.</summary>
    private const string BinderService = "EnhancedPrefabLoader.Core.Services.Internal.CollectionBinderService";

    /// <summary>The fully-qualified EPL service type that populates the card expansion selection screen used by Quick Fill.</summary>
    private const string ExpansionPickerService = "EnhancedPrefabLoader.Core.Services.Internal.CardExpansionSelectService";

    /// <summary>The name of the menu-population method to patch on each EPL service.</summary>
    private const string PopulateMethod = "PopulateMainMenu";

    /// <summary>Whether injected buttons are placed at the top of their menu rather than the bottom.</summary>
    internal static ConfigEntry<bool> InsertAtTop = null!;

    /// <summary>The configured label for the modded-cards (All Pokemon) button.</summary>
    private static ConfigEntry<string> _pokemonLabel = null!;

    /// <summary>The configured label for the base-game-cards (All Tetramon) button.</summary>
    private static ConfigEntry<string> _tetramonLabel = null!;

    /// <summary>Whether the modded-cards button is shown.</summary>
    private static ConfigEntry<bool> _showPokemon = null!;

    /// <summary>Whether the base-game-cards button is shown.</summary>
    private static ConfigEntry<bool> _showTetramon = null!;

    /// <summary>Gets the configured label for the modded-cards (All Pokemon) button.</summary>
    internal static string PokemonLabel => _pokemonLabel.Value;

    /// <summary>Gets the configured label for the base-game-cards (All Tetramon) button.</summary>
    internal static string TetramonLabel => _tetramonLabel.Value;

    /// <summary>Gets a value indicating whether the modded-cards button is shown.</summary>
    internal static bool ShowPokemonButton => _showPokemon.Value;

    /// <summary>Gets a value indicating whether the base-game-cards button is shown.</summary>
    internal static bool ShowTetramonButton => _showTetramon.Value;

    /// <summary>The Harmony instance that owns every patch applied by this plugin.</summary>
    private readonly Harmony _harmony = new(MyPluginInfo.PLUGIN_GUID);

    /// <summary>Unity lifecycle entry point: binds configuration and applies all patches.</summary>
    private void Awake()
    {
        var enabled = Config.Bind("General", "Enabled", true, "Master switch.");
        _pokemonLabel = Config.Bind("General", "PokemonButtonLabel", "All Pokemon", "All Pokemon button label.");
        _tetramonLabel = Config.Bind("General", "TetramonButtonLabel", "All Tetramon", "All Tetramon button label.");
        _showPokemon = Config.Bind("General", "ShowPokemonButton", true, "Show the All Pokemon button.");
        _showTetramon = Config.Bind("General", "ShowTetramonButton", true, "Show the All Tetramon button.");
        InsertAtTop = Config.Bind("General", "InsertAtTop", true, "Buttons at top of menu (else bottom).");

        if (!enabled.Value)
            return;

        PatchMenu(BinderService, nameof(MenuPatch.BinderPostfix));
        PatchMenu(ExpansionPickerService, nameof(MenuPatch.QuickFillScreenPostfix));
        PatchAlbum();
        PatchQuickFill();
    }

    /// <summary>Removes every patch applied by this plugin on shutdown.</summary>
    private void OnDestroy() => _harmony.UnpatchSelf();

    /// <summary>
    /// Applies a postfix that injects the combined-album buttons into the expansion menu produced
    /// by an EPL service's <see cref="PopulateMethod"/> method.
    /// </summary>
    /// <param name="serviceType">The fully-qualified name of the EPL service type to patch.</param>
    /// <param name="postfix">The name of the <see cref="MenuPatch"/> postfix method to apply.</param>
    private void PatchMenu(string serviceType, string postfix)
    {
        var target = AccessTools.Method(AccessTools.TypeByName(serviceType), PopulateMethod);
        _harmony.Patch(target, postfix: new HarmonyMethod(AccessTools.Method(typeof(MenuPatch), postfix)));
    }

    /// <summary>Applies the patches that drive the combined-album binder mode.</summary>
    private void PatchAlbum()
    {
        var t = typeof(CombinedAlbum);
        var album = typeof(CollectionBinderFlipAnimCtrl);
        Patch(album, "OnPressSwitchExpansion", t, nameof(CombinedAlbum.SwitchExpansionPrefix), null);
        Patch(album, "UpdateBinderAllCardUI", t, nameof(CombinedAlbum.UpdateBinderAllCardUIPrefix), null, Priority.First);
        Patch(album, "OnSortingMethodUpdated", t, nameof(CombinedAlbum.OnSortingMethodUpdatedPrefix), nameof(CombinedAlbum.OnSortingMethodUpdatedPostfix));
    }

    /// <summary>Applies the patches that drive the Quick Fill "All" group behavior.</summary>
    private void PatchQuickFill()
    {
        var t = typeof(QuickFill);
        var screen = typeof(BulkDonationBoxQuickFillScreen);
        Patch(screen, "OpenScreen", t, null, nameof(QuickFill.OpenScreenPostfix));
        Patch(screen, "OnCardExpansionUpdated", t, null, nameof(QuickFill.OnCardExpansionUpdatedPostfix));
        Patch(screen, "OnPressQuickFillButton", t, nameof(QuickFill.OnPressQuickFillButtonPrefix), null);
    }

    /// <summary>Applies a prefix and/or postfix to a game method.</summary>
    /// <param name="target">The game type declaring the method.</param>
    /// <param name="method">The name of the method to patch.</param>
    /// <param name="patches">The type declaring the patch methods.</param>
    /// <param name="prefix">The name of the prefix patch, or <see langword="null"/> for none.</param>
    /// <param name="postfix">The name of the postfix patch, or <see langword="null"/> for none.</param>
    /// <param name="priority">The Harmony priority for the prefix patch.</param>
    private void Patch(System.Type target, string method, System.Type patches, string prefix, string postfix, int priority = Priority.Normal)
    {
        var pre = prefix != null ? new HarmonyMethod(AccessTools.Method(patches, prefix)) { priority = priority } : null;
        var post = postfix != null ? new HarmonyMethod(AccessTools.Method(patches, postfix)) : null;
        _harmony.Patch(AccessTools.Method(target, method), prefix: pre, postfix: post);
    }
}
