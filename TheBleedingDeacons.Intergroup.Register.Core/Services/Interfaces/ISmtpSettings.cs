using TheBleedingDeacons.Intergroup.Register.Models;

namespace TheBleedingDeacons.Intergroup.Register.Services.Interfaces;

/// <summary>The mail server, from Freedom.</summary>
public interface ISmtpSettings
{
	SmtpConfiguration GetSmtpConfiguration();
	Task<SmtpConfiguration> LoadSmtpConfigurationAsync();
}
