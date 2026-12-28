namespace TheBleedingDeacons.Intergroup.Register.Support;

/// <summary>
/// Names the parts inside a shared control after the control itself, so a UI
/// test can reach the text box of one entry and not the next one's: an entry
/// the page calls <c>EditGroupNameEntry</c> has an <c>EditGroupNameEntryInput</c>.
/// A fixed id in the control's own XAML would repeat for every use of it.
/// </summary>
internal static class AutomationIds
{
	/// <summary>
	/// Give each part the owner's id plus its suffix. Does nothing for an
	/// owner with no id, and leaves a part that already has one alone: MAUI
	/// throws if an id is set a second time.
	/// </summary>
	public static void NameParts(Element owner, params (Element Part, string Suffix)[] parts)
	{
		if (string.IsNullOrEmpty(owner.AutomationId))
			return;

		foreach (var (part, suffix) in parts)
		{
			if (string.IsNullOrEmpty(part.AutomationId))
				part.AutomationId = owner.AutomationId + suffix;
		}
	}
}
