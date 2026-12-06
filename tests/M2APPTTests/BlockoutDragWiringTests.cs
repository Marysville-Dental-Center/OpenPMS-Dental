// FB-2b-1 (docs/specs/fb2-blockouts-and-mounts.md, sections 3 and 6): source checks for the blockout drag and double-click, which cannot run
// without a window: the panel's hooks into its mouse handlers and its drawing, and the module's order of checks before a save.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace M2APPTTests {
	[TestClass]
	public class BlockoutDragWiringTests {
		private static string ReadPanel() {
			return RepoFiles.Read("OpenPmsDental","UI","Appt","ControlApptPanel.cs");
		}

		private static void AssertBefore(string source,string first,string second) {
			int indexFirst=source.IndexOf(first,StringComparison.Ordinal);
			int indexSecond=source.IndexOf(second,StringComparison.Ordinal);
			Assert.IsTrue(indexFirst>=0,first);
			Assert.IsTrue(indexSecond>=0,second);
			Assert.IsTrue(indexFirst<indexSecond,first+" comes before "+second);
		}

		[TestMethod]
		public void Panel_DoubleClick_BlockoutEditsBeforeBooking() {
			string method=RepoFiles.GetMethod(ReadPanel(),"OnDoubleClick");
			AssertBefore(method,"OnApptDoubleClicked(appt)","TryBlockoutDoubleClick()");//an appointment on a blockout opens the appointment
			AssertBefore(method,"TryBlockoutDoubleClick()","EnumPermType.AppointmentCreate");
			AssertBefore(method,"TryBlockoutDoubleClick()","OnApptMainAreaDoubleClicked(");
		}

		[TestMethod]
		public void Panel_MouseHandlers_GrabMoveDropTheBlockout_AppointmentsFirst() {
			string source=ReadPanel();
			string mouseDown=RepoFiles.GetMethod(source,"OnMouseDown");
			AssertBefore(mouseDown,"//clicked on empty space, not appt","BlockoutGrab(e.Location)");
			string mouseMove=RepoFiles.GetMethod(source,"OnMouseMove");
			StringAssert.Contains(mouseMove,"GetBlockoutCursor(e.Location)");
			AssertBefore(mouseMove,"BlockoutDragMove(e.Location)","if(SelectedAptNum<0)");
			string mouseUp=RepoFiles.GetMethod(source,"OnMouseUp");
			AssertBefore(mouseUp,"BlockoutDrop()","if(_isResizingAppt)");
			StringAssert.Contains(mouseUp,"BlockoutDragEnd();");
			StringAssert.Contains(RepoFiles.GetMethod(source,"OnPaint"),"DrawBlockoutGhost(graphics);");
			StringAssert.Contains(RepoFiles.GetMethod(source,"DrawBlockouts"),"GetBlockoutRectMain(","drawing and hit test share one rectangle");
		}

		[TestMethod]
		public void Module_Drop_ChecksInTheDesignsOrder_NoMoveQuestion() {
			string source=RepoFiles.Read("OpenPmsDental","Main Modules","ControlAppt.Blockouts.cs");
			string method=RepoFiles.GetMethod(source,"contrApptPanel_BlockoutDropped");
			AssertBefore(method,"plan.IsUnchanged","IsAuthorizedForBlockoutType(BlockoutAction.Edit");
			AssertBefore(method,"IsAuthorizedForBlockoutType(BlockoutAction.Edit","plan.Refusal");
			AssertBefore(method,"plan.Refusal","BlockoutMove.CheckFresh(");
			AssertBefore(method,"BlockoutMove.CheckFresh(","Schedules.Overlaps(");
			AssertBefore(method,"Schedules.Overlaps(","BlockoutMove.GetAppointmentQuestion(");
			AssertBefore(method,"BlockoutMove.GetAppointmentQuestion(","BlockoutMove.Apply(");
			Assert.IsFalse(method.Contains("Move blockout?"),"owner, 2026-12-02: no question on a move");
			StringAssert.Contains(RepoFiles.GetMethod(source,"contrApptPanel_BlockoutDoubleClicked"),"menuBlockEdit_Click(");
			StringAssert.Contains(RepoFiles.GetMethod(RepoFiles.Read("OpenPmsDental","Main Modules","ControlAppt.cs"),"ControlAppt"),"WireBlockoutDrag();");
		}
	}
}
