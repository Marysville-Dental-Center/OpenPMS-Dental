// The Images module: what could put an image with the wrong patient, or lose one. Without a database: the module in a window far off the screen, and what it would store told by the test. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using BPROCTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Crud;
using OpenPmsDental.UI;

namespace OpenPmsApiTests {
	[TestClass]
	public class ImagesFaultTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private const long PATNUM_ANNA=101;
		private const long PATNUM_BEN=102;
		private Userod? _userodBefore;

		[TestInitialize]
		public void TestInitialize() {
			_userodBefore=Security.CurUser;
			//The module's constructor reads the program links; the permissions are looked up in these two. All of them empty: this user may do nothing.
			Programs.FillCacheFromTable(ProgramCrud.ListToTable(new List<OpenPmsDentalBusiness.Program>()));
			UserGroupAttaches.FillCacheFromTable(UserGroupAttachCrud.ListToTable(new List<UserGroupAttach>()));
			GroupPermissions.FillCacheFromTable(GroupPermissionCrud.ListToTable(new List<GroupPermission>()));
			UserGroups.FillCacheFromTable(UserGroupCrud.ListToTable(new List<UserGroup> { new UserGroup { UserGroupNum=1,Description="Everybody" } }));//for a permission with a date limit
			Security.CurUser=new Userod { UserNum=7,UserName="synthetic" };
		}

		[TestCleanup]
		public void TestCleanup() {
			Security.CurUser=_userodBefore;
			Programs.ClearCache();
			UserGroupAttaches.ClearCache();
			GroupPermissions.ClearCache();
			UserGroups.ClearCache();
		}

		private static void Allow(params EnumPermType[] arrayPermissions) {
			UserGroupAttaches.FillCacheFromTable(UserGroupAttachCrud.ListToTable(new List<UserGroupAttach> { new UserGroupAttach { UserGroupAttachNum=1,UserNum=7,UserGroupNum=1 } }));
			GroupPermissions.FillCacheFromTable(GroupPermissionCrud.ListToTable(arrayPermissions.Select((x,i) => new GroupPermission { GroupPermNum=i+1,UserGroupNum=1,PermType=x }).ToList()));
		}

		private static Patient MakePatient(long patNum) {
			return new Patient { PatNum=patNum,LName="Sample",FName=patNum==PATNUM_ANNA ? "Anna" : "Ben" };
		}

		///<summary>The module in a window far off the screen, without an image, for Anna.</summary>
		private sealed class ModuleRig:IDisposable {
			private readonly Form _form;
			public readonly ControlImages Module=new ControlImages { Dock=DockStyle.Fill };

			public ModuleRig() {
				_form=new Form { ClientSize=new Size(1200,800),StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0),ShowInTaskbar=false };
				_form.Controls.Add(Module);
				_form.Show();
				Choose(PATNUM_ANNA);
			}

			public void Choose(long patNum) {
				WindowRig.Set(Module,"_patient",MakePatient(patNum));
			}

			public object? Call(string method,params object?[] arrayArgs) {
				try {
					return typeof(ControlImages).GetMethod(method,FLAGS)!.Invoke(Module,arrayArgs);
				}
				catch(TargetInvocationException ex) when(ex.InnerException!=null) {
					throw ex.InnerException;
				}
			}

