// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using ImagingDeviceManager.Capture;
using ImagingDeviceManager.Journal;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ImagingDeviceManager.Tests {
	///<summary>BUGS-IMAGES 25: CaptureQuarantine.Keep, an X-ray of the plain Mount/Acquire loop whose save failed: listed among the unassigned
	///captures with its patient and slot, its pixels unchanged. Temp folders only.</summary>
	[TestClass]
	public class CaptureQuarantineKeepTests {
		private static readonly DateTime _now=new DateTime(2026,12,22,9,5,0);
		private string _folder;
		private Bitmap _bitmap;

		[TestInitialize]
		public void Setup() {
			_folder=Path.Combine(Path.GetTempPath(),"CaptureQuarantineKeep_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(_folder);
			_bitmap=new Bitmap(7,5);
		}

		[TestCleanup]
		public void Cleanup() {
			_bitmap.Dispose();
			Directory.Delete(_folder,true);
		}

		private CaptureFileEntry Keep(Bitmap bitmap,CaptureUnsaved captureUnsaved) {
			string error;
			string path=CaptureQuarantine.Keep(CaptureFolders.CreateForFolder(_folder),bitmap,captureUnsaved,_now,out error);
			Assert.IsNotNull(path,error);
			return CaptureFileStore.CreateForFolder(_folder,() => _now).ListQuarantine().Single(x => x.ImagePath==path);
		}

		[TestMethod]
		public void Keep_ASlotsImage_ReadsBackAsItWas_WithItsTarget() {
			Bitmap bitmap=_bitmap;
			for(int y=0;y<5;y++) {
				for(int x=0;x<7;x++) {
					bitmap.SetPixel(x,y,Color.FromArgb(x*30,y*40,x+y));
				}
			}
			CaptureFileEntry entry=Keep(bitmap,new CaptureUnsaved { PatNum=42,PatientName="Doe, Jane",MountNum=50,MountItemNum=103,SlotItemOrder=3,ToothNumbers="2,3",
				Slot="Slot 3 (teeth 2,3)",DocCategory=12,ImagingDeviceNum=9,Source="Example Sensor DS",Reason="The network path was not found." });
			Assert.AreEqual(42,entry.PatNum);
			Assert.IsFalse(entry.IsPatientUnknown,"So Assign is offered.");
			Assert.AreEqual("Doe, Jane",entry.PatientName);
			Assert.AreEqual(50,entry.MountNum);
			Assert.AreEqual(103,entry.MountItemNum);
			Assert.IsTrue(entry.IsSlotKnown);
			Assert.AreEqual("2,3",entry.ToothNumbers);
			Assert.AreEqual(12,entry.DocCategory);
			Assert.AreEqual(9,entry.ImagingDeviceNum);
			StringAssert.Contains(entry.Reason,"The network path was not found.");
			string error;
			AcquiredImage image=CaptureFileStore.CreateForFolder(_folder,() => _now).ReadImage(entry,out error);
			Assert.IsNotNull(image,error);
			Assert.AreEqual(7,image.Width);
			Assert.AreEqual(5,image.Height);
			using(Bitmap bitmapKept=new Bitmap(entry.ImagePath)) {
				for(int y=0;y<5;y++) {
					for(int x=0;x<7;x++) {
						Assert.AreEqual(bitmap.GetPixel(x,y).ToArgb()&0xFFFFFF,bitmapKept.GetPixel(x,y).ToArgb()&0xFFFFFF);
					}
				}
			}
		}

		[TestMethod]
		public void Keep_AnExtraOfAFullMount_AndASingleImage() {
			Bitmap bitmap=_bitmap;
			CaptureFileEntry entryExtra=Keep(bitmap,new CaptureUnsaved { PatNum=42,MountNum=50,Slot="Unmounted" });
			Assert.IsFalse(entryExtra.IsSlotKnown,"No slot was left for it: it goes to the mount's unmounted area.");
			CaptureFileEntry entrySingle=Keep(bitmap,new CaptureUnsaved { PatNum=42,Slot="Single image" });
			Assert.AreEqual(0,entrySingle.MountNum);
			Assert.IsTrue(entrySingle.IsSlotKnown);
			Assert.AreEqual(2,CaptureFileStore.CreateForFolder(_folder,() => _now).ListQuarantine().Count);
			string error;
			Assert.IsNull(CaptureQuarantine.Keep(CaptureFolders.CreateForFolder(null),bitmap,new CaptureUnsaved { PatNum=42 },_now,out error));
			Assert.AreNotEqual("",error);
		}
	}
}
