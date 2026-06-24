using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace CombinedAlbums;

/// <summary>
/// Implements the combined-album binder mode: flattens a group of expansions into one flippable
/// album and drives the binder's paging, slot fill, sorting, and counters from the flattened list.
/// </summary>
internal static class CombinedAlbum
{
    /// <summary>Identifies which universe of cards a combined album covers.</summary>
    internal enum Scope
    {
        /// <summary>Every modded card sourced from Enhanced Prefab Loader expansions.</summary>
        Modded,

        /// <summary>Every base-game card across all shipped expansions.</summary>
        BaseGame
    }

    /// <summary>
    /// A single card paired with the lookup data needed to render, sort, and total it within a
    /// combined album.
    /// </summary>
    private readonly struct CardEntry
    {
        /// <summary>The card to render; it retains its own expansion so the art is correct.</summary>
        public readonly CardData Card;

        /// <summary>The card's index into the player's per-expansion collected list.</summary>
        public readonly int SaveIndex;

        /// <summary>The card's expansion position, used as the default sort tiebreaker.</summary>
        public readonly int ExpansionOrder;

        /// <summary>Initializes a new entry.</summary>
        /// <param name="card">The card to render.</param>
        /// <param name="saveIndex">The card's index into the per-expansion collected list.</param>
        /// <param name="expansionOrder">The card's expansion position.</param>
        public CardEntry(CardData card, int saveIndex, int expansionOrder)
        {
            Card = card;
            SaveIndex = saveIndex;
            ExpansionOrder = expansionOrder;
        }

        /// <summary>Gets how many copies of this card the player owns.</summary>
        public int Amount => CPlayerData.GetCardCollectedList(Card.expansionType, Card.isDestiny)[SaveIndex];

        /// <summary>Gets the card's market price.</summary>
        public float Price => CPlayerData.GetCardMarketPrice(SaveIndex, Card.expansionType, Card.isDestiny, 0);

        /// <summary>Gets the card's price when owned, otherwise zero (used to rank owned cards first).</summary>
        public float OwnedPrice => Amount > 0 ? Price : 0f;
    }

    /// <summary>Whether the combined-album mode is currently driving the open binder.</summary>
    internal static bool Active;

    /// <summary>Flag set by <see cref="Enter"/> and consumed on the next switch to activate the mode.</summary>
    private static bool _enterNext;

    /// <summary>The cached modded-card list, built once per session.</summary>
    private static List<CardEntry> _modded;

    /// <summary>The cached base-game-card list, built once per session.</summary>
    private static List<CardEntry> _baseGame;

    /// <summary>The unsorted card list for the active scope.</summary>
    private static List<CardEntry> _cardsBase = new();

    /// <summary>The card list in the order currently displayed (sorted).</summary>
    private static List<CardEntry> _cards = new();

    /// <summary>The identity page index list (0..N-1), assigned so every card is its own page anchor.</summary>
    private static int[] _identity = Array.Empty<int>();

    /// <summary>The sorting method currently applied to <see cref="_cards"/>.</summary>
    private static ECollectionSortingType _sorting = ECollectionSortingType.Default;

    /// <summary>The last sorting method sorted into <see cref="_cards"/>; sentinel-initialized to force a first sort.</summary>
    private static ECollectionSortingType _lastSorted = (ECollectionSortingType)(-1);

    /// <summary>The page count for the active album.</summary>
    private static int _maxPage = 1;

    /// <summary>The EPL monster-data lookup delegate, bound to the card expansion library.</summary>
    private static Func<CardData, MonsterData> _monsterData;

    /// <summary>The EPL card expansion library instance, resolved via reflection.</summary>
    private static object _eplLibrary;

    /// <summary>The EPL <c>ModCardData</c> to <see cref="CardData"/> implicit conversion.</summary>
    private static MethodInfo _toCardData;

    /// <summary>Whether the EPL reflection entries have been resolved.</summary>
    private static bool _eplResolved;

    /// <summary>The number of card slots the binder renders per page.</summary>
    private const int CardsPerPage = 12;

    /// <summary>The binder's <c>m_SortingType</c> field, read to track the active sort.</summary>
    private static readonly FieldInfo SortingTypeField = AccessTools.Field(typeof(CollectionBinderFlipAnimCtrl), "m_SortingType");

