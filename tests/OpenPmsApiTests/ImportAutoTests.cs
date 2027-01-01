// Import Automatically in the Images module belongs to the patient for whom Start was pressed, and ends with them; and the rights behind Item Info's Enter and behind Delete in the
// unmounted bar. With Windows' own folder watcher on a folder of the test, and without a database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using BPROCTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Crud;

namespace OpenPmsApiTests {
	[TestClass]
	public class ImportAutoTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private const long PATNUM_ANNA=101;
		private const long PATNUM_BEN=102;
		private string _folder="";
		private Userod? _userodBefore;

		[TestInitialize]
		public void TestInitialize() {
			_folder=Path.Combine(Path.GetTempPath(),"opms_import_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(_folder);
			_userodBefore=Security.CurUser;
			//The module's constructor reads the program links; the permissions are looked up in these two. All of them empty: this user may do nothing.
			Programs.FillCacheFromTable(ProgramCrud.ListToTable(new List<OpenPmsDentalBusiness.Program>()));
			UserGroupAttaches.FillCacheFromTable(UserGroupAttachCrud.ListToTable(new List<UserGroupAttach>()));
			GroupPermissions.FillCacheFromTable(GroupPermissionCrud.ListToTable(new List<GroupPermission>()));
			Security.CurUser=new Userod { UserNum=7,UserName="synthetic" };
		}

		[TestCleanup]
		public void TestCleanup() {
			Security.CurUser=_userodBefore;
			Programs.ClearCache();
			UserGroupAttaches.ClearCache();
			GroupPermissions.ClearCache();
			Directory.Delete(_folder,true);
		}

		///<summary>The module in a window far off the screen, without an image. Saved: each file that was to be stored, with the patient it was for.</summary>
		private sealed class ModuleRig:IDisposable {
			private readonly Form _form;
			public readonly ControlImages Module=new ControlImages { Dock=DockStyle.Fill };
			public readonly List<(string file,long patNum)> ListSaved=new List<(string file,long patNum)>();
			///<summary>What happens while a file is on its way to the server.</summary>
			public Action? ActionWhileSaving;

			public ModuleRig() {
				_form=new Form { ClientSize=new Size(1200,800),StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0),ShowInTaskbar=false };
				_form.Controls.Add(Module);
				_form.Show();
				Func<string,Document> funcSave=path => {
					ListSaved.Add((Path.GetFileName(path),PatNumShown));
					ActionWhileSaving?.Invoke();
					return new Document { DocNum=ListSaved.Count,PatNum=ListSaved.Last().patNum };
				};
				typeof(ControlImages).GetField("_funcImportAutoSave",FLAGS)?.SetValue(Module,funcSave);
				Choose(PATNUM_ANNA);
			}

			public long PatNumShown => WindowRig.Get<Patient>(Module,"_patient").PatNum;

			public void Choose(long patNum) {
				WindowRig.Set(Module,"_patient",new Patient { PatNum=patNum,LName="Sample",FName="Number "+patNum });
			}

			///<summary>As its Start button, once the panel is open.</summary>
			public void Start(string folder) {
				Panel.Visible=true;
				WindowRig.Get<TextBox>(Module,"textImportAuto").Text=folder;
				WindowRig.Call(Module,"butImportStart_Click");
			}

			public Panel Panel => WindowRig.Get<Panel>(Module,"panelImportAuto");

			public void AssertEnded() {
				Assert.IsFalse(Panel.Visible,"Its panel is closed.");
				Assert.IsFalse((bool)typeof(ControlImages).GetField("_isAcquiring",FLAGS)!.GetValue(Module)!,"Nothing is acquired any more.");
			}

			public void Dispose() {
				_form.Dispose();
			}
		}

		private string PutFile(string name,string folder="") {
			string path=Path.Combine(folder=="" ? _folder : folder,name);
			File.WriteAllBytes(path,new byte[] { 1,2,3 });
			return path;
		}

