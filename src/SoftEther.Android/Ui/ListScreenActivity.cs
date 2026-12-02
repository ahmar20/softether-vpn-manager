using Android.Views;
using Android.Widget;

namespace SoftEther.Droid.Ui;

// A screen that is one list of rows in a card (content_list.xml), with an empty-state message.
public abstract class ListScreenActivity : ScreenActivity
{
    protected override int ContentLayout => Resource.Layout.content_list;

    // Clears the list and shows the empty message instead when there is nothing to list.
    protected LinearLayout PrepareList(bool isEmpty, string emptyTitle, string? emptyHint = null)
    {
        var card = Find<View>(Resource.Id.list_card);
        UiKit.ShowEmpty(card, Find<View>(Resource.Id.list_empty), isEmpty, emptyTitle, emptyHint);
        return UiKit.ResetCard(card);
    }
}
