// READS-IMAGES B1 and B4 (docs/port-notes/READS-IMAGES.md, section 13.2): a mount that another computer deleted is said to be gone wherever it is chosen, and the list is filled again;
// nobody asks for the drawings of number 0, which are those of every patient; and what the Images module lists has one fixed order. The windows are never shown. A scratch database and
// folder; synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using WpfControls.UI;

namespace BPROCTests {
	[TestClass]
	public class MountGoneDbTests {
		private const string TEXT_GONE="Mount was previously deleted.";
		private const string TEXT_DOCUMENT_GONE="Document was previously deleted.";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private string _atoZ="";
		private Def _defCategory=new Def();
		private Patient _patient=new Patient();
		private Userod? _userodBefore;

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			_userodBefore=Security.CurUser;
			_atoZ=Path.Combine(Path.GetTempPath(),"bproc_gone_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(_atoZ);
			for(char c='A';c<='Z';c++) {
				Directory.CreateDirectory(Path.Combine(_atoZ,c.ToString()));
			}
			PrefT.UpdateInt(PrefName.AtoZfolderUsed,(int)DataStorageType.LocalAtoZ);
			PrefT.UpdateString(PrefName.DocPath,_atoZ);
			_defCategory=DefT.CreateDefinition(DefCat.ImageCats,"Sample patient pictures",itemValue:"P");
			Defs.RefreshCache();
			long userGroupNum=UserGroupT.CreateUserGroup("Gone group "+Guid.NewGuid().ToString("N").Substring(0,8));
			foreach(EnumPermType permType in new[] { EnumPermType.ImagingModule,EnumPermType.ImageCreate,EnumPermType.ImageEdit }) {
				GroupPermissions.Insert(new GroupPermission { UserGroupNum=userGroupNum,PermType=permType,NewerDate=DateTime.MinValue });
			}
			GroupPermissions.RefreshCache();
			Security.CurUser=UserodT.CreateUser(userGroupNumbers:new List<long> { userGroupNum });
			_patient=PatientT.CreatePatient(suffix:"Gone",lName:"Sample",fName:"Jane");
			//The drawing of another patient's single image, which has no mount, and one of another patient's mount, which has no image.
			Patient patientOther=PatientT.CreatePatient(suffix:"GoneOther",lName:"Sample",fName:"John");
			AddLine(Import(patientOther).DocNum,0);
			AddLine(0,MakeMount(patientOther));
		}

		[TestCleanup]
		public void TestCleanup() {
			Security.CurUser=_userodBefore;
			DataCore.NonQ("DELETE FROM definition WHERE DefNum="+_defCategory.DefNum);
			Defs.RefreshCache();
			PrefT.RevertPrefChanges();
			Directory.Delete(_atoZ,true);
		}

		#region The data
		private Document Import(Patient patient) {
			using Bitmap bitmap=new Bitmap(60,40);
			using MemoryStream memoryStream=new MemoryStream();
			bitmap.Save(memoryStream,ImageFormat.Png);
			return ImageStore.Import(memoryStream.ToArray(),_defCategory.DefNum,ImageType.Radiograph,patient,"image/png",".png");
		}

		private long MakeMount(Patient patient) {
			Mount mount=new Mount { PatNum=patient.PatNum,DocCategory=_defCategory.DefNum,DateCreated=DateTime.Now,Description="Series",Note="",Width=70,Height=50,ColorBack=Color.Black,
				ColorFore=Color.White,ColorTextBack=Color.Black };
			mount.MountNum=Mounts.Insert(mount);
			MountItems.Insert(new MountItem { MountNum=mount.MountNum,ItemOrder=1,Width=60,Height=40,ToothNumbers="",TextShowing="" });
			return mount.MountNum;
		}

