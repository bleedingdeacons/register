using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Serilog;
using TheBleedingDeacons.Intergroup.Register.Services;
using TheBleedingDeacons.Intergroup.Register.Services.Interfaces;
using TheBleedingDeacons.Intergroup.Register.Support;
using TheBleedingDeacons.Intergroup.Register.Views;
using TheBleedingDeacons.Unity.Intergroup.Entities;
using TheBleedingDeacons.Unity.Intergroup.Repositories.Interfaces;

namespace TheBleedingDeacons.Intergroup.Register.ViewModels;

/// <summary>
/// Handles the read-only verification and registration flow for a position.
/// The user confirms the position holder details are correct (Yes) or navigates to edit them (No).
///
/// Displays ALL active holders for the position as a member-centric list.
///
/// Receives a positionId from navigation and loads the Position (with Holders)
/// from <see cref="IPositionRepository"/>, so verify/edit always operate on the position.
///
/// NOTE: [QueryProperty] attributes are intentionally omitted here.
/// Using [QueryProperty] alongside a manual ApplyQueryAttributes override causes
/// OnPositionIdChanged to fire twice — once from the source-generated setter
/// (before ApplyQueryAttributes runs) and again when ApplyQueryAttributes sets
/// PositionId. The second call hits the IsLoading guard and returns early,
/// leaving the holders list empty. All navigation parameter handling is done
/// exclusively in ApplyQueryAttributes instead.
/// </summary>
public partial class VerifyPositionViewModel : BaseViewModel
{
	private static readonly ILogger Logger = AppLogger.ForContext<VerifyPositionViewModel>();

	private readonly IAttendanceRegistration<Position> _attendanceRegistration;
	private readonly IPositionRepository _positionRepository;
	private readonly IPopupNotification _popupService;
	private readonly IPrivacyPolicyCache _privacyPolicyCache;
	private readonly ConsentRound _consentRound;

	[ObservableProperty]
	private Position? position;

	[ObservableProperty]
	private int positionId;

	[ObservableProperty]
	private string attendedStatusText = string.Empty;

	[ObservableProperty]
	private bool edited;

	[ObservableProperty]
	private bool standingIn;

	[ObservableProperty]
	private string? standinEmail;

	[ObservableProperty]
	private string? standinName;

	[ObservableProperty]
	[NotifyCanExecuteChangedFor(nameof(YesCommand))]
	private bool canRegister;

	[ObservableProperty]
	private bool isLoading;

	/// <summary>
	/// Identifies which page initiated this Verify flow, so that on
	/// successful register we know whether to reset to MainPage (the
	/// standard registration flow) or just pop back to the Registrations
	/// overview so its list re-evaluates with the new state.
	/// Empty / unset → MainPage behaviour (default).
	/// "overview" → pop back to RegistrationOverviewPage.
	/// </summary>
	[ObservableProperty]
	private string entrySource = string.Empty;

	/// <summary>
	/// Active holders for the position, displayed as a list.
	/// </summary>
	public ObservableCollection<Member> ActiveHolders { get; } = new();

	/// <summary>
	/// True when the position has at least one active holder to display.
	/// </summary>
	[ObservableProperty]
	private bool hasActiveHolders;

	/// <summary>
	/// Descriptive text showing how many holders are registered for this position.
	/// </summary>
	[ObservableProperty]
	private string holderCountText = string.Empty;

	public VerifyPositionViewModel(
		IAttendanceRegistration<Position> attendanceRegistration,
		IPositionRepository positionRepository,
		IPopupNotification popupService,
		IPrivacyPolicyCache privacyPolicyCache,
		ConsentRound consentRound)
	{
		_attendanceRegistration = attendanceRegistration;
		_positionRepository = positionRepository;
		_popupService = popupService;
		_privacyPolicyCache = privacyPolicyCache;
		_consentRound = consentRound;
	}

	#region Query Attributes Handling

