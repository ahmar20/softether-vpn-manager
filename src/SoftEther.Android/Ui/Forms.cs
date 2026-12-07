using Android.App;
using Android.Content;
using Android.Runtime;
using Android.Views;
using Android.Widget;
using Google.Android.Material.Dialog;
using Google.Android.Material.TextField;

namespace SoftEther.Droid.Ui;

public enum FieldKind { Text, Password, Number, Multiline, Uri }

// Fills a dialog's form_root with fields inflated from the form_*.xml layouts and remembers how to read
// each one back.
public sealed class FormBuilder(Context context, LinearLayout root)
{
    private readonly Context _c = context;
    private readonly LayoutInflater _inflater = LayoutInflater.From(context)!;
    private readonly Dictionary<string, Func<string>> _readers = [];
    private readonly Dictionary<string, View> _views = [];
    private AndroidX.AppCompat.App.AlertDialog? _choiceDialog;

    public LinearLayout Root { get; } = root;

    // Lets a button built mid-form (e.g. "Browse the VPN Gate list") close the dialog this form lives in,
    // for a flow that continues on another screen instead of submitting this form - Dialogs.Form wires
    // this to the dialog it creates, since FormBuilder itself has no reference to that dialog.
    public event Action? CloseRequested;
    public void RequestClose() => CloseRequested?.Invoke();

    public string Get(string key) => _readers[key]().Trim();
    public string GetRaw(string key) => _readers[key]();
    public bool GetBool(string key) => _readers[key]() == "true";
    public int GetIndex(string key) => int.TryParse(_readers[key](), out var i) ? i : 0;

    private View Inflate(int layout) => _inflater.Inflate(layout, Root, false)!;

    public FormBuilder Heading(string text)
    {
        var v = Inflate(Resource.Layout.form_heading);
        v.JavaCast<TextView>().Text = text;
        Root.AddView(v);
        return this;
    }

    public FormBuilder Note(string text)
    {
        var v = Inflate(Resource.Layout.form_note);
        v.JavaCast<TextView>().Text = text;
        Root.AddView(v);
        return this;
    }

    public FormBuilder Text(string key, string label, string initial = "", FieldKind kind = FieldKind.Text,
        bool enabled = true, string? helper = null)
    {
        var layoutId = kind switch
        {
            FieldKind.Password => Resource.Layout.form_password,
            FieldKind.Number => Resource.Layout.form_number,
            FieldKind.Multiline => Resource.Layout.form_multiline,
            FieldKind.Uri => Resource.Layout.form_uri,
            _ => Resource.Layout.form_text
        };

        var v = Inflate(layoutId);
        var layout = v.JavaCast<TextInputLayout>();
        layout.Hint = label;
        if (helper is not null) layout.HelperText = helper;

        var edit = v.FindViewById<EditText>(Resource.Id.field_edit)!;
        edit.Text = initial;
        edit.Enabled = enabled;

        Root.AddView(v);
        _readers[key] = () => edit.Text ?? "";
        _views[key] = v;
        return this;
    }

    // A plain action button with no stored value - for a shortcut into another screen/flow from the
    // middle of a form (e.g. "Browse VPN Gate"), as opposed to Choice which picks one of a fixed set of
    // options into a field. Reuses the same outlined-button layout as Choice for a consistent look.
    public FormBuilder Button(string text, Action onClick)
    {
        var button = Inflate(Resource.Layout.form_choice).JavaCast<Button>();
        button.Text = text;
        button.Click += (_, _) => onClick();
        Root.AddView(button);
        return this;
    }

    public FormBuilder Switch(string key, string label, bool initial = false)
    {
        var toggle = Inflate(Resource.Layout.form_switch).JavaCast<CompoundButton>();
        toggle.Text = label;
        toggle.Checked = initial;

        Root.AddView(toggle);
        _readers[key] = () => toggle.Checked ? "true" : "false";
        _views[key] = toggle;
        return this;
    }