		private static void AddLine(long docNum,long mountNum) {
			ImageDraws.Insert(new ImageDraw { DocNum=docNum,MountNum=mountNum,ColorDraw=Color.Red,DrawingSegment="5,5;30,30",DrawText="",Details="",DrawType=ImageDrawType.Line });
		}

		///<summary>As another computer does it.</summary>
		private static void DeleteElsewhere(long mountNum) {
			DataCore.NonQ("DELETE FROM mountitem WHERE MountNum="+mountNum);
			DataCore.NonQ("DELETE FROM mount WHERE MountNum="+mountNum);
		}

		private static void DeleteElsewhere(Document document) {
			DataCore.NonQ("DELETE FROM document WHERE DocNum="+document.DocNum);
		}
		#endregion The data

		#region The windows
		private static List<string> OnModule(Action<ControlImages> action) {
			return WindowRig.Run(() => {
				WindowsFormsSynchronizationContext.AutoInstall=false;//what an await comes back to, as inside the program's own message loop
				System.Threading.SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
				using Form form=new Form { Size=new Size(1200,800) };
				ControlImages controlImages=new ControlImages { Dock=DockStyle.Fill };
				form.Controls.Add(controlImages);
				Assert.AreNotEqual(IntPtr.Zero,form.Handle);
				controlImages.CreateControl();
				controlImages.InitializeOnStartup();
				action(controlImages);
			});
		}

		private static ImageSelector Selector(object window,string field) {
			return WindowRig.Get<ImageSelector>(window,field);
		}

		private static List<long> KeysListed(ImageSelector imageSelector,string key) {
			return WindowRig.Get<System.Collections.IEnumerable>(imageSelector,"_listNodeObjTags").Cast<object>().Select(x => WindowRig.Get<long>(x,key)).Where(x => x>0).ToList();
		}

		private static bool IsListed(ControlImages controlImages,long mountNum) {
			return KeysListed(Selector(controlImages,"imageSelector"),"MountNum").Contains(mountNum);
		}

		///<summary>The mount that shows, in the module or in a window of its own; -1 for none.</summary>
		private static long MountShowing(ControlImages controlImages) {
			List<ControlImageDisplay?> listDisplays=WindowRig.Get<List<FormImageFloat>>(controlImages,"_listFormImageFloats").Select(x => (ControlImageDisplay?)x.ControlImageDisplay_).ToList();
			listDisplays.Add((ControlImageDisplay?)typeof(ControlImages).GetMethod("GetControlImageDisplaySelected",FLAGS)!.Invoke(controlImages,null));
			return listDisplays.Select(x => x?.GetMountShowing()?.MountNum??-1).DefaultIfEmpty(-1).Max();
		}

		private static void AssertSaidOnce(List<string> listMessages,string text=TEXT_GONE,int count=1) {
			Assert.AreEqual(count,listMessages.Count,string.Join(" | ",listMessages));
			Assert.IsTrue(listMessages.All(x => x.Contains(text)),string.Join(" | ",listMessages));
		}
		#endregion The windows

		#region B1: a mount that is gone
		[TestMethod]
		public void AMountDeletedElsewhere_ChosenInTheList_IsSaidToBeGone_AndTheListIsFilledAgain() {
			long mountNum=MakeMount(_patient);
			long mountNumStays=MakeMount(_patient);
			List<string> listMessages=OnModule(x => {
				x.ModuleSelected(_patient.PatNum);
				x.SelectTreeNode1(new NodeTypeAndKey(EnumImageNodeType.Mount,mountNumStays));
				Assert.AreEqual(mountNumStays,MountShowing(x));
				DeleteElsewhere(mountNum);
				x.SelectTreeNode1(new NodeTypeAndKey(EnumImageNodeType.Mount,mountNum));
				Assert.AreEqual(-1,MountShowing(x),"An empty mount, or the last one, shows for the one that is gone.");
				Assert.IsFalse(IsListed(x,mountNum));
				Assert.IsTrue(IsListed(x,mountNumStays));
				//The next one opens as ever.
				x.SelectTreeNode1(new NodeTypeAndKey(EnumImageNodeType.Mount,mountNumStays));
				Assert.AreEqual(mountNumStays,MountShowing(x));
			});
			AssertSaidOnce(listMessages);
		}