	public override void ApplyQueryAttributes(IDictionary<string, object> query)
	{
		Logger.Information("VerifyPositionViewModel.ApplyQueryAttributes called with {Count} parameters", query.Count);

		// Handle edited flag returning from Edit flow — reload from DB so updated
		// holder values are reflected rather than the stale in-memory Position object.
		// PositionId is already set from the original navigation, so reload directly.
		if (query.TryGetValue("edited", out var editedObj) &&
			editedObj?.ToString() == "true")
		{
			MainThread.BeginInvokeOnMainThread(async () =>
			{
				if (PositionId > 0)
					await LoadPositionAsync(PositionId);
			});
			return;
		}

		// Initial navigation: parse positionId and trigger a single load.
		// We set PositionId for reference but call LoadPositionAsync directly rather
		// than relying on OnPositionIdChanged, which would race with this method.
		if (query.TryGetValue("positionId", out var positionIdObj))
		{
			int parsedPositionId = 0;

			// Folding the parse into the pattern uses TryParse's result rather
			// than discarding it (MA0060). Behaviour is unchanged: a string
			// that fails to parse leaves parsedPositionId at 0 and falls past
			// the int branch, which the guard below already rejects.
			if (positionIdObj is string positionIdStr && int.TryParse(positionIdStr, out var parsedFromString))
				parsedPositionId = parsedFromString;
			else if (positionIdObj is int intValue)
				parsedPositionId = intValue;

			if (parsedPositionId > 0)
			{
				PositionId = parsedPositionId;

				// Capture optional entrySource so Yes() knows whether to reset
				// to MainPage or pop back to the page that opened us. Only set
				// on the initial nav; the edited-return branch above retains it.
				if (query.TryGetValue("entrySource", out var entrySourceObj) &&
					entrySourceObj is string entrySourceStr)
				{
					EntrySource = entrySourceStr;
				}

				MainThread.BeginInvokeOnMainThread(async () =>
				{
					await LoadPositionAsync(parsedPositionId);
				});
			}
		}
	}

	#endregion

	#region Property Change Handlers

	partial void OnPositionIdChanged(int value)
	{
		// PositionId is set for reference only. Loading is triggered exclusively
		// from ApplyQueryAttributes to prevent double-load races.
		Logger.Information("OnPositionIdChanged: PositionId updated to {Value}", value);
	}

	partial void OnPositionChanged(Position? value)
	{
		if (value != null)
		{
			UpdateTitle();
			RefreshActiveHolders();
			UpdateCanRegister();
		}
	}

	#endregion

	#region Commands

	/// <summary>
	/// User indicates their details are NOT correct — navigate to edit page.
	/// </summary>
	[RelayCommand]
	public async Task No()
	{
		if (Position == null)
		{
			Logger.Warning("Cannot navigate to edit - Position is null");
			return;
		}

		var parameters = new Dictionary<string, object>(StringComparer.Ordinal)
		{
			["position"] = Position
		};

		await Shell.Current.GoToAsync(nameof(EditPositionPage), parameters);
	}