    /// <summary>The binder's <c>m_MaxIndex</c> field, written with the combined album's page count.</summary>
    private static readonly FieldInfo MaxIndexField = AccessTools.Field(typeof(CollectionBinderFlipAnimCtrl), "m_MaxIndex");

    /// <summary>The binder's <c>m_Index</c> field, read to report the current page to the UI.</summary>
    private static readonly FieldInfo IndexField = AccessTools.Field(typeof(CollectionBinderFlipAnimCtrl), "m_Index");

    /// <summary>The binder's <c>m_SortedIndexList</c> field, repopulated so paging uses the flattened order.</summary>
    private static readonly FieldInfo SortedIndexListField = AccessTools.Field(typeof(CollectionBinderFlipAnimCtrl), "m_SortedIndexList");

    /// <summary>
    /// Opens a combined album for a scope: builds (or reuses) the flat card list, computes paging,
    /// then triggers an expansion switch that <see cref="SwitchExpansionPrefix"/> converts into the
    /// combined-album mode.
    /// </summary>
    /// <param name="scope">Which universe of cards to combine.</param>
    /// <remarks>Does nothing when the scope has no cards.</remarks>
    internal static void Enter(Scope scope)
    {
        _cardsBase = scope == Scope.BaseGame ? GetBaseGameCards() : GetModdedCards();
        if (_cardsBase.Count == 0)
            return;

        _cards = _cardsBase;
        _lastSorted = (ECollectionSortingType)(-1);
        _identity = Identity(_cardsBase.Count);
        _maxPage = Mathf.Max(1, Mathf.CeilToInt(_cardsBase.Count / (float)CardsPerPage));
        _enterNext = true;
        CSingleton<InteractionPlayerController>.Instance.m_CollectionBinderFlipAnimCtrl.m_CollectionBinderUI.OnPressSwitchExpansion(0);
    }

    /// <summary>
    /// Prefix for <c>OnPressSwitchExpansion</c>: activates the combined-album mode when
    /// <see cref="Enter"/> armed it, then clears the one-shot flag.
    /// </summary>
    internal static void SwitchExpansionPrefix()
    {
        Active = _enterNext;
        _enterNext = false;
    }

    /// <summary>
    /// Prefix for <c>OnSortingMethodUpdated</c>: re-sorts the flat list when the selected sort has
    /// changed since the last pass.
    /// </summary>
    /// <param name="__instance">The binder controller instance.</param>
    internal static void OnSortingMethodUpdatedPrefix(CollectionBinderFlipAnimCtrl __instance)
    {
        if (!Active)
            return;

        _sorting = (ECollectionSortingType)SortingTypeField.GetValue(__instance);
        if (_sorting == _lastSorted)
            return;

        _cards = SortCards(_sorting);
        _lastSorted = _sorting;
    }

    /// <summary>
    /// Prefix for <c>UpdateBinderAllCardUI</c>: draws the current page's slots from the flat list
    /// instead of a single expansion.
    /// </summary>
    /// <param name="__instance">The binder controller instance.</param>
    /// <param name="binderIndex">The binder page group being rendered.</param>
    /// <param name="pageIndex">The 1-based page index to render.</param>
    /// <returns>
    /// <see langword="false"/> to skip the original fill while the mode is active; otherwise
    /// <see langword="true"/>.
    /// </returns>
    internal static bool UpdateBinderAllCardUIPrefix(CollectionBinderFlipAnimCtrl __instance, int binderIndex, int pageIndex)
    {
        if (!Active)
            return true;

        BinderPageGrp page = __instance.m_BinderPageGrpList[binderIndex];
        int slots = page.m_CardList.Count;
        bool validPage = pageIndex > 0 && pageIndex <= _maxPage;
        int pageStart = (pageIndex - 1) * CardsPerPage;
        List<CardEntry> cards = _cards;

        for (int slot = 0; slot < slots; slot++)
        {
            int cardIndex = pageStart + slot;
            if (validPage && cardIndex < cards.Count)
            {
                CardEntry entry = cards[cardIndex];
                page.SetSingleCard(slot, entry.Card, entry.Amount, _sorting);
            }
            else
            {
                page.SetSingleCard(slot, null, 0, _sorting);
            }
        }

        return false;
    }

