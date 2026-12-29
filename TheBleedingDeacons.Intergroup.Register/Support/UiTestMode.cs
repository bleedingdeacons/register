#if REGISTER_UITESTS && ANDROID
namespace TheBleedingDeacons.Intergroup.Register.Support;

/// <summary>
/// The app's half of a UI-test build; see <see cref="UiTestSettings"/>. Not
/// compiled into any build that ships.
/// </summary>
internal static class UiTestMode
{
	/// <summary>
	/// Turn the screen code off for Administration and Settings, once per
	/// fresh install: no test can type a tablet's real screen code. A test
	/// that switches it back on is left alone.
	/// </summary>
	public static void Prepare()
	{
		const string key = "screen_code_required";
		if (!Preferences.ContainsKey(key))
			Preferences.Set(key, "false");
	}

	/// <summary>A setting, or null when the test asked for a tablet that has not signed in.</summary>
	public static string? Setting(string key)
	{
		var notSignedIn = Platform.CurrentActivity?.Intent?.GetBooleanExtra(UiTestSettings.NotSignedInExtra, false) == true;
		return notSignedIn ? null : UiTestSettings.Get(key);
	}
}
#endif