		private static void Pump(int milliseconds,Func<bool>? funcUntil=null) {
			Stopwatch stopwatch=Stopwatch.StartNew();
			while(stopwatch.ElapsedMilliseconds<milliseconds && funcUntil?.Invoke()!=true) {
				Application.DoEvents();
				Thread.Sleep(10);
			}
		}

		[TestMethod]
		[Timeout(120000)]
		[DataRow("CloseFloaters")]//another patient was chosen, or the user logs off
		[DataRow("ModuleUnselected")]
		public void ItEndsWithItsPatient(string method) {
			string path="";
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig();
				moduleRig.Start(_folder);
				Assert.IsTrue(moduleRig.Panel.Visible);
				typeof(ControlImages).GetMethod(method,FLAGS)!.Invoke(moduleRig.Module,null);
				moduleRig.AssertEnded();
				moduleRig.Choose(PATNUM_BEN);
				path=PutFile("one.png");
				Pump(2500);
				Assert.AreEqual(0,moduleRig.ListSaved.Count,"Not into the images of the next patient.");
			});
			Assert.AreEqual("",string.Join(" | ",listMessages));
			Assert.IsTrue(File.Exists(path),"It is still in the folder.");
		}

		[TestMethod]
		[Timeout(120000)]
		public void FilesThatCameBeforeAnotherPatientWasChosen_StayInTheFolder_AndAreToldOnce() {
			List<string> listPaths=new List<string>();
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig();
				moduleRig.Start(_folder);
				for(int i=0;i<3;i++) {
					listPaths.Add(PutFile("file"+i+".png"));
				}
				Thread.Sleep(500);//Windows reports them, and the window has not come to them yet
				moduleRig.Module.CloseFloaters();
				moduleRig.Choose(PATNUM_BEN);
				Pump(2500);
				Assert.AreEqual(0,moduleRig.ListSaved.Count);
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"another patient was chosen");
			foreach(string path in listPaths) {
				StringAssert.Contains(listMessages[0],path);
				Assert.IsTrue(File.Exists(path));
			}
		}

		///<summary>Whatever changed the patient: a file is looked at again right before it is saved, and one that is being saved is the first patient's.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void WhenThePatientChangesWhileAFileIsSaved_ItIsTheFirstPatients_AndTheNextOneStays() {
			string path1="";
			string path2="";
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig();
				moduleRig.ActionWhileSaving=() => moduleRig.Choose(PATNUM_BEN);
				moduleRig.Start(_folder);
				path1=PutFile("one.png");
				Pump(8000,() => moduleRig.ListSaved.Count==1);
				Pump(200);
				Assert.IsFalse(File.Exists(path1),"It is saved, and can't be taken once more.");
				path2=PutFile("two.png");
				Pump(2500);
				Assert.AreEqual("(one.png, "+PATNUM_ANNA+")",string.Join(" ",moduleRig.ListSaved));
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],path2);
			Assert.IsTrue(File.Exists(path2));
		}

		[TestMethod]
		[Timeout(120000)]
		[DataRow("butImportClose_Click")]
		[DataRow("ToolBarDraw_Click")]
		public void StopStopsIt_AlsoWhenNoImageShows(string method) {
			string path="";
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig();
				moduleRig.Start(_folder);
				WindowRig.Call(moduleRig.Module,method);
				moduleRig.AssertEnded();
				path=PutFile("one.png");
				Pump(2500);
				Assert.AreEqual(0,moduleRig.ListSaved.Count);
			});
			Assert.AreEqual("",string.Join(" | ",listMessages));
			Assert.IsTrue(File.Exists(path));
		}

		[TestMethod]
		[Timeout(120000)]
		public void AnotherStart_WatchesItsOwnFolderAlone_ForThePatientWhoIsShownThen() {
			string folder2=Path.Combine(_folder,"second");
			Directory.CreateDirectory(folder2);
			string path1="";
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig();
				moduleRig.ActionWhileSaving=() => moduleRig.Choose(PATNUM_ANNA);//after it, nothing of the list is drawn, which needs a database
				moduleRig.Start(_folder);
				moduleRig.Choose(PATNUM_BEN);
				moduleRig.Start(folder2);
				path1=PutFile("one.png");
				PutFile("two.png",folder2);
				Pump(8000,() => moduleRig.ListSaved.Count>0);
				Pump(1500);
				Assert.AreEqual("(two.png, "+PATNUM_BEN+")",string.Join(" ",moduleRig.ListSaved));
			});
			Assert.AreEqual("",string.Join(" | ",listMessages));
			Assert.IsTrue(File.Exists(path1));
		}

		[TestMethod]
		[Timeout(120000)]
		public void WhenASaveIsRefused_ItEnds_AndTheFileStays() {
			string path="";
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig();
				moduleRig.ActionWhileSaving=() => throw new ApplicationException("No, thank you.");
				moduleRig.Start(_folder);
				path=PutFile("one.png");
				Pump(8000,() => moduleRig.ListSaved.Count==1);
				Pump(300);
				moduleRig.AssertEnded();
				PutFile("two.png");
				Pump(2500);
				Assert.AreEqual(1,moduleRig.ListSaved.Count);
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"No, thank you.");
			Assert.IsTrue(File.Exists(path));
		}

		[TestMethod]
		[Timeout(120000)]
		public void AFileAfterTheWindowIsGone_IsNobodys() {
			string path="";
			List<string> listMessages=WindowRig.Run(() => {
				ModuleRig moduleRig=new ModuleRig();
				moduleRig.Start(_folder);
				moduleRig.Dispose();
				path=PutFile("one.png");
				Pump(1500);
				Assert.AreEqual(0,moduleRig.ListSaved.Count);
			});
			Assert.AreEqual("",string.Join(" | ",listMessages));
			Assert.IsTrue(File.Exists(path));
		}

		///<summary>Enter and Alt+S in Item Info do what the Save button does.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void ItemInfo_WithoutImageEdit_IsNotSavedByAKeyEither() {
			List<string> listMessages=WindowRig.Run(() => {
				FrmDocInfo frmDocInfo=new FrmDocInfo(new Patient { PatNum=PATNUM_ANNA },new Document { DocNum=1,PatNum=PATNUM_ANNA,DateCreated=new DateTime(2026,1,5),ToothNumbers="",Description="" });
				WindowRig.Call(frmDocInfo,"butSave_Click");
				Assert.IsFalse(frmDocInfo.IsDialogOK);
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],GroupPermissions.GetDesc(EnumPermType.ImageEdit));
		}

		[TestMethod]
		[Timeout(120000)]
		public void DeleteInTheUnmountedBar_WithoutImageDelete_IsRefusedBeforeItAsks() {
			List<string> listMessages=WindowRig.Run(() => {
				WpfControls.UI.UnmountedBar unmountedBar=new WpfControls.UI.UnmountedBar();
				WpfControls.UI.UnmountedObj unmountedObj=new WpfControls.UI.UnmountedObj { MountItem_=new MountItem { MountItemNum=1 },
					Document_=new Document { DocNum=1,PatNum=PATNUM_ANNA,DateCreated=new DateTime(2026,1,5) } };
				unmountedObj.SetBitmap(new Bitmap(20,20));
				unmountedBar.SetObjects(new List<WpfControls.UI.UnmountedObj> { unmountedObj });
				WindowRig.Call(unmountedBar,"butDelete_Click");
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],GroupPermissions.GetDesc(EnumPermType.ImageDelete));
		}

		///<summary>In the module, its own Delete decides.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void TheModuleGivesTheUnmountedBarItsOwnDelete() {
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig();
				using ControlImageDisplay controlImageDisplay=new ControlImageDisplay();
				WpfControls.UI.UnmountedBar unmountedBar=WindowRig.Get<WpfControls.UI.UnmountedBar>(moduleRig.Module,"unmountedBar");
				Assert.IsNotNull(unmountedBar.FuncDeleteDocument);
				Assert.IsFalse(controlImageDisplay.DeleteUnmounted(new Document { DocNum=1,PatNum=PATNUM_ANNA,DateCreated=new DateTime(2026,1,5) }));
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],GroupPermissions.GetDesc(EnumPermType.ImageDelete));
		}
	}
}
