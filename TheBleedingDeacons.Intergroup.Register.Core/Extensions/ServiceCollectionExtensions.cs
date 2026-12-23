using Microsoft.Extensions.DependencyInjection;
using TheBleedingDeacons.Intergroup.Register.Services;
using TheBleedingDeacons.Intergroup.Register.Services.Interfaces;

namespace TheBleedingDeacons.Intergroup.Register.Extensions;

/// <summary>Registrations a test can check, since the app itself cannot be built by one.</summary>
public static class ServiceCollectionExtensions
{
	/// <summary>
	/// Registers the tablet's settings as each interface they are read or changed
	/// through. Every one is the same object.
	/// </summary>
	public static IServiceCollection AddSettings<TSettings>(
		this IServiceCollection services,
		Func<IServiceProvider, TSettings> create)
		where TSettings :
			class,
			ISmtpSettings,
			IUnitySettings,
			ILogShippingSettings,
			IAttendanceSettings,
			IComplianceSettings,
			ITabletSettings,
			ISettingsCache => services
		.AddSingleton(create)
		.AddSingleton<ISmtpSettings>(sp => sp.GetRequiredService<TSettings>())
		.AddSingleton<IUnitySettings>(sp => sp.GetRequiredService<TSettings>())
		.AddSingleton<ILogShippingSettings>(sp => sp.GetRequiredService<TSettings>())
		.AddSingleton<IAttendanceSettings>(sp => sp.GetRequiredService<TSettings>())
		.AddSingleton<IComplianceSettings>(sp => sp.GetRequiredService<TSettings>())
		.AddSingleton<ITabletSettings>(sp => sp.GetRequiredService<TSettings>())
		.AddSingleton<ISettingsCache>(sp => sp.GetRequiredService<TSettings>());

	/// <summary>
	/// Registers the email service as each interface it is used through. Every one is
	/// the same object, because it owns the timer that works through the queue.
	/// </summary>
	public static IServiceCollection AddEmail(
		this IServiceCollection services,
		Func<IServiceProvider, EmailService> create) => services
		.AddSingleton(create)
		.AddSingleton<IEmailSender>(sp => sp.GetRequiredService<EmailService>())
		.AddSingleton<IEmailQueue>(sp => sp.GetRequiredService<EmailService>())
		.AddSingleton<ISmtpConnection>(sp => sp.GetRequiredService<EmailService>());
}
