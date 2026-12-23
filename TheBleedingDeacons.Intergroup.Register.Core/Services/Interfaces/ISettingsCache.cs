namespace TheBleedingDeacons.Intergroup.Register.Services.Interfaces;

/// <summary>The settings that are kept once read, for what changes them.</summary>
public interface ISettingsCache
{
	/// <summary>
	/// Forget the cached SMTP, Unity and Better Stack settings, so the
	/// next read picks up what a Freedom sync, sign-in or sign-out just
	/// changed.
	/// </summary>
	void InvalidateCache();
}
