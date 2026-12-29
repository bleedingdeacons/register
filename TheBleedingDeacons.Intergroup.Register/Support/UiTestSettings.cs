#if REGISTER_UITESTS
namespace TheBleedingDeacons.Intergroup.Register.Support;

/// <summary>
/// What a UI-test build runs on in place of Freedom: made-up settings that
/// point at the stand-in Unity the UI tests run on the PC. Compiled only with
/// <c>-p:RegisterUiTests=true</c>, and linked into Register.UiTests so the app
/// and the tests cannot disagree about a port or a key.
/// </summary>
public static class UiTestSettings
{
	/// <summary>The app id of a UI-test build. Never Register's own.</summary>
	public const string Package = "org.thebleedingdeacons.intergroup.register.uitests";

	/// <summary>The stand-in Unity's port: the PC's, and the tablet's through <c>adb reverse</c>.</summary>
	public const int UnityPort = 18190;

	public const string UnityApiKey = "ui-tests-only";

	/// <summary>Nothing listens here, so a UI test can never send an email.</summary>
	public const string SmtpHost = "127.0.0.1";

	public const string SmtpUsername = "register@example.org";

	/// <summary>An intent extra: start as a tablet that has never signed in to Freedom.</summary>
	public const string NotSignedInExtra = "register.uitests.not_signed_in";

	public static string UnityBaseUrl => $"http://127.0.0.1:{UnityPort}";

	/// <summary>The value for a <c>FreedomSettings</c> key, or null for one that is not set.</summary>
	public static string? Get(string key) => key switch
	{
		"unity.base_url" => UnityBaseUrl,
		"unity.api_key" => UnityApiKey,
		"smtp.host" => SmtpHost,
		"smtp.port" => "18125",
		"smtp.username" => SmtpUsername,
		"smtp.password" => "ui-tests-only",
		"smtp.from_display_name" => "Register UI tests",
		"smtp.timeout_seconds" => "5",
		"compliance.email" => "compliance@example.org",
		_ => null,
	};
}
#endif