		[TestMethod]
		public void AMountThatShows_DeletedElsewhere_ClickedAgain_IsSaidToBeGone() {
			long mountNum=MakeMount(_patient);
			long mountNumSecond=MakeMount(_patient);
			List<string> listMessages=OnModule(x => {
				x.ModuleSelected(_patient.PatNum);
				x.SelectTreeNode1(new NodeTypeAndKey(EnumImageNodeType.Mount,mountNum));
				DeleteElsewhere(mountNum);
				x.SelectTreeNode1(new NodeTypeAndKey(EnumImageNodeType.Mount,mountNum));
				Assert.AreEqual(-1,MountShowing(x));
				Assert.IsFalse(IsListed(x,mountNum));
				x.SelectTreeNode1(new NodeTypeAndKey(EnumImageNodeType.Mount,mountNumSecond));
				DeleteElsewhere(mountNumSecond);
				WindowRig.Call(x,"imageSelector_ItemReselected");
				Assert.AreEqual(-1,MountShowing(x));
				Assert.IsFalse(IsListed(x,mountNumSecond));
			});
			AssertSaidOnce(listMessages,count:2);
		}

		[TestMethod]
		public void OpenedFromTheChart_WhenItIsGone_ItIsSaidOnce_AndNoEmptyWindowOpens() {
			long mountNum=MakeMount(_patient);
			Document document=Import(_patient);
			List<string> listMessages=OnModule(x => {
				x.ModuleSelected(_patient.PatNum);
				DeleteElsewhere(mountNum);
				x.LaunchFloaterFromChart(_patient.PatNum,0,mountNum);
				Assert.AreEqual(0,WindowRig.Get<List<FormImageFloat>>(x,"_listFormImageFloats").Count);
				Assert.IsFalse(IsListed(x,mountNum));
			});
			AssertSaidOnce(listMessages);
			listMessages=OnModule(x => {
				x.ModuleSelected(_patient.PatNum);
				DeleteElsewhere(document);
				x.LaunchFloaterFromChart(_patient.PatNum,document.DocNum,0);
				Assert.AreEqual(0,WindowRig.Get<List<FormImageFloat>>(x,"_listFormImageFloats").Count);
			});
			AssertSaidOnce(listMessages,TEXT_DOCUMENT_GONE);
		}

		[TestMethod]
		public void DraggedOrSplit_WhenItIsGone_TheListIsFilledAgain() {
			long mountNumDragged=MakeMount(_patient);
			long mountNumSplit=MakeMount(_patient);
			Document document=Import(_patient);
			List<string> listMessages=OnModule(x => {
				x.ModuleSelected(_patient.PatNum);
				DeleteElsewhere(mountNumDragged);
				WindowRig.CallWith(x,"imageSelector_DraggedToCategory",new DragEventArgsOD { MountNum=mountNumDragged,DefNumNew=_defCategory.DefNum });
				Assert.IsFalse(IsListed(x,mountNumDragged));
				Selector(x,"imageSelector").SetSelected(EnumImageNodeType.Mount,mountNumSplit);
				DeleteElsewhere(mountNumSplit);
				typeof(ControlImages).GetMethod("HandleRegroupMenu",FLAGS)!.Invoke(x,new object[] { "SplitMount" });
				Assert.IsFalse(IsListed(x,mountNumSplit));
			});
			AssertSaidOnce(listMessages,count:2);
			listMessages=OnModule(x => {
				x.ModuleSelected(_patient.PatNum);
				DeleteElsewhere(document);
				WindowRig.CallWith(x,"imageSelector_DraggedToCategory",new DragEventArgsOD { DocNum=document.DocNum,DefNumNew=_defCategory.DefNum });
				Assert.IsFalse(KeysListed(Selector(x,"imageSelector"),"DocNum").Contains(document.DocNum));
			});
			AssertSaidOnce(listMessages,TEXT_DOCUMENT_GONE);
		}

