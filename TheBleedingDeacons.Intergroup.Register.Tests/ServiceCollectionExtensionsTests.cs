using Microsoft.Extensions.DependencyInjection;
using TheBleedingDeacons.Intergroup.Register.Extensions;
using TheBleedingDeacons.Intergroup.Register.Services;
using TheBleedingDeacons.Intergroup.Register.Services.Interfaces;
using TheBleedingDeacons.Intergroup.Register.Tests.Support;

namespace TheBleedingDeacons.Intergroup.Register.Tests;

public sealed class ServiceCollectionExtensionsTests
{
	/// <summary>
	/// A part left out would only be noticed when the app opened the page that
	/// asks for it, and a part that was another object would miss changes made
	/// to the whole.
	/// </summary>
	[Fact]
	public void EveryPartOfTheSettingsAndEmailIsTheWhole()
	{
		using var mail = Databases.Mail();
		using var email = new EmailService(mail, () => false, "smtp.test", 587, "user", "password", true);
		var settings = new FakeConfigurationService();

		using var services = new ServiceCollection()
			.AddSingleton<IConfigurationService>(settings)
			.AddSingleton<IEmailService>(email)
			.AddSettingsAndEmailParts()
			.BuildServiceProvider();

		Assert.All(typeof(IConfigurationService).GetInterfaces(), part => Assert.Same(settings, services.GetService(part)));
		Assert.All(typeof(IEmailService).GetInterfaces(), part => Assert.Same(email, services.GetService(part)));
	}
}
