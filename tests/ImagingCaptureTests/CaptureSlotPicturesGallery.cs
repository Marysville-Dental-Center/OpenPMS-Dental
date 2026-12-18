// The gallery of the X-ray in its slot while capturing (docs/specs/capture-slot-pictures.md, IMG-SLOTPIC): the capture session window with two
// of four slots taken, with the four taken and the sensor ready for an extra, with two extras, and an eighteen-slot layout half taken, at 100% and
// 150%, drawn off screen as ImgDispGallery draws it. It uses only what the window had before the change, so the same test draws the before
// pictures from the previous build. Opt-in: OPMS_SLOTPIC_GALLERY names the folder. No device, database or program.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using ImagingCapture.Session;
using ImagingCapture.UI;
using ImagingDeviceManager.Capture;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace ImagingCapture.Tests {
	[TestClass]
	public class CaptureSlotPicturesGallery {
		[TestMethod]
		public void Gallery_SlotPictures_At100And150() {
			string folder=Environment.GetEnvironmentVariable("OPMS_SLOTPIC_GALLERY");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_SLOTPIC_GALLERY names the folder for the slot picture gallery.");
			}
			Directory.CreateDirectory(folder);
			ImgDispGallery.RunSta(() => {
				ImgDispGallery.AssertRendersWpf();
				foreach(float scale in new[] { 1f,1.5f }) {
					string suffix="-"+(int)Math.Round(scale*100)+".png";
					Draw(Path.Combine(folder,"slotpic-two-of-four"+suffix),scale,countSlots:4,countExposed:2);
					Draw(Path.Combine(folder,"slotpic-full"+suffix),scale,countSlots:4,countExposed:4);
					Draw(Path.Combine(folder,"slotpic-two-extras"+suffix),scale,countSlots:4,countExposed:6);
					Draw(Path.Combine(folder,"slotpic-fmx"+suffix),scale,countSlots:18,countExposed:9);
				}
			});
		}

		///<summary>A session on a layout of countSlots slots, countExposed X-rays taken (those beyond the slots are extras); the sensor waits for
		///the next one.</summary>
		private static void Draw(string path,float scale,int countSlots,int countExposed) {
			CaptureControllerHarness harness=new CaptureControllerHarness(countSlots:countSlots);
			harness.Setup.Patient=new Patient { PatNum=CaptureControllerHarness.PatNum,FName="Ava",LName="Example",PriProv=3,
				Birthdate=new DateTime(1984,3,14),Gender=PatientGender.Female };
			Providers.FillCacheFromTable(OpenPmsDentalBusiness.Crud.ProviderCrud.ListToTable(new List<Provider> {
				new Provider { ProvNum=3,Abbr="DOC",FName="Robin",LName="Sample",ItemOrder=0 },
			}));
			harness.Setup.ProvNumDefault=3;
			harness.Started();
			for(int i=0;i<countExposed;i++) {
				HowToCaptureScreenshots.ExposeTooth(harness,i);
			}
			harness.Status(TwainCaptureState.WaitingForImage);
			ImgDispGallery.Render(new FrmCaptureSession(harness.Controller),path,scale,() => harness.Dispatcher.RunPending(),isLoadRaised:true);
		}
	}
}