		[TestMethod]
		public void NoDrawingsAreReadOrDeletedForNumberZero() {
			int count=DrawingsStored();
			Assert.IsTrue(count>1);
			Assert.AreEqual(0,ImageDraws.RefreshForMount(0).Count,"Those of all single images of all patients.");
			Assert.AreEqual(0,ImageDraws.RefreshForDoc(0).Count,"Those of all mounts of all patients.");
			ImageDraws.DeleteByDocNum(0);
			ImageDraws.DeleteByDocNumAndVendor(0,EnumImageAnnotVendor.OpenDental);
			Assert.AreEqual(count,DrawingsStored());
		}

		private static int DrawingsStored() {
			return PIn.Int(DataCore.GetScalar("SELECT COUNT(*) FROM imagedraw"));
		}

		///<summary>The window that chooses an image for a sheet, an e-mail or a claim.</summary>
		[TestMethod]
		public void ThePickers_SayThatItIsGone_AndFillTheirList() {
			foreach(bool isForClaim in new[] { false,true }) {
				long mountNum=MakeMount(_patient);
				Document document=Import(_patient);
				List<string> listMessages=WindowRig.Run(() => {
					using Form form=isForClaim ? new FormImagePickerDXC { PatientCur=_patient,ClaimCur=new Claim() } : (Form)new FormImagePickerPatient { PatientCur=_patient };
					Assert.AreNotEqual(IntPtr.Zero,form.Handle);
					WindowRig.Call(form,"FillTree");
					ImageSelector imageSelector=Selector(form,isForClaim ? "_imageSelector" : "imageSelector");
					imageSelector.SetSelected(EnumImageNodeType.Mount,mountNum);
					DeleteElsewhere(mountNum);
					WindowRig.Call(form,"imageSelector_SelectionChangeCommitted");
					Assert.IsFalse(KeysListed(imageSelector,"MountNum").Contains(mountNum));
					Assert.IsNull(WindowRig.Get<System.Windows.Forms.PictureBox>(form,"pictureBox").Image);
					imageSelector.SetSelected(EnumImageNodeType.Document,document.DocNum);
					DeleteElsewhere(document);
					WindowRig.Call(form,"imageSelector_SelectionChangeCommitted");
					Assert.IsFalse(KeysListed(imageSelector,"DocNum").Contains(document.DocNum));
					if(isForClaim) {//gone between the choice and Send
						WindowRig.Set(form,"_mountNumSelected",mountNum);
						WindowRig.Call(form,"SendSelectedToDXCAndSaveLocally");
					}
				});
				Assert.AreEqual(isForClaim ? 3 : 2,listMessages.Count,string.Join(" | ",listMessages));
				StringAssert.Contains(listMessages[0],TEXT_GONE);
				StringAssert.Contains(listMessages[1],TEXT_DOCUMENT_GONE);
				StringAssert.Contains(listMessages.Last(),isForClaim ? TEXT_GONE : TEXT_DOCUMENT_GONE);
			}
		}

		[TestMethod]
		public void AnEmail_GetsNoEmptyPicture_OfAMountThatIsGone() {
			long mountNum=MakeMount(_patient);
			DeleteElsewhere(mountNum);
			EmailAttach? emailAttach=new EmailAttach();
			List<string> listMessages=WindowRig.Run(() => emailAttach=EmailAttachL.PickAttachmentsImages(_patient),form => {
				if(form is FormImagePickerPatient formImagePickerPatient) {
					formImagePickerPatient.MountNumSelected=mountNum;//chosen, and gone before it is read
					formImagePickerPatient.DialogResult=DialogResult.OK;
				}
				return false;
			});
			Assert.IsNull(emailAttach);
			StringAssert.Contains(listMessages.Last(),TEXT_GONE);
		}

