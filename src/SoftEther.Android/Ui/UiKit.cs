using Android.Content;
using Android.Graphics;
using Android.Runtime;
using Android.Views;
using Android.Views.Animations;
using Android.Widget;

namespace SoftEther.Droid.Ui;

// Helpers for filling the XML layouts with data. The structure of every screen lives in Resources/layout;
// this only inflates the small reusable pieces (rows, dividers, chips) and sets their text.
internal static class UiKit
{
    public static int Dp(Context c, float dp) => (int)Math.Round(dp * c.Resources!.DisplayMetrics!.Density);

    public static LayoutInflater Inflater(Context c) => LayoutInflater.From(c)!;

    // The list inside a card included from view_card.xml.
    public static LinearLayout CardList(View card) => card.FindViewById<LinearLayout>(Resource.Id.card_list)!;

    // Clears a card and returns its list, ready to be refilled.
    public static LinearLayout ResetCard(View card)
    {
        var list = CardList(card);
        list.RemoveAllViews();
        return list;
    }

    // Shows either the card or its empty-state message.
    public static void ShowEmpty(View card, View empty, bool isEmpty, string title = "", string? hint = null)
    {
        card.Visibility = isEmpty ? ViewStates.Gone : ViewStates.Visible;
        empty.Visibility = isEmpty ? ViewStates.Visible : ViewStates.Gone;
        if (!isEmpty) return;

        empty.FindViewById<TextView>(Resource.Id.empty_title)!.Text = title;
        var hintView = empty.FindViewById<TextView>(Resource.Id.empty_hint)!;
        hintView.Text = hint ?? "";
        hintView.Visibility = string.IsNullOrEmpty(hint) ? ViewStates.Gone : ViewStates.Visible;
    }

    // Adds a row (item_row.xml) to a card's list, with a hairline divider above it when it is not the first.
    // online: shows a small leading status dot when not null (green when true, muted when false) - for
    // anything with a real connected/online state. pending: paints that same dot amber instead - for a
    // transient in-progress state (e.g. a VPN connection still negotiating) rather than a settled
    // on/off one; has no effect when online is null. monoSubtitle: renders the subtitle in monospace -
    // for technical values (addresses, host:port, MAC/fingerprints) rather than prose. onLongClick: a
    // secondary long-press action (e.g. a quick-actions menu) alongside the row's primary tap action.
    public static View AddRow(LinearLayout list, string title, string? subtitle = null, Action? onClick = null,
        bool chevron = false, bool? online = null, bool monoSubtitle = false, bool monoTitle = false,
        Action? onLongClick = null, bool pending = false)
    {
        var c = list.Context!;
        var row = Inflater(c).Inflate(Resource.Layout.item_row, list, false)!;
        var titleView = row.FindViewById<TextView>(Resource.Id.row_title)!;
        titleView.Text = title;
        if (monoTitle) titleView.SetTypeface(Typeface.Monospace, TypefaceStyle.Normal);

        if (!string.IsNullOrEmpty(subtitle))
        {
            var sub = row.FindViewById<TextView>(Resource.Id.row_subtitle)!;
            sub.Text = subtitle;
            sub.Visibility = ViewStates.Visible;
            if (monoSubtitle) sub.SetTypeface(Typeface.Monospace, TypefaceStyle.Normal);
        }

        if (chevron) row.FindViewById<View>(Resource.Id.row_chevron)!.Visibility = ViewStates.Visible;

        if (online is not null)
        {
            var dot = row.FindViewById<View>(Resource.Id.row_status)!;
            dot.Visibility = ViewStates.Visible;
            var colorRes = pending ? Resource.Color.connecting : online.Value ? Resource.Color.online : Resource.Color.text_secondary;
            dot.Background?.Mutate()!.SetTint(new Color(c.GetColor(colorRes)));
        }

        if (onClick is not null)
        {
            row.Clickable = true;
            row.Click += (_, _) => onClick();
        }

        if (onLongClick is not null)
        {
            row.LongClickable = true;
            row.LongClick += (_, e) => { onLongClick(); e.Handled = true; };
        }

        if (list.ChildCount > 0)
            list.AddView(Inflater(c).Inflate(Resource.Layout.item_divider, list, false));
        list.AddView(row);
        return row;
    }

    // Adds an already-inflated custom row to a card's list (with the same divider rule as AddRow).
    public static void AddCustom(LinearLayout list, View view)
    {
        if (list.ChildCount > 0)
            list.AddView(Inflater(list.Context!).Inflate(Resource.Layout.item_divider, list, false));
        list.AddView(view);
    }

