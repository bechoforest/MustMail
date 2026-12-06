namespace MustMail.App.Components.Pages.Admin.Config;

public class AllowedRecipientsBase : ConfigPageBase
{
    protected string NewAllowedRecipient = "";

    // Allowed recipients are applied without a restart
    protected override bool ChangesRequireRestart => false;

    protected void AddAllowedRecipient()
    {
        string v = NewAllowedRecipient.Trim();
        if (string.IsNullOrWhiteSpace(v)) return;

        string? error = ValidateAllowedEmail(v);
        if (error is not null)
        {
            _ = Snackbar.Add(error, Severity.Error);
            return;
        }

        Configuration.Mail.AllowedRecipients.Add(v);
        NewAllowedRecipient = "";
        HasUnsavedChanges = true;
    }

    protected void UpdateAllowedRecipient(string oldValue, string newValue)
    {
        string v = newValue.Trim();

        // Invalid values are shown as a validation error on the field and not applied
        if (ValidateAllowedEmail(v) is not null) return;

        int index = Configuration.Mail.AllowedRecipients.IndexOf(oldValue);
        if (index < 0 || Configuration.Mail.AllowedRecipients[index] == v) return;

        Configuration.Mail.AllowedRecipients[index] = v;
        HasUnsavedChanges = true;
    }

    protected void RemoveAllowedRecipient(string value)
    {
        if (Configuration.Mail.AllowedRecipients.Remove(value))
        {
            HasUnsavedChanges = true;
        }
    }
}
