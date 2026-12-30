using TheBleedingDeacons.Intergroup.Register.Models;

namespace TheBleedingDeacons.Intergroup.Register.Services.Interfaces;

/// <summary>The queue of email waiting to go: what is in it, retrying it, and pausing it. It pauses itself after repeated failures, which is what the circuit is.</summary>
public interface IEmailQueue
{
	bool IsOfflineMode { get; set; }
	int MaxRetries { get; set; }

	/// <summary>True when background processing is paused due to repeated failures.</summary>
	bool IsCircuitOpen { get; }
	/// <summary>Number of consecutive queue processing failures.</summary>
	int ConsecutiveQueueFailures { get; }
	/// <summary>Error message from the most recent failure, or null.</summary>
	string? LastQueueError { get; }
	/// <summary>UTC timestamp when the circuit breaker opened, or null.</summary>
	DateTime? CircuitOpenedAt { get; }

	event EventHandler<QueueProcessedEventArgs>? QueueProcessed;

	/// <summary>
	/// Fires when the background-queue circuit breaker transitions between
	/// open (paused) and closed (running). Raised from background threads —
	/// marshal to the UI thread in handlers if you touch bindable state.
	/// </summary>
	event EventHandler<CircuitStateChangedEventArgs>? CircuitStateChanged;

	Task<bool> ProcessQueueAsync();
	Task<List<QueuedEmail>> GetQueuedEmailsAsync();
	Task<List<QueuedEmail>> GetQueuedEmailsByStatusAsync(EmailStatus status);
	Task<int> GetQueueCountAsync();
	Task ClearQueueAsync();
	Task ClearSentEmailsAsync();
	Task RetryFailedEmailsAsync();
	Task ResetRetryCountAsync();
	Task ResetRetryCountAsync(int emailId);

	void EnableOfflineMode();
	void DisableOfflineMode();

	/// <summary>
	/// Resets the circuit breaker and resumes background queue processing.
	/// Call after updating SMTP settings or resolving the underlying issue.
	/// </summary>
	void ResetCircuitBreaker();
}
