using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace MakersMark;

/// <summary>
/// The Reforge window, opened from a piece of gear's Reforge button. Every slot is listed, free and filled; the player picks a
/// known tradition for any of them from a list grouped by the stat it changes, and sees what all the picks together do to the
/// item's real stat values after repeats shrink, what they cost and who will do it. Reforge places one order for all of them; a
/// master carries out one pick per job. Built for a colony that knows many traditions and gear with several slots.
/// </summary>
public class Dialog_Reforge : Window
{
    private enum SortBy { Stat, Strength }

    private sealed class Choice
    {
        public Tradition tradition;
        public CraftBonusDef bonus;
        public AcceptanceReport report;
        public string shortReason;
        public float share;
        public int seals;
        /// <summary>What the choice adds to its stat in this slot, after shrinking: what "best" compares.</summary>
        public float Worth => tradition.percent * share;
    }

    private sealed class Group
    {
        public string key;
        public CraftBonusDef bonus;
        public List<Choice> choices;
        public Choice Best => choices.OrderByDescending(c => c.tradition.percent).First();
        public int Ready => choices.Count(c => c.report.Accepted);
    }

    private const float HeaderHeight = 80f, SlotsWidth = 270f, Gap = 12f, RowHeight = 34f, GroupHeight = 30f, SlotHeight = 52f,
        BottomHeight = 196f, RequirementsHeight = 74f, Icon = 24f;
    private static readonly Color Muted = new Color(0.6f, 0.6f, 0.6f), Bad = new Color(1f, 0.48f, 0.42f),
        Good = new Color(0.56f, 0.82f, 0.44f), Warn = new Color(0.91f, 0.76f, 0.35f), Section = new Color(1f, 1f, 1f, 0.05f),
        BarBack = new Color(1f, 1f, 1f, 0.12f), BarFill = new Color(0.79f, 0.66f, 0.31f);

    private readonly Thing item;
    private readonly CompMakerTags tags;
    // The slot being picked for, counted over all slots: below Filled a filled slot to replace, from Filled on a free one.
    private int slot;
    // The pick for each slot, or null to leave it as it is.
    private readonly Tradition[] picks;
    private bool autoPicked;
    private Choice hovered;
    // The row hovered last frame: the slots are drawn before the list finds this frame's.
    private Choice lastHovered;
    // What the Reforge button would do now, for the Enter key.
    private AcceptanceReport lastReport;
    private readonly HashSet<string> expanded = new HashSet<string>();
    private readonly QuickSearchWidget search = new QuickSearchWidget();
    private Vector2 scroll;

    // Remembered between openings, so a player who filters or sorts once keeps it.
    private static bool onlyReady;
    private static SortBy sortBy = SortBy.Stat;

    public Dialog_Reforge(Thing item)
    {
        this.item = item;
        tags = CompMakerTags.Of(item);
        picks = new Tradition[tags?.SlotCapacity ?? 0];
        // Gear already waiting for a master opens on its order, so changing it starts from what was asked for.
        var order = ReforgeOrders.Current?.OrderFor(item);
        if (order != null)
        {
            autoPicked = true;
            int free = Filled;
            foreach (var pick in order.picks)
            {
                int at = pick.slot >= 0 ? pick.slot : free++;
                if (at < picks.Length) picks[at] = pick.tradition;
            }
        }
        // An empty free slot if there is one, else the first picked slot, so the list opens on something to pick or change.
        int firstPicked = Array.FindIndex(picks, p => p != null);
        slot = NextEmpty(-1) ?? Math.Max(0, firstPicked);
        doCloseX = true;
        forcePause = true;
        absorbInputAroundWindow = true;
        closeOnClickedOutside = true;
    }

    public override Vector2 InitialSize => new Vector2(980f, 800f);

    public override void DoWindowContents(Rect inRect)
    {
        if (tags == null || item.Destroyed || !item.Spawned) { Close(); return; }
        var map = item.Map;
        var groups = Groups(map);
        var best = groups.SelectMany(g => g.choices).Where(c => c.report.Accepted).OrderByDescending(c => c.Worth).FirstOrDefault();
        if (best != null && expanded.Count == 0) expanded.Add(groups.First(g => g.choices.Contains(best)).key);
        // On opening, the strongest speciality that can be reforged now goes in the first slot picked for, and the next empty
        // slot is selected, so one click adds a second trait.
        if (!autoPicked)
        {
            autoPicked = true;
            if (best != null)
            {
                Pick(best.tradition);
                groups = Groups(map);
                best = groups.SelectMany(g => g.choices).Where(c => c.report.Accepted).OrderByDescending(c => c.Worth).FirstOrDefault();
            }
        }

        DrawHeader(new Rect(inRect.x, inRect.y, inRect.width - 30f, HeaderHeight));
        float top = inRect.y + HeaderHeight + 8f;
        var order = ReforgeOrders.Current?.OrderFor(item);
        if (order != null)
        {
            DrawOrderBanner(new Rect(inRect.x, top, inRect.width, 34f), order);
            top += 42f;
        }
        var body = new Rect(inRect.x, top, inRect.width, inRect.yMax - top - BottomHeight - Gap);
        DrawSlots(new Rect(body.x, body.y, SlotsWidth, body.height), groups);
        hovered = null;
        DrawChoices(new Rect(body.x + SlotsWidth + Gap, body.y, body.width - SlotsWidth - Gap, body.height), groups, best);

        var bottom = new Rect(inRect.x, inRect.yMax - BottomHeight, inRect.width, BottomHeight);
        Widgets.DrawLineHorizontal(bottom.x, bottom.y - Gap / 2f, bottom.width);
        DrawSummary(bottom, map);
        lastHovered = hovered;
        Text.Anchor = TextAnchor.UpperLeft;
        Text.Font = GameFont.Small;
        GUI.color = Color.white;
    }

    // ---- The tags that count now, and the picks laid over them. ----

