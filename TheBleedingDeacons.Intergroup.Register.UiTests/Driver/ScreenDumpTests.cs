namespace TheBleedingDeacons.Intergroup.Register.UiTests.Driver;

/// <summary>Reading the screen, on a dump kept here. These need no device.</summary>
public sealed class ScreenDumpTests
{
	// Two rows with the same ids, as every list in the app has.
	private const string Rows = """
		<?xml version='1.0' encoding='UTF-8' standalone='yes' ?><hierarchy rotation="1">
		<node class="android.widget.FrameLayout" resource-id="" text="" package="x" bounds="[0,0][1000,600]">
		  <node class="android.widget.FrameLayout" resource-id="x:id/Row" text="" bounds="[0,0][1000,100]">
		    <node class="android.view.ViewGroup" resource-id="" text="" bounds="[0,0][500,100]">
		      <node class="android.widget.TextView" resource-id="x:id/RowName" text="Jo R" bounds="[0,0][500,100]" enabled="true"/></node>
		    <node class="android.widget.Button" resource-id="x:id/RowEdit" text="Edit" bounds="[500,0][600,100]" enabled="true"/></node>
		  <node class="android.widget.FrameLayout" resource-id="x:id/Row" text="" bounds="[0,100][1000,200]">
		    <node class="android.widget.TextView" resource-id="x:id/RowName" text="Sam T" bounds="[0,100][500,200]" enabled="true"/>
		    <node class="android.widget.Button" resource-id="x:id/RowEdit" text="Edit" bounds="[500,100][600,200]" enabled="false"/></node>
		  <node class="android.widget.Switch" resource-id="x:id/Hidden" text="" bounds="[0,0][0,0]" checked="true"/>
		</node></hierarchy>UI hierchary dumped to: /dev/tty
		""";

	private static ScreenDump Screen => ScreenDump.Parse(Rows).ShouldNotBeNull();

	[Fact]
	public void An_id_is_read_without_its_package()
	{
		Screen.Find("RowEdit").ShouldNotBeNull().Text.ShouldBe("Edit");
	}

	[Theory]
	[InlineData("Jo R", 50, true)]
	[InlineData("Sam T", 150, false)]
	public void A_button_is_found_in_the_row_that_has_the_text(string name, int y, bool enabled)
	{
		var button = Screen.FindBeside(name, "RowEdit").ShouldNotBeNull();

		button.CentreY.ShouldBe(y);
		button.Enabled.ShouldBe(enabled);
	}

	[Fact]
	public void A_text_in_no_row_finds_no_button()
	{
		// A heading beside both rows is nearer to neither, so guessing one is wrong.
		var dump = Rows.Replace(
			"<node class=\"android.widget.Switch\"",
			"<node class=\"android.widget.TextView\" text=\"Heading\" bounds=\"[0,300][9,309]\"/><node class=\"android.widget.Switch\"",
			StringComparison.Ordinal);

		ScreenDump.Parse(dump).ShouldNotBeNull().FindBeside("Heading", "RowEdit").ShouldBeNull();
		Screen.FindBeside("Nobody", "RowEdit").ShouldBeNull();
	}

	[Fact]
	public void Something_with_no_size_is_not_on_the_screen()
	{
		Screen.Find("Hidden").ShouldBeNull();
	}

	[Theory]
	[InlineData("ERROR: could not get idle state.")]
	[InlineData("")]
	public void A_screen_still_moving_is_no_answer(string output)
	{
		ScreenDump.Parse(output).ShouldBeNull();
	}

	[Fact]
	public void Typed_text_is_quoted_for_the_device_s_shell()
	{
		Tablet.Quote("Pat N").ShouldBe("'Pat%sN'");
		Should.Throw<ArgumentException>(() => Tablet.Quote("it's"));
	}

	[Theory]
	[InlineData("")]
	[InlineData("../other.db")]
	[InlineData("a/b.log")]
	[InlineData("x'; rm -rf y")]
	public void Only_a_name_Register_gives_an_export_can_be_deleted(string name)
	{
		// Refused before adb is run, so the serial names no device.
		Should.Throw<ArgumentException>(() => new Tablet(new Adb("none")).DeleteExport(name));
	}
}
