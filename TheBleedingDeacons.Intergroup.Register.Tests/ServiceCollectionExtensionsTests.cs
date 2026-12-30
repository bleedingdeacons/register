using Microsoft.Extensions.DependencyInjection;
using TheBleedingDeacons.Intergroup.Register.Extensions;
using TheBleedingDeacons.Intergroup.Register.Services;
using TheBleedingDeacons.Intergroup.Register.Services.Interfaces;
using TheBleedingDeacons.Intergroup.Register.Tests.Support;

namespace TheBleedingDeacons.Intergroup.Register.Tests;

public sealed class ServiceCollectionExtensionsTests
{
	/// <summary>
	/// An interface left out would only be noticed when the app opened the page
	/// that asks for it, and one that was another object would miss changes made
	/// through the rest.
	/// </summary>
	[Fact]
	public void TheSettingsAndTheEmailServiceAreOneObjectEachWhicheverInterfaceIsAsked()
	{
		using var mail = Databases.Mail();
		using var email = new EmailService(mail, () => false, "smtp.test", 587, "user", "password", true);
		var settings = new FakeConfigurationService();

		using var services = new ServiceCollection()
			.AddSettings(_ => settings)
			.AddEmail(_ => email)
			.BuildServiceProvider();

		// Found by name, so that a new one is missed here rather than on a tablet.
		var kinds = typeof(ISettingsCache).Assembly.GetTypes()
			.Where(type => type.IsInterface && type.Name.EndsWith("Settings", StringComparison.Ordinal))
			.Append(typeof(ISettingsCache))
			.ToList();

		Assert.Equal(7, kinds.Count);
		Assert.All(kinds, kind => Assert.Same(settings, services.GetService(kind)));
		Assert.All(
			typeof(EmailService).GetInterfaces().Where(kind => kind != typeof(IDisposable)),
			kind => Assert.Same(email, services.GetService(kind)));
	}
}