    /// <summary>
    /// Postfix for <c>OnSortingMethodUpdated</c>: fixes the binder's page count, sorted index list,
    /// and the owned/total/value counters so they reflect the full combined set.
    /// </summary>
    /// <param name="__instance">The binder controller instance.</param>
    internal static void OnSortingMethodUpdatedPostfix(CollectionBinderFlipAnimCtrl __instance)
    {
        if (!Active)
            return;

        MaxIndexField.SetValue(__instance, _maxPage);

        var sorted = (List<int>)SortedIndexListField.GetValue(__instance);
        sorted.Clear();
        sorted.AddRange(_identity);

        ComputeTotals(out int owned, out float value);

        CollectionBinderUI ui = __instance.m_CollectionBinderUI;
        ui.SetMaxPage(_maxPage);
        ui.SetCurrentPage((int)IndexField.GetValue(__instance));
        ui.SetMaxCardCollectCount(_cards.Count);
        ui.SetCardCollected(owned, (ECardExpansionType)0);
        ui.SetTotalValue(value);
    }

    /// <summary>
    /// Returns the flat list reordered for the selected sort, mirroring the game's ranking rules.
    /// Owned cards rank first for value-based sorts; <c>Type</c> groups by border then expansion;
    /// the default is expansion order then save index.
    /// </summary>
    /// <param name="sorting">The sort to apply.</param>
    /// <returns>The reordered card list.</returns>
    private static List<CardEntry> SortCards(ECollectionSortingType sorting) => sorting switch
    {
        ECollectionSortingType.Price => _cardsBase.OrderByDescending(e => e.OwnedPrice).ToList(),
        ECollectionSortingType.Amount => _cardsBase.OrderByDescending(e => e.Amount).ToList(),
        ECollectionSortingType.TotalValue => _cardsBase.OrderByDescending(e => e.Price * e.Amount).ToList(),
        ECollectionSortingType.DuplicatePrice => _cardsBase.OrderByDescending(e => e.Amount > 1 ? e.Price : -1f).ToList(),
        ECollectionSortingType.Rarity => _cardsBase.OrderByDescending(e => RarityOf(e.Card)).ThenByDescending(e => e.OwnedPrice).ToList(),
        ECollectionSortingType.Type => _cardsBase.OrderBy(e => (int)e.Card.borderType).ThenBy(e => e.ExpansionOrder).ThenBy(e => e.SaveIndex).ToList(),
        _ => _cardsBase.OrderBy(e => e.ExpansionOrder).ThenBy(e => e.SaveIndex).ToList(),
    };

    /// <summary>Returns the rarity tier of a card via the EPL monster-data lookup.</summary>
    /// <param name="card">The card whose rarity to read.</param>
    /// <returns>The numeric rarity tier.</returns>
    private static int RarityOf(CardData card) => (int)_monsterData(card).Rarity;

    /// <summary>
    /// Computes the owned-card count and total market value across the displayed list.
    /// </summary>
    /// <param name="owned">Receives the count of distinct owned cards.</param>
    /// <param name="value">Receives the total market value of all owned copies.</param>
    private static void ComputeTotals(out int owned, out float value)
    {
        owned = 0;
        value = 0f;
        foreach (CardEntry entry in _cards)
        {
            int amount = entry.Amount;
            if (amount <= 0)
                continue;

            owned++;
            value += entry.Price * amount;
        }
    }

    /// <summary>Builds a 0..count-1 identity array used as the sorted index list.</summary>
    /// <param name="count">The number of cards in the active album.</param>
    /// <returns>An array where element <c>i</c> equals <c>i</c>.</returns>
    private static int[] Identity(int count)
    {
        var identity = new int[count];
        for (int i = 0; i < count; i++)
            identity[i] = i;

        return identity;
    }

