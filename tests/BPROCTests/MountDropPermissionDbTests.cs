// Files dropped on a mount that is open in the Imaging module are an import like the others: they need Image Create. The display itself, never shown, on a scratch database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class MountDropPermissionDbTests {
		private Patient _patient=new Patient();
		private Userod? _userodBefore;

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			_userodBefore=Security.CurUser;
			_patient=PatientT.CreatePatient(suffix:"Drop",lName:"Sample",fName:"Jane");
		}

		[TestCleanup]
		public void TestCleanup() {
			Security.CurUser=_userodBefore;
			PrefT.RevertPrefChanges();
		}

		[TestMethod]
		public void FilesDroppedOnAMount_NeedImageCreate() {
			PrefT.UpdateInt(PrefName.AtoZfolderUsed,(int)DataStorageType.InDatabase);
			Mount mount=new Mount { PatNum=_patient.PatNum,DocCategory=Defs.GetFirstForCategory(DefCat.ImageCats,true).DefNum,DateCreated=DateTime.Now,Description="Two",Note="",Width=320,Height=200,
				ColorBack=Color.Black,ColorFore=Color.White,ColorTextBack=Color.Black };
			mount.MountNum=Mounts.Insert(mount);
			for(int i=0;i<2;i++) {
				MountItems.Insert(new MountItem { MountNum=mount.MountNum,ItemOrder=i+1,Xpos=160*i,Ypos=10,Width=150,Height=150,ToothNumbers="",TextShowing="" });
			}
			string folder=Path.Combine(Path.GetTempPath(),"opms-drop-"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(folder);
			try {
				string file=Path.Combine(folder,"synthetic.png");
				using(Bitmap bitmap=new Bitmap(60,40)) {
					bitmap.Save(file,ImageFormat.Png);
				}
				LogInWith(EnumPermType.ImagingModule,EnumPermType.ImageEdit);
				List<string> listMessages=Drop(mount,file);
				Assert.AreEqual(0,CountDocuments(),"Nothing was imported.");
				StringAssert.Contains(listMessages.Single(),"Image Create");
				LogInWith(EnumPermType.ImagingModule,EnumPermType.ImageCreate);
				listMessages=Drop(mount,file);
				Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
				Assert.AreEqual(1,CountDocuments());
			}
			finally {
				Directory.Delete(folder,recursive:true);
			}
		}

		private int CountDocuments() {
			return Documents.GetAllWithPat(_patient.PatNum).Length;
		}

		private static void LogInWith(params EnumPermType[] arrayPermTypes) {
			long userGroupNum=UserGroupT.CreateUserGroup("Drop test group "+Guid.NewGuid().ToString("N").Substring(0,8));
			foreach(EnumPermType permType in arrayPermTypes) {
				GroupPermissions.Insert(new GroupPermission { UserGroupNum=userGroupNum,PermType=permType,NewerDate=DateTime.MinValue });
			}
			GroupPermissions.RefreshCache();
			Security.CurUser=UserodT.CreateUser(userGroupNumbers:new List<long> { userGroupNum });
		}

		private List<string> Drop(Mount mount,string file) {
			return WindowRig.Run(() => {
				using Form form=new Form { Size=new Size(700,600) };
				ControlImageDisplay controlImageDisplay=new ControlImageDisplay { PatientCur=_patient,Size=new Size(600,500) };
				form.Controls.Add(controlImageDisplay);
				Assert.AreNotEqual(IntPtr.Zero,form.Handle);
				controlImageDisplay.CreateControl();
				controlImageDisplay.SelectTreeNode2(new NodeTypeAndKey(EnumImageNodeType.Mount,mount.MountNum));
				WindowRig.WaitForPictures(controlImageDisplay);
				Assert.IsTrue(controlImageDisplay.IsMountShowing());
				DragEventArgs dragEventArgs=new DragEventArgs(new DataObject(DataFormats.FileDrop,new[] { file }),0,0,0,DragDropEffects.Copy,DragDropEffects.Copy);
				WindowRig.CallThis(controlImageDisplay,"panelMain_DragDrop",controlImageDisplay,dragEventArgs);
			});
		}
	}
}