	/// <summary>
	/// User confirms details are correct — register attendance for the position.
	/// </summary>
	[RelayCommand(CanExecute = nameof(CanExecuteYes))]
	public async Task Yes()
	{
		if (Position == null)
		{
			Logger.Warning("Cannot register - Position is null");
			return;
		}

		try
		{
			// GDPR gate. Any active holder who has not accepted the current
			// version of the privacy policy is asked, by name, before their
			// data is committed as a registered attendance (mirrors
			// VerifyGroupViewModel) — declining for any holder aborts the
			// registration silently. Who needs asking is
			// RegistrationGate.NeedingConsent; the asking is ConsentRound.
			var cachedVersion = _privacyPolicyCache.GetCached()?.Version;
			var unaccepted = RegistrationGate.NeedingConsent(ActiveHolders, cachedVersion);
			if (unaccepted.Count > 0)
			{
				var consentGiven = await _consentRound.AskAsync(unaccepted, _popupService, "this position holder");
				if (!consentGiven)
				{
					Logger.Information(
						"Position {Position} registration aborted: GDPR consent not given, or not recorded, for all of {Count} holder(s)",
						Position.ShortDescription, unaccepted.Count);
					return;
				}
			}

			await _attendanceRegistration.Register(Position);

			await _popupService.ShowCountdownPopupAsync(
				"Registered",
				$"Welcome {Position.ShortDescription}",
				async () =>
				{
					// Symmetric with VerifyGroupViewModel.Yes() — return to
					// the Registrations overview when that's where we came
					// from, so its OnAppearing reload re-evaluates the row.
					if (string.Equals(EntrySource, "overview", StringComparison.OrdinalIgnoreCase))
						await Shell.Current.GoToAsync("..");
					else
						await Shell.Current.GoToAsync("//MainPage");
				}
			);
		}
		catch (Exception ex)
		{
			Logger.Error(ex, "Failed to register attendance");

			var mainPage = Application.Current?.Windows?.FirstOrDefault()?.Page;
			if (mainPage != null)
			{
				await mainPage.DisplayAlertAsync("Error", $"Failed to register: {ex.Message}", "OK");
			}
		}
	}

	#endregion

	#region Private Methods

	private async Task LoadPositionAsync(int positionId)
	{
		Logger.Information("LoadPositionAsync called with positionId: {PositionId}", positionId);

		if (IsLoading) return;

		try
		{
			IsLoading = true;

			var loadedPosition = await _positionRepository.GetByIdWithHoldersAsync(positionId);

			if (loadedPosition != null)
			{
				Position = loadedPosition;
			}
			else
			{
				Logger.Warning("Position not found for ID: {PositionId}", positionId);
				var mainPage = Application.Current?.Windows?.FirstOrDefault()?.Page;
				if (mainPage != null)
				{
					await mainPage.DisplayAlertAsync("Not Found", $"Position with ID {positionId} was not found.", "OK");
				}
			}
		}
		catch (Exception ex)
		{
			Logger.Error(ex, "Failed to load position {PositionId}", positionId);

			try
			{
				var mainPage = Application.Current?.Windows?.FirstOrDefault()?.Page;
				if (mainPage != null)
				{
					await mainPage.DisplayAlertAsync("Error", $"Failed to load position: {ex.Message}", "OK");
				}
			}
			catch (Exception alertEx)
			{
				Logger.Error(alertEx, "Failed to show error alert");
			}
		}
		finally
		{
			IsLoading = false;
		}
	}

	/// <summary>
	/// Rebuild the observable list of active holder members from the loaded Position.
	/// Mirrors <see cref="VerifyGroupViewModel.RefreshActiveGsrs"/> for consistency.
	/// </summary>
	private void RefreshActiveHolders()
	{
		ActiveHolders.Clear();

		if (Position?.Holders != null)
		{
			foreach (var holder in Position.Holders)
			{
				ActiveHolders.Add(holder);
			}
		}

		HasActiveHolders = ActiveHolders.Count > 0;

		var count = ActiveHolders.Count;
		HolderCountText = count switch
		{
			0 => "No Position Holders",
			1 => "1 Position Holder",
			_ => $"{count} Position Holders"
		};
	}

	private void UpdateTitle()
	{
		Title = !string.IsNullOrEmpty(Position?.ShortDescription)
			? Position.ShortDescription
			: "Position Verification";
	}

	private void UpdateCanRegister()
	{
		// At least one active holder must be contactable.
		CanRegister = RegistrationGate.CanRegisterPosition(ActiveHolders);
	}

	/// <summary>
	/// Authoritative guard for the Yes command. Mirrors the CanRegister invariant so the
	/// button cannot fire even if IsEnabled propagation misbehaves. Wired via
	/// [NotifyCanExecuteChangedFor(nameof(YesCommand))] on CanRegister, so any change
	/// re-runs this automatically and the button's Disabled visual state updates.
	/// </summary>
	private bool CanExecuteYes() =>
		RegistrationGate.CanRegisterPosition(ActiveHolders);

	#endregion
}