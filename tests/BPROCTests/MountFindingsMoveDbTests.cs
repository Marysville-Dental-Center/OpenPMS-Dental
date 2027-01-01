// The AI findings of an image in a mount go with it (docs/port-notes/BUGS-IMAGES.md, "Findings of a moved image"): dragged to another slot,
// swapped, moved by Adjust, turned and flipped, on the image display itself, never shown, on a scratch database; images are stored in the
// database. Where the findings must be is told by the mount's own drawing (FindingPicture). Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalTests;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class MountFindingsMoveDbTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private Patient _patient=new Patient();
		private Userod? _userodBefore;
		private Mount _mount=new Mount();
		private List<MountItem> _listSlots=new List<MountItem>();

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=x => false;//a statement lets go of its document in this database, as the API would
			_userodBefore=Security.CurUser;
			PrefT.UpdateInt(PrefName.AtoZfolderUsed,(int)DataStorageType.InDatabase);
			_patient=PatientT.CreatePatient(suffix:"Findings",lName:"Sample",fName:"Jane");
			long userGroupNum=UserGroupT.CreateUserGroup("Findings test group "+Guid.NewGuid().ToString("N").Substring(0,8));
			foreach(EnumPermType permType in new[] { EnumPermType.ImagingModule,EnumPermType.ImageEdit,EnumPermType.ImageCreate,EnumPermType.ImageDelete }) {
				GroupPermissions.Insert(new GroupPermission { UserGroupNum=userGroupNum,PermType=permType,NewerDate=DateTime.MinValue });
			}
			GroupPermissions.RefreshCache();
			Security.CurUser=UserodT.CreateUser(userGroupNumbers:new List<long> { userGroupNum });
			_mount=new Mount { PatNum=_patient.PatNum,DocCategory=Defs.GetFirstForCategory(DefCat.ImageCats,true).DefNum,DateCreated=DateTime.Now,Description="Two",Note="",
				Width=320,Height=200,ColorBack=Color.Black,ColorFore=Color.White,ColorTextBack=Color.Black };
			_mount.MountNum=Mounts.Insert(_mount);
			MountItems.Insert(new MountItem { MountNum=_mount.MountNum,ItemOrder=1,Xpos=10,Ypos=20,Width=160,Height=160,ToothNumbers="",TextShowing="" });
			MountItems.Insert(new MountItem { MountNum=_mount.MountNum,ItemOrder=2,Xpos=200,Ypos=30,Width=100,Height=130,ToothNumbers="",TextShowing="" });
			_listSlots=MountItems.GetItemsForMount(_mount.MountNum);
		}

		[TestCleanup]
		public void TestCleanup() {
			OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=null;
			Security.CurUser=_userodBefore;
			PrefT.RevertPrefChanges();
		}

		///<summary>An image in the slot, with a finding on it from its red mark to its blue one.</summary>
		private long MakeImage(MountItem mountItem,int degrees=0,int cropSide=0) {
			Document document=ImageStore.Import(FindingPicture.CreatePng(),_mount.DocCategory,ImageType.Radiograph,_patient,"image/png",".png");
			Document documentOld=document.Copy();
			document.DegreesRotated=degrees;
			document.CropW=cropSide;
			document.CropH=cropSide;
			Documents.Update(document,documentOld);
			FindingPicture.InsertFinding(document.DocNum,0);
			Assert.AreEqual("",MountRegroup.ApplyDrop(new MountRegroup.DropRequest { DocumentSeen=Documents.GetByNum(document.DocNum),MountNum=_mount.MountNum,
				MountItemNumSlot=mountItem.MountItemNum,FuncSizeBitmap=x => FindingPicture.SizeImage }).Error);
			return document.DocNum;
		}

		private void OnDisplay(Action<ControlImageDisplay> action,string messageExpected="") {
			List<string> listMessages=WindowRig.Run(() => {
				using Form form=new Form { Size=new Size(700,600) };
				ControlImageDisplay controlImageDisplay=new ControlImageDisplay { PatientCur=_patient,Size=new Size(600,500) };
				form.Controls.Add(controlImageDisplay);
				Assert.AreNotEqual(IntPtr.Zero,form.Handle);
				controlImageDisplay.CreateControl();
				controlImageDisplay.SelectTreeNode2(new NodeTypeAndKey(EnumImageNodeType.Mount,_mount.MountNum));
				WindowRig.WaitForPictures(controlImageDisplay);
				Assert.IsTrue(controlImageDisplay.IsMountShowing());
				controlImageDisplay.ZoomSliderValue=100;
				action(controlImageDisplay);
			});
			if(messageExpected!="") {
				StringAssert.Contains(listMessages.Single(),messageExpected);
				return;
			}
			Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
		}

		private void Drag(ControlImageDisplay controlImageDisplay,PointF pointFrom,PointF pointTo) {
			Mouse(controlImageDisplay,"panelMain_MouseDown",pointFrom);
			Mouse(controlImageDisplay,"panelMain_MouseMove",pointTo);
			Mouse(controlImageDisplay,"panelMain_MouseUp",pointTo);
		}

		///<summary>At a point of the mount: the point of the panel that the display itself reads as that point.</summary>
		private static void Mouse(ControlImageDisplay controlImageDisplay,string method,PointF pointMount) {
			MethodInfo methodInfoConvert=typeof(ControlImageDisplay).GetMethod("ControlPointToBitmapPointF",FLAGS)!;
			PointF point0=(PointF)methodInfoConvert.Invoke(controlImageDisplay,new object[] { new Point(0,0) })!;
			PointF point1=(PointF)methodInfoConvert.Invoke(controlImageDisplay,new object[] { new Point(100,100) })!;
			Point pointPanel=new Point((int)Math.Round((pointMount.X-point0.X)*100/(point1.X-point0.X)),(int)Math.Round((pointMount.Y-point0.Y)*100/(point1.Y-point0.Y)));
			typeof(ControlImageDisplay).GetMethod(method,FLAGS)!.Invoke(controlImageDisplay,new object?[] { null,new MouseEventArgs(MouseButtons.Left,1,pointPanel.X,pointPanel.Y,0) });
		}

		///<summary>The display's own list of drawings, which it paints, is the stored one.</summary>
		private void AssertDisplayUpToDate(ControlImageDisplay controlImageDisplay) {
			CollectionAssert.AreEqual(ImageDraws.RefreshForMount(_mount.MountNum).OrderBy(x => x.ImageDrawNum).Select(x => x.DrawingSegment).ToList(),
				WindowRig.Get<List<ImageDraw>>(controlImageDisplay,"_listImageDraws").OrderBy(x => x.ImageDrawNum).Select(x => x.DrawingSegment).ToList());
		}

		///<summary>Bug 102 (owner, 2026-12-27): a double click on a text of a mount opened its window without a question. It asks what Layout, the other way to it, asks: Image Edit for the mount's
		///date, and Signed Image Edit when one of the images is signed.</summary>
		[TestMethod]
		public void ATextOfAMount_IsOpenedOnlyByWhoeverMayEditTheMount() {
			MountItems.Insert(new MountItem { MountNum=_mount.MountNum,ItemOrder=0,Xpos=10,Ypos=182,Width=300,Height=16,ToothNumbers="",TextShowing="Words",FontSize=8 });
			void DoubleClick(string messageExpected) {
				OnDisplay(x => Mouse(x,"panelMain_MouseDoubleClick",new PointF(60,190)),messageExpected);
			}
			DoubleClick("(FormFrame)");//the text's own window
			long userGroupNum=UserGroupT.CreateUserGroup("Mount text group "+Guid.NewGuid().ToString("N").Substring(0,8));
			Userod userodAllowed=Security.CurUser;
			Security.CurUser=UserodT.CreateUser(userGroupNumbers:new List<long> { userGroupNum });
			DoubleClick("Image Edit");
			GroupPermissions.Insert(new GroupPermission { UserGroupNum=userGroupNum,PermType=EnumPermType.ImageEdit,NewerDate=DateTime.MinValue,NewerDays=3 });
			GroupPermissions.RefreshCache();
			DoubleClick("(FormFrame)");
			_mount.DateCreated=DateTime.Now.AddDays(-10);
			Mounts.Update(_mount);
			DoubleClick("Image Edit");
			Security.CurUser=userodAllowed;
			DoubleClick("(FormFrame)");
			Document document=Documents.GetByNum(MakeImage(_listSlots[0]));
			Document documentOld=document.Copy();
			document.Signature="synthetic-signature";
			Documents.Update(document,documentOld);
			DoubleClick("This image is signed.");
		}

		private void ShowInASheet(long docNum) {
			Sheet sheet=new Sheet { IsNew=true,PatNum=_patient.PatNum,DateTimeSheet=DateTime.Now,SheetType=SheetTypeEnum.PatientLetter,Description="Letter",FontName="Arial",FontSize=9,
				Width=850,Height=1100,InternalNote="" };
			SheetFields.Insert(new SheetField { SheetNum=Sheets.Insert(sheet),FieldType=SheetFieldType.PatImage,FieldName="0",FieldValue=docNum.ToString(),FontName="",RadioButtonGroup="",
				RadioButtonValue="",ReportableName="",UiLabelMobile="",UiLabelMobileRadioButton="" });
		}

		///<summary>MA-ROUTE-IMAGES, bug 70: a delete that was refused, here because a sheet shows the image, said so and emptied the slot on the screen all the same.</summary>
		[TestMethod]
		public void ADeleteThatIsRefused_LeavesTheImageInItsSlot() {
			long docNum=MakeImage(_listSlots[0]);
			ShowInASheet(docNum);
			OnDisplay(x => {
				WindowRig.Set(x,"_idxSelectedInMount",0);
				Assert.IsTrue(x.IsMountItemSelected());
				x.DeleteDocument(isVerbose:false,doSecurityCheck:false,x.GetDocumentShowing(0));
				Assert.IsNotNull(Documents.GetByNum(docNum,doReturnNullIfNotFound:true),"It was not deleted.");
				Assert.AreEqual(docNum,x.GetDocumentShowing(0)?.DocNum??0,"So it is still shown.");
			},"it is referenced by sheets");
		}

		private long MakeStatementOf(long docNum) {
			return Statements.Insert(new Statement { PatNum=_patient.PatNum,DateSent=DateTime.Today,IsSent=true,Mode_=StatementMode.InPerson,DocNum=docNum,Note="",NoteBold="",EmailSubject="",EmailBody="" });
		}

		private static long GetDocNumOfStatement(long statementNum) {
			return PIn.Long(DataCore.GetTable("SELECT DocNum FROM statement WHERE StatementNum="+POut.Long(statementNum)).Rows[0][0].ToString());
		}

		///<summary>SP-STMT: the statement was asked to let go of its document before the delete. The OpenPMS API refuses that for a document that is still there, so no copy of a statement could be deleted.</summary>
		[TestMethod]
		public void TheCopyOfAStatementIsDeleted_AndThenTheStatementLetsGoOfIt() {
			long docNum=MakeImage(_listSlots[0]);
			long statementNum=MakeStatementOf(docNum);
			int count=0;
			OnDisplay(x => {
				x.ActionDetachFromStatements=docNumDetached => {
					Assert.AreEqual(docNum,docNumDetached);
					Assert.IsNull(Documents.GetByNum(docNum,doReturnNullIfNotFound:true),"The document is gone by then.");
					Statements.DetachDocFromStatements(docNumDetached);
					count++;
				};
				WindowRig.Set(x,"_idxSelectedInMount",0);
				x.DeleteDocument(isVerbose:false,doSecurityCheck:false,x.GetDocumentShowing(0));
			});
			Assert.AreEqual(1,count);
			Assert.AreEqual(0,GetDocNumOfStatement(statementNum));
		}

		[TestMethod]
		public void TheCopyOfAStatementThatCannotBeDeleted_StaysOnItsStatement() {
			long docNum=MakeImage(_listSlots[0]);
			long statementNum=MakeStatementOf(docNum);
			ShowInASheet(docNum);
			OnDisplay(x => {
				WindowRig.Set(x,"_idxSelectedInMount",0);
				x.DeleteDocument(isVerbose:false,doSecurityCheck:false,x.GetDocumentShowing(0));
			},"it is referenced by sheets");
			Assert.AreEqual(docNum,GetDocNumOfStatement(statementNum));
		}

		///<summary>MA-ROUTE-IMAGES, bug 71: the bar of the unmounted images let the refusal go, and the program's error window came instead of the reason.</summary>
		[TestMethod]
		public void ADeleteInTheUnmountedBarThatIsRefused_SaysWhy() {
			long docNum=MakeImage(new MountItem());//without a slot: the unmounted area
			MountItem mountItem=MountItems.GetOne(Documents.GetByNum(docNum).MountItemNum);
			Assert.AreEqual(-1,mountItem.ItemOrder);
			ShowInASheet(docNum);
			List<string> listMessages=WindowRig.Run(() => {
				WpfControls.UI.UnmountedBar unmountedBar=new WpfControls.UI.UnmountedBar();
				WpfControls.UI.UnmountedObj unmountedObj=new WpfControls.UI.UnmountedObj { MountItem_=mountItem,Document_=Documents.GetByNum(docNum) };
				unmountedObj.SetBitmap(new Bitmap(20,20));
				unmountedBar.SetObjects(new List<WpfControls.UI.UnmountedObj> { unmountedObj });//as the module does when the mount is shown
				WindowRig.Call(unmountedBar,"butDelete_Click");
			},form => {
				if(!form.Controls.Cast<Control>().Any(x => x.Text.Contains("Permanently delete"))) {
					return false;
				}
				form.BeginInvoke(new Action(() => ((System.Windows.Forms.Button)form.Controls.Find("butOK",true).Single()).PerformClick()));//the question; it takes no other answer
				return true;
			});
			Assert.AreEqual(2,listMessages.Count,"The question, then why not: "+string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[1],"it is referenced by sheets");
			Assert.IsNotNull(Documents.GetByNum(docNum,doReturnNullIfNotFound:true));
			Assert.IsNotNull(MountItems.GetOne(mountItem.MountItemNum),"It is in the mount yet.");
		}

		///<summary>Item Info of the image: the action, then Save. Returns the image as it is stored then.</summary>
		private Document SaveItemInfo(long docNum,bool isMountItem,Action<FrmDocInfo>? action=null) {
			List<string> listMessages=WindowRig.Run(() => {
				FrmDocInfo frmDocInfo=new FrmDocInfo(_patient,Documents.GetByNum(docNum)) { IsMountItem=isMountItem };
				WindowRig.Call(frmDocInfo,"FrmDocInfo_Load");
				WindowRig.Get<WpfControls.UI.TextBox>(frmDocInfo,"textDescript").Text="Changed";
				action?.Invoke(frmDocInfo);
				WindowRig.Call(frmDocInfo,"butSave_Click");
				Assert.IsTrue(frmDocInfo.IsDialogOK);
			});
			Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
			Document document=Documents.GetByNum(docNum);
			Assert.AreEqual("Changed",document.Description,"It was saved.");
			return document;
		}

		///<summary>MA-ROUTE-IMAGES, bug 72: the list of categories has the visible ones only, its first was selected, and Save moved the image there unseen.</summary>
		[TestMethod]
		public void ItemInfoOfAnImageInAMountOfAHiddenCategory_LeavesItsCategory() {
			Def defHidden=DefT.CreateDefinition(DefCat.ImageCats,"Hidden mounts",isHidden:true);
			try {
				long docNum=MakeImage(_listSlots[0]);
				Document document=Documents.GetByNum(docNum);
				Document documentOld=document.Copy();
				document.DocCategory=defHidden.DefNum;
				Documents.Update(document,documentOld);
				Assert.AreEqual(defHidden.DefNum,SaveItemInfo(docNum,isMountItem:true).DocCategory);
			}
			finally {
				DefT.DeleteOne(defHidden.DefNum);
			}
		}

		///<summary>Bug 72, a single image: it stays in its hidden category unless the user picks another.</summary>
		[TestMethod]
		public void ItemInfoOfASingleImageInAHiddenCategory_MovesItOnlyWhenAnotherIsPicked() {
			Def defHidden=DefT.CreateDefinition(DefCat.ImageCats,"Hidden images",isHidden:true);
			try {
				Document document=ImageStore.Import(FindingPicture.CreatePng(),defHidden.DefNum,ImageType.Radiograph,_patient,"image/png",".png");
				Assert.AreEqual(defHidden.DefNum,SaveItemInfo(document.DocNum,isMountItem:false).DocCategory,"Nothing was picked.");
				long defNumPicked=Defs.GetDefsForCategory(DefCat.ImageCats,true)[1].DefNum;
				Assert.AreEqual(defNumPicked,SaveItemInfo(document.DocNum,isMountItem:false,
					x => WindowRig.Get<WpfControls.UI.ListBox>(x,"listCategory").SelectedIndex=1).DocCategory,"The second of the list was picked.");
			}
			finally {
				DefT.DeleteOne(defHidden.DefNum);
			}
		}

		[TestMethod]
		public void DraggedToAnEmptySlot_TheFindingGoesAlong() {
			long docNum=MakeImage(_listSlots[0],90);
			FindingPicture.AssertFindingOnImage(docNum,"Before");
			OnDisplay(x => {
				x.SetCropPanAdj(EnumCropPanAdj.Pan);
				Drag(x,new PointF(90,100),new PointF(250,100));
				AssertDisplayUpToDate(x);
			});
			Assert.AreEqual(_listSlots[1].MountItemNum,Documents.GetByNum(docNum).MountItemNum,"It was dragged.");
			FindingPicture.AssertFindingOnImage(docNum,"Dragged");
		}

		[TestMethod]
		public void Swapped_InViewingMode_EachFindingGoesWithItsImage() {
			Swap(EnumCropPanAdj.Pan);
		}

		[TestMethod]
		public void Swapped_InAdjustMode_EachFindingGoesWithItsImage() {
			Swap(EnumCropPanAdj.Adj);
		}

		private void Swap(EnumCropPanAdj enumCropPanAdj) {
			long docNum1=MakeImage(_listSlots[0]);
			long docNum2=MakeImage(_listSlots[1],180,cropSide:70);//the drag takes its crop away
			OnDisplay(x => {
				x.SetCropPanAdj(enumCropPanAdj);
				Drag(x,new PointF(90,100),new PointF(250,100));
				AssertDisplayUpToDate(x);
			});
			Assert.AreEqual(_listSlots[1].MountItemNum,Documents.GetByNum(docNum1).MountItemNum,"They were swapped");
			Assert.AreEqual(_listSlots[0].MountItemNum,Documents.GetByNum(docNum2).MountItemNum);
			FindingPicture.AssertFindingOnImage(docNum1,"Swapped, first");
			FindingPicture.AssertFindingOnImage(docNum2,"Swapped, second");
		}

		[TestMethod]
		public void Adjusted_WithinTheSlot_AndToAnotherSlotWithItsCrop() {
			long docNum=MakeImage(_listSlots[0]);
			OnDisplay(x => {
				x.SetCropPanAdj(EnumCropPanAdj.Adj);
				Drag(x,new PointF(90,100),new PointF(98,94));
				AssertDisplayUpToDate(x);
			});
			Assert.AreNotEqual(0,Documents.GetByNum(docNum).CropX,"Moved within its slot.");
			FindingPicture.AssertFindingOnImage(docNum,"Adjusted within the slot");
			OnDisplay(x => {
				x.SetCropPanAdj(EnumCropPanAdj.Adj);
				Drag(x,new PointF(90,100),new PointF(252,97));
			});
			Assert.AreEqual(_listSlots[1].MountItemNum,Documents.GetByNum(docNum).MountItemNum);
			FindingPicture.AssertFindingOnImage(docNum,"Adjusted into the other slot");
		}

		[TestMethod]
		public void TurnedAndFlipped_TheFindingTurnsToo() {
			long docNum=MakeImage(_listSlots[1]);
			foreach(string method in new[] { "ToolBarRotateR_Click","ToolBarFlip_Click","ToolBarRotate180_Click","ToolBarRotateL_Click" }) {
				OnDisplay(x => {
					x.SelectFromViewer(1);
					Assert.IsTrue(x.IsMountItemSelected());
					typeof(ControlImageDisplay).GetMethod(method,FLAGS)!.Invoke(x,null);
					AssertDisplayUpToDate(x);
				});
				FindingPicture.AssertFindingOnImage(docNum,method);
			}
		}

		///<summary>The findings of an unmounted image are not drawn; the text that shows when the pointer rests on one must not come up either.</summary>
		[TestMethod]
		public void AnUnmountedImage_NoHoverText() {
			OpenPmsDentalBusiness.Program program=Programs.GetCur(ProgramName.Pearl);
			bool isEnabledOld=program.Enabled;
			try {
				program.Enabled=true;
				Programs.Update(program);
				Cache.Refresh(InvalidType.Programs);
				long docNum=MakeImage(_listSlots[0]);
				FindingPicture.InsertFinding(docNum,_mount.MountNum,new PointF(40,40),new PointF(120,40),new PointF(120,120),new PointF(40,120),new PointF(40,40));
				int HitTest() {
					int idx=-2;
					OnDisplay(x => {
						x.SetShowDrawings(true,true,new List<OpenPmsDentalBusiness.Pearl.EnumCategoryOD> { OpenPmsDentalBusiness.Pearl.EnumCategoryOD.Calculus });
						idx=(int)typeof(ControlImageDisplay).GetMethod("HitTestHover",FLAGS)!.Invoke(x,new object[] { new PointF(60,60) })!;
					});
					return idx;
				}
				Assert.AreNotEqual(-1,HitTest(),"In its slot.");
				Assert.IsTrue(MountRegroup.Unmount(_mount,_listSlots[0],Documents.GetByNum(docNum),suppressMessage:true));
				Assert.AreEqual(-1,HitTest(),"Unmounted.");
			}
			finally {
				program.Enabled=isEnabledOld;
				Programs.Update(program);
				Cache.Refresh(InvalidType.Programs);
			}
		}
	}
}
