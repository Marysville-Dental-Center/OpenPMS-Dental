// SPEED step 3 (docs/specs/speed.md, section 4), in the image window itself, never shown: a mount and a single image load in the background; another patient, an X-ray taken meanwhile, a
// moved image, a broken file and a closed window. Nothing comes before the window's thread takes it, so "while loading" is every moment until Pump. A scratch database and folder; synthetic
// data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using ToolBarButtonState=OpenPmsDental.ToolBarButtonState;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class PicturesInBackgroundDbTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private static readonly Color[] _arrayColors=new[] { Color.Red,Color.Lime,Color.Blue,Color.Yellow,Color.Cyan,Color.Magenta };
		private string _atoZ="";
		private Patient _patient=new Patient();
		private Userod? _userodBefore;

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			_userodBefore=Security.CurUser;
			_atoZ=Path.Combine(Path.GetTempPath(),"bproc_background_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(_atoZ);
			for(char c='A';c<='Z';c++) {
				Directory.CreateDirectory(Path.Combine(_atoZ,c.ToString()));
			}
			PrefT.UpdateInt(PrefName.AtoZfolderUsed,(int)DataStorageType.LocalAtoZ);
			PrefT.UpdateString(PrefName.DocPath,_atoZ);
			_patient=PatientT.CreatePatient(suffix:"Background",lName:"Sample",fName:"Jane");
			long userGroupNum=UserGroupT.CreateUserGroup("Background group "+Guid.NewGuid().ToString("N").Substring(0,8));
			foreach(EnumPermType permType in new[] { EnumPermType.ImagingModule,EnumPermType.ImageCreate,EnumPermType.ImageEdit }) {
				GroupPermissions.Insert(new GroupPermission { UserGroupNum=userGroupNum,PermType=permType,NewerDate=DateTime.MinValue });
			}
			GroupPermissions.RefreshCache();
			Security.CurUser=UserodT.CreateUser(userGroupNumbers:new List<long> { userGroupNum });
		}

		[TestCleanup]
		public void TestCleanup() {
			Security.CurUser=_userodBefore;
			PrefT.RevertPrefChanges();
			Directory.Delete(_atoZ,true);//nothing holds a file
		}

		private static string Folder(Patient patient) {
			return ImageStore.GetPatientFolder(patient,ImageStore.GetPreferredAtoZpath());
		}

		private static Document Import(Patient patient,Color color) {
			using Bitmap bitmap=new Bitmap(60,40);
			using(Graphics g=Graphics.FromImage(bitmap)) {
				g.Clear(color);
			}
			using MemoryStream memoryStream=new MemoryStream();
			bitmap.Save(memoryStream,ImageFormat.Png);
			return ImageStore.Import(memoryStream.ToArray(),Defs.GetFirstForCategory(DefCat.ImageCats,true).DefNum,ImageType.Radiograph,patient,"image/png",".png");
		}

		///<summary>A mount of countSlots places, in the first of them pictures of these colours.</summary>
		private static Mount MakeMount(Patient patient,int countSlots,params Color[] arrayColors) {
			Mount mount=new Mount { PatNum=patient.PatNum,DocCategory=Defs.GetFirstForCategory(DefCat.ImageCats,true).DefNum,DateCreated=DateTime.Now,Description="Series",Note="",
				Width=70*countSlots,Height=50,ColorBack=Color.Black,ColorFore=Color.White,ColorTextBack=Color.Black };
			mount.MountNum=Mounts.Insert(mount);
			for(int i=0;i<countSlots;i++) {
				MountItems.Insert(new MountItem { MountNum=mount.MountNum,ItemOrder=i+1,Xpos=70*i,Ypos=0,Width=60,Height=40,ToothNumbers="",TextShowing="" });
			}
			List<MountItem> listMountItems=MountItems.GetItemsForMount(mount.MountNum);
			for(int i=0;i<arrayColors.Length;i++) {
				Document document=Import(patient,arrayColors[i]);
				Document documentOld=document.Copy();
				document.MountItemNum=listMountItems[i].MountItemNum;
				Documents.Update(document,documentOld);
			}
			return mount;
		}

		private List<string> OnDisplay(Action<ControlImageDisplay> action) {
			return WindowRig.Run(() => {
				using Form form=new Form { Size=new Size(700,600) };
				ControlImageDisplay controlImageDisplay=new ControlImageDisplay { PatientCur=_patient,Size=new Size(600,500),PatFolder=Folder(_patient) };
				form.Controls.Add(controlImageDisplay);
				Assert.AreNotEqual(IntPtr.Zero,form.Handle);
				controlImageDisplay.CreateControl();
				action(controlImageDisplay);
			});
		}

		private static void Select(ControlImageDisplay controlImageDisplay,Mount mount) {
			controlImageDisplay.ClearObjects();//as ControlImages.SelectTreeNode1
			controlImageDisplay.SetMountShowing(mount);
			controlImageDisplay.SelectTreeNode2(new NodeTypeAndKey(EnumImageNodeType.Mount,mount.MountNum));
		}

		private static void Select(ControlImageDisplay controlImageDisplay,long docNum) {
			controlImageDisplay.ClearObjects();
			controlImageDisplay.SetDocumentShowing(0,Documents.GetByNum(docNum));
			controlImageDisplay.SelectTreeNode2(new NodeTypeAndKey(EnumImageNodeType.Document,docNum));
		}

		///<summary>The colour of the picture in each place; empty for none.</summary>
		private static string[] Colors(ControlImageDisplay controlImageDisplay) {
			return controlImageDisplay.GetListBitmaps().Select(x => x==null ? "" : Name(x.GetPixel(30,20))).ToArray();
		}

		private static string Name(Color color) {
			return color.ToArgb().ToString("X8");
		}

		private static string[] Names(params Color[] arrayColors) {
			return arrayColors.Select(x => x==Color.Empty ? "" : Name(x)).ToArray();
		}

		[TestMethod]
		public void AMount_ShowsAtOnce_AndEachPictureInItsPlace() {
			Mount mount=MakeMount(_patient,7,_arrayColors);
			List<string> listMessages=OnDisplay(x => {
				List<ToolBarButtonState> listStates=new List<ToolBarButtonState>();
				int countLoaded=0;
				x.EventEnableToolBarButtons+=(sender,e) => listStates.Add(e);
				x.EventPicturesLoaded+=(sender,e) => countLoaded++;
				Select(x,mount);
				Assert.IsTrue(x.IsLoadingPictures);
				Assert.IsTrue(x.IsMountShowing(),"The mount is there at once.");
				Assert.IsTrue(Colors(x).All(y => y==""),"The window did not wait.");
				Assert.IsTrue(listStates.Last().Pan && listStates.Last().Zoom && !listStates.Last().Print && !listStates.Last().Export && !listStates.Last().Copy);
				CollectionAssert.AreEqual(new[] { 7 },x.GetAvailSlots().Select(y => y.ItemOrder).ToArray(),"Which places are free is known at once.");
				//A place whose picture is coming shows no number, the empty one does.
				Assert.IsFalse(HasNumber(x,0),"coming");
				Assert.IsTrue(HasNumber(x,6),"empty");
				WindowRig.WaitForPictures(x);
				Assert.AreEqual(1,countLoaded);
				CollectionAssert.AreEqual(Names(_arrayColors).Append("").ToArray(),Colors(x));
				x.EnableToolBarButtons();
				Assert.IsTrue(listStates.Last().Print && listStates.Last().Export && listStates.Last().Copy);
				Assert.IsTrue(File.Exists(Path.Combine(Folder(_patient),"Thumbnails","Mount"+mount.MountNum+".jpg")),"the mount's small picture");
			});
			Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
		}

		///<summary>Whether something is drawn in the middle of a place, without its picture.</summary>
		private static bool HasNumber(ControlImageDisplay controlImageDisplay,int idx) {
			using Bitmap bitmap=new Bitmap(500,60);
			using(Graphics g=Graphics.FromImage(bitmap)) {
				g.Clear(Color.Black);
				typeof(ControlImageDisplay).GetMethod("DrawMountOneBigNumber",FLAGS)!.Invoke(controlImageDisplay,new object[] { g,idx });
			}
			for(int x=70*idx;x<70*idx+60;x++) {
				for(int y=0;y<40;y++) {
					if(bitmap.GetPixel(x,y).R>10) {//the number of so small a place is thin
						return true;
					}
				}
			}
			return false;
		}

		///<summary>The patient is changed while the pictures load, also when some are ready and wait to be shown.</summary>
		[TestMethod]
		public void AnotherPatientWhileLoading_NoPictureOfTheLastOne() {
			Mount mount=MakeMount(_patient,6,_arrayColors);
			Patient patientOther=PatientT.CreatePatient(suffix:"BackgroundOther",lName:"Sample",fName:"John");
			Mount mountOther=MakeMount(patientOther,6,Color.White,Color.Gray);
			OnDisplay(x => {
				Select(x,mount);
				System.Threading.Thread.Sleep(500);//ready, not shown
				x.PatientCur=patientOther;
				x.PatFolder=Folder(patientOther);
				Select(x,mountOther);
				Assert.IsTrue(Colors(x).All(y => y==""));
				WindowRig.WaitForPictures(x);
				CollectionAssert.AreEqual(Names(Color.White,Color.Gray,Color.Empty,Color.Empty,Color.Empty,Color.Empty),Colors(x));
				Select(x,Import(patientOther,Color.Orange).DocNum);
				x.ClearObjects();//nobody is selected
				Application.DoEvents();
				System.Threading.Thread.Sleep(300);
				Application.DoEvents();
				Assert.IsNull(x.GetBitmapShowing(0));
				Assert.IsFalse(x.IsLoadingPictures);
			});
			Assert.IsFalse(Directory.GetFiles(Folder(patientOther),"Mount"+mount.MountNum+".*",SearchOption.AllDirectories).Any(),"No small picture in the other patient's folder.");
		}

		///<summary>An X-ray is taken into the free place, and an image is moved, before the others are there.</summary>
		[TestMethod]
		public void CaptureAndMoveWhileLoading_EachPictureIsWhereItsDocumentIs() {
			Mount mount=MakeMount(_patient,4,Color.Red,Color.Lime);
			Document documentNew=Import(_patient,Color.Blue);
			OnDisplay(x => {
				Select(x,mount);
				x.SetIdxSelectedInMount(2);
				using(Bitmap bitmap=new Bitmap(60,40)) {
					using(Graphics g=Graphics.FromImage(bitmap)) {
						g.Clear(Color.Blue);
					}
					x.DocumentAcquiredForMount(documentNew,bitmap,x.GetListMountItems()[2],false);
				}
				Assert.IsTrue(x.IsLoadingPictures);
				CollectionAssert.AreEqual(Names(Color.Empty,Color.Empty,Color.Blue,Color.Empty),Colors(x));
				typeof(ControlImageDisplay).GetMethod("MoveImageToSlot",FLAGS)!.Invoke(x,new object[] { 0,3 });
				WindowRig.WaitForPictures(x);
				CollectionAssert.AreEqual(Names(Color.Empty,Color.Lime,Color.Blue,Color.Red),Colors(x));
				Assert.AreEqual(3,x.GetIdxSelectedInMount());
				Assert.IsNotNull(WindowRig.Get<Bitmap?>(x,"_bitmapRaw"),"The selected image can be changed: brightness/contrast has its picture.");
			});
		}

		[TestMethod]
		public void ABrokenAndAMissingFile_TheOthersShow_OneMessage() {
			Mount mount=MakeMount(_patient,5,_arrayColors.Take(5).ToArray());
			string folder=Folder(_patient);
			Document[] arrayDocuments=Documents.GetDocumentsForMountItems(MountItems.GetItemsForMount(mount.MountNum));
			File.WriteAllText(Path.Combine(folder,arrayDocuments[3].FileName),"not a picture");
			File.Delete(Path.Combine(folder,arrayDocuments[1].FileName));
			List<string> listMessages=OnDisplay(x => {
				Select(x,mount);
				WindowRig.WaitForPictures(x);
				CollectionAssert.AreEqual(Names(_arrayColors[0],Color.Empty,_arrayColors[2],Color.Empty,_arrayColors[4]),Colors(x));
				Assert.IsTrue(HasNumber(x,1),"empty after all");
			});
			string message=listMessages.Single();
			int idxSecond=message.IndexOf("Mount position 2: "+arrayDocuments[1].FileName,StringComparison.Ordinal);
			int idxFourth=message.IndexOf("Mount position 4: "+arrayDocuments[3].FileName,StringComparison.Ordinal);
			Assert.IsTrue(idxSecond>0 && idxFourth>idxSecond,message);
		}

		[TestMethod]
		public void ASingleImage_ComesInTheBackground_WithItsZoom_AndABrokenOneSaysSo() {
			Document document=Import(_patient,Color.Red);
			Document documentBroken=Import(_patient,Color.Lime);
			File.WriteAllText(Path.Combine(Folder(_patient),documentBroken.FileName),"not a picture");
			List<string> listMessages=OnDisplay(x => {
				Select(x,document.DocNum);
				Assert.IsTrue(x.IsLoadingPictures);
				Assert.IsNull(x.GetBitmapShowing(0),"The window did not wait.");
				bool hasRun=false;
				x.RunWhenPicturesLoaded(() => hasRun=true);
				Assert.IsFalse(hasRun);
				WindowRig.WaitForPictures(x);
				Assert.IsTrue(hasRun);
				CollectionAssert.AreEqual(Names(Color.Red),Colors(x));
				Assert.AreEqual(60,x.ZoomSliderStateInitial.SizeImage.Width);
				Select(x,documentBroken.DocNum);
				WindowRig.WaitForPictures(x);
				Assert.IsNull(x.GetBitmapShowing(0));
			});
			StringAssert.Contains(listMessages.Single(),"File found but cannot be opened");
		}

		///<summary>The picture's file is deleted while it is being unpacked, as Delete does right after the click on the picture.</summary>
		[TestMethod]
		public void AFileCanBeDeletedWhileItsPictureIsLoading() {
			string folder=Folder(_patient);
			using(Bitmap bitmap=new Bitmap(3000,2000)) {
				bitmap.Save(Path.Combine(folder,"large.png"),ImageFormat.Png);
			}
			Document document=Import(_patient,Color.Red);
			File.Copy(Path.Combine(folder,"large.png"),Path.Combine(folder,document.FileName),true);
			OnDisplay(x => {
				Select(x,document.DocNum);
				System.Threading.Thread.Sleep(30);
				File.Delete(Path.Combine(folder,document.FileName));
				WindowRig.WaitForPictures(x);
			});
			Assert.IsFalse(File.Exists(Path.Combine(folder,document.FileName)));
		}

		///<summary>The Chart's strip: its entries at once, their small pictures from the background, and none of the last patient's.</summary>
		[TestMethod]
		public void ChartsStrip_TheEntriesAtOnce_AndOnlyThisPatientsPictures() {
			Document[] arrayDocuments=_arrayColors.Take(3).Select(x => Import(_patient,x)).ToArray();
			Patient patientOther=PatientT.CreatePatient(suffix:"BackgroundStrip",lName:"Sample",fName:"John");
			Import(patientOther,Color.White);
			List<string> listMessages=WindowRig.Run(() => {
				using Form form=new Form { ClientSize=new Size(900,300),StartPosition=FormStartPosition.Manual,Location=new Point(-4000,-4000),ShowInTaskbar=false };
				using ControlChart controlChart=new ControlChart();
				Control panelImages=WindowRig.Get<Control>(controlChart,"panelImages");
				form.Controls.Add(panelImages);
				panelImages.Visible=true;
				form.Show();
				ListView listView=WindowRig.Get<ListView>(controlChart,"listViewImages");
				ImageList imageList=WindowRig.Get<ImageList>(controlChart,"imageListThumbnails");
				WindowRig.Set(controlChart,"_listDefNumsVisImageCats",new List<long> { arrayDocuments[0].DocCategory });
				WindowRig.Set(controlChart,"_isModuleSelected",true);
				void Fill(Patient patient) {
					controlChart.Pd=new PatientData { PatNum=patient.PatNum,Patient=patient };
					WindowRig.Set(controlChart,"_patFolder",Folder(patient));
					typeof(ControlChart).GetMethod("FillImages",FLAGS)!.Invoke(controlChart,null);
				}
				string[] Pictures() {
					return imageList.Images.Cast<Image>().Select(x => {
						using Bitmap bitmap=new Bitmap(x);
						Color color=bitmap.GetPixel(50,50);
						return color.A==0 ? "" : (color.R>128 ? "R" : "")+(color.G>128 ? "G" : "")+(color.B>128 ? "B" : "");
					}).ToArray();
				}
				void Wait(Func<bool> funcIsReached) {
					DateTime dateTimeEnd=DateTime.Now.AddSeconds(30);
					while(!funcIsReached()) {
						Assert.IsTrue(DateTime.Now<dateTimeEnd,string.Join("|",Pictures()));
						Application.DoEvents();
						System.Threading.Thread.Sleep(5);
					}
				}
				Fill(_patient);
				Assert.AreEqual(3,listView.Items.Count,"The entries are there at once.");
				CollectionAssert.AreEqual(new[] { "","","" },Pictures(),"The window did not wait.");
				System.Threading.Thread.Sleep(300);//ready, not shown
				Fill(patientOther);
				Assert.AreEqual(1,listView.Items.Count);
				Wait(() => Pictures()[0]!="");
				CollectionAssert.AreEqual(new[] { "RGB" },Pictures());
				Fill(_patient);
				Wait(() => Pictures().All(x => x!=""));
				CollectionAssert.AreEquivalent(new[] { "R","G","B" },Pictures());
				form.Controls.Remove(panelImages);
			});
			Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
		}

		[TestMethod]
		public void TheWindowClosesWhileLoading_NothingComes_AndNoFileIsHeld() {
			Mount mount=MakeMount(_patient,6,_arrayColors);
			List<string> listMessages=OnDisplay(x => {
				x.EventPicturesLoaded+=(sender,e) => Assert.Fail("closed");
				Select(x,mount);
				x.Dispose();
				System.Threading.Thread.Sleep(500);
				Application.DoEvents();
			});
			Assert.AreEqual(0,listMessages.Count);
			foreach(string path in Directory.GetFiles(Folder(_patient))) {
				File.Delete(path);
			}
		}
	}
}
