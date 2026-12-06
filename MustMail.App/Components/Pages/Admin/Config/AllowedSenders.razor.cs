namespace MustMail.App.Components.Pages.Admin.Config;

public class AllowedSendersBase : ConfigPageBase
{
    protected string NewAllowedSender = "";

    // Allowed senders are applied without a restart
    protected override bool ChangesRequireRestart => false;

    protected void AddAllowedSender()
    {
        string v = NewAllowedSender.Trim();
        if (string.IsNullOrWhiteSpace(v)) return;

        string? error = ValidateAllowedEmail(v);
        if (error is not null)
        {
            _ = Snackbar.Add(error, Severity.Error);
            return;
        }

        Configuration.Mail.AllowedSenders.Add(v);
        NewAllowedSender = "";
        HasUnsavedChanges = true;
    }

    protected void UpdateAllowedSender(string oldValue, string newValue)
    {
        string v = newValue.Trim();

        // Invalid values are shown as a validation error on the field and not applied
        if (ValidateAllowedEmail(v) is not null) return;

        int index = Configuration.Mail.AllowedSenders.IndexOf(oldValue);
        if (index < 0 || Configuration.Mail.AllowedSenders[index] == v) return;

        Configuration.Mail.AllowedSenders[index] = v;
        HasUnsavedChanges = true;
    }

    protected void RemoveAllowedSender(string value)
    {
        if (Configuration.Mail.AllowedSenders.Remove(value))
        {
            HasUnsavedChanges = true;
        }
    }
}
