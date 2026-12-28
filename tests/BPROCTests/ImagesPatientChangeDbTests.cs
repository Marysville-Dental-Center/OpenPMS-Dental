// SPEED step 2 (docs/specs/speed.md, section 3, row 4): another patient in Images, through the module itself, never shown: the list is read once, the rows of its small pictures in one
// question, and a patient whose folder cannot be used shows neither the last patient's picture nor their list. A scratch database and folder; synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class ImagesPatientChangeDbTests {
		private string _atoZ="";
		private Def _defCategory=new Def();
		private Userod? _userodBefore;

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			_userodBefore=Security.CurUser;
			_atoZ=Path.Combine(Path.GetTempPath(),"bproc_images_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(_atoZ);
			for(char c='A';c<='Z';c++) {
				Directory.CreateDirectory(Path.Combine(_atoZ,c.ToString()));
			}
			PrefT.UpdateInt(PrefName.AtoZfolderUsed,(int)DataStorageType.LocalAtoZ);
			PrefT.UpdateString(PrefName.DocPath,_atoZ);
			_defCategory=DefT.CreateDefinition(DefCat.ImageCats,"Sample pictures",itemValue:"M");//with small pictures
			Defs.RefreshCache();
			long userGroupNum=UserGroupT.CreateUserGroup("Images group "+Guid.NewGuid().ToString("N").Substring(0,8));
			GroupPermissions.Insert(new GroupPermission { UserGroupNum=userGroupNum,PermType=EnumPermType.ImagingModule,NewerDate=DateTime.MinValue });
			GroupPermissions.RefreshCache();
			Security.CurUser=UserodT.CreateUser(userGroupNumbers:new List<long> { userGroupNum });
			UserOdPrefs.Insert(new UserOdPref { UserNum=Security.CurUser.UserNum,FkeyType=UserOdFkeyType.ImageCategoryExpanded,Fkey=_defCategory.DefNum,ValueString="" });
			UserOdPrefs.RefreshCache();
		}

		[TestCleanup]
		public void TestCleanup() {
			Security.CurUser=_userodBefore;
			DataCore.NonQ("DELETE FROM definition WHERE DefNum="+_defCategory.DefNum);
			Defs.RefreshCache();
			PrefT.RevertPrefChanges();
			Directory.Delete(_atoZ,true);
		}

		private Patient MakePatient(string fName,int countImages) {
			Patient patient=PatientT.CreatePatient(suffix:"Images",lName:"Sample",fName:fName);
			ImageStore.GetPatientFolder(patient,_atoZ);
			using Bitmap bitmap=new Bitmap(60,40);
			using MemoryStream memoryStream=new MemoryStream();
			bitmap.Save(memoryStream,ImageFormat.Png);
			for(int i=0;i<countImages;i++) {
				ImageStore.Import(memoryStream.ToArray(),_defCategory.DefNum,ImageType.Radiograph,patient,"image/png",".png");
			}
			return patient;
		}

		///<summary>The module in a window, and every question the program asks (of all threads) while the action runs.</summary>
		private static List<string> OnModule(Action<ControlImages,Func<Action,List<string>>> action) {
			return WindowRig.Run(() => {
				KeepContext();
				using Form form=new Form { Size=new Size(1200,800) };
				ControlImages controlImages=new ControlImages { Dock=DockStyle.Fill };
				form.Controls.Add(controlImages);
				Assert.AreNotEqual(IntPtr.Zero,form.Handle);
				controlImages.CreateControl();
				controlImages.InitializeOnStartup();
				action(controlImages,actionOne => {
					ConcurrentQueue<string> queueCommands=new ConcurrentQueue<string>();
					HashSet<DbQueryObj> hashSetSeen=new HashSet<DbQueryObj>();
					ODEventHandler odEventHandler=e => {
						if(e.Tag is DbQueryObj dbQueryObj) {
							lock(hashSetSeen) {
								if(hashSetSeen.Add(dbQueryObj)) {
									queueCommands.Enqueue(dbQueryObj.Command);
								}
							}
						}
					};
					QueryMonitor queryMonitor=QueryMonitor.Monitor;//that of all threads
					queryMonitor.Fired+=odEventHandler;
					queryMonitor.IsMonitoring=true;
					try {
						actionOne();
						for(int i=0;i<20;i++) {
							Application.DoEvents();
							Thread.Sleep(20);
						}
					}
					finally {
						queryMonitor.IsMonitoring=false;
						queryMonitor.Fired-=odEventHandler;
					}
					return queueCommands.ToList();
				});
			});
		}

		///<summary>What an await comes back to, as inside the program's own message loop: without one, DoEvents takes it away at its end.</summary>
		private static void KeepContext() {
			WindowsFormsSynchronizationContext.AutoInstall=false;
			SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
		}

		private static List<long> DocNumsListed(ControlImages controlImages) {
			object imageSelector=WindowRig.Get<object>(controlImages,"imageSelector");
			return WindowRig.Get<System.Collections.IEnumerable>(imageSelector,"_listNodeObjTags").Cast<object>().Select(x => WindowRig.Get<long>(x,"DocNum")).Where(x => x>0).ToList();
		}

		[TestMethod]
		public void AnotherPatient_TheListIsReadOnce_AndIsTheirs() {
			Patient patient1=MakePatient("Jane",3);
			Patient patient2=MakePatient("John",2);
			List<long> listDocNums2=Documents.GetAllWithPat(patient2.PatNum).Select(x => x.DocNum).ToList();
			List<string> listMessages=OnModule((controlImages,funcRecord) => {
				controlImages.ModuleSelected(patient1.PatNum);
				Assert.AreEqual(3,DocNumsListed(controlImages).Count);
				List<string> listCommands=funcRecord(() => controlImages.ModuleSelected(patient2.PatNum));
				CollectionAssert.AreEquivalent(listDocNums2,DocNumsListed(controlImages));
				string commands=string.Join("\r\n",listCommands);
				Assert.AreEqual(1,listCommands.Count(x => x.StartsWith("SELECT MountNum,DocCategory,DateCreated,Description FROM mount",StringComparison.Ordinal)),commands);
				//The small pictures of the patient before may still be on their way in the background: only the reads of this patient's count.
				Assert.AreEqual(1,listCommands.Count(x => x.StartsWith("SELECT * FROM document WHERE DocNum IN(",StringComparison.Ordinal)
					&& listDocNums2.Any(y => System.Text.RegularExpressions.Regex.IsMatch(x,@"\b"+y+@"\b"))),commands);
				Assert.AreEqual(0,listCommands.Count(x => x.Contains("WHERE DocNum = ")),"each picture's row by itself: "+commands);
				//A picture that came into the folder meanwhile is in the list at once.
				File.Copy(Path.Combine(ImageStore.GetPatientFolder(patient1,_atoZ),Documents.GetAllWithPat(patient1.PatNum)[0].FileName),
					Path.Combine(ImageStore.GetPatientFolder(patient1,_atoZ),"copied in.png"));
				controlImages.ModuleSelected(patient1.PatNum);
				Assert.AreEqual(4,DocNumsListed(controlImages).Count);
			});
			Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
		}

		[TestMethod]
		public void APatientWhoseFolderCannotBeUsed_NothingOfTheLastOneStays() {
			Patient patient1=MakePatient("Jane",2);
			Patient patient2=MakePatient("John",1);
			long docNum1=Documents.GetAllWithPat(patient1.PatNum)[0].DocNum;
			string folder2=ImageStore.GetPatientFolder(patient2,_atoZ);
			Directory.Delete(folder2,true);
			File.WriteAllText(folder2,"a file where the folder should be");
			bool isAsked=false;
			ControlImages? controlImagesTested=null;
			List<string> listMessages=WindowRig.Run(() => {
				KeepContext();
				using Form form=new Form { Size=new Size(1200,800) };
				ControlImages controlImages=new ControlImages { Dock=DockStyle.Fill };
				controlImagesTested=controlImages;
				form.Controls.Add(controlImages);
				Assert.AreNotEqual(IntPtr.Zero,form.Handle);
				controlImages.CreateControl();
				controlImages.InitializeOnStartup();
				controlImages.ModuleSelected(patient1.PatNum,docNum1);
				Assert.AreEqual(docNum1,DocNumShowing(controlImages));
				controlImages.ModuleSelected(patient2.PatNum);
				Assert.AreEqual(0,DocNumShowing(controlImages));
				Assert.IsFalse(DocNumsListed(controlImages).Any(x => Documents.GetByNum(x).PatNum==patient1.PatNum));
			},formMessage => {
				if(!isAsked) {//behind the message
					isAsked=true;
					Assert.AreEqual(0,DocNumShowing(controlImagesTested!));
					Assert.IsFalse(DocNumsListed(controlImagesTested!).Any(x => Documents.GetByNum(x).PatNum==patient1.PatNum));
				}
				return false;
			});
			Assert.IsTrue(isAsked);
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));//Error accessing images
		}

		private static long DocNumShowing(ControlImages controlImages) {
			return WindowRig.Get<List<FormImageFloat>>(controlImages,"_listFormImageFloats").Select(x => x.ControlImageDisplay_?.GetDocumentShowing(0)?.DocNum??0).DefaultIfEmpty(0).Max()
				+(((ControlImageDisplay?)typeof(ControlImages).GetMethod("GetControlImageDisplaySelected",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public)
				!.Invoke(controlImages,null))?.GetDocumentShowing(0)?.DocNum??0);
		}
	}
}
