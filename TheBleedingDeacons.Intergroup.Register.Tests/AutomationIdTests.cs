using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace TheBleedingDeacons.Intergroup.Register.Tests;

/// <summary>
/// The ids UI tests find Register's controls by. No test project can load the
/// app, so this reads its XAML, copied beside the tests at build time. A
/// control added without an id, or with one already in use, fails here rather
/// than in a UI test that cannot find it.
/// </summary>
public sealed class AutomationIdTests
{
	/// <summary>What a person can tap, type in, choose from or scroll through.</summary>
	private static readonly HashSet<string> NeedsAnId =
	[
		"Button", "ImageButton", "Entry", "Editor", "SearchBar", "Switch", "CheckBox", "RadioButton",
		"Picker", "DatePicker", "TimePicker", "Slider", "Stepper", "CollectionView", "ListView",
		"CarouselView", "RefreshView", "SwipeItem", "SwipeItemView", "ToolbarItem", "ShellContent",
		"InteractiveEntry", "ClearableEntry", "CloseableEntry", "MaskedRevealLabel",
	];

	/// <summary>
	/// Controls used many times over. Their parts are named in code, after the
	/// id the page gives the control, because a fixed id would repeat.
	/// </summary>
	private static readonly HashSet<string> NamesItsOwnParts =
	[
		"InteractiveEntry.xaml", "ClearableEntry.xaml", "CloseableEntry.xaml", "MaskedRevealLabel.xaml",
	];

	private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "Xaml");

	public static TheoryData<string> Files() => new(AllFiles());

	public static TheoryData<string> Screens() => new(AllFiles().Where(f => f.StartsWith("Views", StringComparison.Ordinal)));

	public static TheoryData<string> SharedControls() => new(NamesItsOwnParts);

	[Fact]
	public void TheScreensWereFound() => Assert.True(Screens().Count >= 19, "The app's XAML was not copied beside the tests.");

	[Theory]
	[MemberData(nameof(Files))]
	public void EveryControlHasAnId(string file)
	{
		if (NamesItsOwnParts.Contains(Path.GetFileName(file)))
			return;

		var missing = Elements(file)
			.Where(e => NeedsAnId.Contains(e.Name.LocalName) || IsTappable(e))
			.Where(e => e.Attribute("AutomationId") is null)
			.Select(e => $"{file}:{((IXmlLineInfo)e).LineNumber} {e.Name.LocalName}");

		Assert.Empty(missing);
	}

	[Fact]
	public void NoIdIsUsedTwice()
	{
		var repeated = AllFiles()
			.SelectMany(f => Ids(f).Select(id => (Id: id, File: f)))
			.GroupBy(x => x.Id, StringComparer.Ordinal)
			.Where(g => g.Count() > 1)
			.Select(g => $"{g.Key} in {string.Join(", ", g.Select(x => x.File))}");

		Assert.Empty(repeated);
	}

	/// <summary>
	/// A list reuses its rows, and MAUI throws when an id is set a second
	/// time, so an id is never bound. Rows are told apart by their text.
	/// </summary>
	[Theory]
	[MemberData(nameof(Files))]
	public void IdsArePlainWords(string file) =>
		Assert.All(Ids(file), id => Assert.Matches("^[A-Z][A-Za-z0-9]+$", id));

	[Theory]
	[MemberData(nameof(Screens))]
	public void AScreenIsNamedAfterItself(string file) =>
		Assert.Equal(Path.GetFileNameWithoutExtension(file), (string?)Elements(file).First().Attribute("AutomationId"));

	[Theory]
	[MemberData(nameof(SharedControls))]
	public void ASharedControlNamesEveryPart(string file)
	{
		XNamespace x = "http://schemas.microsoft.com/winfx/2009/xaml";
		var code = File.ReadAllText(Path.Combine(Folder, "Controls", file + ".cs"));
		var named = Regex.Match(code, @"AutomationIds\.NameParts\((.*?)\);", RegexOptions.Singleline).Groups[1].Value;

		var parts = Elements(Path.Combine("Controls", file)).Where(e => NeedsAnId.Contains(e.Name.LocalName)).ToList();

		Assert.NotEmpty(parts);
		Assert.All(parts, p => Assert.Contains($"({(string?)p.Attribute(x + "Name")}, ", named, StringComparison.Ordinal));
	}

	private static IEnumerable<string> AllFiles() =>
		Directory.EnumerateFiles(Folder, "*.xaml", SearchOption.AllDirectories)
			.Select(f => Path.GetRelativePath(Folder, f))
			.Order(StringComparer.Ordinal);

	private static IEnumerable<XElement> Elements(string file) =>
		XDocument.Load(Path.Combine(Folder, file), LoadOptions.SetLineInfo).Root!.DescendantsAndSelf();

	private static IEnumerable<string> Ids(string file) =>
		Elements(file).Select(e => (string?)e.Attribute("AutomationId")).OfType<string>();

	/// <summary>Has a tap gesture of its own: <c>&lt;Border.GestureRecognizers&gt;</c> and the like.</summary>
	private static bool IsTappable(XElement e) => e.Elements(e.Name + ".GestureRecognizers").Any();
}
