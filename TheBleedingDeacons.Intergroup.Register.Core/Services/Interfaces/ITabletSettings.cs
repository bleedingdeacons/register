namespace TheBleedingDeacons.Intergroup.Register.Services.Interfaces;

/// <summary>How this tablet behaves, whatever it is used for.</summary>
public interface ITabletSettings
{
	/// <summary>
	/// A short human-readable label that identifies this physical device
	/// in the Better Stack live tail (and any other log sink). Resolution
	/// order:
	/// <list type="number">
	/// <item>The user-set value persisted in Preferences, if any.</item>
	/// <item>Otherwise, an auto-generated default that combines manufacturer,
	///       model, and OS version so two physically-similar devices on
	///       different OS versions are still distinguishable.</item>
	/// </list>
	/// On desktop (Windows / macOS Catalyst) the auto-default is
	/// <c>Environment.MachineName</c>, which is meaningful there. On Android
	/// it's <c>"Pixel Tablet (Android 16)"</c>-style; on iOS it's the
	/// model-plus-OS-version. Never returns <c>"localhost"</c>.
	/// </summary>
	string DeviceLabel { get; }

	/// <summary>
	/// Persists a user-chosen device label and rebuilds the Serilog pipeline
	/// so the new value appears in subsequent log events without an app
	/// restart. Pass an empty / whitespace string to clear the override and
	/// fall back to the auto-default.
	/// </summary>
	void SetDeviceLabel(string? label);

	/// <summary>
	/// When true, every button on the registration workflow plays a short
	/// click as it is tapped — audible confirmation that a tap registered,
	/// in a noisy hall. Played on the media stream, so it is heard even
	/// with Android's Touch sounds off. Defaults to true. The tablet's own
	/// switch, not Freedom's.
	/// </summary>
	bool IsButtonSoundEnabled { get; }

	/// <summary>
	/// Persists the button-sound switch. Takes effect on the next tap.
	/// </summary>
	void SetButtonSoundEnabled(bool enabled);

	/// <summary>
	/// When true, Administration and Settings ask for the tablet's screen
	/// code before they open; see <see cref="OperatorLock"/>. Defaults to
	/// true. The tablet's own switch, not Freedom's.
	/// </summary>
	bool IsScreenCodeRequired { get; }

	/// <summary>
	/// Persists the screen-code switch. Takes effect on the next
	/// navigation to an operator's page.
	/// </summary>
	void SetScreenCodeRequired(bool required);

	/// <summary>
	/// When true, everything is logged from Debug up; when false, from
	/// Information up. Defaults to true. The tablet's own switch, not
	/// Freedom's.
	/// </summary>
	bool IsDebugLoggingEnabled { get; }

	/// <summary>
	/// Persists the debug-logging switch. Takes effect from the next line
	/// logged.
	/// </summary>
	void SetDebugLoggingEnabled(bool enabled);
}