    private List<Tradition> Current() => tags.Tags.Take(tags.SlotCapacity).ToList();

    private int Filled => Math.Min(tags.Tags.Count, tags.SlotCapacity);

    /// <summary>The slot as an order names it: a filled slot's index, or -1 for a free one.</summary>
    private int OrderSlot(int index) => index < Filled ? index : -1;

    /// <summary>The picks, with a hovered row previewed in the selected slot.</summary>
    private Tradition[] Plan(Tradition hover = null)
    {
        var plan = (Tradition[])picks.Clone();
        if (hover != null && slot < plan.Length) plan[slot] = hover;
        return plan;
    }

    /// <summary>The tags the gear would carry with these picks: replaced slots in place, then the new traits.</summary>
    private List<Tradition> Planned(Tradition[] plan)
    {
        var set = Current();
        for (int i = 0; i < plan.Length && i < set.Count; i++)
            if (plan[i] != null) set[i] = plan[i];
        for (int i = set.Count; i < plan.Length; i++)
            if (plan[i] != null) set.Add(plan[i]);
        return set;
    }

    private List<ReforgePick> ToPicks(Tradition[] plan)
    {
        var list = new List<ReforgePick>();
        for (int i = 0; i < plan.Length; i++)
            if (plan[i] != null) list.Add(new ReforgePick(plan[i], OrderSlot(i)));
        return list;
    }

    /// <summary>The next free slot without a pick after this one, wrapping round; null when every free slot has one.</summary>
    private int? NextEmpty(int after)
    {
        for (int step = 1; step <= picks.Length; step++)
        {
            int i = ((after + step) % picks.Length + picks.Length) % picks.Length;
            if (i >= Filled && picks[i] == null) return i;
        }
        return null;
    }

    /// <summary>Puts the tradition in the selected slot and moves on to the next empty free slot.</summary>
    private void Pick(Tradition tradition)
    {
        picks[slot] = tradition;
        slot = NextEmpty(slot) ?? slot;
    }

    // ---- Header: the item, its quality and slots, and its traits as chips. ----

    private void DrawHeader(Rect rect)
    {
        var iconRect = new Rect(rect.x, rect.y, 64f, 64f);
        Widgets.DrawMenuSection(iconRect);
        Widgets.ThingIcon(iconRect.ContractedBy(6f), item);
        float x = iconRect.xMax + 12f;
        Text.Font = GameFont.Medium;
        Widgets.Label(new Rect(x, rect.y, rect.width - x, 32f), "MakersMark_ReforgeTitle".Translate(item.LabelCapNoCount));
        Text.Font = GameFont.Small;
        GUI.color = Muted;
        string quality = item.TryGetQuality(out var q) ? q.GetLabel().CapitalizeFirst() : "";
        Widgets.Label(new Rect(x, rect.y + 30f, rect.width - x, 22f), "MakersMark_ReforgeSubtitle".Translate(quality, tags.SlotCapacity));
        GUI.color = Color.white;
        float cx = x;
        foreach (var tag in Current())
        {
            string text = tag.Describe();
            float w = Text.CalcSize(text).x + 16f;
            var chip = new Rect(cx, rect.y + 54f, w, 24f);
            Widgets.DrawBoxSolid(chip, Section);
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(chip, text);
            Text.Anchor = TextAnchor.UpperLeft;
            cx += w + 6f;
        }
    }

    // "Ordered: Totheberium -15% aim time, in a free slot. Waiting for a master craftsman." with a Cancel order button.
    private void DrawOrderBanner(Rect rect, ReforgeOrder order)
    {
        Widgets.DrawBoxSolid(rect, new Color(Warn.r, Warn.g, Warn.b, 0.15f));
        string what = string.Join(", ", order.picks.Select(p => "MakersMark_ReforgeOrderPick".Translate(p.tradition.DisplayName, p.tradition.Describe(),
            p.slot < 0 ? "MakersMark_ReforgeOrderFree".Translate().Resolve() : "MakersMark_ReforgeOrderSlot".Translate(p.slot + 1).Resolve()).Resolve()));
        string full = "MakersMark_ReforgeOrderBanner".Translate(what).Resolve();
        Text.Anchor = TextAnchor.MiddleLeft;
        GUI.color = Warn;
        var text = new Rect(rect.x + 10f, rect.y, rect.width - 180f, rect.height);
        string shownText = full.Truncate(text.width);
        Widgets.Label(text, shownText);
        if (shownText != full) TooltipHandler.TipRegion(text, full);
        GUI.color = Color.white;
        Text.Anchor = TextAnchor.UpperLeft;
        if (Widgets.ButtonText(new Rect(rect.xMax - 160f, rect.y + 3f, 152f, rect.height - 6f), "MakersMark_ReforgeCancelOrder".Translate()))
            ReforgeOrders.Current.Cancel(item);
    }

    // ---- Left: slot cards and the item's current values for the stats on offer. ----

