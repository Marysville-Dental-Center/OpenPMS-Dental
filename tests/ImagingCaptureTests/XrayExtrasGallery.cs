// The gallery of extra X-rays in a layout (docs/specs/imaging-extra-xrays-in-layout.md): the capture session window once every slot of a
// four-slot layout has an image and two extras went to the unmounted bar, and once every slot that was not skipped has one, at 100% and 150%,
// drawn off screen as ImgDispGallery draws it. Opt-in: OPMS_XRAY_EXTRAS_GALLERY names the folder. No device, database or program.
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
	public class XrayExtrasGallery {
		[TestMethod]
		public void Gallery_XrayExtras_At100And150() {
			string folder=Environment.GetEnvironmentVariable("OPMS_XRAY_EXTRAS_GALLERY");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_XRAY_EXTRAS_GALLERY names the folder for the extra X-ray pictures.");
			}
			Directory.CreateDirectory(folder);
			ImgDispGallery.RunSta(() => {
				ImgDispGallery.AssertRendersWpf();
				foreach(float scale in new[] { 1f,1.5f }) {
					string suffix="-"+(int)Math.Round(scale*100)+".png";
					Draw(Path.Combine(folder,"xray-extras-full"+suffix),scale,isSkipped:false);
					Draw(Path.Combine(folder,"xray-extras-skipped"+suffix),scale,isSkipped:true);
				}
			});
		}

		///<summary>Four slots exposed (or slots 2, 3 and 4 with slot 1 skipped), then two extras; the sensor waits for the next one.</summary>
		private static void Draw(string path,float scale,bool isSkipped) {
			CaptureControllerHarness harness=new CaptureControllerHarness(countSlots:4);
			harness.Setup.Patient=new Patient { PatNum=CaptureControllerHarness.PatNum,FName="Ava",LName="Example",PriProv=3,
				Birthdate=new DateTime(1984,3,14),Gender=PatientGender.Female };
			Providers.FillCacheFromTable(OpenPmsDentalBusiness.Crud.ProviderCrud.ListToTable(new List<Provider> {
				new Provider { ProvNum=3,Abbr="DOC",FName="Robin",LName="Sample",ItemOrder=0 },
				new Provider { ProvNum=4,Abbr="HYG",FName="Casey",LName="Demo",ItemOrder=1,IsSecondary=true },
			}));
			harness.Setup.ProvNumDefault=3;
			int countSlotImages=4;
			if(isSkipped) {
				harness.BeginArmed();
				harness.Execute(CaptureSessionAction.Skip);//slot 1, before the first enable
				harness.Start();
				countSlotImages=3;
			}
			else {
				harness.Started();
			}
			for(int i=0;i<countSlotImages+2;i++) {
				HowToCaptureScreenshots.ExposeTooth(harness,i);
			}
			harness.Status(TwainCaptureState.WaitingForImage);
			Assert.AreEqual(2,harness.Controller.CountExtras);
			ImgDispGallery.Render(new FrmCaptureSession(harness.Controller),path,scale,() => harness.Dispatcher.RunPending(),isLoadRaised:true);
		}
	}
}
