using TheBleedingDeacons.Intergroup.Register.Models;

namespace TheBleedingDeacons.Intergroup.Register.Services.Interfaces
{
	/// <summary>
	/// Event arguments for successful email sending.
	/// </summary>
	public class EmailSentEventArgs : EventArgs
	{
		/// <summary>
		/// The email that was successfully sent.
		/// </summary>
		public QueuedEmail Email { get; set; } = null!;

		/// <summary>
		/// Timestamp when the email was sent.
		/// </summary>
		public DateTime SentAt { get; set; } = DateTime.UtcNow;

		/// <summary>
		/// Time taken to send the email (if available).
		/// </summary>
		public TimeSpan? SendDuration { get; set; }

		/// <summary>
		/// Additional metadata about the send operation.
		/// </summary>
		public Dictionary<string, object> Metadata { get; set; } = new(StringComparer.Ordinal);
	}

	/// <summary>
	/// Event arguments for failed email sending.
	/// </summary>
	public class EmailFailedEventArgs : EventArgs
	{
		/// <summary>
		/// The email that failed to send.
		/// </summary>
		public QueuedEmail Email { get; set; } = null!;

		/// <summary>
		/// Error message describing the failure.
		/// </summary>
		public string Error { get; set; } = string.Empty;

		/// <summary>
		/// Timestamp when the failure occurred.
		/// </summary>
		public DateTime FailedAt { get; set; } = DateTime.UtcNow;

		/// <summary>
		/// Whether this failure is considered retryable.
		/// </summary>
		public bool IsRetryable { get; set; }

		/// <summary>
		/// The underlying exception that caused the failure (if available).
		/// </summary>
		public Exception? Exception { get; set; }

		/// <summary>
		/// Current attempt number when this failure occurred.
		/// </summary>
		public int AttemptNumber { get; set; }

		/// <summary>
		/// Whether this was the final attempt (max retries reached).
		/// </summary>
		public bool IsFinalAttempt { get; set; }
	}

	/// <summary>
	/// Event arguments for queue processing completion.
	/// </summary>
	public class QueueProcessedEventArgs : EventArgs
	{
		/// <summary>
		/// Number of emails successfully processed and sent.
		/// </summary>
		public int ProcessedCount { get; set; }

		/// <summary>
		/// Number of emails that failed during processing.
		/// </summary>
		public int FailedCount { get; set; }

		/// <summary>
		/// Number of emails remaining in the queue after processing.
		/// </summary>
		public int RemainingCount { get; set; }

		/// <summary>
		/// Timestamp when processing completed.
		/// </summary>
		public DateTime ProcessedAt { get; set; } = DateTime.UtcNow;

		/// <summary>
		/// Total time taken to process the queue.
		/// </summary>
		public TimeSpan ProcessingTime { get; set; }

		/// <summary>
		/// Whether processing was interrupted (due to offline mode or network issues).
		/// </summary>
		public bool WasInterrupted { get; set; }

		/// <summary>
		/// Reason for interruption (if any).
		/// </summary>
		public string? InterruptionReason { get; set; }

		/// <summary>
		/// Average time per email sent during this processing session.
		/// </summary>
		public TimeSpan AverageTimePerEmail => ProcessedCount > 0
			? TimeSpan.FromMilliseconds(ProcessingTime.TotalMilliseconds / ProcessedCount)
			: TimeSpan.Zero;

		/// <summary>
		/// Success rate for this processing session (0.0 to 1.0).
		/// </summary>
		public double SuccessRate => ProcessedCount + FailedCount > 0
			? (double)ProcessedCount / (ProcessedCount + FailedCount)
			: 0.0;
	}

	/// <summary>
	/// Event arguments for circuit-breaker state transitions.
	/// Fired when the background queue pauses due to repeated failures
	/// (<see cref="IsOpen"/> = true) and when it resumes after a reset
	/// or SMTP config update (<see cref="IsOpen"/> = false).
	/// </summary>
	public class CircuitStateChangedEventArgs : EventArgs
	{
		/// <summary>
		/// True when the breaker is now open (background processing paused);
		/// false when it has just been reset (processing will resume on the
		/// next timer tick).
		/// </summary>
		public bool IsOpen { get; set; }

		/// <summary>
		/// Number of consecutive queue-processing failures recorded at the
		/// moment of the transition. Zero for close transitions.
		/// </summary>
		public int ConsecutiveFailures { get; set; }

		/// <summary>
		/// The most recent error message observed by the background queue
		/// processor, or <c>null</c> if none. Useful for surfacing the
		/// underlying cause (SMTP auth failure, DNS failure, etc.) in the UI.
		/// </summary>
		public string? LastError { get; set; }

		/// <summary>
		/// UTC timestamp when the breaker opened, or <c>null</c> for close
		/// transitions.
		/// </summary>
		public DateTime? OpenedAt { get; set; }
	}

	/// <summary>
	/// Outcome of a lightweight SMTP reachability probe. The kind field lets
	/// the UI choose the right message ("check your password" vs "check your
	/// connection") rather than showing a raw exception string.
	/// </summary>
	public sealed class SmtpReachabilityResult
	{
		/// <summary>True when connect + authenticate both succeeded.</summary>
		public bool IsReachable { get; init; }

		/// <summary>Categorised failure kind (or <see cref="SmtpReachabilityKind.Success"/>).</summary>
		public SmtpReachabilityKind Kind { get; init; }

		/// <summary>Human-readable detail: the exception message, or a success confirmation.</summary>
		public string Message { get; init; } = string.Empty;

		/// <summary>Underlying exception on failure, for logging.</summary>
		public Exception? Exception { get; init; }

		public static SmtpReachabilityResult Success() =>
			new() { IsReachable = true, Kind = SmtpReachabilityKind.Success, Message = "SMTP server is reachable and credentials are valid." };

		public static SmtpReachabilityResult Failure(SmtpReachabilityKind kind, string message, Exception? ex = null) =>
			new() { IsReachable = false, Kind = kind, Message = message, Exception = ex };
	}

	/// <summary>
	/// Coarse failure categories from a reachability probe. Used by callers
	/// to decide whether to count a failure toward the circuit breaker
	/// (Auth/Config = yes, Network/Timeout = no) and to show the user a
	/// meaningful hint rather than a raw stack trace.
	/// </summary>
	public enum SmtpReachabilityKind
	{
		/// <summary>Connect + authenticate both succeeded.</summary>
		Success,

		/// <summary>No network route, DNS resolution failed, or TCP connect refused.</summary>
		Network,

		/// <summary>Connection opened but the operation timed out.</summary>
		Timeout,

		/// <summary>TCP connection refused, TLS handshake failed, or certificate invalid.</summary>
		Tls,

		/// <summary>Server reachable but credentials were rejected.</summary>
		Auth,

		/// <summary>Everything else (protocol errors, unexpected exceptions).</summary>
		Other
	}
}