    private void DrawSlots(Rect rect, List<Group> groups)
    {
        Widgets.DrawMenuSection(rect);
        var inner = rect.ContractedBy(8f);
        GUI.color = Muted;
        Widgets.Label(new Rect(inner.x, inner.y, inner.width, 22f), "MakersMark_ReforgeSlots".Translate(tags.Tags.Count, tags.SlotCapacity));
        GUI.color = Color.white;
        float y = inner.y + 26f;
        // Every slot, with what it holds now and what it is picked to hold, the hovered row previewed in the selected one.
        var plan = Plan(lastHovered?.tradition);
        var planned = Planned(plan);
        var now = Current();
        for (int i = 0; i < picks.Length; i++)
        {
            SlotCard(new Rect(inner.x, y, inner.width, SlotHeight), i, i < now.Count ? now[i] : null, plan[i], planned);
            y += SlotHeight + 6f;
        }

        // Current values of the stats the list offers, so the preview below has something to compare against.
        y += 6f;
        Widgets.DrawLineHorizontal(inner.x, y, inner.width);
        y += 8f;
        GUI.color = Muted;
        Widgets.Label(new Rect(inner.x, y, inner.width, 22f), "MakersMark_ReforgeCurrentEffects".Translate());
        GUI.color = Color.white;
        y += 24f;
        var stats = now.Concat(planned).Select(t => t.Bonus).Where(b => b != null).Concat(groups.Select(g => g.bonus));
        var seen = new List<CraftBonusDef>();
        foreach (var bonus in stats)
        {
            if (seen.Any(s => CompMakerTags.SameStat(s, bonus)) || y + 32f > inner.yMax) continue;
            seen.Add(bonus);
            var row = new Rect(inner.x, y, inner.width, 22f);
            Widgets.Label(row, bonus.LabelCap);
            Text.Anchor = TextAnchor.UpperRight;
            Widgets.Label(row, Value(bonus, CompMakerTags.CombinedFactor(now, bonus)));
            Text.Anchor = TextAnchor.UpperLeft;
            ContributionBar(new Rect(inner.x, y + 22f, inner.width, 6f), bonus, now, planned);
            y += 34f;
        }
    }

    // How much each trait adds to one stat, as segments in its faction's colour, sized by what counts after repeats shrink.
    // When the picks change this stat the bar shows the result: new traits in gold, the others reshrunk, and a tick where the
    // total stands now.
    private void ContributionBar(Rect bar, CraftBonusDef bonus, List<Tradition> now, List<Tradition> planned)
    {
        const float Scale = 30f; // percent across the full width: about the most one stat reaches with repeats
        bool onStat(Tradition t) => t.Bonus != null && CompMakerTags.SameStat(t.Bonus, bonus);
        bool preview = !now.Where(onStat).SequenceEqual(planned.Where(onStat));
        var set = preview ? planned : now;
        Widgets.DrawBoxSolid(bar, BarBack);
        float x = bar.x;
        var tip = new List<string>();
        foreach (var tag in set)
        {
            if (!onStat(tag)) continue;
            float share = CompMakerTags.ShareIn(set, tag);
            float w = bar.width * Mathf.Clamp01(tag.percent * share / Scale);
            bool isNew = preview && !now.Contains(tag);
            var faction = tag.Faction;
            Widgets.DrawBoxSolid(new Rect(x, bar.y, Mathf.Max(0f, w - 1f), bar.height), isNew ? Warn : faction != null ? faction.Color : BarFill);
            x += w;
            tip.Add(tag.DisplayName + ": " + tag.Describe() + (share < 1f ? " " + "MakersMark_TagShare".Translate(Percent(share)) : ""));
        }
        if (preview)
        {
            float total = now.Where(onStat).Sum(t => t.percent * CompMakerTags.ShareIn(now, t));
            Widgets.DrawBoxSolid(new Rect(bar.x + bar.width * Mathf.Clamp01(total / Scale) - 1f, bar.y - 2f, 2f, bar.height + 4f), Color.white);
        }
        if (tip.Count > 0) TooltipHandler.TipRegion(new Rect(bar.x, bar.y - 22f, bar.width, bar.height + 22f), string.Join("\n", tip));
    }

    // One slot: what it holds now, and what it is picked to hold in gold. A trait a pick would overwrite is struck through in red,
    // so what the picks lose is plain. A picked slot has a cross to clear its pick.
    private void SlotCard(Rect card, int index, Tradition old, Tradition pick, List<Tradition> planned)
    {
        if (slot == index) Widgets.DrawHighlightSelected(card);
        else Widgets.DrawBoxSolid(card, Section);
        Widgets.DrawHighlightIfMouseover(card);
        var icon = new Rect(card.x + 8f, card.y + (card.height - Icon) / 2f, Icon, Icon);
        var shownTag = pick ?? old;
        if (shownTag != null) FactionIcon(icon, shownTag);
        else
        {
            GUI.color = Muted;
            Widgets.DrawBox(icon);
            GUI.DrawTexture(icon.ContractedBy(5f), TexButton.Plus);
            GUI.color = Color.white;
        }
        bool hasPick = picks[index] != null;
        float clearWidth = hasPick ? 22f : 0f;
        // The clear cross sits on the title line, so the trait line below has the card's full width.
        var text = new Rect(icon.xMax + 8f, card.y + 6f, card.xMax - icon.xMax - 16f, card.height - 8f);
        string title = pick?.factionName ?? old?.factionName ?? "MakersMark_ReforgeSlotFree".Translate().Resolve();
        GUI.color = pick != null ? Warn : Color.white;
        Widgets.Label(new Rect(text.x, text.y, text.width - clearWidth, 22f), title.Truncate(text.width - clearWidth));

        var detailRect = new Rect(text.x, text.y + 20f, text.width, 22f);
        float x = detailRect.x;
        if (old != null)
        {
            string oldText = old.Describe() + ShareNote(planned, old, pick == null);
            GUI.color = pick != null ? Bad : Muted;
            // A trait being replaced goes in small type, so it and its replacement both fit on the line.
            if (pick != null) Text.Font = GameFont.Tiny;
            string shownOld = oldText.Truncate(pick != null ? detailRect.width * 0.45f : detailRect.width);
            float w = Text.CalcSize(shownOld).x;
            var oldRect = pick != null ? new Rect(x, detailRect.y + 3f, w + 2f, 18f) : new Rect(x, detailRect.y, w + 2f, 22f);
            Widgets.Label(oldRect, shownOld);
            if (pick != null) Widgets.DrawLineHorizontal(x, oldRect.y + 8f, w);
            Text.Font = GameFont.Small;
            x += w + 6f;
            if (pick != null)
                TooltipHandler.TipRegion(card, old.DisplayName + " " + old.Describe() + " → " + pick.DisplayName + " " + pick.Describe());
        }
        if (pick != null)
        {
            GUI.color = Color.white;
            string newText = (old != null ? "→ " : "") + pick.Describe() + ShareNote(planned, pick, true);
            Widgets.Label(new Rect(x, detailRect.y, detailRect.xMax - x, 22f), newText.Truncate(detailRect.xMax - x));
        }
        else if (old == null)
        {
            GUI.color = Muted;
            Widgets.Label(detailRect, "MakersMark_ReforgeSlotEmpty".Translate().Resolve().Truncate(detailRect.width));
        }
        GUI.color = Color.white;

        if (hasPick)
        {
            var clear = new Rect(card.xMax - 22f, card.y + 8f, 14f, 14f);
            TooltipHandler.TipRegion(clear, "MakersMark_ReforgeClearPick".Translate());
            if (Widgets.ButtonImage(clear, TexButton.CloseXSmall))
            {
                picks[index] = null;
                slot = index;
            }
        }
        if (Widgets.ButtonInvisible(card)) slot = index;
    }

