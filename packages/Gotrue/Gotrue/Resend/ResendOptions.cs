namespace Supabase.Gotrue.Resend;

/// <summary>
/// Represents optional parameters used in the Resend API. These parameters provide
/// additional customization for the resend operation, such as including a CAPTCHA
/// token or specifying a redirection URL after email confirmation.
/// </summary>
public class ResendOptions
{
    /// <summary>
    /// Verification token received when the user completes the captcha on the site.
    /// </summary>
    public string? CaptchaToken { get; }

    /// <summary>
    /// A URL or mobile address to send the user to after they are confirmed.
    /// </summary>
    public string? EmailRedirectTo { get; }

    /// <summary>
    /// Creates the options for a resend.
    /// </summary>
    /// <param name="captchaToken">The captcha verification token, if the project requires captcha.</param>
    /// <param name="emailRedirectTo">The URL to send the user to after they are confirmed.</param>
    public ResendOptions(string? captchaToken, string? emailRedirectTo)
    {
        this.CaptchaToken = captchaToken;
        this.EmailRedirectTo = emailRedirectTo;
    }
}
