namespace TheBleedingDeacons.Intergroup.Register.Services.Interfaces;

/// <summary>
/// The tablet's settings.
///
/// <para><b>Credentials and endpoints come from Freedom and nowhere
/// else</b>: SMTP, Unity, Better Stack and the compliance address. Nothing
/// is built into the app and nothing can be typed in on the tablet; a
/// tablet that is not signed in to Freedom has none of them, and says so.
/// See FreedomSettings for the keys.</para>
///
/// <para>The switches below, the device label and the active meeting
/// are the tablet's own, kept in Preferences.</para>
///
/// <para>This is all of them, for the Settings page and for Freedom, which
/// change them. Anything else should take the one it reads, such as
/// <see cref="IUnitySettings"/>.</para>
/// </summary>
public interface IConfigurationService :
	ISmtpSettings,
	IUnitySettings,
	ILogShippingSettings,
	IAttendanceSettings,
	IComplianceSettings,
	ITabletSettings
{
	/// <summary>
	/// Forget the cached SMTP, Unity and Better Stack settings, so the
	/// next read picks up what a Freedom sync, sign-in or sign-out just
	/// changed.
	/// </summary>
	void InvalidateCache();
}