    // Small labeled facts below a row's title/subtitle (item_chip.xml via row_chips) - for the several
    // small typed values a row can carry (counts, addresses, versions) that used to get mashed into one
    // bullet- or newline-joined subtitle string. Pass only non-empty chips; mono for addresses/identifiers.
    public static void AddChips(View row, params (string Text, bool Mono)[] chips)
    {
        var group = row.FindViewById<ViewGroup>(Resource.Id.row_chips)!;
        group.RemoveAllViews();
        var any = false;
        foreach (var (text, mono) in chips)
        {
            if (string.IsNullOrEmpty(text)) continue;
            any = true;
            var chip = Inflater(row.Context!).Inflate(Resource.Layout.item_chip, group, false)!.JavaCast<TextView>();
            chip.Text = text;
            if (mono) chip.SetTypeface(Typeface.Monospace, TypefaceStyle.Normal);
            group.AddView(chip);
        }
        group.Visibility = any ? ViewStates.Visible : ViewStates.Gone;
    }

    private static FrameLayout TrailingHost(View row)
    {
        var host = row.FindViewById<FrameLayout>(Resource.Id.row_trailing)!;
        host.RemoveAllViews();
        host.Visibility = ViewStates.Visible;
        return host;
    }

    // Small text on the right of a row. "good" paints it green and bold (e.g. Online).
    public static TextView TrailingText(View row, string text, bool good = false)
    {
        var host = TrailingHost(row);
        var view = Inflater(row.Context!).Inflate(Resource.Layout.item_trailing_text, host, false)!.JavaCast<TextView>();
        view.Text = text;
        if (good)
        {
            view.SetTextColor(new Android.Graphics.Color(row.Context!.GetColor(Resource.Color.online)));
            view.SetTypeface(view.Typeface, TypefaceStyle.Bold);
        }
        host.AddView(view);
        return view;
    }

    // A switch on the right of a row. The handler is attached after the initial state is set, so it only
    // fires for the user's own taps.
    public static CompoundButton TrailingSwitch(View row, bool isChecked, Action<bool> onChanged)
    {
        var host = TrailingHost(row);
        var toggle = Inflater(row.Context!).Inflate(Resource.Layout.item_trailing_switch, host, false)!.JavaCast<CompoundButton>();
        toggle.Checked = isChecked;
        toggle.CheckedChange += (_, e) => onChanged(e.IsChecked);
        host.AddView(toggle);
        return toggle;
    }


    // Fills a view_stat_strip.xml instance with up to 3 (label, value) tiles, hiding unused slots (and
    // the divider that precedes them) so 1-3 stats all look intentional, not like empty space.
    public static void SetStats(View strip, params (string Label, string Value)[] stats)
    {
        var slots = new[]
        {
            (value: Resource.Id.stat1_value, label: Resource.Id.stat1_label, root: Resource.Id.stat1, div: 0),
            (value: Resource.Id.stat2_value, label: Resource.Id.stat2_label, root: Resource.Id.stat2, div: Resource.Id.stat_div1),
            (value: Resource.Id.stat3_value, label: Resource.Id.stat3_label, root: Resource.Id.stat3, div: Resource.Id.stat_div2),
        };

        for (var i = 0; i < slots.Length; i++)
        {
            var (value, label, root, div) = slots[i];
            var show = i < stats.Length;
            strip.FindViewById<View>(root)!.Visibility = show ? ViewStates.Visible : ViewStates.Gone;
            if (div != 0) strip.FindViewById<View>(div)!.Visibility = show ? ViewStates.Visible : ViewStates.Gone;
            if (!show) continue;

            strip.FindViewById<TextView>(value)!.Text = stats[i].Value;
            strip.FindViewById<TextView>(label)!.Text = stats[i].Label;
        }
    }

    // Children fade and rise into place one after another. Used once, when content first appears.
    public static void Reveal(ViewGroup parent)
    {
        var c = parent.Context!;
        for (var i = 0; i < parent.ChildCount; i++)
        {
            var child = parent.GetChildAt(i)!;
            child.Alpha = 0f;
            child.TranslationY = Dp(c, 14);
            child.Animate()!
                .Alpha(1f)
                .TranslationY(0f)
                .SetStartDelay(Math.Min(i, 8) * 40)
                .SetDuration(280)
                .SetInterpolator(new DecelerateInterpolator())!
                .Start();
        }
    }
}
