namespace STS2Mobile.Launcher.Sections;

internal sealed partial class CodeSection
{
    private const string DefaultPrompt = "Check your Steam app or email";
    private const string IncorrectPrompt = "Steam rejected that code. Enter the latest one.";
    private const string CompactIncorrectPrompt = "Code rejected. Try the newest code.";
    private const string CompactDefaultHelp = "The launcher uses your code once and never stores it.";
    private const string CompactIncorrectHelp = "Check your Steam app or email for a new code. Earlier codes may have expired.";
    private const int CompactCodePromptHeight = 30;
    private const int CompactCodePromptFontSize = LauncherSectionMetrics.CompactVersionSummaryFontSize;
    private const int CompactCodeHelpHeight = 48;
    private const int CompactCodeHelpFontSize = LauncherSectionMetrics.CompactVersionSummaryFontSize;

    internal void Show(bool wasIncorrect)
    {
        Visible = true;
        _codeField.Text = "";
        _codeField.PlaceholderText = _compact ? "Code" : "Steam Guard code";
        _codeLabel.Text = CodePromptText(_compact, wasIncorrect);
        _codeHelpLabel.Text = CodeHelpText(_compact, wasIncorrect);
        _codeField.GrabFocus();
    }

    private static string CodePromptText(bool compact, bool wasIncorrect)
    {
        if (!wasIncorrect)
            return DefaultPrompt;

        return compact ? CompactIncorrectPrompt : IncorrectPrompt;
    }

    private static string CodeHelpText(bool compact, bool wasIncorrect)
    {
        if (compact)
            return wasIncorrect ? CompactIncorrectHelp : CompactDefaultHelp;

        return wasIncorrect
            ? "Use the newest code from your Steam app or Steam email. StS2 Launcher submits it once and never stores Steam Guard codes."
            : "Use the current code from your Steam app or Steam email. StS2 Launcher submits it once and never stores Steam Guard codes.";
    }
}
