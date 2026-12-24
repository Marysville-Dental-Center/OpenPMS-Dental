// FB-2b-2 (docs/specs/fb2-blockouts-and-mounts.md, sections 5 and 6): where the three actions live. The image area's right-click menu has
// Save as Single Image and Split into Single Images at its end; the image list's has Split into Single Images and Group into Mount...; the
// unmounted bar has Single Image after Close; the list takes Ctrl+click and Shift+click; the module wires each to MountRegroup. The windows
// cannot be opened in a test run, so these tests read the sources.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System.IO;
using ForkMigrationTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ImagingTests {
	[TestClass]
	public class MountRegroupWiringTests {
		private static string Read(params string[] arrayParts) {
			return File.ReadAllText(TestDb.FindRepoFile(Path.Combine(arrayParts)));
		}

		[TestMethod]
		public void ImageArea_TwoItemsAtTheEnd_DisabledWithTheReason() {
			string display=Read("OpenPmsDental","User Controls","ControlImageDisplay.cs");
			StringAssert.Contains(display,"_menuItemSaveSingle=new ToolStripMenuItem(\"Save as Single Image\");");
			StringAssert.Contains(display,"_menuItemSplit=new ToolStripMenuItem(\"Split into Single Images\");");
			StringAssert.Contains(display,"menuPanelMain.Items.Add(_menuItemSaveSingle);");
			StringAssert.Contains(display,"_menuItemSaveSingle.ToolTipText=reasonSingle;");
			StringAssert.Contains(display,"EventSaveAsSingleRequested?.Invoke(this,idxSingle)");
			StringAssert.Contains(display,"EventSplitRequested?.Invoke(this,EventArgs.Empty)");
		}

		[TestMethod]
		public void ImageList_MultiSelect_AndTwoItems() {
			string selector=Read("WpfControlsOD","UI","Controls","ImagingModule","ImageSelector.xaml.cs");
			StringAssert.Contains(selector,"new MenuItem(\"Split into Single Images\",menuItem_Click);");
			StringAssert.Contains(selector,"new MenuItem(\"Group into Mount...\",menuItem_Click);");
			StringAssert.Contains(selector,"if((isCtrl || isShift) && _nodeObjTagSelected!=null");
			StringAssert.Contains(selector,"public List<NodeTypeAndKey> GetSelectedMulti(){");
		}

		[TestMethod]
		public void UnmountedBar_SingleImage_AfterClose() {
			string xaml=Read("WpfControlsOD","UI","Controls","ImagingModule","UnmountedBar.xaml");
			Assert.IsTrue(xaml.IndexOf("Text=\"Close\"")<xaml.IndexOf("Text=\"Single Image\""),"At the end of the bar's buttons.");
		}

		[TestMethod]
		public void Module_WiresEachToMountRegroup() {
			string module=Read("OpenPmsDental","Main Modules","ControlImages.cs");
			StringAssert.Contains(module,"InitRegroup();//FB-2b-2");
			StringAssert.Contains(module,"InitRegroupDisplay(controlImageDisplay);//FB-2b-2");
			StringAssert.Contains(module,"if(HandleRegroupMenu(((WpfControls.UI.MenuItem)sender).Name)){");
			string regroup=Read("OpenPmsDental","Main Modules","ControlImages.Regroup.cs");
			StringAssert.Contains(regroup,"MountRegroup.ApplySingle(");
			StringAssert.Contains(regroup,"MountRegroup.ApplySplit(");
			StringAssert.Contains(regroup,"MountRegroup.ApplyGroup(");
			StringAssert.Contains(regroup,"ImageSignaturePermissions.IsAuthorizedToEdit(document)","ImageEdit, and SignedImageEdit for a signed image.");
			StringAssert.Contains(regroup,"Security.IsAuthorized(EnumPermType.ImageCreate)","Group makes a mount.");
		}

		///<summary>The windows that move or resize a slot, and Size, save through what moves the image's AI findings along; there is one formula for it.
		///The other ways an image moves are tested on the display and the sessions themselves (MountFindingsMoveDbTests of BPROCTests, PhotoSessionDbTests).
		///</summary>
		[TestMethod]
		public void Layout_AndSize_TakeTheFindingsAlong() {
			string layout=Read("WpfControlsOD","Frms","FrmMountLayoutEdit.xaml.cs");
			foreach(string change in new[] { "Xpos--;","Xpos++;","Ypos--;","Ypos++;","//save any movement; its image's AI findings go along" }) {
				int idx=layout.IndexOf(change);
				Assert.IsTrue(idx>0,change);
				StringAssert.StartsWith(layout.Substring(layout.IndexOf('\n',idx)+1).TrimStart(),"MountRegroup.UpdateMountItem(",change);
			}
			StringAssert.Contains(Read("WpfControlsOD","Frms","FrmMountItemEdit.xaml.cs"),"MountRegroup.UpdateMountItem(MountItemCur);");
			string display=Read("OpenPmsDental","User Controls","ControlImageDisplay.cs");
			int idxSize=display.IndexOf("if(frmDocumentSizeMount.IsDialogOK){");
			StringAssert.StartsWith(display.Substring(display.IndexOf('\n',idxSize)+1).TrimStart(),"MoveFindings(documentOld,_idxSelectedInMount,_idxSelectedInMount);");
		}

		///<summary>IMG-VIEW2: while a mount shows, pressing a single image in the list waits (a click selects it on release, a drag keeps the mount
		///showing); the module outlines the slot under the pointer and drops through MountRegroup.ApplyDrop after both images' permissions.</summary>
		[TestMethod]
		public void DropIntoMount_TheListWaits_TheSlotOutlined_PermissionsThenApplyDrop() {
			string selector=Read("WpfControlsOD","UI","Controls","ImagingModule","ImageSelector.xaml.cs");
			StringAssert.Contains(selector,"FuncCanDragImageIntoDisplay!=null && FuncCanDragImageIntoDisplay()");
			StringAssert.Contains(selector,"SystemParameters.MinimumHorizontalDragDistance","A click is not a drag.");
			int idxEnd=selector.IndexOf("private void EndDragOut(");
			string bodyEnd=selector.Substring(idxEnd,selector.IndexOf("private DocumentDragEventArgs RaiseDragOut(")-idxEnd);
			StringAssert.Contains(bodyEnd,"SelectionChangeCommitted?.Invoke(this,new EventArgs());","A click still selects the image.");
			string drop=Read("OpenPmsDental","Main Modules","ControlImages.MountDrop.cs");
			StringAssert.Contains(drop,"imageSelector.FuncCanDragImageIntoDisplay=() => IsMountShowing();");
			StringAssert.Contains(drop,"controlImageDisplay.SetDropHighlight(idxSlot);");
			Assert.IsTrue(drop.IndexOf("ImageSignaturePermissions.IsAuthorizedToEdit(documentInSlot)")<drop.IndexOf("MountRegroup.ApplyDrop(dropRequest)"),
				"Both images' permissions before the write.");
			StringAssert.Contains(drop,"MountRegroup.GetDropRefusal(document,mount.PatNum)");
			string display=Read("OpenPmsDental","User Controls","ControlImageDisplay.cs");
			StringAssert.Contains(display,"if(idx<0 || _listMountItems[idx].ItemOrder<1){","Slots only, never a text item.");
			StringAssert.Contains(Read("OpenPmsDental","Main Modules","ControlImages.cs"),"InitMountDrop();");
		}
	}
}