		[TestMethod]
		public void ASheet_LeavesTheFieldBlank_AndItsWindowSaysWhy() {
			long mountNum=MakeMount(_patient);
			Document document=Import(_patient);
			DeleteElsewhere(mountNum);
			DeleteElsewhere(document);
			SheetField sheetField=new SheetField { FieldType=SheetFieldType.PatImage,FieldName="1",FieldValue="MountNum:"+mountNum,Width=100,Height=100 };
			using Bitmap bitmapPage=new Bitmap(100,100);
			using(Graphics g=Graphics.FromImage(bitmapPage)) {
				g.Clear(Color.Red);
				new SheetDrawingJob().DrawFieldImage(sheetField,g,null);
			}
			Assert.AreEqual(Color.Red.ToArgb(),bitmapPage.GetPixel(50,50).ToArgb());
			Assert.IsNull(MountHelper.GetBitmapOfMountFromDb(mountNum));
			Assert.IsNull(ImageHelper.GetBitmapOfDocumentFromDb(document.DocNum));
			WindowRig.Run(() => {
				using FormSheetFieldEditPatImage formSheetFieldEditPatImage=new FormSheetFieldEditPatImage { SheetFieldCur=sheetField,SheetCur=new Sheet { PatNum=_patient.PatNum,Height=1100 } };
				Assert.AreNotEqual(IntPtr.Zero,formSheetFieldEditPatImage.Handle);
				WindowRig.Call(formSheetFieldEditPatImage,"FillFields");
				Assert.AreEqual(TEXT_GONE,WindowRig.Get<Control>(formSheetFieldEditPatImage,"textFieldValueMount").Text);
				sheetField.FieldValue=document.DocNum.ToString();
				WindowRig.Call(formSheetFieldEditPatImage,"FillFields");
				Assert.AreEqual(TEXT_DOCUMENT_GONE,WindowRig.Get<Control>(formSheetFieldEditPatImage,"textFieldValueDoc").Text);
			});
		}
		#endregion B1: a mount that is gone

		#region B4: one fixed order
		///<summary>Images and mounts of one moment, more than a sort leaves alone: by date, documents before mounts, then by number, whichever way the dates go.</summary>
		[TestMethod]
		public void TheList_AtTheSameTime_DocumentsThenMounts_ByNumber() {
			DateTime dateTime=new DateTime(2026,3,2,10,30,0);
			List<long> listDocNums=new List<long>();
			List<long> listMountNums=new List<long>();
			for(int i=0;i<30;i++) {
				listDocNums.Add(Documents.Insert(new Document { PatNum=_patient.PatNum,DocCategory=_defCategory.DefNum,FileName="sample"+i+".png",Description="",DateCreated=dateTime }));
				listMountNums.Add(MakeMount(_patient));
			}
			DataCore.NonQ("UPDATE document SET DateCreated="+POut.DateT(dateTime)+" WHERE PatNum="+_patient.PatNum);
			DataCore.NonQ("UPDATE mount SET DateCreated="+POut.DateT(dateTime)+" WHERE PatNum="+_patient.PatNum);
			foreach(bool isDescending in new[] { false,true }) {
				DataTable table=Documents.GetTreeListTableForPatient(_patient.PatNum,isDescending);
				Assert.AreEqual(string.Join(",",listDocNums.Concat(listMountNums)),string.Join(",",table.Rows.Cast<DataRow>().Select(x => PIn.Long(x["DocNum"].ToString())+PIn.Long(x["MountNum"].ToString()))));
			}
		}

