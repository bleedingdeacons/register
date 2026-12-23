using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Serilog;
using System.Collections.ObjectModel;
using TheBleedingDeacons.Intergroup.Register.Models;
using TheBleedingDeacons.Intergroup.Register.Services.Interfaces;
using TheBleedingDeacons.Intergroup.Register.Support;

namespace TheBleedingDeacons.Intergroup.Register.ViewModels;

public partial class EmailStatusViewModel : BaseViewModel
{
	private static readonly ILogger Logger = AppLogger.ForContext<EmailStatusViewModel>();

	private readonly IEmailSender _sender;
	private readonly IEmailQueue _queue;
	private readonly ISmtpConnection _connection;
	private readonly ISmtpSettings _configService;

	private readonly Timer _refreshTimer;

	private bool _disposed;

	[ObservableProperty]
	private ObservableCollection<EmailDisplayModel> _emails = new();

	[ObservableProperty]
	private bool _isOnline = true;

	[ObservableProperty]
	private bool _isLoading;

	[ObservableProperty]
	private bool _isRefreshing;

	[ObservableProperty]
	private string _statusMessage = "Ready";

	[ObservableProperty]
	private int _totalEmails;

	[ObservableProperty]
	private int _pendingEmails;

	[ObservableProperty]
	private int _sentEmails;

	[ObservableProperty]
	private int _failedEmails;

	[ObservableProperty]
	private EmailDisplayModel? _selectedEmail;

	// ── Circuit breaker surface ──────────────────────────────────────
	// Mirrors IEmailQueue.IsCircuitOpen/LastQueueError/CircuitOpenedAt so the
	// Email Status page can bind directly. Updated both proactively (in the
	// constructor so the UI reflects state on first render, even if the
	// breaker tripped before this VM was created) and reactively via the
	// CircuitStateChanged event so transitions appear live without polling.

	/// <summary>
	/// True when background email delivery is paused due to repeated failures.
	/// Bind to a warning banner or similar on the Email Status page.
	/// </summary>
	[ObservableProperty]
	private bool _isCircuitOpen;

	/// <summary>
	/// The SMTP error that tripped the breaker, surfaced to the user so they
	/// know what to fix (typically an auth failure or DNS miss).
	/// </summary>
	[ObservableProperty]
	private string? _circuitLastError;

	/// <summary>
	/// Human-readable timestamp for when the breaker opened. Empty when closed.
	/// </summary>
	[ObservableProperty]
	private string _circuitOpenedText = string.Empty;

	/// <summary>
	/// True while a reachability probe is in flight. Bind to a spinner /
	/// disable state on the Test Connection button to prevent double-taps.
	/// </summary>
	[ObservableProperty]
	private bool _isTestingConnection;

	public EmailStatusViewModel(
		IEmailSender sender,
		IEmailQueue queue,
		ISmtpConnection connection,
		ISmtpSettings configService)
	{
		_sender = sender ?? throw new ArgumentNullException(nameof(sender));
		_queue = queue ?? throw new ArgumentNullException(nameof(queue));
		_connection = connection ?? throw new ArgumentNullException(nameof(connection));
		_configService = configService ?? throw new ArgumentNullException(nameof(configService));

		// Subscribe to mail service events
		_sender.EmailSent += OnEmailSent;
		_sender.EmailFailed += OnEmailFailed;
		_queue.QueueProcessed += OnQueueProcessed;
		_queue.CircuitStateChanged += OnCircuitStateChanged;

		// The breaker may already be open when we wire up — mirror current
		// state so the UI reflects reality on first render rather than only
		// after the next transition.
		ApplyCircuitState(
			_queue.IsCircuitOpen,
			_queue.ConsecutiveQueueFailures,
			_queue.LastQueueError,
			_queue.CircuitOpenedAt);

		// Setup auto-refresh timer (every 30 seconds). The callback runs on
		// a thread-pool thread, so RefreshEmailsAsync / LoadEmailsAsync are
		// responsible for marshalling any UI-touching property writes back
		// to the UI thread — see the MainThread.InvokeOnMainThreadAsync
		// blocks in those methods.
		_refreshTimer = new Timer(async _ => await RefreshEmailsAsync(), null,
			TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30));