			public void Dispose() {
				_form.Dispose();
			}
		}

		///<summary>The window with the other image of a pair named no patient, and stayed when the next one was chosen.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void ThePairsOtherImage_SaysWhoseItIs_AndClosesWithThePatient() {
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig();
				ControlImageDisplay controlImageDisplay=(ControlImageDisplay)moduleRig.Call("CreateControlImageDisplay")!;
				controlImageDisplay.PatientCur=MakePatient(PATNUM_ANNA);
				typeof(ControlImageDisplay).GetMethod("ShowInViewer",FLAGS)!.Invoke(controlImageDisplay,new object[] { new Bitmap(20,20),new Document { DocNum=1,PatNum=PATNUM_ANNA,DateCreated=new DateTime(2026,1,5) } });
				FormImageViewer formImageViewer=Application.OpenForms.OfType<FormImageViewer>().Single();
				StringAssert.StartsWith(WindowRig.Get<Label>(formImageViewer,"labelInfo").Text,"Sample, Anna: ");
				moduleRig.Module.CloseFloaters();
				Assert.IsTrue(formImageViewer.IsDisposed);
				controlImageDisplay.Dispose();
			});
			Assert.HasCount(0,listMessages,string.Join(" | ",listMessages));
		}

		///<summary>With an empty slot selected, Delete asked to delete the whole mount with all its images.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void Delete_WithAnEmptySlotSelected_LeavesTheMount() {
			Allow(EnumPermType.ImageDelete);
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig();
				using ControlImageDisplay controlImageDisplay=(ControlImageDisplay)moduleRig.Call("CreateControlImageDisplay")!;
				ShowMount(controlImageDisplay,9,new Document { DocNum=1,PatNum=PATNUM_ANNA,DateCreated=new DateTime(2026,1,5) },null);
				controlImageDisplay.SetIdxSelectedInMount(1);
				WpfControls.UI.ImageSelector imageSelector=WindowRig.Get<WpfControls.UI.ImageSelector>(moduleRig.Module,"imageSelector");
				FieldInfo fieldInfo=typeof(WpfControls.UI.ImageSelector).GetField("_nodeObjTagSelected",FLAGS)!;
				object nodeObjTag=System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(fieldInfo.FieldType);
				fieldInfo.FieldType.GetField("NodeType")!.SetValue(nodeObjTag,EnumImageNodeType.Mount);
				fieldInfo.SetValue(imageSelector,nodeObjTag);
				controlImageDisplay.ToolBarDelete_Click(controlImageDisplay,EventArgs.Empty);
				Assert.IsTrue(controlImageDisplay.IsMountShowing());
			});
			Assert.HasCount(1,listMessages,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"has no image, so nothing was deleted");
		}

		///<summary>As it is once the mount was read: one slot for each of arrayDocuments.</summary>
		private static void ShowMount(ControlImageDisplay controlImageDisplay,long mountNum,params Document?[] arrayDocuments) {
			controlImageDisplay.PatientCur=MakePatient(PATNUM_ANNA);
			WindowRig.Set(controlImageDisplay,"_mountShowing",new Mount { MountNum=mountNum,PatNum=PATNUM_ANNA,DateCreated=new DateTime(2026,1,5),Width=200,Height=100,Description="Two" });
			WindowRig.Set(controlImageDisplay,"_listMountItems",arrayDocuments.Select((x,i) => new MountItem { MountItemNum=mountNum*10+i,MountNum=mountNum,ItemOrder=i+1,Xpos=i*100,Width=100,Height=100 }).ToList());
			WindowRig.Set(controlImageDisplay,"_documentArrayShowing",arrayDocuments);
			WindowRig.Set(controlImageDisplay,"_bitmapArrayShowing",new Bitmap[arrayDocuments.Length]);
			SetSelected(controlImageDisplay,EnumImageNodeType.Mount,mountNum);
		}

		private static void SetSelected(ControlImageDisplay controlImageDisplay,EnumImageNodeType enumImageNodeType,long num) {
			FieldInfo fieldInfo=typeof(ControlImageDisplay).GetField("_nodeTypeKeyCatSelected",FLAGS)!;
			object nodeTypeKeyCat=Activator.CreateInstance(fieldInfo.FieldType,nonPublic:true)!;
			fieldInfo.FieldType.GetField("ImageNodeType")!.SetValue(nodeTypeKeyCat,enumImageNodeType);
			fieldInfo.FieldType.GetField("PriKey")!.SetValue(nodeTypeKeyCat,num);
			fieldInfo.SetValue(controlImageDisplay,nodeTypeKeyCat);
		}

		///<summary>After one file was imported into a mount with unmounted images or texts, another image was selected, and Delete or Flip worked on that one.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void AfterAnImport_TheFilledPlaceIsSelected() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig();
				ControlImageDisplay controlImageDisplay=(ControlImageDisplay)moduleRig.Call("CreateControlImageDisplay")!;
				Document?[] arrayDocuments=new int[] { 1,2,0,3,4 }.Select(x => x==0 ? null : new Document { DocNum=x,PatNum=PATNUM_ANNA }).ToArray();
				ShowMount(controlImageDisplay,9,arrayDocuments);
				List<MountItem> listMountItems=WindowRig.Get<List<MountItem>>(controlImageDisplay,"_listMountItems");
				int[] arrayItemOrders={ -1,-1,0,1,2 };//two unmounted images, a text and two places, in the order in which they are read
				for(int i=0;i<listMountItems.Count;i++) {
					listMountItems[i].ItemOrder=arrayItemOrders[i];
				}
				typeof(ControlImageDisplay).GetMethod("SelectImported",FLAGS)!.Invoke(controlImageDisplay,new object[] { listMountItems[4].Copy() });
				Assert.AreEqual(4,controlImageDisplay.GetIdxSelectedInMount(),"The second place, not the unmounted image that stands at its number.");
				Assert.AreEqual(4L,controlImageDisplay.GetDocumentShowing(4).DocNum);
			});
		}

		///<summary>The unmounted images are the docked mount's. With another mount selected in a window of its own, Remount put one of them into that mount.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void Remount_PutsNoImageIntoAnotherMount() {
			Allow(EnumPermType.ImageEdit,EnumPermType.ImageCreate);
			Document document=new Document { DocNum=1,PatNum=PATNUM_ANNA,MountItemNum=77,DateCreated=new DateTime(2026,1,5) };
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig();
				ControlImageDisplay controlImageDisplay=(ControlImageDisplay)moduleRig.Call("CreateControlImageDisplay")!;
				WindowRig.Get<ControlImageDock>(moduleRig.Module,"controlImageDock").SetControlImageDisplay(controlImageDisplay);
				WindowRig.Get<ControlImageDock>(moduleRig.Module,"controlImageDock").IsImageFloatSelected=true;
				ShowMount(controlImageDisplay,9,null,null);
				moduleRig.Call("unmountedBar_Remount",null,new WpfControls.UI.UnmountedObj { MountItem_=new MountItem { MountItemNum=77,MountNum=8,ItemOrder=-1 },Document_=document });
			});
			Assert.HasCount(1,listMessages,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"belongs to another mount");
			Assert.AreEqual(77L,document.MountItemNum);
		}

		///<summary>A crop that is off the center in one direction alone was turned with the image, and then showed another part of it.</summary>
		[TestMethod]
		[Timeout(120000)]
		[DataRow("ToolBarRotateL_Click",5,0)]
		[DataRow("ToolBarRotateL_Click",0,-5)]
		[DataRow("ToolBarRotateR_Click",5,0)]
		[DataRow("ToolBarRotate180_Click",0,-5)]
		public void ACropOffTheCenter_InEitherDirection_IsNotTurned(string method,int cropX,int cropY) {
			Allow(EnumPermType.ImageEdit);
			foreach(bool isMount in new[] { false,true }) {
				Document document=new Document { DocNum=1,PatNum=PATNUM_ANNA,DateCreated=new DateTime(2026,1,5),CropX=cropX,CropY=cropY,CropW=50,CropH=40 };
				List<string> listMessages=WindowRig.Run(() => {
					using ControlImageDisplay controlImageDisplay=new ControlImageDisplay();
					ShowMount(controlImageDisplay,9,document);
					if(isMount) {
						controlImageDisplay.SetIdxSelectedInMount(0);
					}
					else {
						SetSelected(controlImageDisplay,EnumImageNodeType.Document,1);
					}
					typeof(ControlImageDisplay).GetMethod(method,FLAGS)!.Invoke(controlImageDisplay,null);
				});
				Assert.HasCount(1,listMessages,string.Join(" | ",listMessages));
				StringAssert.Contains(listMessages[0],"Remove crop before");
				Assert.AreEqual(0,document.DegreesRotated);
			}
		}

		///<summary>A mount made of images of which one has no date, or with the date cleared, was of the year 1, and stood below all others.</summary>
		[TestMethod]
		public void AMountOfSingleImages_AlwaysHasADate() {
			DateTime dateTaken=new DateTime(2026,1,5,10,30,0);
			List<Document> listDocuments=new List<Document> { new Document { DateCreated=dateTaken.AddDays(2) },new Document(),new Document { DateCreated=dateTaken } };
			Assert.AreEqual(dateTaken,MountRegroup.GetGroupDate(listDocuments));
			Assert.AreEqual(dateTaken,MountRegroup.GetGroupDateChosen(listDocuments,DateTime.MinValue));
			Assert.AreEqual(dateTaken,MountRegroup.GetGroupDateChosen(listDocuments,dateTaken.Date));
			Assert.AreEqual(new DateTime(2026,2,1),MountRegroup.GetGroupDateChosen(listDocuments,new DateTime(2026,2,1)));
			Assert.AreEqual(DateTime.Today,MountRegroup.GetGroupDate(new List<Document> { new Document() }).Date);
		}

		///<summary>The file that a document's note names is fetched from the practice's own server, or from this computer.</summary>
		[TestMethod]
		[DataRow("https://pms.example.com/files/one.pdf",true)]
		[DataRow("https://PMS.example.com:8443/one.pdf",true)]
		[DataRow("file:///C:/Synthetic/one.pdf",true)]
		[DataRow("https://files.example.org/one.pdf",false)]
		[DataRow("https://pms.example.com.example.org/one.pdf",false)]
		[DataRow("https://pms.example.com@example.org/one.pdf",false)]
		[DataRow("file://files.example.org/share/one.pdf",false)]
		[DataRow(@"\\files.example.org\share\one.pdf",false)]
		[DataRow("ftp://pms.example.com/one.pdf",false)]
		[DataRow("one.pdf",false)]
		[DataRow("",false)]
		public void TheFileOfANote_IsFetchedFromTheOwnServerAlone(string address,bool isAllowed) {
			Assert.AreEqual(isAllowed,NoteFileAddress.GetAllowed(address,() => "pms.example.com")!=null);
		}

		///<summary>Forms is an import like the others, and Move puts images with another patient as Paste does. Both ask for its permission.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void FormsAndMoveToPatient_NeedImageCreate() {
			Allow(EnumPermType.ImageDelete,EnumPermType.ImageEdit);
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig();
				moduleRig.Call("menuForms_Click",new WpfControls.UI.MenuItem { Text="Synthetic.jpg" },EventArgs.Empty);
				ControlImageDisplay controlImageDisplay=(ControlImageDisplay)moduleRig.Call("CreateControlImageDisplay")!;
				ControlImageDock controlImageDock=WindowRig.Get<ControlImageDock>(moduleRig.Module,"controlImageDock");
				controlImageDock.SetControlImageDisplay(controlImageDisplay);
				controlImageDock.IsImageFloatSelected=true;
				ShowMount(controlImageDisplay,9,new Document { DocNum=1,PatNum=PATNUM_ANNA,DateCreated=new DateTime(2026,1,5) });
				moduleRig.Call("ToolBarMoveToPatient",null,EventArgs.Empty);
			});
			Assert.HasCount(2,listMessages,string.Join(" | ",listMessages));
			listMessages.ForEach(x => StringAssert.Contains(x,GroupPermissions.GetDesc(EnumPermType.ImageCreate)));
		}

		[TestMethod]
		[Timeout(120000)]
		public void MoveToPatient_SaysWhoGetsTheImages() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig();
				Assert.AreEqual("Move selected item to this patient?\r\n\r\nSample, Ben",moduleRig.Call("GetMoveQuestion","Sample, Ben",false,0));
				Assert.AreEqual("Move the entire mount, with the 16-bit originals of its X-rays (2), to this patient?\r\n\r\nSample, Ben",moduleRig.Call("GetMoveQuestion","Sample, Ben",true,2));
			});
		}

		///<summary>An image dragged out of the list is a file in another program or folder afterwards, as with Export, and takes the same permission. Without it a message names the permission: a drag that just does nothing looks like a broken mouse.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void DraggingAnImageOut_NeedsImageExport_AsExportDoes() {
			List<string> listMessages=WindowRig.Run(() => {
				WpfControls.UI.ImageSelector imageSelector=new WpfControls.UI.ImageSelector();
				FieldInfo fieldInfo=typeof(WpfControls.UI.ImageSelector).GetField("_nodeObjTagSelected",FLAGS)!;
				object nodeObjTag=System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(fieldInfo.FieldType);
				fieldInfo.FieldType.GetField("DateCreated")!.SetValue(nodeObjTag,new DateTime(2026,1,5));
				fieldInfo.SetValue(imageSelector,nodeObjTag);
				bool IsAllowed() => (bool)typeof(WpfControls.UI.ImageSelector).GetMethod("IsDragOutAllowed",FLAGS)!.Invoke(imageSelector,null)!;
				Assert.IsFalse(IsAllowed());
				Allow(EnumPermType.ImageExport);
				Assert.IsTrue(IsAllowed());
			});
			Assert.HasCount(1,listMessages,"Once for the drag that is refused, never for the one that is allowed. "+string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],GroupPermissions.GetDesc(EnumPermType.ImageExport));
		}

		#region Scans
		///<summary>The scanner's window stood open, somebody chose the next patient, and the page went into that one's images.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void AScan_IsThePatientsForWhomItWasStarted() {
			List<(long patNum,long defNum,ImageType imageType)> listSaved=new List<(long,long,ImageType)>();
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig();
				Func<Bitmap,long,ImageType,Patient,Document> func=(bitmap,defNum,imageType,patient) => {
					listSaved.Add((patient.PatNum,defNum,imageType));
					return new Document { DocNum=5,PatNum=patient.PatNum };
				};
				WindowRig.Set(moduleRig.Module,"_funcScanSavePage",func);
				Patient patient=WindowRig.Get<Patient>(moduleRig.Module,"_patient");
				moduleRig.Choose(PATNUM_BEN);
				using Bitmap bitmap=new Bitmap(20,20);
				Assert.AreEqual(PATNUM_ANNA,((Document)moduleRig.Call("SaveScan",bitmap,ImageType.Document,patient,7L)!).PatNum);
				Assert.AreEqual(false,moduleRig.Call("IsScanShown",patient));
				moduleRig.Choose(PATNUM_ANNA);
				Assert.AreEqual(true,moduleRig.Call("IsScanShown",patient));
			});
			Assert.AreEqual((PATNUM_ANNA,7L,ImageType.Document),listSaved.Single());
			Assert.HasCount(1,listMessages,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"Sample, Anna");
		}

		///<summary>A page that could not be saved was only on the clipboard, until the next copy.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void AScannedPageThatCannotBeSaved_IsKeptInAFile() {
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig();
				Func<Bitmap,long,ImageType,Patient,Document> func=(bitmap,defNum,imageType,patient) => throw new ApplicationException("No, thank you.");
				WindowRig.Set(moduleRig.Module,"_funcScanSavePage",func);
				using Bitmap bitmap=new Bitmap(20,30);
				Assert.IsNull(moduleRig.Call("SaveScan",bitmap,ImageType.Document,MakePatient(PATNUM_ANNA),7L));
			});
			Assert.HasCount(1,listMessages,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"No, thank you.");
			StringAssert.Contains(listMessages[0],"Sample, Anna");
			string path=Regex.Match(listMessages[0],@"[A-Za-z]:\\[^\r\n|\[]+\.png").Value;
			Assert.IsTrue(File.Exists(path),listMessages[0]);
			using(Image image=Image.FromFile(path)) {
				Assert.AreEqual(new Size(20,30),image.Size);
			}
			File.Delete(path);
		}

		///<summary>While the next patient is on the way there is nobody to scan for.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void WithoutAPatient_NoScanBegins() {
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig();
				typeof(ControlImages).GetField("_patient",FLAGS)!.SetValue(moduleRig.Module,null);
				Assert.AreEqual(false,moduleRig.Call("TryBeginScan",null,0L));
			});
			Assert.HasCount(0,listMessages,string.Join(" | ",listMessages));
		}
		#endregion Scans
	}
}
