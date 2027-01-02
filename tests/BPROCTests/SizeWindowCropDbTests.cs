// The two Size windows of the Imaging module turn no image whose crop is off the center, in one direction or in both (ImageTools.IsCropOffCenter), as the toolbar's Rotate. The windows, never shown, on
// a scratch database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class SizeWindowCropDbTests {
		private Patient _patient=new Patient();

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			PrefT.UpdateInt(PrefName.AtoZfolderUsed,(int)DataStorageType.InDatabase);
			_patient=PatientT.CreatePatient(suffix:"SizeCrop",lName:"Sample",fName:"Jane");
		}

		[TestCleanup]
		public void TestCleanup() {
			PrefT.RevertPrefChanges();
		}

		private Document NewImage(int cropX,int cropY,int cropW) {
			using Bitmap bitmap=new Bitmap(100,80);
			using MemoryStream memoryStream=new MemoryStream();
			bitmap.Save(memoryStream,ImageFormat.Png);
			Document document=ImageStore.Import(memoryStream.ToArray(),Defs.GetFirstForCategory(DefCat.ImageCats,true).DefNum,ImageType.Photo,_patient,"image/png",".png");
			Document documentOld=document.Copy();
			document.CropX=cropX;
			document.CropY=cropY;
			document.CropW=cropW;
			document.CropH=cropW;
			Documents.Update(document,documentOld);
			return Documents.GetByNum(document.DocNum);
		}

		///<summary>Types the degrees and saves. Returns the messages shown.</summary>
		private static List<string> Turn(Document document,bool isMount,string degrees) {
			return WindowRig.Run(() => {
				FrmODBase frm=isMount ? (FrmODBase)new FrmDocumentSizeMount { DocumentCur=document,SizeRaw=new Size(100,80),SizeMount=new Size(50,40) }
					: new FrmDocumentSize { DocumentCur=document,SizeRaw=new Size(100,80) };
				string name=isMount ? "FrmDocumentSizeMount_Load" : "FrmDocumentSize_Load";
				WindowRig.Call(frm,name);
				WindowRig.Get<WpfControls.UI.TextBox>(frm,"textDegreesRotated").Text=degrees;
				WindowRig.Call(frm,"butSave_Click");
			});
		}

		[TestMethod]
		public void ACropOffTheCenter_InEitherDirection_IsNotTurned() {
			foreach(bool isMount in new[] { false,true }) {
				foreach((int x,int y) in new[] { (5,0),(0,-5),(5,5) }) {
					string what=(isMount ? "in a mount" : "alone")+", crop at "+x+","+y;
					Document document=NewImage(x,y,40);
					List<string> listMessages=Turn(document,isMount,"90");
					Assert.AreEqual(1,listMessages.Count,what+": "+string.Join(" | ",listMessages));
					StringAssert.Contains(listMessages.Single(),"Remove crop before",what);
					Document documentDb=Documents.GetByNum(document.DocNum);
					Assert.AreEqual((0f,x,y,40),(documentDb.DegreesRotated,documentDb.CropX,documentDb.CropY,documentDb.CropW),what);
				}
			}
		}

		[TestMethod]
		public void ACropAtTheCenter_OrNone_IsTurned() {
			foreach(bool isMount in new[] { false,true }) {
				foreach(int cropW in new[] { 0,40 }) {
					Document document=NewImage(0,0,cropW);
					Assert.AreEqual(0,Turn(document,isMount,"90").Count);
					Assert.AreEqual(90f,Documents.GetByNum(document.DocNum).DegreesRotated,isMount+" "+cropW);
				}
			}
		}
	}
}