    /// <summary>
    /// Enumerates the expansions that belong to a scope: every shipped expansion with monster data
    /// for <see cref="Scope.BaseGame"/>, or every EPL-registered expansion for <see cref="Scope.Modded"/>.
    /// </summary>
    /// <param name="scope">Which universe of expansions to enumerate.</param>
    /// <returns>The expansions in the scope, in registration order.</returns>
    internal static List<ECardExpansionType> GetExpansions(Scope scope)
    {
        EnsureEpl();
        var result = new List<ECardExpansionType>();

        if (scope == Scope.BaseGame)
        {
            for (int exp = 0; exp < (int)ECardExpansionType.MAX; exp++)
            {
                var type = (ECardExpansionType)exp;
                if (InventoryBase.GetShownMonsterList(type)?.Count > 0 && CPlayerData.GetCardCollectedList(type, false) != null)
                    result.Add(type);
            }
        }
        else
        {
            foreach (DictionaryEntry entry in (IDictionary)Traverse.Create(_eplLibrary).Property("CardExpansionData").GetValue())
                result.Add((ECardExpansionType)entry.Key);
        }

        return result;
    }

    /// <summary>Returns the first expansion in a scope, used to prime the picker when a group is selected.</summary>
    /// <param name="scope">Which universe of expansions to query.</param>
    /// <returns>The first expansion in the scope.</returns>
    internal static ECardExpansionType FirstExpansion(Scope scope) => GetExpansions(scope)[0];

    /// <summary>
    /// Builds and caches the base-game card list: every card across every shipped expansion,
    /// including both Ghost variants.
    /// </summary>
    /// <returns>The cached base-game card list.</returns>
    private static List<CardEntry> GetBaseGameCards()
    {
        if (_baseGame != null)
            return _baseGame;

        _baseGame = new List<CardEntry>();
        int order = 0;
        foreach (ECardExpansionType type in GetExpansions(Scope.BaseGame))
        {
            int count = InventoryBase.GetShownMonsterList(type).Count * CPlayerData.GetCardAmountPerMonsterType(type);
            int variants = type == ECardExpansionType.Ghost ? 2 : 1;
            for (int dim = 0; dim < variants; dim++)
                for (int idx = 0; idx < count; idx++)
                    _baseGame.Add(new CardEntry(CPlayerData.GetCardData(idx, type, dim == 1), idx, order));
            order++;
        }

        return _baseGame;
    }

    /// <summary>
    /// Builds and caches the modded-card list by walking every EPL expansion and converting each
    /// registered card to a <see cref="CardData"/>.
    /// </summary>
    /// <returns>The cached modded-card list.</returns>
    private static List<CardEntry> GetModdedCards()
    {
        if (_modded != null)
            return _modded;

        EnsureEpl();
        _modded = new List<CardEntry>();
        int order = 0;
        foreach (DictionaryEntry expansion in (IDictionary)Traverse.Create(_eplLibrary).Property("CardExpansionData").GetValue())
        {
            foreach (DictionaryEntry card in (IDictionary)Traverse.Create(expansion.Value).Property("Cards").GetValue())
            {
                var data = (CardData)_toCardData.Invoke(null, new[] { card.Value });
                _modded.Add(new CardEntry(data, CPlayerData.GetCardSaveIndex(data), order));
            }
            order++;
        }

        return _modded;
    }

    /// <summary>
    /// Resolves the EPL reflection entries (the card expansion library, the monster-data lookup,
    /// and the <c>ModCardData</c> conversion) once per session.
    /// </summary>
    private static void EnsureEpl()
    {
        if (_eplResolved)
            return;

        _eplResolved = true;
        Type modCardData = AccessTools.TypeByName("EnhancedPrefabLoader.Core.Models.Runtime.ModCardData");
        _toCardData = AccessTools.Method(modCardData, "op_Implicit", new[] { modCardData });
        object assets = Traverse.Create(AccessTools.TypeByName("EnhancedPrefabLoader.Core.EplRuntimeData")).Property("Assets").GetValue();
        _eplLibrary = Traverse.Create(assets).Property("CardExpansionLibrary").GetValue();
        MethodInfo getMonsterData = AccessTools.Method(_eplLibrary.GetType(), "GetMonsterData", new[] { typeof(CardData) });
        _monsterData = (Func<CardData, MonsterData>)getMonsterData.CreateDelegate(typeof(Func<CardData, MonsterData>), _eplLibrary);
    }
}
