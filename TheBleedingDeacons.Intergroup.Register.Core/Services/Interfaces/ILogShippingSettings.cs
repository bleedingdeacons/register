using TheBleedingDeacons.Inventory;

namespace TheBleedingDeacons.Intergroup.Register.Services.Interfaces;

/// <summary>Where logs are sent, from Freedom.</summary>
public interface ILogShippingSettings
{
	BetterStackConfiguration GetBetterStackConfiguration();
	Task<BetterStackConfiguration> LoadBetterStackConfigurationAsync();
}