    // " (counts 50%)" when the trait counts for less in the planned set; empty otherwise.
    private static string ShareNote(List<Tradition> planned, Tradition tag, bool show)
    {
        if (!show) return "";
        float share = CompMakerTags.ShareIn(planned, tag);
        return share < 1f ? " " + "MakersMark_TagShare".Translate(Percent(share)) : "";
    }

    // ---- Right: search, filter, sort and the grouped list. ----

    private List<Group> Groups(Map map)
    {
        var groups = new List<Group>();
        var cost = Reforging.Cost(item);
        // The materials this row would need on top of the other slots' picks.
        int need = cost.count * (picks.Where((p, i) => p != null && i != slot).Count() + 1);
        bool materialsShort = map != null && Reforging.MaterialsOn(map, cost.thingDef) < need;
        foreach (var tradition in ColonyTraditions.Current.KnownFor(item.def))
        {
            var bonus = tradition.Bonus;
            if (bonus == null || tags.Has(tradition)) continue;
            if (search.filter.Active && !search.filter.Matches(tradition.DisplayName) && !search.filter.Matches(bonus.label)) continue;
            // The count the row shows: a lost tradition's is its relic parts, a faction's its seals.
            int seals = tradition.NeedsRelicPart ? RelicParts.Count(map) : FactionSeals.Count(map, tradition.factionLoadId);
            int partsNeeded = picks.Where((p, i) => p != null && p.NeedsRelicPart && i != slot).Count() + 1;
            // One trait per faction: a speciality picked for another slot is shown there, not offered again.
            int elsewhere = Array.FindIndex(picks, p => p != null && p.SameAs(tradition));
            string shortReason = null;
            AcceptanceReport report;
            if (elsewhere >= 0 && elsewhere != slot)
            {
                report = "MakersMark_ReforgePickedElsewhere".Translate(elsewhere + 1);
                shortReason = "MakersMark_ReforgeShortPicked".Translate(elsewhere + 1);
            }
            else
            {
                report = Reforging.Check(item, tradition, OrderSlot(slot));
                bool noSeal = !Reforging.HasSeal(map, tradition);
                bool noPart = tradition.NeedsRelicPart && seals < partsNeeded;
                if (report.Accepted && noSeal) report = "MakersMark_ReforgeNoSeal".Translate(tradition.DisplayName);
                else if (report.Accepted && noPart) report = "MakersMark_ReforgeNoRelicPart".Translate();
                else if (report.Accepted && materialsShort) report = "MakersMark_ReforgeNoMaterials".Translate(cost.thingDef.label, need);
                if (!report.Accepted)
                    shortReason = noSeal ? "MakersMark_ReforgeShortNoSeal".Translate()
                        : noPart ? "MakersMark_ReforgeShortNoRelicPart".Translate()
                        : materialsShort ? "MakersMark_ReforgeShortNoMaterials".Translate(cost.thingDef.label)
                        : "MakersMark_ReforgeShortUnavailable".Translate();
            }
            if (onlyReady && !report.Accepted) continue;
            var choice = new Choice
            {
                tradition = tradition, bonus = bonus, report = report, seals = seals, shortReason = shortReason,
                share = elsewhere >= 0 && elsewhere != slot ? 1f : CompMakerTags.ShareIn(Planned(Plan(tradition)), tradition),
            };
            string key = bonus.kind + "/" + bonus.stat?.defName + "/" + bonus.wearer;
            var group = groups.Find(g => g.key == key);
            if (group == null) groups.Add(group = new Group { key = key, bonus = bonus, choices = new List<Choice>() });
            group.choices.Add(choice);
        }
        foreach (var g in groups)
            g.choices = g.choices.OrderByDescending(c => c.report.Accepted).ThenByDescending(c => c.tradition.percent).ToList();
        return sortBy == SortBy.Stat
            ? groups.OrderBy(g => g.bonus.label).ToList()
            : groups.OrderByDescending(g => g.Best.tradition.percent).ToList();
    }

