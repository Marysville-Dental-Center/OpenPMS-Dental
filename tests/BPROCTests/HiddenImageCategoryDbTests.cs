// READS-IMAGES B3 (docs/port-notes/READS-IMAGES.md, section 13.2; the owner's answer of 2026-12-27): the images of a category that was hidden later stay in the patient's list, under its name
// marked as hidden, and nothing new is filed in it: not by import, scan, capture, a new mount, a move, or a setting that names it. The windows are never shown. A scratch database that
// holds the images; synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalTests;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class HiddenImageCategoryDbTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
		private const string TEXT_HIDDEN="This category is hidden, so nothing new can be filed in it.";
		private readonly List<Def> _listDefsMade=new List<Def>();
		private Def _defBefore=new Def();
		private Def _defHidden=new Def();
		private Def _defHiddenEmpty=new Def();
		private Def _defAfter=new Def();
		private Patient _patient=new Patient();
		private Userod? _userodBefore;
		private string _folder="";

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=x => false;
			_userodBefore=Security.CurUser;
			PrefT.UpdateInt(PrefName.AtoZfolderUsed,(int)DataStorageType.InDatabase);
			PrefT.UpdateLong(PrefName.ImageCategoryDefault,0);
			_defBefore=MakeCategory("Sample photos",isHidden:false);
			_defHidden=MakeCategory("Old scans",isHidden:true);
			_defHiddenEmpty=MakeCategory("Never used",isHidden:true);
			_defAfter=MakeCategory("Sample letters",isHidden:false);
			long userGroupNum=UserGroupT.CreateUserGroup("Hidden category group "+Guid.NewGuid().ToString("N").Substring(0,8));
			foreach(EnumPermType permType in new[] { EnumPermType.ImagingModule,EnumPermType.ImageCreate,EnumPermType.ImageEdit }) {
				GroupPermissions.Insert(new GroupPermission { UserGroupNum=userGroupNum,PermType=permType,NewerDate=DateTime.MinValue });
			}
			GroupPermissions.RefreshCache();
			Security.CurUser=UserodT.CreateUser(userGroupNumbers:new List<long> { userGroupNum });
			_patient=PatientT.CreatePatient(suffix:"Hidden",lName:"Sample",fName:"Jane");
			_folder=Path.Combine(Path.GetTempPath(),"bproc_hidden_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(_folder);
		}

		[TestCleanup]
		public void TestCleanup() {
			OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=null;
			Security.CurUser=_userodBefore;
			_listDefsMade.ForEach(x => DataCore.NonQ("DELETE FROM definition WHERE DefNum="+x.DefNum));
			Defs.RefreshCache();
			PrefT.RevertPrefChanges();
			Directory.Delete(_folder,true);
		}

		#region The data
		private Def MakeCategory(string name,bool isHidden) {
			Def def=DefT.CreateDefinition(DefCat.ImageCats,name,isHidden:isHidden);
			def.ItemOrder=1000+_listDefsMade.Count;//after the program's own, in this order
			Defs.Update(def);
			Defs.RefreshCache();
			_listDefsMade.Add(def);
			return def;
		}

		private Document MakeImage(Def def) {
			return ImageStore.Import(FindingPicture.CreatePng(),def.DefNum,ImageType.Radiograph,_patient,"image/png",".png");
		}

		private Mount MakeMount(Def def) {
			Mount mount=new Mount { PatNum=_patient.PatNum,DocCategory=def.DefNum,DateCreated=DateTime.Now,Description="Series",Note="",Width=70,Height=50,ColorBack=Color.Black,ColorFore=Color.White,
				ColorTextBack=Color.Black };
			mount.MountNum=Mounts.Insert(mount);
			MountItems.Insert(new MountItem { MountNum=mount.MountNum,ItemOrder=1,Width=60,Height=40,ToothNumbers="",TextShowing="" });
			return mount;
		}

		private static long FirstVisible() {
			return Defs.GetFirstForCategory(DefCat.ImageCats,true).DefNum;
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

		private static object? Invoke(object window,string method,params object[] args) {
			MethodInfo? methodInfo=window.GetType().GetMethod(method,FLAGS);
			Assert.IsNotNull(methodInfo,"No method "+method);
			return methodInfo!.Invoke(window,args);
		}

		///<summary>Each line of the list: a category's text, "D" and the number of an image, "M" and that of a mount.</summary>
		private static List<string> Listed(WpfControls.UI.ImageSelector imageSelector) {
			return WindowRig.Get<System.Collections.IEnumerable>(imageSelector,"_listNodeObjTags").Cast<object>().Select(x => WindowRig.Get<Def?>(x,"Def")!=null ? WindowRig.Get<string>(x,"Description")
				: WindowRig.Get<long>(x,"DocNum")!=0 ? "D"+WindowRig.Get<long>(x,"DocNum") : "M"+WindowRig.Get<long>(x,"MountNum")).ToList();
		}

		private static WpfControls.UI.ImageSelector Selector(ControlImages controlImages) {
			return WindowRig.Get<WpfControls.UI.ImageSelector>(controlImages,"imageSelector");
		}
		#endregion The windows

		#region The list
		[TestMethod]
		public void TheList_ShowsWhatIsInAHiddenCategory_UnderItsNameMarkedAsHidden() {
			Document documentBefore=MakeImage(_defBefore);
			Document document=MakeImage(_defHidden);
			Mount mount=MakeMount(_defHidden);
			Patient patientOther=PatientT.CreatePatient(suffix:"HiddenOther",lName:"Sample",fName:"John");
			List<string> listMessages=OnModule(x => {
				x.ModuleSelected(_patient.PatNum);
				List<string> listListed=Listed(Selector(x));
				Assert.AreEqual(string.Join("|","Sample photos","D"+documentBefore.DocNum,"Old scans (hidden)","D"+document.DocNum,"M"+mount.MountNum,"Sample letters"),
					string.Join("|",listListed.Skip(listListed.IndexOf("Sample photos"))),"At its place in the setup; the other hidden one has nothing of this patient.");
				x.SelectTreeNode1(new NodeTypeAndKey(EnumImageNodeType.Document,document.DocNum));
				Assert.AreEqual(document.DocNum,Selector(x).GetSelectedKey(),"It opens as any other.");
				//The user's open and closed categories go from patient to patient, the hidden ones too.
				Selector(x).ExpandAll();
				CollectionAssert.Contains(WindowRig.Get<List<long>>(Selector(x),"_listDefNumsExpanded"),_defHidden.DefNum);
				x.ModuleSelected(patientOther.PatNum);
				Assert.IsFalse(Listed(Selector(x)).Any(y => y.Contains("(hidden)")),"Nothing of this patient is in it.");
			});
			Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
		}

		[TestMethod]
		public void ThePicker_ShowsThemToo() {
			Document document=MakeImage(_defHidden);
			WindowRig.Run(() => {
				using FormImagePickerPatient formImagePickerPatient=new FormImagePickerPatient { PatientCur=_patient };
				Assert.AreNotEqual(IntPtr.Zero,formImagePickerPatient.Handle);
				WindowRig.Call(formImagePickerPatient,"FillTree");
				List<string> listListed=Listed(WindowRig.Get<WpfControls.UI.ImageSelector>(formImagePickerPatient,"imageSelector"));
				Assert.AreEqual("D"+document.DocNum,listListed.SkipWhile(x => x!="Old scans (hidden)").Skip(1).FirstOrDefault());
			});
		}
		#endregion The list

		#region Nothing new goes there
		[TestMethod]
		public void WithAHiddenCategorySelected_NewImagesGoToAVisibleOne() {
			Document document=MakeImage(_defHidden);
			Document documentAfter=MakeImage(_defAfter);
			Mount mount=MakeMount(_defHidden);
			List<string> listMessages=OnModule(x => {
				x.ModuleSelected(_patient.PatNum);
				foreach(NodeTypeAndKey nodeTypeAndKey in new[] { new NodeTypeAndKey(EnumImageNodeType.Category,_defHidden.DefNum),new NodeTypeAndKey(EnumImageNodeType.Document,document.DocNum),
					new NodeTypeAndKey(EnumImageNodeType.Mount,mount.MountNum) })
				{
					x.SelectTreeNode1(nodeTypeAndKey);
					Selector(x).SetSelected(nodeTypeAndKey.NodeType,nodeTypeAndKey.PriKey);
					string what=nodeTypeAndKey.NodeType.ToString();
					Assert.AreEqual(_defHidden.DefNum,Selector(x).GetSelectedCategory(),"What Print Category prints: "+what);
					Assert.AreEqual(FirstVisible(),(long)Invoke(x,"GetCurrentCategory")!,"A scan, a form, a session: "+what);
					PrefT.UpdateLong(PrefName.ImageCategoryDefault,_defAfter.DefNum);
					Assert.AreEqual(_defAfter.DefNum,(long)Invoke(x,"GetCurrentCategory")!,"The category for imports of the preferences: "+what);
					PrefT.UpdateLong(PrefName.ImageCategoryDefault,_defHiddenEmpty.DefNum);
					Assert.AreEqual(FirstVisible(),(long)Invoke(x,"GetCurrentCategory")!,"The preference's was hidden too: "+what);
					PrefT.UpdateLong(PrefName.ImageCategoryDefault,0);
					//A new mount, by its definition
					Assert.AreEqual(FirstVisible(),(long)Invoke(x,"GetCategoryForNewMount",new MountDef { DefaultCat=_defHidden.DefNum })!,what);
					Assert.AreEqual(FirstVisible(),(long)Invoke(x,"GetCategoryForNewMount",new MountDef())!,what);
					Assert.AreEqual(_defAfter.DefNum,(long)Invoke(x,"GetCategoryForNewMount",new MountDef { DefaultCat=_defAfter.DefNum })!,what);
				}
				//An image that is taken into a mount belongs to the mount, wherever that is.
				Assert.AreEqual(_defHidden.DefNum,(long)Invoke(x,"GetCategoryForPlace")!);
				//A visible category that is selected is still the target.
				x.SelectTreeNode1(new NodeTypeAndKey(EnumImageNodeType.Document,documentAfter.DocNum));
				Assert.AreEqual(_defAfter.DefNum,(long)Invoke(x,"GetCurrentCategory")!);
				Assert.AreEqual(_defAfter.DefNum,(long)Invoke(x,"GetCategoryForPlace")!);
			});
			Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
		}

		///<summary>Import and Paste of the display itself.</summary>
		[TestMethod]
		public void TheDisplay_FilesNewImagesInAVisibleOne_AndThoseOfAMountWithTheMount() {
			Document document=MakeImage(_defHidden);
			Mount mount=MakeMount(_defHidden);
			WindowRig.Run(() => {
				using Form form=new Form { Size=new Size(700,600) };
				ControlImageDisplay controlImageDisplay=new ControlImageDisplay { PatientCur=_patient,Size=new Size(600,500) };
				form.Controls.Add(controlImageDisplay);
				Assert.AreNotEqual(IntPtr.Zero,form.Handle);
				Assert.AreEqual(FirstVisible(),(long)Invoke(controlImageDisplay,"GetCurrentCategory")!,"Nothing selected.");
				PrefT.UpdateLong(PrefName.ImageCategoryDefault,_defHiddenEmpty.DefNum);
				Assert.AreEqual(FirstVisible(),(long)Invoke(controlImageDisplay,"GetCurrentCategory")!,"The preference's was hidden.");
				PrefT.UpdateLong(PrefName.ImageCategoryDefault,0);
				controlImageDisplay.SelectTreeNode2(new NodeTypeAndKey(EnumImageNodeType.Category,_defHidden.DefNum));
				Assert.AreEqual(FirstVisible(),(long)Invoke(controlImageDisplay,"GetCurrentCategory")!,"The category.");
				controlImageDisplay.SelectTreeNode2(new NodeTypeAndKey(EnumImageNodeType.Document,document.DocNum));
				Assert.AreEqual(FirstVisible(),(long)Invoke(controlImageDisplay,"GetCurrentCategory")!,"An image in it.");
				controlImageDisplay.SelectTreeNode2(new NodeTypeAndKey(EnumImageNodeType.Mount,mount.MountNum));
				Assert.AreEqual(_defHidden.DefNum,(long)Invoke(controlImageDisplay,"GetCurrentCategory")!,"A mount in it.");
			});
		}

		///<summary>What a drop asks, of files from a folder and of an item of the list; out of a hidden category an image is moved as ever.</summary>
		[TestMethod]
		public void ADropOnAHiddenCategory_IsRefusedWithTheReason() {
			Document document=MakeImage(_defHidden);
			List<string> listMessages=OnModule(x => {
				x.ModuleSelected(_patient.PatNum);
				Assert.IsTrue((bool)Invoke(Selector(x),"CanFileInto",_defAfter.DefNum)!);
				Assert.IsFalse((bool)Invoke(Selector(x),"CanFileInto",_defHidden.DefNum)!);
				WindowRig.CallWith(x,"imageSelector_DraggedToCategory",new DragEventArgsOD { DocNum=document.DocNum,DefNumNew=_defAfter.DefNum });
				Assert.IsFalse(Listed(Selector(x)).Any(y => y.Contains("(hidden)")),"It is empty now.");
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],TEXT_HIDDEN);
			Assert.AreEqual(_defAfter.DefNum,Documents.GetByNum(document.DocNum).DocCategory);
		}

		///<summary>Moving is what puts such an image or mount right; it stopped with an error before anything was saved.</summary>
		[TestMethod]
		public void OutOfACategoryThatNoLongerExists_AnImageAndAMountAreMoved() {
			Document document=MakeImage(_defBefore);
			Mount mount=MakeMount(_defBefore);
			DataCore.NonQ("UPDATE document SET DocCategory=987654 WHERE DocNum="+POut.Long(document.DocNum));
			DataCore.NonQ("UPDATE mount SET DocCategory=987654 WHERE MountNum="+POut.Long(mount.MountNum));
			List<string> listMessages=OnModule(x => {
				x.ModuleSelected(_patient.PatNum);
				WindowRig.CallWith(x,"imageSelector_DraggedToCategory",new DragEventArgsOD { DocNum=document.DocNum,DefNumNew=_defAfter.DefNum });
				WindowRig.CallWith(x,"imageSelector_DraggedToCategory",new DragEventArgsOD { MountNum=mount.MountNum,DefNumNew=_defAfter.DefNum });
			});
			Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
			Assert.AreEqual(_defAfter.DefNum,Documents.GetByNum(document.DocNum).DocCategory);
			Assert.AreEqual(_defAfter.DefNum.ToString(),DataCore.GetScalar("SELECT DocCategory FROM mount WHERE MountNum="+POut.Long(mount.MountNum)));
		}

		[TestMethod]
		public void AGroupIntoAMount_OfHiddenImages_OffersAVisibleCategory() {
			List<Document> listDocuments=new List<Document> { MakeImage(_defHidden),MakeImage(_defHidden) };
			WindowRig.Run(() => {
				FrmMountGroup frmMountGroup=new FrmMountGroup(_patient.PatNum,listDocuments,x => null,x => new Size(100,80),hasDrawings:false);
				WindowRig.Call(frmMountGroup,"FrmMountGroup_Load");
				Assert.AreEqual(FirstVisible(),WindowRig.Get<WpfControls.UI.ComboBox>(frmMountGroup,"comboCategory").GetSelectedDefNum());
			});
			listDocuments.ForEach(x => x.DocCategory=_defAfter.DefNum);
			WindowRig.Run(() => {
				FrmMountGroup frmMountGroup=new FrmMountGroup(_patient.PatNum,listDocuments,x => null,x => new Size(100,80),hasDrawings:false);
				WindowRig.Call(frmMountGroup,"FrmMountGroup_Load");
				Assert.AreEqual(_defAfter.DefNum,WindowRig.Get<WpfControls.UI.ComboBox>(frmMountGroup,"comboCategory").GetSelectedDefNum(),"Their own, as ever.");
			});
		}

		///<summary>The window has it for an image that is in it, chosen, and for no other image.</summary>
		[TestMethod]
		public void ItemInfo_ShowsTheHiddenCategory_OfAnImageInIt() {
			foreach(Def def in new[] { _defHidden,_defAfter }) {
				Document document=MakeImage(def);
				WindowRig.Run(() => {
					FrmDocInfo frmDocInfo=new FrmDocInfo(_patient,document);
					WindowRig.Call(frmDocInfo,"FrmDocInfo_Load");
					WpfControls.UI.ListBox listCategory=WindowRig.Get<WpfControls.UI.ListBox>(frmDocInfo,"listCategory");
					List<string> listTexts=Enumerable.Range(0,listCategory.Items.Count).Select(x => listCategory.Items.GetTextShowingAt(x)).ToList();
					Assert.AreEqual(def.IsHidden ? "Old scans (hidden)" : "Sample letters",listCategory.SelectedIndex==-1 ? "" : listTexts[listCategory.SelectedIndex]);
					Assert.AreEqual(def.IsHidden ? 1 : 0,listTexts.Count(x => x.Contains("(hidden)")));
				});
			}
		}
		#endregion Nothing new goes there

		#region Settings that name a hidden category
		[TestMethod]
		public void TheSettingsThatNameAHiddenCategory_FileInAVisibleOne() {
			byte[] byteArray=System.Text.Encoding.ASCII.GetBytes("synthetic text");
			//A letter that was merged
			string path=Path.Combine(_folder,"letter.txt");
			File.WriteAllBytes(path,byteArray);
			WindowRig.Run(() => {
				using FormLetterMerges formLetterMerges=new FormLetterMerges(_patient);
				Document document=(Document)Invoke(formLetterMerges,"SaveToImageFolder",path,new LetterMerge { ImageFolder=_defHidden.DefNum,Description="Sample letter" })!;
				Assert.AreEqual(FirstVisible(),Documents.GetByNum(document.DocNum).DocCategory,"Letter merge");
			});
			//The file of a medical lab message
			Type type=typeof(OpenPmsDentalBusiness.HL7.MessageParserMedLab);
			Dictionary<string,object?> dictBefore=new[] { "_defCur","_patCur","_medLabResultCur" }.ToDictionary(x => x,x => type.GetField(x,FLAGS)!.GetValue(null));
			try {
				type.GetField("_defCur",FLAGS)!.SetValue(null,new HL7Def { LabResultImageCat=_defHidden.DefNum });
				type.GetField("_patCur",FLAGS)!.SetValue(null,_patient);
				type.GetField("_medLabResultCur",FLAGS)!.SetValue(null,new MedLabResult());//gets the number of the document
				long docNum=(long)type.GetMethod("StoreFile",FLAGS)!.Invoke(null,new object[] { byteArray,".txt" })!;
				Assert.AreEqual(FirstVisible(),Documents.GetByNum(docNum).DocCategory,"Medical lab");
			}
			finally {
				dictBefore.ToList().ForEach(x => type.GetField(x.Key,FLAGS)!.SetValue(null,x.Value));
			}
			//A sheet with a category of its own, else those for autosave
			Def defAutosave=MakeCategory("Sample autosave",isHidden:false);
			defAutosave.ItemValue="U";
			Defs.Update(defAutosave);
			Defs.RefreshCache();
			SheetDef sheetDef=new SheetDef { IsNew=true,SheetFieldDefs=new List<SheetFieldDef>(),Description="Sample sheet",SheetType=SheetTypeEnum.PatientForm,FontName="Arial",FontSize=9,Width=400,Height=400,
				AutoCheckSaveImageDocCategory=_defHidden.DefNum };
			sheetDef.SheetDefNum=SheetDefs.InsertOrUpdate(sheetDef);
			SheetDefs.RefreshCache();
			try {
				WindowRig.Run(() => {
					using FormSheetFillEdit formSheetFillEdit=new FormSheetFillEdit {
						SheetCur=new Sheet { PatNum=_patient.PatNum,SheetDefNum=sheetDef.SheetDefNum,SheetType=SheetTypeEnum.PatientForm,FontName="Arial",FontSize=9,Width=400,Height=400,
							DateTimeSheet=DateTime.Now,Parameters=new List<SheetParameter>(),SheetFields=new List<SheetField>() } };
					Assert.IsTrue((bool)Invoke(formSheetFillEdit,"SaveAsDocument",'U',"PatientForm")!);
				});
				List<Document> listDocuments=Documents.GetAllWithPat(_patient.PatNum).Where(x => x.Description.StartsWith("PatientForm",StringComparison.Ordinal)).ToList();
				Assert.IsTrue(listDocuments.Count>0);
				Assert.IsTrue(listDocuments.Any(x => x.DocCategory==defAutosave.DefNum),"Sheet");
				Assert.IsFalse(listDocuments.Any(x => x.DocCategory==_defHidden.DefNum),"Sheet");
			}
			finally {
				SheetDefs.DeleteObject(sheetDef.SheetDefNum);
				SheetDefs.RefreshCache();
			}
		}
		#endregion Settings that name a hidden category
	}
}
