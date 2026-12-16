// FB-4d (docs/specs/fb4-revisions.md, section 5, item 1): the program's split container keeps the distance asked for. A container laid out
// briefly small (a module moved to its own window, to the right side or back) shows its splitter where it fits, and back at its size shows it
// where it was; before, it kept the squeezed distance, and Account's list stayed at its 60 px minimum until a restart. A drag past the limits
// keeps where the splitter could be drawn, as before. No window is shown.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Drawing;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UiRefreshTests {
	[TestClass]
	public class SplitContainerDistanceTests {
		///<summary>A horizontal split 400 px high at 96 dpi, its panels' minimum 60 and 85 as Account's list and log.</summary>
		private static SplitDrag MakeSplit() {
			SplitDrag splitDrag=new SplitDrag();
			OpenPmsDental.UI.SplitterPanel splitterPanel1=new OpenPmsDental.UI.SplitterPanel();
			OpenPmsDental.UI.SplitterPanel splitterPanel2=new OpenPmsDental.UI.SplitterPanel();
			splitDrag.Controls.Add(splitterPanel1);
			splitDrag.Controls.Add(splitterPanel2);
			splitDrag.Orientation=Orientation.Horizontal;
			splitDrag.Panel1=splitterPanel1;
			splitDrag.Panel2=splitterPanel2;
			splitDrag.Bounds=new Rectangle(0,0,300,400);
			splitDrag.Panel1MinSize=60;
			splitDrag.Panel2MinSize=85;
			splitDrag.SplitterDistance=240;
			_=splitDrag.Handle;//laid out as on screen
			splitDrag.PerformLayout();
			return splitDrag;
		}

		[TestMethod]
		public void SqueezedThenBackToItsSize_TheSplitterIsWhereItWas() {
			IconRendererTests.RunSta(() => {
				using SplitDrag splitDrag=MakeSplit();
				Assert.AreEqual(240,splitDrag.SplitterDistance);
				splitDrag.Height=100;//a module moved: its controls laid out once at a small size
				splitDrag.PerformLayout();
				Assert.AreEqual(100-85-4,splitDrag.SplitterDistance,"where it fits at 100 px: above the log's minimum (Open Dental's order when both do not fit)");
				Assert.AreEqual(100-85-4,splitDrag.Panel1.Height,"the list drawn at the distance that fits");
				splitDrag.Panel2MinSize=85;//Account sets its minimums again at every layout
				splitDrag.Height=400;
				Assert.AreEqual(240,splitDrag.SplitterDistance,"back at its size, where it was");
				Assert.AreEqual(240,splitDrag.Panel1.Height);
			});
		}

		[TestMethod]
		public void SetWhileSmall_TheDistanceAskedForIsKept() {
			IconRendererTests.RunSta(() => {
				using SplitDrag splitDrag=MakeSplit();
				splitDrag.Height=100;
				splitDrag.SplitterDistance=300;
				Assert.AreEqual(100-85-4,splitDrag.SplitterDistance);
				splitDrag.Height=500;
				Assert.AreEqual(300,splitDrag.SplitterDistance);
			});
		}

		[TestMethod]
		public void DraggedPastTheLimit_KeepsWhereItCouldBeDrawn() {
			IconRendererTests.RunSta(() => {
				using SplitDrag splitDrag=MakeSplit();
				splitDrag.Drag(242,242+300);//300 px down: past the log's minimum (400-85-4=311)
				Assert.AreEqual(311,splitDrag.SplitterDistance,"panel 1 "+splitDrag.Panel1.Bounds+", panel 2 "+splitDrag.Panel2.Bounds+", size "+splitDrag.Size
					+", splitter "+splitDrag.SplitterWidth);
				splitDrag.Height=600;
				Assert.AreEqual(311,splitDrag.SplitterDistance,"the user's drag is kept where it was drawn, not where the mouse went");
			});
		}

		///<summary>The split container with its mouse handlers reachable, to drag its splitter as a person does.</summary>
		private class SplitDrag:OpenPmsDental.UI.SplitContainer {
			public void Drag(int yFrom,int yTo) {
				OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,10,yFrom,0));
				OnMouseMove(new MouseEventArgs(MouseButtons.Left,0,10,yTo,0));
				OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,10,yTo,0));
			}
		}
	}
}