    private void DrawChoices(Rect rect, List<Group> groups, Choice best)
    {
        var top = new Rect(rect.x, rect.y, rect.width, 28f);
        search.OnGUI(new Rect(top.x, top.y, 220f, 24f));
        // As wide as its label, so the box sits beside the text rather than out by the sort button.
        string readyLabel = "MakersMark_ReforgeOnlyReady".Translate();
        Widgets.CheckboxLabeled(new Rect(top.x + 232f, top.y, Text.CalcSize(readyLabel).x + 34f, 24f), readyLabel, ref onlyReady);
        string sortLabel = (sortBy == SortBy.Stat ? "MakersMark_ReforgeSortStat" : "MakersMark_ReforgeSortStrength").Translate();
        if (Widgets.ButtonText(new Rect(top.xMax - 180f, top.y, 180f, 24f), sortLabel))
            Find.WindowStack.Add(new FloatMenu(new List<FloatMenuOption>
            {
                new FloatMenuOption("MakersMark_ReforgeSortStat".Translate(), () => sortBy = SortBy.Stat),
                new FloatMenuOption("MakersMark_ReforgeSortStrength".Translate(), () => sortBy = SortBy.Strength),
            }));

        var outer = new Rect(rect.x, rect.y + 34f, rect.width, rect.height - 34f);
        Widgets.DrawMenuSection(outer);
        outer = outer.ContractedBy(4f);
        if (groups.Count == 0)
        {
            GUI.color = Muted;
            Widgets.Label(outer.ContractedBy(4f), (onlyReady || search.filter.Active ? "MakersMark_ReforgeNoneMatch" : "MakersMark_ReforgeNoneLearn").Translate());
            GUI.color = Color.white;
            return;
        }
        bool open(Group g) => search.filter.Active || expanded.Contains(g.key);
        float height = groups.Sum(g => GroupHeight + (open(g) ? g.choices.Count * RowHeight : 0f));
        var view = new Rect(0f, 0f, outer.width - 16f, height);
        Widgets.BeginScrollView(outer, ref scroll, view);
        float y = 0f;
        foreach (var g in groups)
        {
            GroupHeader(new Rect(0f, y, view.width, GroupHeight), g, open(g));
            y += GroupHeight;
            if (!open(g)) continue;
            foreach (var c in g.choices)
            {
                ChoiceRow(new Rect(0f, y, view.width, RowHeight), c, c == best);
                y += RowHeight;
            }
        }
        Widgets.EndScrollView();
    }

    private void GroupHeader(Rect row, Group g, bool isOpen)
    {
        Widgets.DrawLightHighlight(row);
        Widgets.DrawHighlightIfMouseover(row);
        GUI.DrawTexture(new Rect(row.x + 6f, row.y + (row.height - 14f) / 2f, 14f, 14f), isOpen ? TexButton.Collapse : TexButton.Reveal);
        Text.Anchor = TextAnchor.MiddleLeft;
        Widgets.Label(new Rect(row.x + 28f, row.y, row.width * 0.4f, row.height), g.bonus.LabelCap);
        Text.Anchor = TextAnchor.MiddleRight;
        int ready = g.Ready;
        string readyText = "MakersMark_ReforgeGroupReady".Translate(ready, g.choices.Count);
        var right = new Rect(row.x, row.y, row.width - 8f, row.height);
        GUI.color = ready > 0 ? Good : Muted;
        Widgets.Label(right, readyText);
        GUI.color = Muted;
        right.width -= Text.CalcSize(readyText).x + 10f;
        Widgets.Label(right, "MakersMark_ReforgeGroupBest".Translate(g.Best.tradition.Describe()));
        GUI.color = Color.white;
        Text.Anchor = TextAnchor.UpperLeft;
        if (Widgets.ButtonInvisible(row) && !search.filter.Active)
        {
            if (!expanded.Remove(g.key)) expanded.Add(g.key);
        }
    }

    private void ChoiceRow(Rect row, Choice c, bool isBest)
    {
        if (slot < picks.Length && c.tradition.SameAs(picks[slot])) Widgets.DrawHighlightSelected(row);
        Widgets.DrawHighlightIfMouseover(row);
        if (Mouse.IsOver(row)) hovered = c;
        bool ready = c.report.Accepted;
        float x = row.x + 8f;
        var iconRect = new Rect(x, row.y + (row.height - Icon) / 2f, Icon, Icon);
        FactionIcon(iconRect, c.tradition, ready ? 1f : 0.45f);
        RelationMark(iconRect, c.tradition);
        x += Icon + 8f;

        // Columns: name, trait with its strength bar, seals, ready or the reason not.
        float statusWidth = 120f, sealWidth = 56f, traitWidth = Mathf.Min(230f, row.width * 0.36f);
        float nameWidth = row.xMax - x - traitWidth - sealWidth - statusWidth - 16f;
        GUI.color = ready ? Color.white : Muted;
        Text.Anchor = TextAnchor.MiddleLeft;
        var nameRect = new Rect(x, row.y, nameWidth, row.height);
        string name = c.tradition.DisplayName;
        float bestWidth = isBest ? Text.CalcSize("MakersMark_ReforgeBest".Translate()).x + 12f : 0f;
        Widgets.Label(nameRect, name.Truncate(nameWidth - bestWidth));
        if (isBest)
        {
            float after = Mathf.Min(Text.CalcSize(name).x, nameWidth - bestWidth) + 8f;
            GUI.color = Warn;
            Text.Font = GameFont.Tiny;
            Widgets.Label(new Rect(nameRect.x + after, row.y, bestWidth, row.height), "MakersMark_ReforgeBest".Translate());
            Text.Font = GameFont.Small;
        }
        x += nameWidth + 8f;

        GUI.color = ready ? Color.white : Muted;
        Text.Anchor = TextAnchor.UpperLeft;
        var trait = new Rect(x, row.y + 3f, traitWidth, 22f);
        string describe = c.tradition.Describe();
        if (c.share < 1f)
        {
            // The note goes after the trait in small type, and the trait gives way so neither runs into the seal column.
            string counts = "MakersMark_TagShare".Translate(Percent(c.share));
            Text.Font = GameFont.Tiny;
            float countsWidth = Text.CalcSize(counts).x;
            Text.Font = GameFont.Small;
            string shownDescribe = describe.Truncate(traitWidth - countsWidth - 6f);
            Widgets.Label(trait, shownDescribe);
            float describeWidth = Text.CalcSize(shownDescribe).x;
            GUI.color = Warn;
            Text.Font = GameFont.Tiny;
            Widgets.Label(new Rect(trait.x + describeWidth + 6f, trait.y + 3f, countsWidth + 2f, 20f), counts);
            Text.Font = GameFont.Small;
            TooltipHandler.TipRegion(trait, "MakersMark_ReforgeRepeatTip".Translate(c.bonus.label));
        }
        else Widgets.Label(trait, describe.Truncate(traitWidth));
        StrengthBar(new Rect(x, row.y + row.height - 8f, traitWidth - 20f, 4f), c.tradition, c.bonus, ready);
        x += traitWidth + 8f;

        // The colony's own tradition needs no seal, so its row leaves the seal column empty.
        bool needsSeal = c.tradition.NeedsSeal, needsPart = c.tradition.NeedsRelicPart;
        if (needsSeal || needsPart)
        {
            var sealIcon = new Rect(x, row.y + (row.height - 20f) / 2f, 20f, 20f);
            GUI.color = ready ? Color.white : new Color(1f, 1f, 1f, 0.45f);
            Widgets.DefIcon(sealIcon, needsPart ? MakersMarkRelicDefOf.MakersMark_RelicPart : MakersMarkSealDefOf.MakersMark_Seal);
            GUI.color = c.seals > 0 ? Color.white : Muted;
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(new Rect(sealIcon.xMax + 4f, row.y, sealWidth - 24f, row.height), c.seals.ToString());
        }
        Text.Anchor = TextAnchor.MiddleLeft;
        x += sealWidth + 8f;

        GUI.color = ready ? Good : Bad;
        Text.Font = GameFont.Tiny;
        Widgets.Label(new Rect(x, row.y, statusWidth, row.height), ready ? "MakersMark_ReforgeShortReady".Translate().Resolve() : c.shortReason);
        Text.Font = GameFont.Small;
        Text.Anchor = TextAnchor.UpperLeft;
        GUI.color = Color.white;
        // Most rows wait on a seal, so the tooltip says where this faction's seals come from.
        if (!ready) TooltipHandler.TipRegion(row, needsSeal && c.seals < 1 ? c.report.Reason + "\n\n" + SealSources.HowToGet(c.tradition)
            : needsPart && c.seals < 1 ? c.report.Reason + "\n\n" + "MakersMark_RelicPartHint".Translate() : c.report.Reason);
        // Clicking the selected slot's pick again clears it; a row that cannot go in this slot now is not picked.
        if (Widgets.ButtonInvisible(row))
        {
            if (c.tradition.SameAs(picks[slot])) picks[slot] = null;
            else if (ready) Pick(c.tradition);
            else Messages.Message(c.report.Reason, MessageTypeDefOf.RejectInput, historical: false);
        }
    }

