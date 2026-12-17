namespace LifeFitAI.Application.Email;

public static class SignupEmailLayout
{
    public static (string Subject, string HtmlBody, string TextBody) Render(string templateKey, IReadOnlyDictionary<string, string> values)
    {
        var name = Text(values, "name", "there");
        var business = Text(values, "business", "your gym");
        var plan = Text(values, "plan", "your selected plan");
        var period = Text(values, "period", "");
        var link = values.GetValueOrDefault("link") ?? "";
        var login = values.GetValueOrDefault("loginUrl") ?? link;
        var subject = templateKey switch
        {
            EmailTemplateKeys.SignupVerification => "Verify your Growventur registration",
            EmailTemplateKeys.SignupReceived => "Your Growventur registration has been received",
            EmailTemplateKeys.AccountSetup => "Set up your Growventur administrator account",
            _ => "Your Growventur account is ready",
        };
        var body = templateKey switch
        {
            EmailTemplateKeys.SignupVerification =>
                $"Hello {name},\n\nThank you for choosing Growventur.\n\nPlease verify your email address to complete your business registration.\n\n{link}\n\nYour verification link expires in 30 minutes.\n\nIf you did not initiate this registration, you can ignore this email.\n\nGrowventur Team",
            EmailTemplateKeys.SignupReceived =>
                $"Hello {name},\n\nYour business registration has been successfully submitted.\n\nBusiness: {business}\nSelected Plan: {plan}\nBilling Period: {period}\n\nYour account will be activated after the subscription payment process has been completed.\n\nThank you for choosing Growventur.\n\nGrowventur Team",
            EmailTemplateKeys.AccountSetup =>
                $"Hello {name},\n\nYour Growventur business account has been created successfully.\n\nBusiness: {business}\nAssigned Plan: {plan}\n\nSet your password using the secure link below:\n\n{link}\n\nThis one-time link expires in 24 hours.\n\nDo not share this link with anyone.\n\nGrowventur Team",
            _ =>
                $"Hello {name},\n\nYour administrator account has been successfully activated.\n\nBusiness: {business}\n\nYou can now sign in to Growventur.\n\n{login}\n\nThank you for choosing Growventur.\n\nGrowventur Team",
        };
        var html = $"<pre style=\"font-family:sans-serif;white-space:pre-wrap\">{System.Net.WebUtility.HtmlEncode(body)}</pre>";
        return (subject, html, body);
    }

    private static string Text(IReadOnlyDictionary<string, string> values, string key, string fallback)
    {
        var value = values.GetValueOrDefault(key);
        return string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
    }
}
