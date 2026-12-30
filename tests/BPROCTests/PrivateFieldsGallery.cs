// The pictures of PII-MASK (docs/specs/private-fields-on-screens.md): the windows that got View beside a masked birth date or Social Security number, at 100% and at 150% by the program's own
// zoom, for a user who may see them in a practice that masks them for everybody. The pictures from before are made with the windows' earlier sources.
// Opt-in: OPMS_PRIVATE_FIELDS_GALLERY names the folder of the pictures. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalTests;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class PrivateFieldsGallery {
		public const string VARIABLE_FOLDER="OPMS_PRIVATE_FIELDS_GALLERY";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		[TestMethod]
		[Timeout(300000)]
		public void WindowsWithView_At100And150() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER)??"";
			if(folder=="") {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the pictures.");
			}
			ProcDb.Begin();
			Directory.CreateDirectory(folder);
			Patient patient=Patients.GetPat(PatientT.CreatePatient(lName:"Sample",fName:"Jane",birthDate:new DateTime(1984,3,17)).PatNum);
			Patient patientOld=patient.Copy();
			patient.SSN="000451234";
			Patients.Update(patient,patientOld);
			Carrier carrier=CarrierT.CreateCarrier("Sample Dental Plan");
			InsPlan insPlan=InsPlanT.CreateInsPlan(carrier.CarrierNum);
			InsSub insSub=InsSubT.CreateInsSub(patient.PatNum,insPlan.PlanNum);
			PatPlan patPlan=PatPlanT.CreatePatPlan(1,patient.PatNum,insSub.InsSubNum);
			MedLab medLab=new MedLab { PatNum=patient.PatNum,DateTimeCollected=new DateTime(2026,12,1,9,0,0),DateTimeEntered=new DateTime(2026,12,1),DateTimeReported=new DateTime(2026,12,2,8,0,0) };
			foreach(FieldInfo fieldInfo in typeof(MedLab).GetFields()) {
				if(fieldInfo.FieldType==typeof(string) && fieldInfo.GetValue(medLab)==null) {
					fieldInfo.SetValue(medLab,"");
				}
			}
			medLab.MedLabNum=MedLabs.Insert(medLab);
			bool isDobMasked=PrefC.GetBool(PrefName.PatientDOBMasked);
			bool isSsnMasked=PrefC.GetBool(PrefName.PatientSSNMasked);
			Prefs.UpdateBool(PrefName.PatientDOBMasked,true);
			Prefs.UpdateBool(PrefName.PatientSSNMasked,true);
			Prefs.RefreshCache();
			try {
				using TestUser testUser=new TestUser(EnumPermType.PatientDOBView,EnumPermType.PatientSSNView,EnumPermType.ReferralAdd,EnumPermType.ReferralEdit,EnumPermType.Reports);
				foreach(int percent in new[] { 100,150 }) {
					string Name(string name) => Path.Combine(folder,name+"-"+percent+".png");
					WindowRig.Run(() => {
						using FormInsVerificationList formInsVerificationList=new FormInsVerificationList();
						Draw(formInsVerificationList,Name("1-insurance-verification-list"),percent,() => {
							InsVerifyGridObject insVerifyGridObject=new InsVerifyGridObject { InsVerifyPat=new InsVerify { PatPlanNum=patPlan.PatPlanNum,PatNum=patient.PatNum,Note="" } };
							WindowRig.Set(formInsVerificationList,"_insVerifyGridObjectRowSelected",insVerifyGridObject);
							typeof(FormInsVerificationList).GetMethod("FillDisplayInfo",FLAGS)!.Invoke(formInsVerificationList,new object[] { insVerifyGridObject });
						});
						using FormMedLabEdit formMedLabEdit=new FormMedLabEdit { PatCur=patient,ListMedLabs=new List<MedLab> { medLab } };
						Draw(formMedLabEdit,Name("2-medlab"),percent);
						using FormInfobutton formInfobutton=new FormInfobutton { PatientCur=patient.Copy() };
						Draw(formInfobutton,Name("3-infobutton"),percent,() => {
							foreach((string name,string text) in new[] { ("textProvName","Example Provider"),("textProvID",""),("textOrgName","Example Practice") }) {
								WindowRig.Get<Control>(formInfobutton,name).Text=text;
							}
						});
						using FormScreenEdit formScreenEdit=new FormScreenEdit { ScreenGroupCur=new ScreenGroup { Description="Sample school" },ScreenPatCur=new ScreenPat { PatNum=patient.PatNum },
							ScreenCur=new OpenPmsDentalBusiness.Screen { Birthdate=patient.Birthdate,Age=42,Comments="" } };
						Draw(formScreenEdit,Name("4-edit-screening"),percent);
						using FormCloneAdd formCloneAdd=new FormCloneAdd(patient);
						Draw(formCloneAdd,Name("5-add-clone"),percent);
						DrawReferral(patient.PatNum,Name("6-edit-referral"),percent);
					});
				}
			}
			finally {
				Prefs.UpdateBool(PrefName.PatientDOBMasked,isDobMasked);
				Prefs.UpdateBool(PrefName.PatientSSNMasked,isSsnMasked);
				Prefs.RefreshCache();
			}
			Assert.AreEqual(12,Directory.GetFiles(folder,"*.png").Length);
		}

		private static void Draw(FormODBase form,string path,int percent,Action? actionShown=null) {
			form.StartPosition=FormStartPosition.Manual;
			form.Location=new System.Drawing.Point(-8000,0);
			form.ShowInTaskbar=false;
			int zoomOld=ComputerPrefs.LocalComputer.Zoom;
			ComputerPrefs.LocalComputer.Zoom=percent;
			try {
				form.Show();
				System.Windows.Forms.Application.DoEvents();
				actionShown?.Invoke();
				System.Windows.Forms.Application.DoEvents();
				using Bitmap bitmap=new Bitmap(form.PanelClient.Width,form.PanelClient.Height);
				form.PanelClient.DrawToBitmap(bitmap,new Rectangle(System.Drawing.Point.Empty,form.PanelClient.Size));
				bitmap.Save(path,System.Drawing.Imaging.ImageFormat.Png);
				form.Close();
			}
			finally {
				ComputerPrefs.LocalComputer.Zoom=zoomOld;
			}
		}

		private static void DrawReferral(long patNum,string path,int percent) {
			FrmReferralEdit frmReferralEdit=new FrmReferralEdit(new Referral { PatNum=patNum }) { IsNew=true };
			frmReferralEdit.Show();
			Form formFrame=(Form)typeof(FrmODBase).GetField("_formFrame",FLAGS)!.GetValue(frmReferralEdit)!;
			formFrame.Location=new System.Drawing.Point(-10000,-10000);
			for(int i=0;i<20;i++) {
				System.Windows.Forms.Application.DoEvents();
				System.Threading.Thread.Sleep(30);
			}
			double scale=percent/100d;
			RenderTargetBitmap renderTargetBitmap=new RenderTargetBitmap((int)Math.Ceiling(frmReferralEdit.ActualWidth*scale),(int)Math.Ceiling(frmReferralEdit.ActualHeight*scale),96*scale,96*scale,
				PixelFormats.Pbgra32);
			renderTargetBitmap.Render(frmReferralEdit);
			PngBitmapEncoder pngBitmapEncoder=new PngBitmapEncoder();
			pngBitmapEncoder.Frames.Add(BitmapFrame.Create(renderTargetBitmap));
			using(FileStream fileStream=File.Create(path)) {
				pngBitmapEncoder.Save(fileStream);
			}
			formFrame.Close();
		}
	}
}
