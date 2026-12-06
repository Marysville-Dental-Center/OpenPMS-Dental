// UNIQUE-EMAIL (docs/specs/unique-patient-email.md; owner, 2026-12-05): the gallery the owner reviews. Built as the other galleries build windows
// (WindowBuilder: the designer's controls, no database), filled with synthetic patients (example.com) and drawn at 100% and 150%:
// - Edit Patient: the e-mail and phone box, before ("Same for entire family", which copied the e-mail too) and after ("Phones same for entire
//   family"). The before is the after with the box's two designer values set back (its text and width): nothing else changed.
// - Patients Sharing an E-mail Address (new): as the update shows it, and as the report shows it.
// - Reports > Standard: the Lists, before (Supply Usage the program's only entry) and after (the new report in its alphabetical place).
// - Setup > Preferences > Family: the Add Family e-mail setting, before (available) and after (shown unavailable).
// Opt-in: OPMS_UNIQUE_EMAIL_GALLERY names the folder. Files ue-<window>-<state>-<100|150>.png. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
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
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class UniqueEmailGallery {
		public const string VARIABLE_FOLDER="OPMS_UNIQUE_EMAIL_GALLERY";

		///<summary>Open Dental's own Lists of Reports > Standard, in their order (the displayreport rows of a new database).</summary>
		private static readonly string[] _arrayListsOd={ "Active Patients","Appointments","Birthdays","Broken Appointments","Insurance Plans",
			"New Patients","Patients - Raw","Patient Notes","Prescriptions","Procedure Codes - Fee Schedules","Referrals - Raw","Referral Analysis",
			"Referred Proc Tracking","Treatment Finder","Web Sched Appointments","Discount Plans","Hidden Payment Splits","ERAs Automatically Processed",
			"Insurance Pending Supplementals" };

		[TestMethod]
		public void Gallery_UniqueEmail_BeforeAndAfter() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the UNIQUE-EMAIL gallery.");
			}
			Directory.CreateDirectory(folder);
			List<string> listFailed=new List<string>();
			int countPictures=0;
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				FitGallery.SetGalleryFont("program");
				List<ScanType> listScanTypes=WindowBuilder.GetScanTypes();
				(string window,string state)[] arrayDraws={
					("OpenPmsDental.FormPatientEdit","before"),("OpenPmsDental.FormPatientEdit","after"),
					("OpenPmsDental.FormPatientEmailShared","upgrade"),("OpenPmsDental.FormPatientEmailShared","report"),
					("OpenPmsDental.FormReportsMore","before"),("OpenPmsDental.FormReportsMore","after"),
					("OpenPmsDental.UserControlFamilyGeneral","before"),("OpenPmsDental.UserControlFamilyGeneral","after"),
				};
				foreach(float scale in new[] { 1f,1.5f }) {
					foreach((string window,string state) in arrayDraws) {
						try {
							Draw(listScanTypes,window,state,scale,folder);
							countPictures++;
						}
						catch(Exception ex) {
							listFailed.Add(window+" "+state+" "+scale+": "+ex.GetType().Name+": "+ex.Message);
							File.AppendAllText(Path.Combine(folder,"gallery-failed-detail.txt"),window+" "+state+" "+scale+Environment.NewLine+ex+Environment.NewLine);
						}
					}
				}
			},TimeSpan.FromMinutes(10));
			File.WriteAllLines(Path.Combine(folder,"gallery-failed.txt"),listFailed);
			Assert.AreEqual(16,countPictures,"Not every picture was made: "+string.Join("; ",listFailed));
		}

		private static void Draw(List<ScanType> listScanTypes,string window,string state,float scale,string folder) {
			ScanType scanType=listScanTypes.FirstOrDefault(x => x.WindowKey==window);
			if(scanType==null) {
				throw new InvalidOperationException("not a scanned type");
			}
			string name=window.Substring(window.LastIndexOf('.')+1);
			using BuiltWindow builtWindow=WindowBuilder.Build(scanType);
			Control root=builtWindow.Root;
			if(root is FormODBase formODBase && formODBase.PanelClient!=null) {
				root=formODBase.PanelClient;
			}
			if(scale!=1f) {
				builtWindow.LayOutAt(scale);
			}
			FitGallery.SettleAfterHandles(builtWindow);
			if(scale!=1f) {
				GridStyleGallery.ScaleFontsAsWindowsDoes(root,scale);
			}
			DesignSheetWindows.CreateHandles(root);
			Fill(window,state,root,scale);
			using Bitmap bitmap=DesignSheetWindows.Capture(root,Rectangle.Empty);
			bitmap.Save(Path.Combine(folder,"ue-"+name+"-"+state+"-"+(int)Math.Round(scale*100)+".png"),ImageFormat.Png);
		}

		private static void Fill(string window,string state,Control root,float scale) {
			switch(window) {
				case "OpenPmsDental.FormPatientEdit":
					Find(root,"textLName").Text="Example";
					Find(root,"textFName").Text="Jane";
					Find(root,"textWirelessPhone").Text="(555)555-0188";
					Find(root,"textWkPhone").Text="(555)555-0147";
					Find(root,"textEmail").Text="jane@example.com";
					if(state=="before") {
						Control checkEmailPhoneSame=Find(root,"checkEmailPhoneSame");
						checkEmailPhoneSame.Text="Same for entire family";
						checkEmailPhoneSame.Width=(int)Math.Round(142*scale);
					}
					break;
				case "OpenPmsDental.FormPatientEmailShared":
					List<PatientEmailShared> listShared=new List<PatientEmailShared> {
						Shared("jane@example.com",1201,"Example","Jane",PatientStatus.Patient,new DateTime(1980,4,12)),
						Shared("jane@example.com",1202,"Example","John",PatientStatus.Patient,new DateTime(1978,9,3)),
						Shared("jane@example.com",1203,"Example","Jamie",PatientStatus.Inactive,new DateTime(2012,1,30)),
						Shared("sam.sample@example.com",1410,"Sample","Sam",PatientStatus.Patient,new DateTime(1990,6,21)),
						Shared("Sam.Sample@example.com",1588,"Sample","Samuel",PatientStatus.Prospective,new DateTime(1990,6,21)),
					};
					listShared[4].GroupEmail="sam.sample@example.com";
					Find(root,"labelIntro").Text=PatientEmailSharedText.GetIntro(state=="upgrade",PatientEmailRule.Group(listShared).Count,listShared.Count);
					GridOD gridOD=(GridOD)Find(root,"gridMain");
					gridOD.BeginUpdate();
					gridOD.Columns.Clear();
					gridOD.Columns.Add(new GridColumn("E-mail Address",220){ IsWidthDynamic=true });
					gridOD.Columns.Add(new GridColumn("PatNum",70,HorizontalAlignment.Right));
					gridOD.Columns.Add(new GridColumn("Last Name",130));
					gridOD.Columns.Add(new GridColumn("First Name",110));
					gridOD.Columns.Add(new GridColumn("Status",80));
					gridOD.Columns.Add(new GridColumn("Birthdate",80,HorizontalAlignment.Center));
					gridOD.ListGridRows.Clear();
					foreach(PatientEmailShared patientEmailShared in listShared) {
						gridOD.ListGridRows.Add(new GridRow(patientEmailShared.Email,patientEmailShared.PatNum.ToString(),patientEmailShared.LName,
							patientEmailShared.FName,patientEmailShared.PatStatus.ToString(),patientEmailShared.Birthdate.ToString("MM/dd/yyyy")));
					}
					gridOD.EndUpdate();
					break;
				case "OpenPmsDental.FormReportsMore":
					OpenPmsDental.UI.ListBox listLists=(OpenPmsDental.UI.ListBox)Find(root,"listLists");
					List<string> listEntries=state=="before" ? new List<string> { ForkStandardReports.SupplyUsage } : ForkStandardReports.ListListsEntries.ToList();
					foreach(int code in ForkStandardReports.MergeOrder(_arrayListsOd,listEntries)) {
						listLists.Items.Add(code<0 ? listEntries[~code] : _arrayListsOd[code]);
					}
					break;
				case "OpenPmsDental.UserControlFamilyGeneral":
					Find(root,"checkAutoFillPatEmail").Enabled=state=="before";
					break;
			}
		}

		private static PatientEmailShared Shared(string email,long patNum,string lName,string fName,PatientStatus patientStatus,DateTime birthdate) {
			return new PatientEmailShared { GroupEmail=email,Email=email,PatNum=patNum,LName=lName,FName=fName,PatStatus=patientStatus,Birthdate=birthdate };
		}

		private static Control Find(Control root,string name) {
			return ClickToCallGallery.FindByName(root,name)??throw new InvalidOperationException(name+" not found");
		}
	}
}
