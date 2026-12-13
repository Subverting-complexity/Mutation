using Mutation.Ui.Core;

namespace Mutation.Tests;

/// <summary>
/// Issue #472: the invisible system caret that ZoomText follows must sit where the visible
/// cursor is. These pin the rules that decide that place; the WinUI and Win32 calls around
/// them can only be checked by hand with a magnifier running.
/// </summary>
public class CaretGeometryTests
{
	[Fact]
	public void NoSelection_CursorIsAtTheEnd()
	{
		Assert.False(CaretGeometry.CursorAtStart(3, 3, 4, 4, previousAtStart: true));
	}

	[Fact]
	public void ShiftLeft_MovesTheStart_SoTheCursorIsAtTheStart()
	{
		Assert.True(CaretGeometry.CursorAtStart(5, 5, 4, 5, previousAtStart: false));
	}

	[Fact]
	public void ShiftRight_MovesTheEnd_SoTheCursorIsAtTheEnd()
	{
		Assert.False(CaretGeometry.CursorAtStart(5, 5, 5, 6, previousAtStart: true));
	}

	[Fact]
	public void SelectionUnchanged_KeepsTheCursorWhereItWas()
	{
		Assert.True(CaretGeometry.CursorAtStart(2, 6, 2, 6, previousAtStart: true));
		Assert.False(CaretGeometry.CursorAtStart(2, 6, 2, 6, previousAtStart: false));
	}

	[Fact]
	public void BothEndsMoved_AsWithSelectAll_KeepsTheCursorWhereItWas()
	{
		Assert.False(CaretGeometry.CursorAtStart(3, 3, 0, 10, previousAtStart: false));
		Assert.True(CaretGeometry.CursorAtStart(3, 3, 0, 10, previousAtStart: true));
	}

	[Fact]
	public void ASelectionThatCollapses_PutsTheCursorBackAtTheSinglePlace()
	{
		// Shift+Left selected backwards, then a plain arrow key collapsed the selection.
		Assert.False(CaretGeometry.CursorAtStart(4, 5, 5, 5, previousAtStart: true));
	}

	[Fact]
	public void ClampToBox_LeavesACursorInsideTheBoxAlone()
	{
		Assert.Equal((10.0, 5.0, 18.0), CaretGeometry.ClampToBox(10, 5, 18, 200, 60));
	}

	[Fact]
	public void ClampToBox_PullsAScrolledOffCursorBackToTheNearestEdge()
	{
		Assert.Equal((199.0, 42.0, 18.0), CaretGeometry.ClampToBox(500, 90, 18, 200, 60));
		Assert.Equal((0.0, 0.0, 18.0), CaretGeometry.ClampToBox(-30, -40, 18, 200, 60));
	}

	[Fact]
	public void ClampToBox_NeverMakesTheCaretTallerThanTheBox()
	{
		Assert.Equal((0.0, 0.0, 20.0), CaretGeometry.ClampToBox(0, 0, 50, 200, 20));
	}

	[Fact]
	public void ToPhysicalPixels_ScalesAndRoundsTopAndBottom()
	{
		Assert.Equal((15, 9, 27), CaretGeometry.ToPhysicalPixels(10, 6, 18, 1.5));
		Assert.Equal((10, 5, 18), CaretGeometry.ToPhysicalPixels(10, 5, 18, 1.0));
	}

	[Fact]
	public void ToPhysicalPixels_IsAtLeastOnePixelTall()
	{
		Assert.Equal(1, CaretGeometry.ToPhysicalPixels(0, 0, 0.1, 1.0).Height);
	}
}
