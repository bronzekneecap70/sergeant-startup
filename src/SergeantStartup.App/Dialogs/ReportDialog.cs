using System.Windows;
using System.Windows.Controls;
using SergeantStartup.App.Controls;
using SergeantStartup.App.Services;
using SergeantStartup.Core.Support;

namespace SergeantStartup.App.Dialogs;

/// <summary>
/// "Report a Bug" and "Request a Feature". The user writes, sees the exact text that will be sent, and only Send
/// sends it (through the family relay to the owner's private inbox). Nothing goes out without that click.
/// </summary>
public sealed class ReportDialog : Dialog
{
    private readonly bool _isBug;
    private readonly string _page;
    private readonly TextBox _title = new() { Tag = "A short title (optional)", MaxLength = Report.MaxTitleLength };
    private readonly TextBox _description = new()
    {
        AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 110, MaxHeight = 220,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxLength = Report.MaxDescriptionLength,
    };
    private readonly TextBox _code = new() { Tag = "For example SG-1A2B", MaxLength = 12 };
    private readonly CheckBox _attachLog = new() { Content = "Attach the log (the last lines only, you see them below)", IsChecked = true };
    private readonly TextBox _preview = new()
    {
        IsReadOnly = true, TextWrapping = TextWrapping.Wrap, MinHeight = 120, MaxHeight = 220,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto, FontSize = 12.5,
    };
    private readonly TextBlock _error = Ui.Text("", 13.5, "BadBrush");

    private ReportDialog(Window owner, bool isBug, string page)
        : base(owner, isBug ? "Report a Bug" : "Request a Feature", 600)
    {
        _isBug = isBug;
        _page = page;
        _description.Tag = isBug ? "What happened? What did you expect?" : "What should Sergeant Startup do?";

        AddText(isBug
            ? "Tell us what went wrong. You see the exact text before it is sent."
            : "Tell us your idea. You see the exact text before it is sent.", 14.5, "MutedBrush");
        AddContent(Field("Title", _title));
        AddContent(Field(isBug ? "What happened" : "Your idea", _description));
        if (isBug)
        {
            _code.Text = App.LastErrorCode ?? "";
            AddContent(Field("Error code (if a message showed one)", _code));
            _attachLog.Margin = new Thickness(0, 2, 0, 12);
            _attachLog.ToolTip = "The log is a list of what the program did, kept on your PC for 7 days. " +
                                 "Your user name, PC name and user folder are removed from it.";
            AddContent(_attachLog);
        }
        AddContent(Field("This exact text is sent", _preview));
        _error.Margin = new Thickness(0, 4, 0, 0);
        AddContent(_error);

        AddButton("Send", primary: true, beforeClose: () => false).Click += async (_, _) => await SendAsync();
        AddButton("Cancel");

        foreach (var box in new[] { _title, _description, _code }) box.TextChanged += (_, _) => UpdatePreview();
        _attachLog.Checked += (_, _) => UpdatePreview();
        _attachLog.Unchecked += (_, _) => UpdatePreview();
        Loaded += (_, _) => _description.Focus();
        UpdatePreview();
    }

    public static void Show(Window owner, bool isBug, string page) => new ReportDialog(owner, isBug, page).ShowAndWait();

    /// <summary>A report window that is not shown yet (screenshots).</summary>
    internal static ReportDialog Create(Window owner, bool isBug, string page) => new(owner, isBug, page);

    private static StackPanel Field(string label, Control box)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
        var text = Ui.Text(label, 13.5, "MutedBrush", strong: true);
        text.Margin = new Thickness(0, 0, 0, 4);
        panel.Children.Add(text);
        panel.Children.Add(box);
        return panel;
    }

    private Report Build() => new(_isBug, _title.Text, _description.Text, AppInfo.ShortVersion, AppInfo.WindowsVersion, _page)
    {
        ErrorCode = _code.Text,
        LogTail = _isBug && _attachLog.IsChecked == true && Log.ReadNewest() is { } log ? Report.Tail(log) : null,
    };

    private void UpdatePreview() => _preview.Text = Build().ToText();

    private async Task SendAsync()
    {
        _error.Text = "";
        if (_description.Text.Trim().Length < 10)
        {
            _error.Text = "Please write a bit more (10 letters or more).";
            _description.Focus();
            return;
        }

        if (!Network.Enabled)
        {
            var answer = Ask(this, "You are Offline", "Sending needs the internet. Go Online and send now?\n\n" + Network.Explanation,
                "Go Online and Send", "Cancel");
            if (answer != 0) return;
            Network.SetEnabled(true);
        }

        // Sending cannot be taken back, so a last pop-up says so (family rule for steps without Undo).
        if (Ask(this, "This cannot be undone",
                "After you send it, the text cannot be taken back or changed. It goes to the program's private inbox on GitHub.",
                "Send", "Cancel") != 0) return;

        var report = Build();
        IsEnabled = false;
        try
        {
            await Relay.SendAsync(_isBug, report.ShortTitle, report.ToText());
            Message(this, "Sent", "Thank you. Your message arrived.");
            Close();
        }
        catch (RelayException ex)
        {
            IsEnabled = true;
            var copied = TryCopy(report.ToText());
            _error.Text = ex.Message + (copied ? " The text is copied, so you can paste it (Ctrl+V) somewhere else." : "");
        }
    }

    private static bool TryCopy(string text)
    {
        try
        {
            Clipboard.SetText(text);
            return true;
        }
        catch (System.Runtime.InteropServices.ExternalException) { return false; }
    }
}
