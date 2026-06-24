using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace CombinedAlbums;

/// <summary>
/// Drives the "All" group behavior on the Card Storage Shelf / Bulk Donation Quick Fill screen.
/// Because the game saves a single expansion per shelf, a chosen group is applied for the current
/// session only and is cleared when the screen reopens.
/// </summary>
internal static class QuickFill
{
    /// <summary>The group selected from the expansion picker but not yet confirmed by the game.</summary>
    private static CombinedAlbum.Scope? _pending;

    /// <summary>The group currently applied to the open Quick Fill screen, or <see langword="null"/> when none.</summary>
    private static CombinedAlbum.Scope? _active;

    /// <summary>The screen's <c>m_CurrentCardExpansionType</c> field, driven per-set without a real expansion switch.</summary>
    private static readonly FieldInfo ExpansionTypeField = AccessTools.Field(typeof(BulkDonationBoxQuickFillScreen), "m_CurrentCardExpansionType");

    /// <summary>The screen's <c>m_MaxCapacity</c> field, used to stop the fill at shelf capacity.</summary>
    private static readonly FieldInfo MaxCapacityField = AccessTools.Field(typeof(BulkDonationBoxQuickFillScreen), "m_MaxCapacity");

    /// <summary>The screen's <c>m_MaxTypeCount</c> field, used to enforce the per-fill distinct-type limit.</summary>
    private static readonly FieldInfo MaxTypeCountField = AccessTools.Field(typeof(BulkDonationBoxQuickFillScreen), "m_MaxTypeCount");

    /// <summary>The screen's <c>m_IsWorkingOnTask</c> field, set so the game treats the combined fill as in progress.</summary>
    private static readonly FieldInfo WorkingField = AccessTools.Field(typeof(BulkDonationBoxQuickFillScreen), "m_IsWorkingOnTask");

    /// <summary>The screen's <c>RunBundleCardBulkFunction</c> method, invoked once per expansion in the group.</summary>
    private static readonly MethodInfo RunFill = AccessTools.Method(typeof(BulkDonationBoxQuickFillScreen), "RunBundleCardBulkFunction");

    /// <summary>
    /// Records the selected group and primes the game's expansion selection to the group's first
    /// expansion so the picker closes cleanly.
    /// </summary>
    /// <param name="scope">The combined group to activate.</param>
    internal static void Select(CombinedAlbum.Scope scope)
    {
        _pending = scope;
        CSingleton<CardExpansionSelectScreen>.Instance.OnPressButton((int)CombinedAlbum.FirstExpansion(scope));
    }

    /// <summary>Postfix for <c>OpenScreen</c>: clears any pending or active group when the screen reopens.</summary>
    internal static void OpenScreenPostfix()
    {
        _active = null;
        _pending = null;
    }

    /// <summary>
    /// Postfix for <c>OnCardExpansionUpdated</c>: promotes the pending group to active and updates
    /// the on-screen label to reflect the group rather than the individual expansion.
    /// </summary>
    /// <param name="__instance">The Quick Fill screen instance.</param>
    internal static void OnCardExpansionUpdatedPostfix(BulkDonationBoxQuickFillScreen __instance)
    {
        _active = _pending;
        _pending = null;
        if (_active != null)
            __instance.m_CardExpansionText.text = _active == CombinedAlbum.Scope.Modded ? Plugin.PokemonLabel : Plugin.TetramonLabel;
    }

    /// <summary>
    /// Prefix for <c>OnPressQuickFillButton</c>: when a group is active, gathers each set's eligible
    /// cards via the game's per-set fill, then round-robins across the sets into one fill so shelf
    /// space is shared fairly between them — rather than the first set consuming all capacity — up to
    /// the shelf's card-count and distinct-type limits.
    /// </summary>
    /// <param name="__instance">The Quick Fill screen instance.</param>
    /// <returns>
    /// <see langword="false"/> to skip the original fill when a group is active; otherwise
    /// <see langword="true"/> to run the stock per-set fill.
    /// </returns>
    internal static bool OnPressQuickFillButtonPrefix(BulkDonationBoxQuickFillScreen __instance)
    {
        if (_active == null)
            return true;

        var origExpansion = (ECardExpansionType)ExpansionTypeField.GetValue(__instance);
        int capacity = (int)MaxCapacityField.GetValue(__instance);
        int typeLimit = (int)MaxTypeCountField.GetValue(__instance);

        var perSet = new List<List<CompactCardDataAmount>>();
        foreach (ECardExpansionType expansion in CombinedAlbum.GetExpansions(_active.Value))
        {
            ExpansionTypeField.SetValue(__instance, expansion);
            MaxCapacityField.SetValue(__instance, capacity);
            MaxTypeCountField.SetValue(__instance, typeLimit);
            RunFill.Invoke(__instance, null);

            var owned = new List<CompactCardDataAmount>();
            foreach (CompactCardDataAmount card in __instance.m_CompactCardDataList)
                if (card.amount > 0)
                    owned.Add(card);
            if (owned.Count > 0)
                perSet.Add(owned);
        }

        var accumulated = new List<CompactCardDataAmount>();
        var cursors = new int[perSet.Count];
        int totalCards = 0;
        bool tookOne = true;
        while (tookOne && totalCards < capacity && accumulated.Count < typeLimit)
        {
            tookOne = false;
            for (int s = 0; s < perSet.Count && totalCards < capacity && accumulated.Count < typeLimit; s++)
            {
                if (cursors[s] >= perSet[s].Count)
                    continue;

                CompactCardDataAmount card = perSet[s][cursors[s]++];
                if (card.amount > capacity - totalCards)
                    card.amount = capacity - totalCards;
                accumulated.Add(card);
                totalCards += card.amount;
                tookOne = true;
            }
        }

        MaxCapacityField.SetValue(__instance, capacity);
        MaxTypeCountField.SetValue(__instance, typeLimit);
        ExpansionTypeField.SetValue(__instance, origExpansion);
        __instance.m_CompactCardDataList = accumulated;
        WorkingField.SetValue(__instance, true);
        __instance.m_TaskFinishCirlceGrp.SetActive(true);
        return false;
    }
}
