namespace TheBleedingDeacons.Intergroup.Register.Services.Interfaces;

/// <summary>How recording consent behaves: the tablet's own switches, and the contact from Freedom.</summary>
public interface IComplianceSettings
{
	/// <summary>
	/// When true, each compliance acceptance / revocation is also
	/// appended to the crash-durable compliance event log. When false,
	/// the log is not written — but any existing log file is still
	/// replayed on the next reconcile, and purge still runs on success.
	/// Defaults to true; callers should treat a missing value as true.
	/// </summary>
	bool IsComplianceEventLogEnabled { get; }

	/// <summary>
	/// Persists the compliance event log toggle. Takes effect on the
	/// next compliance action; no restart required.
	/// </summary>
	void SetComplianceEventLogEnabled(bool enabled);

	/// <summary>
	/// When true, a confirmation email is queued for each member who
	/// accepts the active privacy policy via
	/// <see cref="Services.ComplianceService.RecordAcceptance"/>. The
	/// email captures the audit trail (timestamp, capture method,
	/// policy version, policy contact details) and the exact statement
	/// the member accepted, giving them a copy independent of the
	/// local SQLite store.
	///
	/// <para>Defaults to <c>true</c> — fresh installs do not send
	/// any acceptance-confirmation email until an operator explicitly
	/// opts in from Settings. Members without a <c>PersonalEmail</c>
	/// on file are silently skipped regardless of the toggle.</para>
	///
	/// <para>Read per-call inside <c>ComplianceService</c> so flipping
	/// the value in Settings takes effect on the next acceptance
	/// without an app restart.</para>
	/// </summary>
	bool IsComplianceAcceptanceEmailEnabled { get; }

	/// <summary>
	/// Persists the compliance-acceptance-email toggle. Takes effect
	/// on the next acceptance action; no restart required.
	/// </summary>
	void SetComplianceAcceptanceEmailEnabled(bool enabled);

	/// <summary>
	/// The compliance contact, from Freedom (<c>compliance.email</c>) —
	/// used as the Reply-To on acceptance confirmations. Empty when
	/// Freedom holds none, which callers treat as "no compliance contact"
	/// and leave the header off.
	/// </summary>
	string ComplianceEmail { get; }
}