    // Where the trait falls in its def's range, such as 15% in a 10-15% range as a full bar.
    private static void StrengthBar(Rect bar, Tradition tradition, CraftBonusDef bonus, bool ready)
    {
        float span = Math.Max(1, bonus.maxPercent - bonus.minPercent);
        float fill = Mathf.Clamp01((tradition.percent - bonus.minPercent + 1f) / (span + 1f));
        Widgets.DrawBoxSolid(bar, BarBack);
        Widgets.DrawBoxSolid(new Rect(bar.x, bar.y, bar.width * fill, bar.height), ready ? BarFill : BarBack * 1.6f);
    }

    // ---- Bottom: what the picks do to real values, everything they need, and the buttons. ----

    private void DrawSummary(Rect rect, Map map)
    {
        var top = new Rect(rect.x, rect.y, rect.width, rect.height - RequirementsHeight);
        var plan = Plan(hovered?.tradition);
        var now = Current();
        var planned = Planned(plan);
        // Each stat the picks touch: the new traits' stats, and the stats of the traits they replace.
        var touched = new List<CraftBonusDef>();
        for (int i = 0; i < plan.Length; i++)
        {
            if (plan[i] == null) continue;
            foreach (var b in new[] { plan[i].Bonus, i < now.Count ? now[i].Bonus : null })
                if (b != null && !touched.Any(t => CompMakerTags.SameStat(t, b))) touched.Add(b);
        }
        if (touched.Count == 0)
        {
            GUI.color = Muted;
            Widgets.Label(top, "MakersMark_ReforgeChoose".Translate());
            GUI.color = Color.white;
        }
        else
        {
            GUI.color = Muted;
            Widgets.Label(new Rect(top.x, top.y, top.width, 22f), "MakersMark_ReforgeResult".Translate());
            GUI.color = Color.white;
            // Up to two stats in large type; more in two columns of small type.
            bool wide = touched.Count <= 2;
            float lineHeight = wide ? 32f : 24f, columnWidth = wide ? top.width : top.width / 2f;
            int perColumn = wide ? 2 : 3;
            Text.Font = wide ? GameFont.Medium : GameFont.Small;
            for (int i = 0; i < touched.Count && i < perColumn * 2; i++)
            {
                var b = touched[i];
                float x = top.x + i / perColumn * columnWidth, y = top.y + 24f + i % perColumn * lineHeight;
                EffectLine(new Rect(x, y, columnWidth - Gap, lineHeight), b, CompMakerTags.CombinedFactor(now, b), CompMakerTags.CombinedFactor(planned, b));
            }
            Text.Font = GameFont.Small;
        }

        DrawRequirements(new Rect(rect.x, rect.yMax - RequirementsHeight, rect.width - 300f, RequirementsHeight), plan, map);

        if (Widgets.ButtonText(new Rect(rect.xMax - 290f, rect.yMax - 34f, 125f, 34f), "CancelButton".Translate())) Close();
        var order = ReforgeOrders.Current?.OrderFor(item);
        var chosen = ToPicks(picks);
        var report = Reforging.CheckOrder(item, chosen, map);
        if (report.Accepted && order != null && order.picks.Count == chosen.Count && chosen.All(p => order.picks.Any(p.SameAs)))
            report = "MakersMark_ReforgeSameOrder".Translate();
        lastReport = report;
        var reforgeButton = new Rect(rect.xMax - 155f, rect.yMax - 34f, 155f, 34f);
        if (!report.Accepted)
        {
            GUI.color = Muted;
            if (chosen.Count > 0) TooltipHandler.TipRegion(reforgeButton, report.Reason);
        }
        string label = order != null ? "MakersMark_ReforgeChangeOrder".Translate().Resolve()
            : chosen.Count > 1 ? "MakersMark_ReforgeGizmoCount".Translate(chosen.Count).Resolve()
            : "MakersMark_ReforgeGizmo".Translate().Resolve();
        bool clicked = Widgets.ButtonText(reforgeButton, label, active: report.Accepted);
        GUI.color = Color.white;
        if (clicked) PlaceOrder();
    }

