using Mutation.Ui.Views;

namespace Mutation.Tests;

// Where the prompt editor opens. It used to be a fixed 600 by 600 pixels, which hid the
// prompt instructions box on a scaled display (issue #441).
public class ModalWindowPlacementTests
{
	[Fact]
	public void Centred_TakesHalfTheWidthAndHeight()
	{
		var (_, _, width, height) = ModalWindowPlacement.Centred(0, 0, 1920, 1040);

		Assert.Equal(960, width);
		Assert.Equal(520, height);
	}

	[Fact]
	public void Centred_CentresInTheWorkArea()
	{
		var (x, y, _, _) = ModalWindowPlacement.Centred(0, 0, 1920, 1040);

		Assert.Equal(480, x);
		Assert.Equal(260, y);
	}

	[Fact]
	public void Centred_OnASecondScreen_OffsetsByThatScreensOrigin()
	{
		// A screen to the left of the primary one has a negative origin.
		var (x, y, width, height) = ModalWindowPlacement.Centred(-2560, 40, 2560, 1400);

		Assert.Equal(-2560 + 640, x);
		Assert.Equal(40 + 350, y);
		Assert.Equal(1280, width);
		Assert.Equal(700, height);
	}

	[Fact]
	public void Centred_OddSizes_StayInsideTheWorkArea()
	{
		var (x, y, width, height) = ModalWindowPlacement.Centred(0, 0, 1001, 701);

		Assert.True(x + width <= 1001);
		Assert.True(y + height <= 701);
	}

	[Fact]
	public void Centred_EmptyWorkArea_GivesNoSize()
	{
		var (_, _, width, height) = ModalWindowPlacement.Centred(10, 10, 0, -5);

		Assert.Equal(0, width);
		Assert.Equal(0, height);
	}

	// The voice settings confirmation window: three quarters of the screen, centred on the
	// main window rather than on the screen (issue #477).
	[Fact]
	public void CentredOn_TakesThatShareOfTheWorkArea()
	{
		var (_, _, width, height) = ModalWindowPlacement.CentredOn(0, 0, 1920, 1040, 660, 300, 600, 400, 0.75);

		Assert.Equal(1440, width);
		Assert.Equal(780, height);
	}

	[Fact]
	public void CentredOn_CentresOnTheOwner_WhenThereIsRoom()
	{
		// Owner centre (960, 520) is the screen centre, so the window is centred there.
		var (x, y, _, _) = ModalWindowPlacement.CentredOn(0, 0, 1920, 1040, 660, 320, 600, 400, 0.75);

		Assert.Equal(240, x);
		Assert.Equal(130, y);
	}

	[Fact]
	public void CentredOn_AnOwnerNearACorner_KeepsTheWindowOnTheScreen()
	{
		var (x, y, width, height) = ModalWindowPlacement.CentredOn(0, 0, 1920, 1040, 1600, 800, 300, 200, 0.75);

		Assert.Equal(1920 - width, x);
		Assert.Equal(1040 - height, y);
	}

	[Fact]
	public void CentredOn_ASecondScreen_StaysInsideThatScreen()
	{
		var (x, y, width, height) = ModalWindowPlacement.CentredOn(-2560, 40, 2560, 1400, -2500, 60, 400, 300, 0.75);

		Assert.Equal(-2560, x);
		Assert.Equal(40, y);
		Assert.Equal(1920, width);
		Assert.Equal(1050, height);
	}

	[Fact]
	public void CentredOn_EmptyWorkArea_GivesNoSize()
	{
		var (_, _, width, height) = ModalWindowPlacement.CentredOn(0, 0, 0, -1, 0, 0, 100, 100, 0.75);

		Assert.Equal(0, width);
		Assert.Equal(0, height);
	}
}