    // A button that shows the current choice and opens a list to change it.
    public FormBuilder Choice(string key, string label, string[] options, int selected = 0)
    {
        var index = Math.Clamp(selected, 0, options.Length - 1);
        var button = Inflate(Resource.Layout.form_choice).JavaCast<Button>();

        void Refresh() => button.Text = $"{label}: {options[index]}";
        Refresh();

        button.Click += (_, _) =>
        {
            var builder = new MaterialAlertDialogBuilder(_c);
            builder.SetTitle(label);
            builder.SetSingleChoiceItems(options, index, (_, e) =>
            {
                index = e.Which;
                Refresh();
                _choiceDialog?.Dismiss();
            });
            _choiceDialog = builder.Show();
        };

        Root.AddView(button);
        _readers[key] = () => index.ToString();
        _views[key] = button;
        return this;
    }
}

public static class Dialogs
{
    public static void Confirm(Context c, string title, string message, string positive, Action onConfirm)
    {
        var builder = new MaterialAlertDialogBuilder(c);
        builder.SetTitle(title);
        builder.SetMessage(message);
        builder.SetNegativeButton("Cancel", (_, _) => { });
        builder.SetPositiveButton(positive, (_, _) => onConfirm());
        builder.Show();
    }

    public static void Choose(Context c, string title, string[] items, Action<int> onChosen)
    {
        var builder = new MaterialAlertDialogBuilder(c);
        builder.SetTitle(title);
        builder.SetItems(items, (_, e) => onChosen(e.Which));
        builder.Show();
    }

    // A form in a dialog (dialog_form.xml). onSubmit returns null on success (the dialog closes) or an error
    // message that is shown inside the dialog, so the user's input is not lost. Cancel never calls anything.
    public static void Form(Context c, string title, Action<FormBuilder> build, string positive,
        Func<FormBuilder, Task<string?>> onSubmit, string? neutral = null, Action<FormBuilder>? onNeutral = null)
    {
        var content = LayoutInflater.From(c)!.Inflate(Resource.Layout.dialog_form, null)!;
        var form = new FormBuilder(c, content.FindViewById<LinearLayout>(Resource.Id.form_root)!);
        build(form);
        var error = content.FindViewById<TextView>(Resource.Id.form_error)!;

        var builder = new MaterialAlertDialogBuilder(c);
        builder.SetTitle(title);
        builder.SetView(content);
        builder.SetNegativeButton("Cancel", (_, _) => { });
        builder.SetPositiveButton(positive, (_, _) => { });
        if (neutral is not null) builder.SetNeutralButton(neutral, (_, _) => { });

        var dialog = builder.Create();
        dialog.Show();
        form.CloseRequested += () => dialog.Dismiss();

        // Replaced after Show() so a failed save keeps the dialog open instead of closing it.
        var ok = dialog.GetButton((int)DialogButtonType.Positive)!;
        ok.Click += async (_, _) =>
        {
            ok.Enabled = false;
            try
            {
                var message = await onSubmit(form);
                if (message is null)
                {
                    dialog.Dismiss();
                }
                else
                {
                    error.Text = message;
                    error.Visibility = ViewStates.Visible;
                }
            }
            catch (Exception ex)
            {
                error.Text = ex.Message;
                error.Visibility = ViewStates.Visible;
            }
            finally { ok.Enabled = true; }
        };

        if (neutral is not null && onNeutral is not null)
        {
            var extra = dialog.GetButton((int)DialogButtonType.Neutral)!;
            extra.Click += (_, _) => onNeutral(form);
        }
    }

    public static void PickDate(Context c, DateTime? initial, Action<DateTime> onPicked)
    {
        var d = initial ?? DateTime.Today;
        var picker = new DatePickerDialog(c, (_, e) => onPicked(e.Date), d.Year, d.Month - 1, d.Day);
        picker.Show();
    }
}
