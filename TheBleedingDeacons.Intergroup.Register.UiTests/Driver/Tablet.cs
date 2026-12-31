using System.Diagnostics;
using System.Globalization;
using TheBleedingDeacons.Intergroup.Register.Support;

namespace TheBleedingDeacons.Intergroup.Register.UiTests.Driver;

/// <summary>
/// The device a test drives: what a volunteer does with their hands and eyes,
/// and nothing they could not. Every wait is for something to appear on the
/// screen, never for a length of time.
/// </summary>
public sealed class Tablet(Adb adb)
{
	private const string App = UiTestSettings.Package;

	private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

	// ── The app ───────────────────────────────────────────────────────

	/// <summary>Wipe the UI-test app and open it, as on a new tablet. No other app is touched.</summary>
	public void StartFresh(bool signedIn = true)
	{
		adb.Shell("pm", "clear", App);
		Open(signedIn);
	}

	/// <summary>Stop the app dead and open it again, as after a crash or a flat battery.</summary>
	public void Restart()
	{
		adb.Shell("am", "force-stop", App);
		Open(signedIn: true);
	}

	private void Open(bool signedIn)
	{
		adb.Shell("input", "keyevent", "KEYCODE_WAKEUP");
		if (adb.Shell("dumpsys", "window").Contains("mDreamingLockscreen=true", StringComparison.Ordinal))
			throw new InvalidOperationException($"{adb.Serial} is locked. Unlock it, then run the UI tests again.");

		var activity = adb.Shell("cmd", "package", "resolve-activity", "--brief", App)
			.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)[^1];
		adb.Shell("am", "start", "-W", "-n", activity, "--ez", UiTestSettings.NotSignedInExtra, signedIn ? "false" : "true");
		See("MainPage");
	}

	/// <summary>Whether the app keeps a file, by its path under its own private folder.</summary>
	public bool HasFile(string path) => adb.Try("shell", "run-as", App, "test", "-s", path).ExitCode == 0;

	/// <summary>The files in Download/Intergroup Register, the real app's among them.</summary>
	public IReadOnlyList<string> Exports()
	{
		var (exitCode, output) = adb.Try("shell", "ls", "-1", "'/sdcard/Download/Intergroup Register'");
		return exitCode == 0
			? output.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
			: [];
	}

	/// <summary>
	/// Take back one file a test exported to Download/Intergroup Register, and
	/// say how big it was. Only the file named goes: the real app exports there too.
	/// </summary>
	public long CollectExport(string fileName)
	{
		if (fileName.AsSpan().ContainsAny("/*?'\\"))
			throw new ArgumentException($"\"{fileName}\" is not one file's name.", nameof(fileName));

		var path = $"'/sdcard/Download/Intergroup Register/{fileName}'";
		var size = long.Parse(adb.Shell("stat", "-c", "%s", path).Trim(), CultureInfo.InvariantCulture);
		adb.Shell("rm", path);
		return size;
	}

	// ── Looking ───────────────────────────────────────────────────────

	public ScreenDump Look()
	{
		var clock = Stopwatch.StartNew();
		string output;
		do
		{
			output = adb.Try("exec-out", "uiautomator", "dump", "/dev/tty").Output;
			if (ScreenDump.Parse(output) is { } screen)
				return screen;
		}
		while (clock.Elapsed < Patience);

		throw new TimeoutException($"The screen never settled enough to read. UI Automator said: {output.Trim()}");
	}

	/// <summary>Wait until the screen gives an answer, and return it.</summary>
	public T Wait<T>(string what, Func<ScreenDump, T?> answer)
		where T : class
	{
		var clock = Stopwatch.StartNew();
		ScreenDump screen;
		do
		{
			screen = Look();
			if (answer(screen) is { } found)
				return found;
		}
		while (clock.Elapsed < Patience);

		throw new TimeoutException($"Waited {Patience.TotalSeconds:0} seconds for {what}. On the screen:{Environment.NewLine}{screen.Describe()}");
	}

	public ScreenNode See(string id) => Wait($"\"{id}\"", s => s.Find(id));

	public void SeeText(string part) => Wait($"the text \"{part}\"", s => s.HasText(part) ? s : null);

	/// <summary>The text of a control, once it contains what it should.</summary>
	public string SeeText(string id, string part) =>
		Wait($"\"{id}\" to say \"{part}\"", s => s.ById(id).FirstOrDefault(n => n.Text.Contains(part, StringComparison.Ordinal))).Text;

	/// <summary>
	/// Wait for a page, then for something to be missing from it. The page is
	/// what makes it an answer: anything is missing from a screen that has not
	/// loaded yet.
	/// </summary>
	public void SeeNo(string onPage, string id) =>
		Wait($"\"{onPage}\" without \"{id}\"", s => s.Find(onPage) is not null && s.Find(id) is null ? s : null);

	public void SeeEnabled(string id, bool enabled) =>
		Wait($"\"{id}\" to be {(enabled ? "enabled" : "disabled")}", s => s.ById(id).FirstOrDefault(n => n.Enabled == enabled));

	// ── Touching ──────────────────────────────────────────────────────

	public void Tap(string id) =>
		Press(Wait($"\"{id}\", enabled", s => s.ById(id).FirstOrDefault(n => n.Enabled)));

	/// <summary>Tap something by its words: a list entry, or a button on an Android dialog.</summary>
	public void TapText(string text) =>
		Press(Wait($"\"{text}\"", s => s.Nodes.FirstOrDefault(n => n.Enabled && string.Equals(n.Text, text, StringComparison.OrdinalIgnoreCase))));

	/// <summary>Tap the control in the same row or card as some text.</summary>
	public void TapBeside(string text, string id) =>
		Press(Wait($"\"{id}\" beside \"{text}\"", s => s.FindBeside(text, id)));

	/// <summary>Look at the screen while a finger stays on a control.</summary>
	public void WhileHolding(string id, Action look)
	{
		var node = Wait($"\"{id}\", enabled", s => s.ById(id).FirstOrDefault(n => n.Enabled));
		var (x, y) = (Pixels(node.CentreX), Pixels(node.CentreY));

		// A swipe that goes nowhere is a held finger, for as long as adb is told.
		var finger = Task.Run(() => adb.Shell("input", "swipe", x, y, x, y, "15000"));
		try
		{
			look();
		}
		finally
		{
			finger.GetAwaiter().GetResult();
		}
	}

	/// <summary>Scroll down until a control is in sight, wherever it is on the page.</summary>
	public ScreenNode ScrollTo(string id) => ScrollUntil($"\"{id}\"", s => s.Find(id));

	/// <summary>Scroll down to a row by its words.</summary>
	public ScreenNode ScrollToText(string text) => ScrollUntil($"\"{text}\"", s => s.FindText(text));

	/// <summary>Type into a field, replacing what was there, and put the keyboard away.</summary>
	public void Type(string id, string text)
	{
		// Register's own entry control names the box inside it; a plain one is the box.
		var input = Wait($"the box \"{id}\"", s =>
			s.Find(id + "Input")?.Id ?? (s.Find(id) is { ClassName: "android.widget.EditText" } ? id : null));
		Tap(input);

		var before = See(input).Text;
		if (before.Length > 0)
		{
			adb.Shell("input", "keyevent", "KEYCODE_MOVE_END");
			adb.Shell(["input", "keyevent", .. Enumerable.Repeat("KEYCODE_DEL", before.Length)]);
		}

		if (text.Length > 0)
			adb.Shell("input", "text", Quote(text));

		HideKeyboard();
		if (text.Length > 0)
			SeeText(input, text);
	}

	/// <summary>Choose from a drop-down list.</summary>
	public void Choose(string id, string option)
	{
		ScrollTo(id);
		Tap(id);
		ScrollToText(option);
		TapText(option);
		SeeText(id, option);
	}

	/// <summary>Set a switch, and check that it moved.</summary>
	public void Set(string id, bool on)
	{
		if (ScrollTo(id).Checked != on)
			Tap(id);
		Wait($"\"{id}\" to be {(on ? "on" : "off")}", s => s.ById(id).FirstOrDefault(n => n.Checked == on));
	}

	/// <summary>Open a date field and accept the day the calendar opens on.</summary>
	public void AcceptDay(string id)
	{
		ScrollTo(id);
		Tap(id);
		Press(Wait("the calendar's OK", s => s.Find("button1")));
	}

	/// <summary>Open a date field and page forward through the calendar to a day.</summary>
	public void ChooseDate(string id, DateOnly date)
	{
		ScrollTo(id);
		Tap(id);
		See("button1");

		// Each day is described in full, "15 March 2028", in the device's own order.
		var day = date.Day.ToString(CultureInfo.InvariantCulture);
		var month = date.ToString("MMMM", CultureInfo.InvariantCulture);
		var year = date.Year.ToString(CultureInfo.InvariantCulture);
		for (var months = 0; months <= 24; months++)
		{
			if (Look().Nodes.FirstOrDefault(n => n.Text == day
				&& n.Description.Contains(month, StringComparison.Ordinal)
				&& n.Description.Contains(year, StringComparison.Ordinal)) is { } found)
			{
				Press(found);
				Tap("button1");
				SeeText(id, date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
				return;
			}

			Tap("next");
		}

		throw new TimeoutException($"Paged two years on without finding {date:yyyy-MM-dd}. The device must be set to English.");
	}

	/// <summary>Drag a list row to the left, for the buttons behind it.</summary>
	public void SwipeLeft(string id)
	{
		var row = See(id);
		var y = Pixels(row.CentreY);
		adb.Shell("input", "swipe", Pixels(row.Right - ((row.Right - row.Left) / 10)), y, Pixels(row.CentreX), y, "400");
	}

	/// <summary>Open the side menu from its button in the title bar.</summary>
	public void OpenMenu() =>
		Press(Wait("the menu button", s => s.Nodes.FirstOrDefault(n => n.Description == "Open navigation drawer")));

	/// <summary>Android's own back, from a page that has no button for it.</summary>
	public void Back() => adb.Shell("input", "keyevent", "KEYCODE_BACK");

	private ScreenNode ScrollUntil(string what, Func<ScreenDump, ScreenNode?> find)
	{
		string? previous = null;
		for (var clock = Stopwatch.StartNew(); ;)
		{
			var screen = Look();
			if (find(screen) is { } node)
				return node;

			// Unchanged after a swipe is the bottom, unless it was still loading.
			var now = screen.Describe();
			if (now == previous && clock.Elapsed > Patience)
				throw new TimeoutException($"Scrolled to the end without finding {what}. On the screen:{Environment.NewLine}{now}");
			previous = now;

			if (screen.Nodes.Where(n => n.Scrollable).MaxBy(n => (n.Right - n.Left) * (n.Bottom - n.Top)) is { } list)
			{
				var step = (list.Bottom - list.Top) / 4;
				Swipe(list.CentreX, list.CentreY + step, list.CentreY - step);
			}
		}
	}

	private void Press(ScreenNode node) =>
		adb.Shell("input", "tap", Pixels(node.CentreX), Pixels(node.CentreY));

	private void Swipe(int x, int fromY, int toY) =>
		adb.Shell("input", "swipe", Pixels(x), Pixels(fromY), Pixels(x), Pixels(toY), "400");

	/// <summary>
	/// Put the keyboard away. Android counts it as shown from when it is asked
	/// for, and a Back pressed before its window is up leaves the page instead.
	/// </summary>
	private void HideKeyboard()
	{
		for (var clock = Stopwatch.StartNew(); adb.Shell("dumpsys", "input_method").Contains("mInputShown=true", StringComparison.Ordinal);)
		{
			if (adb.Shell("dumpsys", "window", "InputMethod").Contains("isVisible=true", StringComparison.Ordinal))
			{
				Back();
				return;
			}

			if (clock.Elapsed > Patience)
				throw new TimeoutException("Android said the keyboard was up, but its window never appeared.");
		}
	}

	/// <summary>For <c>input text</c>: %s is its space, and the device's own shell reads the quotes.</summary>
	internal static string Quote(string text)
	{
		if (text.Any(c => c is '\'' or '%' or < ' ' or > '~'))
			throw new ArgumentException($"adb cannot type \"{text}\": plain ASCII only, without ' or %.", nameof(text));

		return $"'{text.Replace(" ", "%s", StringComparison.Ordinal)}'";
	}

	private static string Pixels(int value) => value.ToString(CultureInfo.InvariantCulture);
}