		// No constructor-time initial load: EmailStatusPage.OnAppearing
		// invokes LoadEmailsCommand on the UI thread as soon as the page
		// is shown, which is the safe entry point. A Task.Run-based load
		// here would write IsLoading / StatusMessage from a pool thread
		// before the page has a chance to appear, tripping Android's
		// "Only the original thread that created a view hierarchy can
		// touch its views" check via the bound ActivityIndicator / status
		// label.
	}

	[RelayCommand]
	private async Task LoadEmailsAsync()
	{
		// LoadEmailsAsync is reachable from two kinds of callers:
		//   • UI gestures (the bound command) — already on the UI thread.
		//   • The 30-second refresh timer — on a thread-pool thread.
		// Every property assignment below raises PropertyChanged on the
		// calling thread, and the page binds IsLoading / StatusMessage to
		// real Android views, so a pool-thread write blows up with the
		// "Only the original thread that created a view hierarchy can
		// touch its views" exception. Marshal the whole body to the UI
		// thread up-front; the awaited I/O inside still releases the UI
		// thread while the DB read is in flight, so this isn't blocking.
		await MainThread.InvokeOnMainThreadAsync(async () =>
		{
			try
			{
				IsLoading = true;
				StatusMessage = "Loading emails...";

				var emails = await _queue.GetQueuedEmailsAsync();

				Emails.Clear();
				foreach (var email in emails)
				{
					Emails.Add(new EmailDisplayModel(email));
				}

				UpdateStatistics();

				StatusMessage = $"Loaded {emails.Count} emails";
			}
			catch (Exception ex)
			{
				Logger.Error(ex, "Error loading emails");
				StatusMessage = $"Error loading emails: {ex.Message}";
			}
			finally
			{
				IsLoading = false;
			}
		});
	}

	[RelayCommand]
	private async Task RefreshEmailsAsync()
	{
		// Same dual-caller story as LoadEmailsAsync: invoked from the UI
		// (PullToRefresh) and from the 30-second timer on a pool thread.
		// IsRefreshing is bound to the RefreshView spinner, so the writes
		// have to happen on the UI thread.
		await MainThread.InvokeOnMainThreadAsync(async () =>
		{
			if (IsLoading || IsRefreshing) return;

			try
			{
				IsRefreshing = true;
				await LoadEmailsAsync();
			}
			finally
			{
				IsRefreshing = false;
			}
		});
	}

	[RelayCommand]
	private async Task RetryAllEmailsAsync()
	{
		try
		{
			IsLoading = true;
			StatusMessage = "Resetting all email retry counts...";

			await _queue.ResetRetryCountAsync();
			StatusMessage = "All email retry counts reset. Processing queue...";

			// Trigger queue processing
			await _queue.ProcessQueueAsync();

			// Refresh the display
			await LoadEmailsAsync();

			StatusMessage = "All emails queued for retry";
		}
		catch (Exception ex)
		{
			Logger.Error(ex, "Error retrying all emails");
			StatusMessage = $"Error retrying all emails: {ex.Message}";
		}
		finally
		{
			IsLoading = false;
		}
	}

	[RelayCommand]
	private async Task RetryFailedEmailsAsync()
	{
		try
		{
			IsLoading = true;
			StatusMessage = "Retrying failed emails...";

			await _queue.RetryFailedEmailsAsync();
			StatusMessage = "Failed emails reset to pending. Processing queue...";

			// Trigger queue processing
			await _queue.ProcessQueueAsync();

			// Refresh the display
			await LoadEmailsAsync();

			StatusMessage = "Failed emails queued for retry";
		}
		catch (Exception ex)
		{
			Logger.Error(ex, "Error retrying failed emails");
			StatusMessage = $"Error retrying failed emails: {ex.Message}";
		}
		finally
		{
			IsLoading = false;
		}
	}

	[RelayCommand]
	private async Task RetryEmailAsync(EmailDisplayModel emailModel)
	{
		if (emailModel?.Id == null) return;

		try
		{
			StatusMessage = $"Retrying email to {emailModel.To}...";

			await _queue.ResetRetryCountAsync(emailModel.Id.Value);

			// Trigger queue processing
			await _queue.ProcessQueueAsync();

			// Refresh the display
			await LoadEmailsAsync();

			StatusMessage = $"Email to {emailModel.To} queued for retry";
		}
		catch (Exception ex)
		{
			Logger.Error(ex, "Error retrying email {EmailId}", emailModel.Id);
			StatusMessage = $"Error retrying email: {ex.Message}";
		}
	}

	[RelayCommand]
	private async Task DeleteEmailAsync(EmailDisplayModel emailModel)
	{
		if (emailModel?.Id == null) return;

		// Guard the destructive action with a confirm prompt — the swipe
		// gesture is easy to trigger accidentally and there's no undo.
		// Wording names the recipient so the user can sanity-check which
		// row they actually swiped.
		var confirmed = await ConfirmAsync(
			"Delete email?",
			$"Remove the queued email to {emailModel.To} from the list? This cannot be undone.",
			affirmText: "Delete");
		if (!confirmed) return;

		try
		{
			// Note: You'll need to add a delete method to your mail service
			// For now, we'll just remove it from the display and log it
			Logger.Information("Delete email {EmailId} requested", emailModel.Id);

			await MainThread.InvokeOnMainThreadAsync(() =>
			{
				Emails.Remove(emailModel);
				UpdateStatistics();
			});

			StatusMessage = $"Email to {emailModel.To} removed from display";
		}
		catch (Exception ex)
		{
			Logger.Error(ex, "Error deleting email {EmailId}", emailModel.Id);
			StatusMessage = $"Error deleting email: {ex.Message}";
		}
	}

	[RelayCommand]
	private async Task ToggleOfflineModeAsync()
	{
		try
		{
			if (_queue.IsOfflineMode)
			{
				_queue.DisableOfflineMode();
				IsOnline = true;
				StatusMessage = "Online mode enabled";
			}
			else
			{
				_queue.EnableOfflineMode();
				IsOnline = false;
				StatusMessage = "Offline mode enabled";
			}
		}
		catch (Exception ex)
		{
			Logger.Error(ex, "Error toggling offline mode");
			StatusMessage = $"Error toggling offline mode: {ex.Message}";
		}
	}

	[RelayCommand]
	private async Task ProcessQueueAsync()
	{
		try
		{
			IsLoading = true;
			StatusMessage = "Processing email queue...";

			var result = await _queue.ProcessQueueAsync();

			if (result)
			{
				StatusMessage = "Queue processing completed";
			}
			else
			{
				StatusMessage = "Queue processing failed or skipped";
			}

			// Refresh the display
			await LoadEmailsAsync();
		}
		catch (Exception ex)
		{
			Logger.Error(ex, "Error processing queue");
			StatusMessage = $"Error processing queue: {ex.Message}";
		}
		finally
		{
			IsLoading = false;
		}
	}

	[RelayCommand]
	private async Task ClearSentEmailsAsync()
	{
		// Bulk destructive: deletes every successfully-sent email from
		// the local queue store. Confirmation is mandatory because the
		// button sits in the action sidebar where mis-taps are easy and
		// the operation is irreversible. Cancel exits before any work
		// happens — IsLoading and StatusMessage stay untouched so the
		// UI doesn't flicker on a no-op.
		var confirmed = await ConfirmAsync(
			"Clear sent emails?",
			"This permanently removes all successfully-sent emails from the local queue. This cannot be undone.",
			affirmText: "Clear");
		if (!confirmed) return;

		try
		{
			IsLoading = true;
			StatusMessage = "Clearing sent emails...";

			await _queue.ClearSentEmailsAsync();

			// Refresh the display
			await LoadEmailsAsync();

			StatusMessage = "Sent emails cleared";
		}
		catch (Exception ex)
		{
			Logger.Error(ex, "Error clearing sent emails");
			StatusMessage = $"Error clearing sent emails: {ex.Message}";
		}
		finally
		{
			IsLoading = false;
		}
	}

	private void UpdateStatistics()
	{
		TotalEmails = Emails.Count;
		PendingEmails = Emails.Count(e => e.Status == EmailStatus.Pending);
		SentEmails = Emails.Count(e => e.Status == EmailStatus.Sent);
		FailedEmails = Emails.Count(e => e.Status == EmailStatus.Failed);
		IsOnline = !_queue.IsOfflineMode;
	}

	private void OnEmailSent(object? sender, EmailSentEventArgs e)
	{
		MainThread.BeginInvokeOnMainThread(async () =>
		{
			var email = Emails.FirstOrDefault(em => em.Id == e.Email.Id);
			if (email != null)
			{
				email.UpdateFromQueuedEmail(e.Email);
				UpdateStatistics();
			}

			StatusMessage = $"Email sent to {e.Email.To}";
		});
	}

	private void OnEmailFailed(object? sender, EmailFailedEventArgs e)
	{
		MainThread.BeginInvokeOnMainThread(async () =>
		{
			var email = Emails.FirstOrDefault(em => em.Id == e.Email.Id);
			if (email != null)
			{
				email.UpdateFromQueuedEmail(e.Email);
				UpdateStatistics();
			}

			StatusMessage = $"Email failed to {e.Email.To}: {e.Error}";
		});
	}

	private void OnQueueProcessed(object? sender, QueueProcessedEventArgs e)
	{
		MainThread.BeginInvokeOnMainThread(async () =>
		{
			StatusMessage = $"Queue processed: {e.ProcessedCount} sent, {e.FailedCount} failed, {e.RemainingCount} remaining";
			await RefreshEmailsAsync();
		});
	}

	/// <summary>
	/// Fires from the mail service background thread when the breaker opens
	/// or closes. Hop to the UI thread before touching observable properties.
	/// </summary>
	private void OnCircuitStateChanged(object? sender, CircuitStateChangedEventArgs e)
	{
		MainThread.BeginInvokeOnMainThread(() =>
		{
			ApplyCircuitState(e.IsOpen, e.ConsecutiveFailures, e.LastError, e.OpenedAt);

			// Nudge the status line so the user gets an inline hint alongside
			// the banner. Don't overwrite a more-specific status they may be
			// looking at unless this is a transition we want to highlight.
			StatusMessage = e.IsOpen
				? $"Background delivery paused after {e.ConsecutiveFailures} failures. Tap Resume to retry."
				: "Background delivery resumed.";
		});
	}

	/// <summary>
	/// Writes the circuit state into observable properties. Safe to call from
	/// the UI thread only (caller is responsible for marshalling).
	/// </summary>
	private void ApplyCircuitState(bool isOpen, int consecutiveFailures, string? lastError, DateTime? openedAt)
	{
		IsCircuitOpen = isOpen;
		CircuitLastError = lastError;
		CircuitOpenedText = openedAt.HasValue
			? $"Paused at {openedAt.Value.ToLocalTime():HH:mm}"
			: string.Empty;
	}

	/// <summary>
	/// Manually resume background email delivery after the circuit breaker
	/// has tripped. Calls the mail service's reset and immediately attempts
	/// to drain the pending queue so the user can see whether the underlying
	/// issue has been resolved without waiting for the next 5-minute tick.
	/// </summary>
	[RelayCommand]
	private async Task ResetCircuitBreakerAsync()
	{
		try
		{
			StatusMessage = "Resuming background email delivery...";

			// Reset first — this flips _circuitOpen to false and fires
			// CircuitStateChanged, which updates our observable state.
			_queue.ResetCircuitBreaker();

			// Now try to send. If the underlying issue is resolved, pending
			// emails drain; if not, the breaker will re-trip after
			// CircuitBreakerThreshold more failures from the background timer.
			// Either way the user gets immediate feedback rather than waiting
			// five minutes.
			await _queue.ProcessQueueAsync();

			// Refresh the list so status changes for individual emails
			// (Pending → Sent / Failed) show up without another tap.
			await LoadEmailsAsync();
		}
		catch (Exception ex)
		{
			Logger.Error(ex, "Error resetting circuit breaker");
			StatusMessage = $"Error resuming delivery: {ex.Message}";
		}
	}

	/// <summary>
	/// Runs a lightweight SMTP reachability probe using the current saved
	/// config — connects and authenticates without sending a test email.
	/// Lets the user distinguish "my phone is offline" from "my SMTP
	/// credentials are wrong" at a glance, before waiting out three breaker
	/// failures to find out the hard way.
	/// </summary>
	[RelayCommand]
	private async Task TestConnectionAsync()
	{
		if (IsTestingConnection) return;

		try
		{
			IsTestingConnection = true;
			StatusMessage = "Testing SMTP connection...";

			var config = await _configService.LoadSmtpConfigurationAsync();
			if (!config.IsValid())
			{
				StatusMessage = "SMTP is not set up for this tablet. Sign it in to Freedom under Settings → API Settings.";
				return;
			}

			var result = await _connection.TestSmtpReachabilityAsync(config);

			if (result.IsReachable)
			{
				StatusMessage = "✓ SMTP reachable and credentials valid.";
				Logger.Information("SMTP reachability probe OK for {Host}:{Port}", config.Host, config.Port);
			}
			else
			{
				// Prefix with the failure kind so the user sees an actionable
				// hint without having to parse the raw exception message.
				var hint = result.Kind switch
				{
					SmtpReachabilityKind.Auth => "Authentication failed",
					SmtpReachabilityKind.Network => "Network / DNS problem",
					SmtpReachabilityKind.Timeout => "Timed out",
					SmtpReachabilityKind.Tls => "TLS / certificate problem",
					_ => "SMTP unreachable",
				};
				StatusMessage = $"✗ {hint}: {result.Message}";
				Logger.Warning(result.Exception,
					"SMTP reachability probe failed for {Host}:{Port} — {Kind}: {Message}",
					config.Host, config.Port, result.Kind, result.Message);
			}
		}
		catch (Exception ex)
		{
			Logger.Error(ex, "Error during SMTP reachability probe");
			StatusMessage = $"Error testing connection: {ex.Message}";
		}
		finally
		{
			IsTestingConnection = false;
		}
	}

	/// <summary>
	/// Shows a yes/no confirmation dialog on the active page and returns
	/// the user's choice. Used to gate destructive actions (single-email
	/// delete, bulk Clear Sent) so an accidental swipe or sidebar tap
	/// doesn't permanently lose data.
	///
	/// <para>Resolves the active page via the Application/Window chain
	/// rather than holding a Page reference on the VM — same idiom the
	/// rest of the app uses for VM-initiated alerts. If no page can be
	/// found (during teardown, or if Shell hasn't built a window yet) the
	/// helper returns <c>false</c> so the destructive path is skipped:
	/// "no UI available" should never silently destroy data.</para>
	///
	/// <para><paramref name="affirmText"/> is the label on the affirmative
	/// button and should name the action the user is committing to —
	/// "Delete", "Clear", "Discard". This keeps each prompt's buttons
	/// honest about what tapping them will actually do.</para>
	/// </summary>
	private static async Task<bool> ConfirmAsync(string title, string message, string affirmText = "Confirm")
	{
		var page = Application.Current?.Windows?.FirstOrDefault()?.Page;
		if (page is null) return false;
		return await page.DisplayAlertAsync(title, message, affirmText, "Cancel");
	}

	protected override void Dispose(bool disposing)
	{
		if (!_disposed && disposing)
		{
			_disposed = true;

			_refreshTimer?.Dispose();

			// Unsubscribe from events
			_sender.EmailSent -= OnEmailSent;
			_sender.EmailFailed -= OnEmailFailed;
			_queue.QueueProcessed -= OnQueueProcessed;
			_queue.CircuitStateChanged -= OnCircuitStateChanged;
		}
		base.Dispose(disposing);
	}
}