    // Enter does what the Reforge (or Change order) button does; Escape already closes the window.
    public override void OnAcceptKeyPressed()
    {
        PlaceOrder();
        Event.current?.Use();
    }

    private void PlaceOrder()
    {
        if (!lastReport.Accepted) return;
        Reforging.Order(item, ToPicks(picks));
        Close();
    }

    // "Aim time  1.00 s → 0.85 s  (−15%)", green when the stat gets better and red when worse.
    private void EffectLine(Rect rect, CraftBonusDef bonus, float before, float after)
    {
        string from = Value(bonus, before), to = Value(bonus, after);
        float gain = Strength(bonus, after) - Strength(bonus, before);
        float x = rect.x;
        void part(string text, Color color)
        {
            GUI.color = color;
            float w = Text.CalcSize(text).x;
            Widgets.Label(new Rect(x, rect.y, w + 2f, rect.height), text);
            x += w + 10f;
        }
        part(bonus.LabelCap, Muted);
        part(from, Color.white);
        part("→", Muted);
        part(to, gain > 0.0001f ? Good : gain < -0.0001f ? Bad : Color.white);
        if (HasItemValue(bonus))
        {
            var font = Text.Font;
            Text.Font = GameFont.Small;
            // The traits' total change on the stat, from and to: after a repeat the new total is not what the trait adds.
            string change = Mathf.Approximately(before, 1f) ? Change(bonus, after) : Change(bonus, before) + " → " + Change(bonus, after);
            part("(" + change + ")", gain > 0.0001f ? Good : gain < -0.0001f ? Bad : Muted);
            Text.Font = font;
        }
        GUI.color = Color.white;
    }

    // Everything the order needs, in one checklist beside the buttons: who does it and where, then what all the picks cost
    // together. Shown whatever is picked, so an order nobody can carry out is plain before it is placed. The seal line waits for a pick.
    private void DrawRequirements(Rect rect, Tradition[] plan, Map map)
    {
        GUI.color = Muted;
        Widgets.Label(new Rect(rect.x, rect.y, rect.width, 22f), "MakersMark_ReforgeRequirements".Translate());
        GUI.color = Color.white;
        float row1 = rect.y + 24f, row2 = rect.y + 48f;
        float w1 = rect.width * 0.32f, w2 = rect.width * 0.40f, w3 = rect.width - w1 - w2;
        float x2 = rect.x + w1, x3 = x2 + w2;

        var bench = Bench(map);
        Requirement(new Rect(rect.x, row1, w1 - Gap, 24f), null, "MakersMark_ReforgeStatusMaster".Translate(), Reforging.HasMaster());
        Requirement(new Rect(rect.x, row2, w1 - Gap, 24f), null,
            bench != null ? bench.def.LabelCap.Resolve() : BenchNeeded(), bench != null);

        // Full cost for every trait: each pick is its own job.
        var chosen = plan.Where(p => p != null).ToList();
        int times = Math.Max(1, chosen.Count);
        // Only faction traditions cost a seal; the colony's own needs none, so a plan of only those has no seal line.
        var withSeal = chosen.Where(t => t.NeedsSeal).ToList();
        var cost = Reforging.Cost(item);
        int have = Reforging.MaterialsOn(map, cost.thingDef);
        Requirement(new Rect(x2, row1, w2 - Gap, 24f), cost.thingDef,
            "MakersMark_ReforgeCostMaterial".Translate(cost.thingDef.LabelCap, cost.count * times, have), have >= cost.count * times);
        if (withSeal.Count == 1)
        {
            int seals = FactionSeals.Count(map, withSeal[0].factionLoadId);
            Requirement(new Rect(x2, row2, w2 - Gap, 24f), MakersMarkSealDefOf.MakersMark_Seal,
                "MakersMark_ReforgeCostSeal".Translate(withSeal[0].DisplayName, seals), seals > 0);
        }
        else if (withSeal.Count > 1)
        {
            var counts = withSeal.Select(t => (t, n: FactionSeals.Count(map, t.factionLoadId))).ToList();
            string tip = string.Join("\n", counts.Select(c => "MakersMark_ReforgeCostSeal".Translate(c.t.DisplayName, c.n).Resolve()));
            Requirement(new Rect(x2, row2, w2 - Gap, 24f), MakersMarkSealDefOf.MakersMark_Seal,
                "MakersMark_ReforgeCostSeals".Translate(withSeal.Count), counts.All(c => c.n > 0), tip);
        }

        // A lost tradition costs a relic part in place of a seal; with both kinds picked it sits under the work line.
        int partsNeeded = chosen.Count(t => t.NeedsRelicPart);
        if (partsNeeded > 0)
        {
            int parts = RelicParts.Count(map);
            Requirement(new Rect(withSeal.Count == 0 ? x2 : x3, row2, withSeal.Count == 0 ? w2 - Gap : w3, 24f), MakersMarkRelicDefOf.MakersMark_RelicPart,
                "MakersMark_ReforgeCostRelicPart".Translate(partsNeeded, parts), parts >= partsNeeded);
        }

        // Work is time, not something the colony can lack, so it has no tick.
        Requirement(new Rect(x3, row1, w3, 24f), null,
            "MakersMark_ReforgeCostWork".Translate("PeriodHours".Translate((Reforging.WorkFor(item) * times / GenDate.TicksPerHour).ToString("0.#"))), null);
    }

