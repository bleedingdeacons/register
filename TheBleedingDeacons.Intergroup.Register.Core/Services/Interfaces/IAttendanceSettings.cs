namespace TheBleedingDeacons.Intergroup.Register.Services.Interfaces;

/// <summary>How registering groups and positions behaves on this tablet.</summary>
public interface IAttendanceSettings
{
	/// <summary>
	/// When true, each registration action is also appended to the
	/// crash-durable registration event log. When false, the log is
	/// not written — but any existing log file is still replayed on
	/// the next reconcile, and purge still runs on success.
	/// Defaults to true; callers should treat a missing value as true.
	/// </summary>
	bool IsRegistrationEventLogEnabled { get; }

	/// <summary>
	/// Persists the registration event log toggle. Takes effect on the
	/// next registration action; no restart required.
	/// </summary>
	void SetRegistrationEventLogEnabled(bool enabled);

	/// <summary>
	/// When true, registering a group also registers any intergroup position
	/// held by one of its members in the same operation. Useful when an
	/// officer also serves as GSR for their home group and would otherwise
	/// need to be registered twice.
	/// Defaults to true; callers should treat a missing value as true.
	/// </summary>
	bool IsAutoRegisterPositionsOnGroupEnabled { get; }

	/// <summary>
	/// Persists the auto-register-positions toggle. Takes effect on the
	/// next group registration; no restart required.
	/// </summary>
	void SetAutoRegisterPositionsOnGroupEnabled(bool enabled);

	/// <summary>
	/// When true, the verify-group flow takes a shortcut whenever a group
	/// has exactly one GSR: tapping "No" opens that GSR's edit form
	/// directly (skipping the picker), and tapping "Finished" on that
	/// edit form auto-registers attendance on return. When false, the
	/// flow always lands on the GSR list and Finished returns to Verify
	/// without registering — the user must tap "Yes" themselves.
	/// Defaults to false; callers should treat a missing value as false.
	/// </summary>
	bool IsSingleGsrShortcutEnabled { get; }

	/// <summary>
	/// Persists the single-GSR shortcut toggle. Takes effect on the next
	/// verify-group entry; no restart required.
	/// </summary>
	void SetSingleGsrShortcutEnabled(bool enabled);

	/// <summary>
	/// When true, the Edit Position page shows an "+ Add" button that
	/// lets operators create new holders for the position directly from
	/// the device. When false, the button is hidden — holders can only
	/// be created via the Unity API (the typical case, since position
	/// records are managed centrally).
	/// Defaults to <c>false</c>; callers should treat a missing value
	/// as false. Read per-call so flipping the toggle in Settings takes
	/// effect on the next page entry without an app restart.
	/// </summary>
	bool IsAddPositionHolderEnabled { get; }

	/// <summary>
	/// Persists the add-position-holder toggle. Takes effect on the next
	/// Edit Position page entry; no restart required.
	/// </summary>
	void SetAddPositionHolderEnabled(bool enabled);

	/// <summary>
	/// When true, a welcome / confirmation email is queued for each
	/// recipient as part of every successful registration:
	/// <list type="bullet">
	/// <item>Group registrations email each active GSR (and any member
	/// whose held position is auto-registered as a cascade), deduped
	/// by member id so a person who fits both criteria is emailed once.</item>
	/// <item>Position registrations email each holder.</item>
	/// </list>
	/// Defaults to <c>false</c> — fresh installs do not send any
	/// registration-time email until an operator explicitly opts in
	/// from Settings. Members without a <c>PersonalEmail</c> on file
	/// are silently skipped regardless of the toggle.
	/// </summary>
	bool IsWelcomeEmailOnRegistrationEnabled { get; }

	/// <summary>
	/// Persists the welcome-email toggle. Takes effect on the next
	/// registration action; no restart required.
	/// </summary>
	void SetWelcomeEmailOnRegistrationEnabled(bool enabled);
}
