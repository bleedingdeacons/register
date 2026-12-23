using Microsoft.Extensions.DependencyInjection;
using TheBleedingDeacons.Intergroup.Register.Services.Interfaces;

namespace TheBleedingDeacons.Intergroup.Register.Extensions;

/// <summary>Registrations a test can check, since the app itself cannot be built by one.</summary>
public static class ServiceCollectionExtensions
{
	/// <summary>
	/// Offers the settings and the email service through each of their smaller
	/// interfaces. Every one is the same object as the whole.
	/// </summary>
	public static IServiceCollection AddSettingsAndEmailParts(this IServiceCollection services) => services
		.AddSingleton<ISmtpSettings>(sp => sp.GetRequiredService<IConfigurationService>())
		.AddSingleton<IUnitySettings>(sp => sp.GetRequiredService<IConfigurationService>())
		.AddSingleton<ILogShippingSettings>(sp => sp.GetRequiredService<IConfigurationService>())
		.AddSingleton<IAttendanceSettings>(sp => sp.GetRequiredService<IConfigurationService>())
		.AddSingleton<IComplianceSettings>(sp => sp.GetRequiredService<IConfigurationService>())
		.AddSingleton<ITabletSettings>(sp => sp.GetRequiredService<IConfigurationService>())
		.AddSingleton<IEmailSender>(sp => sp.GetRequiredService<IEmailService>())
		.AddSingleton<IEmailQueue>(sp => sp.GetRequiredService<IEmailService>())
		.AddSingleton<ISmtpConnection>(sp => sp.GetRequiredService<IEmailService>());
}