    // One checklist line: an optional icon, the text (red when missing, cut short with the rest in a tooltip), and the game's
    // green tick or red cross after it.
    private static void Requirement(Rect row, ThingDef icon, string text, bool? ok, string tip = null)
    {
        float x = row.x;
        if (icon != null)
        {
            Widgets.DefIcon(new Rect(x, row.y + 2f, 20f, 20f), icon);
            x += 26f;
        }
        float tick = ok.HasValue ? 26f : 0f;
        float room = row.xMax - x - tick;
        string shownText = text.Truncate(room);
        float w = Mathf.Min(Text.CalcSize(shownText).x + 2f, room);
        var label = new Rect(x, row.y, w, row.height);
        Text.Anchor = TextAnchor.MiddleLeft;
        GUI.color = ok == false ? Bad : Color.white;
        Widgets.Label(label, shownText);
        GUI.color = Color.white;
        Text.Anchor = TextAnchor.UpperLeft;
        if (tip != null) TooltipHandler.TipRegion(label, tip);
        else if (shownText != text) TooltipHandler.TipRegion(label, text);
        if (ok.HasValue)
            GUI.DrawTexture(new Rect(label.xMax + 6f, row.y + (row.height - 18f) / 2f, 18f, 18f), ok.Value ? Widgets.CheckboxOnTex : Widgets.CheckboxOffTex);
    }

    // ---- Values. ----

    /// <summary>
    /// True when the trait changes a stat of the item itself, so its real value can be shown (range in tiles, aim time in
    /// seconds). Not when the stat runs the other way to the trait's name: attack speed lowers the melee cooldown multiplier,
    /// and "100% → 88%" would read as slower, so it is shown as the change, "+12%".
    /// </summary>
    private static bool HasItemValue(CraftBonusDef bonus) =>
        bonus.kind == BonusKind.Stat && !bonus.wearer && bonus.stat != null && !(bonus.reducesStat && !bonus.shownAsReduction);

    /// <summary>The stat as the player reads it with this total factor from the traits: the item's real value where it has one, else the change as a percent.</summary>
    private string Value(CraftBonusDef bonus, float factor)
    {
        if (!HasItemValue(bonus)) return Change(bonus, factor);
        float now = item.GetStatValue(bonus.stat);
        float current = CompMakerTags.CombinedFactor(Current(), bonus);
        float value = current == 0f ? now : now / current * factor;
        // Range and aim time are multipliers on the gun's own range and warm-up; show them in tiles and seconds, as the info card does.
        var verb = item.def.Verbs?.FirstOrDefault(v => v.range > 0f);
        if (verb != null && bonus.stat.defName == "RangedWeapon_RangeMultiplier") return (verb.range * value).ToString("0.#");
        if (verb != null && bonus.stat.defName == "RangedWeapon_WarmupMultiplier")
            return (verb.warmupTime * value).ToString("0.00") + " " + "LetterSecond".Translate();
        return bonus.stat.ValueToString(value, ToStringNumberSense.Absolute);
    }

    /// <summary>A total factor as a change, such as "+19.8%" or "-15%", or "none" when nothing changes the stat.</summary>
    private static string Change(CraftBonusDef bonus, float factor)
    {
        if (Mathf.Approximately(factor, 1f)) return "MakersMark_ReforgeEffectNone".Translate();
        return (bonus.shownAsReduction ? "-" : "+") + (Strength(bonus, factor) * 100f).ToString("0.#") + "%";
    }

    /// <summary>How much the traits help the stat, whichever way the stat should move: 0.15 for -15% aim time and for +15% range.</summary>
    private static float Strength(CraftBonusDef bonus, float factor) => bonus.reducesStat ? 1f - factor : factor - 1f;

    private static string Percent(float share) => (share * 100f).ToString("0.#") + "%";

    // With no ready bench, name the ones that can make this gear, such as "Machining table".
    private string BenchNeeded()
    {
        var benches = Reforging.BenchesFor(item.def);
        return benches.Count == 0 ? "MakersMark_ReforgeStatusBench".Translate().Resolve() : string.Join(", ", benches.Select(b => b.LabelCap.Resolve()));
    }

    private Thing Bench(Map map) =>
        map?.listerBuildings.allBuildingsColonist.Where(b => Reforging.BenchReady(b, item) && !b.IsForbidden(Faction.OfPlayer))
            .OrderBy(b => b.Position.DistanceToSquared(item.Position)).FirstOrDefault();

    // A small square in the colour of the faction's relation to the colony (hostile, neutral, ally) on the icon's corner: it says
    // which seals come from trade and which only from fighting.
    private static void RelationMark(Rect icon, Tradition tradition)
    {
        var faction = tradition.Faction;
        if (faction == null || faction.IsPlayer) return;
        var kind = faction.PlayerRelationKind;
        var mark = new Rect(icon.xMax - 7f, icon.yMax - 7f, 9f, 9f);
        Widgets.DrawBoxSolid(mark, Color.black);
        Widgets.DrawBoxSolid(mark.ContractedBy(1.5f), kind.GetColor());
        TooltipHandler.TipRegion(icon, faction.Name + ": " + kind.GetLabelCap());
    }

    // The faction's own icon in its colour; a plain seal when the faction is gone.
    private static void FactionIcon(Rect rect, Tradition tradition, float alpha = 1f)
    {
        var faction = tradition.Faction;
        if (faction?.def.FactionIcon != null)
        {
            var color = faction.Color;
            GUI.color = new Color(color.r, color.g, color.b, alpha);
            GUI.DrawTexture(rect, faction.def.FactionIcon);
        }
        else
        {
            GUI.color = new Color(1f, 1f, 1f, alpha * 0.8f);
            Widgets.DefIcon(rect, MakersMarkSealDefOf.MakersMark_Seal);
        }
        GUI.color = Color.white;
    }
}
