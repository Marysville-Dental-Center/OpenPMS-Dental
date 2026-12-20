// CHART-PATNUM (docs/specs/patient-number-shown.md; owner, 2026-12-19): the patient number shown where the chart number was, and a claim's
// number under it in the Account module with the payment numbers' setting. The database parts here; the windows' texts are checked in their
// source (the tests never open the program's windows) and drawn in the gallery.
// Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Data;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace BACCTTests {
	[TestClass]
	public class PatientNumberShownDbTests {
		private bool _isShowPaymentNumsBefore;

		[TestInitialize]
		public void TestInitialize() {
			TestDbAssembly.ConnectOrSkip();
			_isShowPaymentNumsBefore=PrefC.GetBool(PrefName.AccountShowPaymentNums);
		}

		[TestCleanup]
		public void TestCleanup() {
			if(TestDbAssembly.SkipReason!=null) {
				return;
			}
			Prefs.UpdateBool(PrefName.AccountShowPaymentNums,_isShowPaymentNumsBefore);
		}

		private static Patient CreatePatientWithChartNumber(string lName) {
			Patient patient=SalesTaxData.CreatePatient(lName);
			Patient patientOld=patient.Copy();
			patient.ChartNumber="A100";
			OpenPmsDentalBusiness.Crud.PatientCrud.Update(patient,patientOld);
			return patient;
		}

		private static Claim InsertClaim(Patient patient) {
			(InsPlan insPlan,InsSub insSub,PatPlan _)=SalesTaxData.AddInsurance(patient);
			Procedure procedure=SalesTaxData.CreateProc(patient,SalesTaxData.CODE_PLAIN,100,ProcStat.C,DateTime.Today.AddDays(-3));
			Claim claim=new Claim {
				PatNum=patient.PatNum,PlanNum=insPlan.PlanNum,InsSubNum=insSub.InsSubNum,PatRelat=Relat.Self,ClaimType="P",ClaimStatus="S",
				DateService=procedure.ProcDate,DateSent=procedure.ProcDate,ProvTreat=procedure.ProvNum,ProvBill=procedure.ProvNum,ClaimFee=100,
			};
			Claims.Insert(claim);
			ClaimProcs.Insert(new ClaimProc {
				ClaimNum=claim.ClaimNum,ProcNum=procedure.ProcNum,PatNum=patient.PatNum,PlanNum=insPlan.PlanNum,InsSubNum=insSub.InsSubNum,
				ProvNum=procedure.ProvNum,Status=ClaimProcStatus.NotReceived,FeeBilled=100,InsPayEst=80,AllowedOverride=-1,CopayAmt=-1,PaidOtherIns=-1,
				ProcDate=procedure.ProcDate,DateCP=procedure.ProcDate,LineNumber=1,
			});
			return claim;
		}

		private static DataRow GetClaimRow(long patNum,long claimNum) {
			DataTable tableAccount=AccountModules.GetAll(patNum,DateTime.MinValue,DateTime.Today.AddDays(1),false,false,false,false,false,false)
				.DataSetMain.Tables["account"];
			return tableAccount.Rows.OfType<DataRow>().Single(x => x["ClaimNum"].ToString()==claimNum.ToString()
				&& (x["ProcNum"].ToString()=="0" || x["ProcNum"].ToString()=="") && x["ClaimPaymentNum"].ToString()=="0");
		}

		[TestMethod]
		public void Account_ClaimRow_ShowsTheClaimNumber_WithThePaymentNumbersSetting() {
			Patient patient=CreatePatientWithChartNumber("Claimnumber");
			Claim claim=InsertClaim(patient);
			Prefs.UpdateBool(PrefName.AccountShowPaymentNums,true);
			string description=GetClaimRow(patient.PatNum,claim.ClaimNum)["description"].ToString();
			StringAssert.Contains(description,"\r\nClaim Number: "+claim.ClaimNum,"Under the claim, as a payment's number under the payment.");
			Prefs.UpdateBool(PrefName.AccountShowPaymentNums,false);
			description=GetClaimRow(patient.PatNum,claim.ClaimNum)["description"].ToString();
			Assert.IsFalse(description.Contains("Claim Number:"),"Off, as the payment numbers: "+description);
		}

		[TestMethod]
		public void Appointments_ChartNumberElements_ShowThePatientNumber() {
			Patient patient=CreatePatientWithChartNumber("Apptnumber");
			Appointment appointment=new Appointment {
				PatNum=patient.PatNum,AptStatus=ApptStatus.Scheduled,AptDateTime=DateTime.Today.AddDays(7).AddHours(9),Pattern="//XX//",
				ProvNum=patient.PriProv,Op=0,IsNewPatient=true,
			};
			Appointments.Insert(appointment);
			DataTable table=Appointments.GetPeriodApptsTable(appointment.AptDateTime.Date,appointment.AptDateTime.Date,appointment.AptNum,false);
			DataRow dataRow=table.Rows.OfType<DataRow>().Single(x => x["AptNum"].ToString()==appointment.AptNum.ToString());
			Assert.AreEqual(patient.PatNum.ToString(),dataRow["chartNumber"].ToString(),"The ChartNumber element shows the patient number.");
			StringAssert.StartsWith(dataRow["chartNumAndName"].ToString(),"NP-"+patient.PatNum+" ","ChartNumAndName: the patient number, then the name.");
			Assert.IsFalse(dataRow["chartNumAndName"].ToString().Contains("A100"),"Never the chart number.");
		}

		[TestMethod]
		public void Source_EveryPlaceShowsThePatientNumber() {
			string titleBar=ReadSource("OpenPmsDental","Logic","PatientL.cs");
			Assert.IsFalse(titleBar.Contains("\" - \"+patient.ChartNumber") || titleBar.Contains("\" - \"+_patientSelected.ChartNumber"),
				"The title bar never shows the chart number.");
			string printHeading=ReadSource("OpenPmsDental","Main Modules","ControlChart.cs");
			StringAssert.Contains(printHeading,"text=Pd.Patient.GetNameFL()+\" - \"+Pd.Patient.PatNum.ToString();");
			string labels=ReadSource("OpenPmsDental","Main Modules","FormOpenDental.cs");
			Assert.IsFalse(labels.Contains("\"Name, ChartNumber\""),"The label menu offers Name, PatNum, not the chart number.");
			string family=ReadSource("OpenPmsDental","Main Modules","ControlFamily.cs").Replace("\r\n","\n");
			int indexFirstRow=family.IndexOf("row.Cells.Add(Lan.g(\"TablePatient\",\"Patient Num\"));\n\t\t\trow.Cells.Add(_patient.PatNum.ToString());\n\t\t\trow.Bold=true;");
			int indexLoop=family.IndexOf("for(int f=0;f<listDisplayFields.Count;f++) {",Math.Max(0,indexFirstRow));
			Assert.IsTrue(indexFirstRow>0 && indexLoop>indexFirstRow,"Family's Patient Information: the patient number first, in bold, before the display fields.");
			StringAssert.Contains(family,"if(displayField.InternalName==\"Chart Num\") {\n\t\t\t\t\tcontinue;","Never a second time.");
			foreach(string[] arrayParts in new[] { new[] { "OpenPmsDental","Forms Reports","FormRpStatement.cs" },
				new[] { "OpenPmsDentalBusiness","SheetFramework","SheetFiller.cs" } })
			{
				string statement=ReadSource(arrayParts);
				Assert.IsFalse(statement.Contains("Guar.ChartNumber"),"A printed statement's account number is the patient number: "+arrayParts.Last());
			}
			string camera=ReadSource("OpenPmsDental","User Controls","ControlCameraSession.cs");
			Assert.IsFalse(camera.Contains("_patient.ChartNumber"),"The camera bar shows the patient number.");
			StringAssert.Contains(ReadSource("OpenPmsDental","User Controls","Preferences","UserControlAccountGeneral.Designer.cs"),
				"\"Show payment and claim numbers\"");
			StringAssert.Contains(ReadSource("OpenPmsDental","User Controls","Preferences","UserControlManageBillingStatements.Designer.cs"),
				"\"E-statement account numbers\"");
		}

		private static string ReadSource(params string[] arrayParts) {
			return File.ReadAllText(TestDb.FindRepoFile(Path.Combine(arrayParts)));
		}
	}
}
