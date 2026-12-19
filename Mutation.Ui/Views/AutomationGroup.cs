using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;

namespace Mutation.Ui.Views;

/// <summary>
/// A container a screen reader reports as a group, under the name set with
/// <c>AutomationProperties.Name</c>. When focus moves into a control inside it, NVDA, JAWS and
/// Narrator read the group's name first, so the user hears what the controls belong to.
/// <para>
/// A plain <c>Grid</c> or <c>StackPanel</c> is not in the automation tree at all, so the tick
/// box and the two value boxes of a confirmation row would each be read alone, and the user
/// would hear "Current value" without knowing which setting it was (issue #477).
/// </para>
/// <para>
/// It takes no focus itself, so Tab goes straight to the first control inside.
/// </para>
/// </summary>
internal sealed partial class AutomationGroup : ContentControl
{
	public AutomationGroup()
	{
		IsTabStop = false;
		HorizontalContentAlignment = Microsoft.UI.Xaml.HorizontalAlignment.Stretch;
	}

	protected override AutomationPeer OnCreateAutomationPeer() => new GroupPeer(this);

	private sealed partial class GroupPeer : FrameworkElementAutomationPeer
	{
		public GroupPeer(AutomationGroup owner)
			: base(owner)
		{
		}

		protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Group;

		protected override string GetClassNameCore() => nameof(AutomationGroup);

		protected override bool IsControlElementCore() => true;

		protected override bool IsContentElementCore() => true;
	}
}
