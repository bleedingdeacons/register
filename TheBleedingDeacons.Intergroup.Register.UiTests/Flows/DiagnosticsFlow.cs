using TheBleedingDeacons.Intergroup.Register.UiTests.Support;

namespace TheBleedingDeacons.Intergroup.Register.UiTests.Flows;

/// <summary>
/// Getting the database and the logs off a tablet. They go to its Downloads,
/// which the device's own Register uses too, so each test deletes what it
/// exported and nothing else.
/// </summary>
public sealed class DiagnosticsFlow : UiTest
{
	[Fact]
	public void A_backup_of_the_database_lands_in_Downloads()
	{
		LoadUnity();
		OpenDiagnostics();
		Tablet.SeeText("DiagnosticDumpStatusMessage", "database file(s)");
		Tablet.See("DiagnosticDumpDatabaseRowFileName");

		var exported = Export("DiagnosticDumpCreateBackupButton", "Backup completed successfully!");

		exported.ShouldHaveSingleItem().ShouldStartWith("backup_");
		Tablet.ScrollTo("DiagnosticDumpLastBackupDate");
		Tablet.SeeText("DiagnosticDumpLastBackupDate", "Last backup: ");
	}

	[Fact]
	public void The_logs_land_in_Downloads()
	{
		Tablet.StartFresh();
		OpenDiagnostics();

		var exported = Export("DiagnosticDumpExportLogsButton", "log file(s) to Download");

		exported.ShouldNotBeEmpty();
		Tablet.ScrollTo("DiagnosticDumpLastLogExportDate");
		Tablet.SeeText("DiagnosticDumpLastLogExportDate", "Last log export: ");
	}

	private void OpenDiagnostics()
	{
		OpenFromMenu("Settings");
		Tablet.ScrollTo("SettingsDiagnosticsButton");
		Tablet.Tap("SettingsDiagnosticsButton");
		Tablet.See("DiagnosticDumpPage");
	}

	/// <summary>Tap one of the export buttons, and return the names of the files it made.</summary>
	private List<string> Export(string button, string done)
	{
		var before = Tablet.Exports();
		try
		{
			Tablet.ScrollTo(button);
			Tablet.Tap(button);
			Tablet.ScrollTo("DiagnosticDumpStatusMessage");
			Tablet.SeeText("DiagnosticDumpStatusMessage", done);
			return [.. Tablet.Exports().Except(before, StringComparer.Ordinal)];
		}
		finally
		{
			foreach (var name in Tablet.Exports().Except(before, StringComparer.Ordinal))
				Tablet.DeleteExport(name);
		}
	}
}
