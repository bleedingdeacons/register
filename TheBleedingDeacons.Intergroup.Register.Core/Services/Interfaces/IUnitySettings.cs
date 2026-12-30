using TheBleedingDeacons.Intergroup.Register.Models;

namespace TheBleedingDeacons.Intergroup.Register.Services.Interfaces;

/// <summary>The Unity site, from Freedom, and the meeting under way, which is the tablet's own.</summary>
public interface IUnitySettings
{
	Task<UnityConfiguration> LoadUnityConfigurationAsync();

	/// <summary>Persists only the active intergroup meeting ID, leaving all other settings untouched.</summary>
	Task SaveActiveIntergroupMeetingAsync(int? meetingId);
}