		[TestMethod]
		public void ThePatientsPicture_OfTwoOfTheSameTime_IsTheLater() {
			DateTime dateTime=new DateTime(2026,3,2,10,30,0);
			long docNum=0;
			for(int i=0;i<3;i++) {
				docNum=Documents.Insert(new Document { PatNum=_patient.PatNum,DocCategory=_defCategory.DefNum,FileName="sample"+i+".png",Description="" });
			}
			DataCore.NonQ("UPDATE document SET DateCreated="+POut.DateT(dateTime)+" WHERE PatNum="+_patient.PatNum);
			//The category of the test is the only one for patient pictures.
			List<Def> listDefsBefore=Defs.GetDefsForCategory(DefCat.ImageCats).Where(x => x.DefNum!=_defCategory.DefNum && x.ItemValue.Contains("P")).ToList();
			try {
				listDefsBefore.ForEach(x => DataCore.NonQ("UPDATE definition SET ItemValue='' WHERE DefNum="+x.DefNum));
				Defs.RefreshCache();
				Assert.AreEqual(docNum,Documents.GetPatPictFromDb(_patient.PatNum).DocNum);
			}
			finally {
				listDefsBefore.ForEach(x => DataCore.NonQ("UPDATE definition SET ItemValue='"+POut.String(x.ItemValue)+"' WHERE DefNum="+x.DefNum));
				Defs.RefreshCache();
			}
		}

		[TestMethod]
		public void AQuestionnaire_ShowsItsAnswersInTheirOrder() {
			long formPatNum=FormPats.Insert(new FormPat { PatNum=_patient.PatNum,FormDateTime=DateTime.Now });
			foreach(int itemOrder in new[] { 3,1,2 }) {
				Questions.Insert(new Question { PatNum=_patient.PatNum,FormPatNum=formPatNum,ItemOrder=itemOrder,Description="Question "+itemOrder,Answer="" });
			}
			Assert.AreEqual("1,2,3",string.Join(",",FormPats.GetOne(formPatNum).QuestionList.Select(x => x.ItemOrder)));
		}

		///<summary>For so few rows the database happens to answer by number, which it promises to nobody; so the questions themselves are looked at.</summary>
		[TestMethod]
		public void DrawingsAndPlacesOfAMount_AreAskedForInOrder() {
			long mountNum=MakeMount(_patient);
			List<string> listCommands=Asked(() => {
				ImageDraws.RefreshForMount(mountNum);
				ImageDraws.RefreshForDoc(1);
				Documents.GetDocumentsForMountItems(MountItems.GetItemsForMount(mountNum));
			});
			Assert.IsTrue(listCommands.Where(x => x.Contains("FROM imagedraw")).Count(x => x.EndsWith(" ORDER BY ImageDrawNum",StringComparison.Ordinal))==2,string.Join("\r\n",listCommands));
			Assert.IsTrue(listCommands.Single(x => x.Contains("FROM mountitem")).EndsWith(" ORDER BY ItemOrder,MountItemNum",StringComparison.Ordinal),string.Join("\r\n",listCommands));
			Assert.IsTrue(listCommands.Single(x => x.Contains("FROM document")).EndsWith(" ORDER BY DocNum",StringComparison.Ordinal),string.Join("\r\n",listCommands));
		}

		private static List<string> Asked(Action action) {
			HashSet<DbQueryObj> hashSetSeen=new HashSet<DbQueryObj>();
			List<string> listCommands=new List<string>();
			CodeBase.ODEventHandler odEventHandler=e => {
				if(e.Tag is DbQueryObj dbQueryObj && hashSetSeen.Add(dbQueryObj)) {
					listCommands.Add(dbQueryObj.Command);
				}
			};
			QueryMonitor queryMonitor=QueryMonitor.Monitor;
			queryMonitor.Fired+=odEventHandler;
			queryMonitor.IsMonitoring=true;
			try {
				action();
			}
			finally {
				queryMonitor.IsMonitoring=false;
				queryMonitor.Fired-=odEventHandler;
			}
			return listCommands;
		}
		#endregion B4: one fixed order
	}
}
