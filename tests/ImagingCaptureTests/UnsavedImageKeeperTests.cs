// BUGS-IMAGES 25: a photo of the Video window and an X-ray of the plain Mount/Acquire loop whose save fails are kept on this computer, and filed
// later. A store that fails, a temporary folder, and the camera session's own filing; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using ImagingCapture.Photo;
using ImagingCapture.Save;
using ImagingDeviceManager.Capture;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace ImagingCapture.Tests {
	[TestClass]
	public class UnsavedImageKeeperTests {
		private string _folder;
		private Bitmap _bitmap;

		[TestInitialize]
		public void Init() {
			_folder=Path.Combine(Path.GetTempPath(),"opms-unsaved-"+Guid.NewGuid().ToString("N"));
			_bitmap=new Bitmap(16,12);
		}

		[TestCleanup]
		public void Cleanup() {
			_bitmap.Dispose();
			if(Directory.Exists(_folder)) {
				Directory.Delete(_folder,true);
			}
		}

		private static Document Fail() {
			throw new IOException("The network path was not found.");
		}

		private static PhotoUnsaved MakePhoto() {
			return new PhotoUnsaved { PatNum=7,PatientName="Test, Sensor",CategoryDefNum=12,DateTimeTaken=new DateTime(2026,12,22,9,5,0) };
		}

		[TestMethod]
		public void Photo_SavedAsBefore_WhenTheStoreWorks() {
			Document document=UnsavedImageKeeper.SavePhoto(_bitmap,() => new Document { DocNum=5 },() => throw new AssertFailedException("Not asked."),out string message,_folder);
			Assert.AreEqual(5,document.DocNum);
			Assert.AreEqual("",message);
			Assert.IsFalse(Directory.Exists(_folder),"Nothing is kept.");
		}

		[TestMethod]
		public void Photo_AStoreThatFails_KeepsIt_ForUnsavedPhotos() {
			Assert.IsNull(UnsavedImageKeeper.SavePhoto(_bitmap,Fail,MakePhoto,out string message,_folder));
			StringAssert.Contains(message,"The network path was not found.");
			StringAssert.Contains(message,"Unsaved photos");
			PhotoUnsaved photoUnsaved=PhotoQuarantine.List(_folder).Single();//what Camera, Unsaved photos lists and files
			Assert.AreEqual(7,photoUnsaved.PatNum);
			Assert.AreEqual(12,photoUnsaved.CategoryDefNum);
			Assert.AreEqual("The network path was not found.",photoUnsaved.Reason);
			using(Bitmap bitmapKept=new Bitmap(photoUnsaved.PathImage)) {
				Assert.AreEqual(new Size(16,12),bitmapKept.Size);
			}
		}

		[TestMethod]
		public void Photo_NotKeptEither_SaysSo() {
			File.WriteAllText(_folder,"a file where the folder should be");
			try {
				Assert.IsNull(UnsavedImageKeeper.SavePhoto(_bitmap,Fail,MakePhoto,out string message,_folder));
				StringAssert.Contains(message,"could not be kept on this computer either");
			}
			finally {
				File.Delete(_folder);
			}
		}

		[TestMethod]
		public void Xray_AStoreThatFails_KeepsIt_AndSaysWhere() {
			CaptureUnsaved captureUnsaved=new CaptureUnsaved { PatNum=7,MountNum=50,MountItemNum=103 };
			List<CaptureUnsaved> listKept=new List<CaptureUnsaved>();
			string Keep(Bitmap bitmapKept,CaptureUnsaved capture,out string error) {
				Assert.AreSame(_bitmap,bitmapKept);
				listKept.Add(capture);
				error="";
				return @"C:\kept.bmp";
			}
			Assert.AreEqual(5,UnsavedImageKeeper.SaveXray(_bitmap,() => new Document { DocNum=5 },() => captureUnsaved,out string message,Keep).DocNum);
			Assert.AreEqual("",message);
			Assert.AreEqual(0,listKept.Count,"Saved: nothing is kept.");
			Assert.IsNull(UnsavedImageKeeper.SaveXray(_bitmap,Fail,() => captureUnsaved,out message,Keep));
			Assert.AreEqual("The network path was not found.",listKept.Single().Reason);
			StringAssert.Contains(message,"Unassigned captures");
			string KeepFails(Bitmap bitmapKept,CaptureUnsaved capture,out string error) {
				error="disk full";
				return null;
			}
			Assert.IsNull(UnsavedImageKeeper.SaveXray(_bitmap,Fail,() => captureUnsaved,out message,KeepFails));
			StringAssert.Contains(message,"could not be kept in Unassigned captures either: disk full");
		}
	}
}
