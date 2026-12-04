using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace MakersMark;

/// <summary>Lets the player pick a gear category and a candidate for a colony quest. Reused by every quest that names both.</summary>
public class Dialog_FoundingOffer : Window
{
    private readonly List<Pawn> candidates;
    private readonly List<GearCategory> categories;
    private readonly Action<Pawn, GearCategory> onConfirm;
    private readonly TaggedString? noCandidate;
    private Pawn candidate;
    private GearCategory? category;
    private Vector2 scrollCandidates, scrollCategories;

    private readonly string titleKey;

    public Dialog_FoundingOffer(List<Pawn> candidates, List<GearCategory> categories, Action<Pawn, GearCategory> onConfirm, string titleKey = "MakersMark_FoundingDialogTitle", TaggedString? noCandidate = null)
    {
        this.titleKey = titleKey;
        this.noCandidate = noCandidate;
        this.candidates = candidates;
        this.categories = categories;
        this.onConfirm = onConfirm;
        doCloseX = true;
        absorbInputAroundWindow = false;
        forcePause = true;
    }

    public override Vector2 InitialSize => new Vector2(560f, 520f);

    public override void DoWindowContents(Rect inRect)
    {
        Text.Font = GameFont.Medium;
        Widgets.Label(new Rect(0f, 0f, inRect.width, 34f), titleKey.Translate());
        Text.Font = GameFont.Small;
        float half = inRect.width / 2f - 6f, top = 44f, listHeight = inRect.height - top - 52f;
        Widgets.Label(new Rect(0f, top, half, 24f), "MakersMark_FoundingPickCategory".Translate());
        Widgets.Label(new Rect(half + 12f, top, half, 24f), "MakersMark_FoundingPickCandidate".Translate());
        DoList(new Rect(0f, top + 26f, half, listHeight - 26f), ref scrollCategories, categories.Count, i =>
        {
            var c = categories[i];
            return (c.Label(), category == c, () => category = c);
        });
        if (candidates.Count == 0)
            Widgets.Label(new Rect(half + 12f, top + 26f, half, listHeight - 26f), noCandidate ?? "MakersMark_FoundingNoCandidate".Translate());
        else
            DoList(new Rect(half + 12f, top + 26f, half, listHeight - 26f), ref scrollCandidates, candidates.Count, i =>
            {
                var p = candidates[i];
                return (p.LabelShortCap + " (" + p.skills.GetSkill(SkillDefOf.Crafting).Level + ")", candidate == p, () => candidate = p);
            });
        var confirm = new Rect(inRect.width - 160f, inRect.height - 40f, 160f, 36f);
        if (Widgets.ButtonText(confirm, "MakersMark_FoundingConfirm".Translate()) && category.HasValue && candidate != null)
        {
            onConfirm(candidate, category.Value);
            Close();
        }
    }

    private static void DoList(Rect rect, ref Vector2 scroll, int count, Func<int, (string label, bool selected, Action select)> row)
    {
        var view = new Rect(0f, 0f, rect.width - 16f, count * 30f);
        Widgets.BeginScrollView(rect, ref scroll, view);
        for (int i = 0; i < count; i++)
        {
            var (label, selected, select) = row(i);
            var r = new Rect(0f, i * 30f, view.width, 28f);
            if (selected) Widgets.DrawHighlightSelected(r);
            else if (Mouse.IsOver(r)) Widgets.DrawHighlight(r);
            Widgets.Label(r, label);
            if (Widgets.ButtonInvisible(r)) select();
        }
        Widgets.EndScrollView();
    }
}

/// <summary>The founding's trait picker. Closing it keeps the founding pending; declining gives up the category.</summary>
public class Dialog_ChooseSpeciality : Window
{
    private readonly QuestPart_ChooseSpeciality part;
    private Vector2 scroll;

    public Dialog_ChooseSpeciality(QuestPart_ChooseSpeciality part)
    {
        this.part = part;
        doCloseX = true;
        absorbInputAroundWindow = false;
        forcePause = true;
    }

    public override Vector2 InitialSize => new Vector2(520f, 480f);

    public override void DoWindowContents(Rect inRect)
    {
        Text.Font = GameFont.Medium;
        Widgets.Label(new Rect(0f, 0f, inRect.width, 34f), "MakersMark_ChooseDialogTitle".Translate(part.category.Label()));
        Text.Font = GameFont.Small;
        bool canChoose = part.CanChoose;
        Widgets.Label(new Rect(0f, 38f, inRect.width, 44f), canChoose ? "MakersMark_ChooseDialogText".Translate() : "MakersMark_QuestChooseNoMaster".Translate(part.candidate?.LabelShort ?? "?", part.category.Label()));
        var options = SpecialtyRoller.BonusesFor(part.category).ToList();
        var outRect = new Rect(0f, 88f, inRect.width, inRect.height - 88f - 48f);
        var view = new Rect(0f, 0f, outRect.width - 16f, options.Count * 40f);
        Widgets.BeginScrollView(outRect, ref scroll, view);
        for (int i = 0; i < options.Count; i++)
        {
            var bonus = options[i];
            var row = new Rect(0f, i * 40f, view.width, 38f);
            if (i % 2 == 1) Widgets.DrawLightHighlight(row);
            Widgets.Label(new Rect(row.x, row.y + 6f, row.width - 130f, 30f), "MakersMark_ChooseOption".Translate(bonus.Describe(bonus.minPercent), bonus.minPercent, bonus.maxPercent));
            if (Widgets.ButtonText(new Rect(row.xMax - 120f, row.y + 3f, 120f, 32f), "MakersMark_ChoosePick".Translate(), active: canChoose) && canChoose)
            {
                part.Choose(bonus);
                Close();
            }
        }
        Widgets.EndScrollView();
        if (Widgets.ButtonText(new Rect(0f, inRect.height - 40f, 200f, 36f), "MakersMark_ChooseDecline".Translate()))
            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation((part.change ? "MakersMark_ChooseDeclineChangeConfirm" : "MakersMark_ChooseDeclineConfirm").Translate(part.category.Label()), () =>
            {
                part.Decline();
                Close();
            }, destructive: true));
    }
}