// Display model for emails in the UI
public partial class EmailDisplayModel : ObservableObject
{
	[ObservableProperty]
	private int? _id;

	[ObservableProperty]
	private string _to = string.Empty;

	[ObservableProperty]
	private string _subject = string.Empty;

	[ObservableProperty]
	private string _from = string.Empty;

	[ObservableProperty]
	private EmailStatus _status;

	[ObservableProperty]
	private DateTime _createdAt;

	[ObservableProperty]
	private DateTime? _lastAttemptAt;

	[ObservableProperty]
	private int _attemptCount;

	[ObservableProperty]
	private int _maxRetries;

	[ObservableProperty]
	private string? _lastError;

	[ObservableProperty]
	private bool _isHtml;

	public string StatusText => Status.ToString();

	public string StatusColor => Status switch
	{
		EmailStatus.Sent => "Green",
		EmailStatus.Failed => "Red",
		EmailStatus.Pending => "Orange",
		EmailStatus.Sending => "Blue",
		_ => "Gray"
	};

	public string AttemptText => $"{AttemptCount}/{MaxRetries}";

	public string CreatedAtText => CreatedAt.ToString("MM/dd/yyyy HH:mm");

	public string LastAttemptText => LastAttemptAt?.ToString("MM/dd/yyyy HH:mm") ?? "Never";

	public bool HasError => !string.IsNullOrWhiteSpace(LastError);

	public bool CanRetry => Status == EmailStatus.Failed || Status == EmailStatus.Pending;

	public string ShortSubject => Subject.Length > 50 ? Subject[..47] + "..." : Subject;

	public EmailDisplayModel(QueuedEmail queuedEmail)
	{
		UpdateFromQueuedEmail(queuedEmail);
	}

	public void UpdateFromQueuedEmail(QueuedEmail queuedEmail)
	{
		Id = queuedEmail.Id;
		To = queuedEmail.To;
		Subject = queuedEmail.Subject;
		From = queuedEmail.From;
		Status = queuedEmail.Status;
		CreatedAt = queuedEmail.CreatedAt;
		LastAttemptAt = queuedEmail.LastAttemptAt;
		AttemptCount = queuedEmail.AttemptCount;
		MaxRetries = queuedEmail.MaxRetries;
		LastError = queuedEmail.LastError;
		IsHtml = queuedEmail.IsHtml;
	}
}