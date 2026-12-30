using TheBleedingDeacons.Intergroup.Register.Models;

namespace TheBleedingDeacons.Intergroup.Register.Services.Interfaces;

/// <summary>The connection to the mail server: which one to use, and whether it works.</summary>
public interface ISmtpConnection
{
	Task UpdateConfigurationAsync(SmtpConfiguration config);

	Task<bool> TestSmtpConnectionAsync(SmtpConfiguration config);

	/// <summary>
	/// Lightweight probe: connects and authenticates against the SMTP server
	/// using the given configuration, without sending any email. Use to
	/// distinguish "network is reachable but SMTP broken" from "no network"
	/// without dropping a test email into the user's inbox.
	/// Returns a structured result so the UI can show the precise failure
	/// reason (auth, timeout, DNS, TLS, etc.).
	/// </summary>
	Task<SmtpReachabilityResult> TestSmtpReachabilityAsync(SmtpConfiguration config, CancellationToken cancellationToken = default);
}
