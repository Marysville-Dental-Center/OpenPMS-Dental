// PRINT-LOG (docs/port-notes/PRINT-LOG.md): the lines of the audit trail for what was printed, kind by kind as the OpenPMS API's description of logPrinting has them: the same words
// in the database, and in the body only what the kind takes. Synthetic names and numbers.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using ForkMigrationTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace BPRINTTests {
	[TestClass]
	public class PrintedItemTests {
		///<summary>Kind, what it takes, its words.</summary>
		private const string KINDS=@"
Claim|ClaimNum|Claim from 1/5/2026 printed
MultipleClaims|ClaimNum|Multiple claims printed
CdaClaimForm|ClaimNum|CDA claim form printed
CcdDefaultForm|EtransNum|Default form printed
CcdEob|EtransNum|EOB form printed
CcdDentaideForm|EtransNum|Dentaide form printed
CcdClaimAcknowledgement|EtransNum|Claim acknowledgement form printed
CcdEmployerCertifiedForm|EtransNum|Employer certified form printed
CcdPredeterminationAcknowledgement|EtransNum|Predetermination acknowledgement form printed
CcdPredeterminationEob|EtransNum|Predetermination EOB form printed
CcdEligibility|EtransNum|Eligibility form printed
BenefitRequest|EtransNum|Electronic benefit request from 1/5/2026 printed
EtransMessage|EtransNum|Etrans message text from 1/5/2026 printed
EraProcedure|ProcNum|Printed 835 Procedure D2391 #30 O, 1/5/2026
Image|DocNum|Patient image Example from 1/5/2026 printed
ImagePdf|DocNum|Patient PDF Example from 1/5/2026 printed
Mount|MountNum|Patient mount Example from 1/5/2026 printed
AmendmentFile|EhrAmendmentNum|Patient image Example printed
TreatPlan|TreatPlanNum|Treatment plan Example from 1/5/2026 printed
SignedTreatPlan|TreatPlanNum|Signed treatment plan from 1/5/2026 printed
Statement|StatementNum|Statement from 1/5/2026 printed
PerioChart|PerioExamNum|Perio chart from 1/5/2026 printed
Sheet|SheetNum|Example sheet from 1/5/2026 printed
ProgressNotes|PatNum|Progress notes printed
OrthoChart|PatNum|Ortho chart printed
GraphicalPerioChart|PatNum|Graphical perio chart printed
MedicationList|PatNum|Medications printed
MedicalInformation|PatNum|Medications information printed
HospitalDayReport|PatNum|Day report for hospital printed
AppointmentCard|PatNum|Appointment reminder postcard printed
LetterMerge|PatNum,LetterMergeNum|Letter merge Example printed
PayPlanCredits|PatNum|Payment plan credits printed
PayPlanProduction|PatNum|Attached PayPlan Production printed
Receipt|PatNum|Receipt printed
GlobalPaymentsV1Receipt|PatNum|Global Payments V1 receipt printed
GlobalPaymentsV2Receipt|PatNum|Global Payments V2 receipt printed
XChargeReceipt|PatNum|X-Charge receipt printed
PayConnectReceipt|PatNum|PayConnect receipt printed
PaySimpleReceipt|PatNum|PaySimple receipt printed
TimeCard|EmployeeNum|Time card for Example,Pat printed
AccountHistory|AccountNum|Accounting transaction history for Example printed
Check|JournalEntryNum|Check #1001, $1,250.00, Example sheet from 1/5/2026 printed
SupplyOrder|SupplyOrderNum|Supplies order from 1/5/2026 printed
ClaimForm|ClaimFormNum|Claim form Example printed
SheetBatch|SheetDefNum|Batch of Example printed
DayView|Date|Daily appointment view for 1/5/2026 printed
Report|Report|Report printed Example
CustomReport|Name|Report printed Example
AppointmentConflicts||Operatory Merge - conflict appointment List printed.
AsapList||ASAP list printed
AuditTrail||Audit trail printed
BillingList||Billing list printed
BirthdayPostcards||Birthday report postcards printed
BlankClaim||Blank claim printed
Certifications||Certifications printed
ClaimHistory||Claim history list printed
CollectionsExcluded||TSI collections Excluded printed
CollectionsSent||TSI collections sent printed
CollectionsUnsent||TSI collections unsent printed
ConfirmationLabels||Confirmation list labels printed
ConfirmationList||Confirmation list printed
ConfirmationPostcards||Confirmation list postcards printed
DatabaseMaintenance||Database Maintenance log printed
EhrMeasures||Meaningful Use measures printed
EhrPatientList||Patient List Printed
EhrPatientList2014||Printed patient list from EHR
Eob||EOB printed
Equipment||Equipment list printed
IncompleteProcNotes||Incomplete Procedure Notes report printed
InsPayPlansPastDue||Past due insurance payment plans report printed
InsPlanFees||Check Insurance Plan Fees list printed
LabCases||Lab case list printed
LaserLabels||Laser labels printed
MaintenanceBoard||Maintenance board printed
MaintenanceHistory||Maintenance history printed
OutstandingInsClaims||Outstanding insurance report printed
PatientsSharingEmail||Patients sharing an e-mail address printed
PlannedTracker||Planned appointment tracker list printed
PrintScreen||Print screen printed
ReactivationLabels||Reactivation list labels printed
ReactivationList||Reactivation list printed
ReactivationPostcards||Reactivation list postcards printed
RecallLabels||Recall list labels printed
RecallList||Recall list printed
RecallPostcards||Recall list postcards printed
Reconcile||Reconcile list printed
RecurringCharges||CreditCard recurring charges list printed
ReferredProcedures||Referred procedure tracking list printed
ServiceDateView||Service date view printed
StaffSchedule||Staff schedule printed
SuppliesNeeded||Supplies needed list printed
SupplyList||Supplies list printed
SupplyUsage||Supply usage report printed
TimeCardGrid||Printed employee time card grid.
TimeCards||Employee time cards printed
TreatmentFinderLabels||Treatment finder labels printed
TreatmentFinderList||Treatment finder list printed
UnfinalizedInsPayments||Unfinalized Payment report printed
UnscheduledList||Unscheduled appointment list printed";
		private static readonly DateTime _date=new DateTime(2026,1,5,14,30,0);
		private CultureInfo _cultureInfo=CultureInfo.CurrentCulture;

		[TestInitialize]
		public void TestInitialize() {
			_cultureInfo=CultureInfo.CurrentCulture;
			CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo("en-US");
		}

		[TestCleanup]
		public void TestCleanup() {
			CultureInfo.CurrentCulture=_cultureInfo;
		}

		private static List<string[]> GetKinds() {
			return KINDS.Split('\n').Select(x => x.Trim()).Where(x => x!="").Select(x => x.Split('|')).ToList();
		}

		private static string GetName(PrintedKind printedKind) {
			switch(printedKind) {
				case PrintedKind.EraProcedure:
					return "D2391 #30 O, 1/5/2026";
				case PrintedKind.TimeCard:
					return "Example,Pat";
				case PrintedKind.Check:
					return "#1001, $1,250.00, Example";
				case PrintedKind.Report:
					return "Referral Analysis";
			}
			return "Example";
		}

		///<summary>With everything that a caller can know. What the kind does not take must not be sent.</summary>
		private static PrintedItem Make(PrintedKind printedKind) {
			switch(printedKind) {
				case PrintedKind.DayView:
					return PrintedItem.OfDay(_date);
				case PrintedKind.Report:
				case PrintedKind.CustomReport:
					return PrintedItem.OfReport(GetName(printedKind));
				case PrintedKind.AmendmentFile://its date is only for one without a description
					return PrintedItem.OfRecord(printedKind,12,34,name:"Example");
			}
			return PrintedItem.OfRecord(printedKind,12,34,_date,GetName(printedKind));
		}

		[TestMethod]
		public void EachKind_HasTheWordsAndTheBodyOfTheApi() {
			List<string[]> listKinds=GetKinds();
			CollectionAssert.AreEquivalent(Enum.GetNames<PrintedKind>(),listKinds.Select(x => x[0]).ToList(),"Every kind once.");
			List<string> listWrong=new List<string>();
			foreach(string[] arrayKind in listKinds) {
				PrintedItem printedItem=Make(Enum.Parse<PrintedKind>(arrayKind[0]));
				string wordsExpected=arrayKind[0]=="Report" ? "Report printed Referral Analysis" : arrayKind[2];
				if(printedItem.GetWords()!=wordsExpected) {
					listWrong.Add(arrayKind[0]+": "+printedItem.GetWords());
				}
				JsonObject jsonObjectExpected=new JsonObject { ["Kind"]=arrayKind[0],["Action"]="Printed" };
				foreach(string member in arrayKind[1].Split(',').Where(x => x!="")) {
					jsonObjectExpected[member]=member switch {
						"PatNum" => 34,
						"Date" => "2026-01-05",
						"Report" => "ReferralAnalysis",
						"Name" => "Example",
						_ => 12
					};
				}
				if(!JsonNode.DeepEquals(jsonObjectExpected,printedItem.ToBody())) {
					listWrong.Add(arrayKind[0]+": "+printedItem.ToBody()?.ToJsonString());
				}
			}
			Assert.AreEqual("",string.Join("\r\n",listWrong));
		}

		[TestMethod]
		public void WhatIsNotStored_IsToldByItsLayoutOrName() {
			Sheet sheet=new Sheet { PatNum=34,SheetDefNum=5,DateTimeSheet=_date,Description="Example consent" };
			Assert.AreEqual("Example consent sheet from 1/5/2026 printed",PrintedItem.OfSheet(sheet).GetWords());
			Assert.AreEqual("{\"Kind\":\"Sheet\",\"Action\":\"Printed\",\"PatNum\":34,\"Date\":\"2026-01-05\",\"SheetDefNum\":5}",PrintedItem.OfSheet(sheet).ToBody()!.ToJsonString());
			sheet.SheetDefNum=0;
			sheet.PatNum=0;
			Assert.AreEqual("{\"Kind\":\"Sheet\",\"Action\":\"Printed\",\"Date\":\"2026-01-05\",\"Name\":\"Example consent\"}",PrintedItem.OfSheet(sheet).ToBody()!.ToJsonString());
			sheet.SheetNum=8;
			sheet.PatNum=34;
			Assert.AreEqual("{\"Kind\":\"Sheet\",\"Action\":\"Printed\",\"SheetNum\":8}",PrintedItem.OfSheet(sheet).ToBody()!.ToJsonString(),"The patient is known by the sheet.");
			Assert.AreEqual("{\"Kind\":\"ClaimForm\",\"Action\":\"Printed\",\"Name\":\"New form\"}",
				PrintedItem.OfRecord(PrintedKind.ClaimForm,0,name:"New form").ToBody()!.ToJsonString());
			PrintedItem printedItemEra=PrintedItem.OfRecord(PrintedKind.EraProcedure,0);
			Assert.AreEqual("Printed 835 Procedure",printedItemEra.GetWords());
			Assert.AreEqual("{\"Kind\":\"EraProcedure\",\"Action\":\"Printed\"}",printedItemEra.ToBody()!.ToJsonString());
			Assert.ThrowsExactly<InvalidOperationException>(() => PrintedItem.OfRecord(PrintedKind.Statement,0,34).ToBody(),"A statement has a number.");
			Assert.ThrowsExactly<InvalidOperationException>(() => PrintedItem.OfPatient(PrintedKind.OrthoChart,0).ToBody(),"An ortho chart has a patient.");
		}

		[TestMethod]
		public void APlanThatIsNotSaved_HasNoDate_AndAPreviewSaysSo() {
			Assert.AreEqual("Treatment plan Active Treatment Plan printed",PrintedItem.OfRecord(PrintedKind.TreatPlan,12,34,DateTime.MinValue,"Active Treatment Plan").GetWords());
			PrintedItem printedItem=PrintedItem.OfImage(PrintedKind.ImagePdf,new Document { DocNum=7,PatNum=34,Description="Referral letter",DateCreated=_date,FileName="Example7.pdf" },isPreviewed:true);
			Assert.AreEqual("Patient PDF Referral letter from 1/5/2026 previewed",printedItem.GetWords());
			Assert.AreEqual("{\"Kind\":\"ImagePdf\",\"Action\":\"Previewed\",\"DocNum\":7}",printedItem.ToBody()!.ToJsonString());
			Assert.AreEqual("Patient image from 1/5/2026 printed",
				EobAmendmentFiles.GetPrintedItem(EobAmendmentFiles.GetFileEntry(new EhrAmendment { EhrAmendmentNum=3,PatNum=34,FileName="Example3.jpg",DateTRequest=_date })).GetWords());
		}

		[TestMethod]
		public void AQuery_IsEnteredInFixedWords_NeverByTheTitleThatWasTyped() {
			PrintedItem printedItem=PrintedItem.OfReport(PrintedItem.QueryResults);
			Assert.AreEqual("Report printed Query results",printedItem.GetWords());
			Assert.AreEqual("{\"Kind\":\"CustomReport\",\"Action\":\"Printed\",\"Name\":\"Query results\"}",printedItem.ToBody().ToJsonString());
			Assert.AreEqual("Report previewed Query results",PrintedItem.OfReport(PrintedItem.QueryResults,isPreviewed:true).GetWords());
			foreach((string path,string source) in GetSources().Where(x => x.path=="FormUserQuery.cs" || x.path=="FormQuery.cs")) {
				Assert.IsTrue(source.Contains("PrintedItem.OfReport("),path);
				Assert.IsFalse(Regex.IsMatch(source,@"PrintedItem\.\w+\([^\r\n]*(textTitle|_reportSimpleGrid)"),path+": a typed title in the line.");
			}
		}

		private static List<(string path,string source)> GetSources() {
			string folder=Path.GetDirectoryName(TestDb.FindRepoFile("OpenDental.sln"))??"";
			return new[] { "OpenPmsDental","WpfControlsOD","OpenPmsDentalBusiness" }.SelectMany(x => Directory.GetFiles(Path.Combine(folder,x),"*.cs",SearchOption.AllDirectories))
				.Where(x => !x.Contains(@"\obj\") && !x.Contains(@"\bin\")).Select(x => (Path.GetFileName(x),File.ReadAllText(x))).ToList();
		}

		[TestMethod]
		public void OnlyOnePlace_WritesTheLines() {
			List<string> listPaths=GetSources().Where(x => Regex.IsMatch(x.source,@"MakeLogEntry\(\s*EnumPermType\.Printing\s*,")).Select(x => x.path).ToList();
			CollectionAssert.AreEqual(new[] { "PrintLog.cs" },listPaths);
		}

		[TestMethod]
		public void EachKind_IsPrintedSomewhere() {
			string sources=string.Join("\n",GetSources().Where(x => x.path!="PrintedItem.cs").Select(x => x.source));
			List<string> listMissing=Enum.GetNames<PrintedKind>().Where(x => x!="Report" && x!="CustomReport" && x!="Sheet" && x!="DayView")
				.Where(x => !Regex.IsMatch(sources,@"PrintedKind\."+x+@"\b")).ToList();
			Assert.AreEqual("",string.Join(", ",listMissing));
		}

		///<summary>A window made from another one's copy also copied its line. A kind belongs to one window, but for a claim, an image, a signed treatment plan (Sign TP, and the stored PDF that Print TP opens) and the cards' receipts.</summary>
		[TestMethod]
		public void AKind_BelongsToOneWindow() {
			List<string> listTwice=GetSources().Where(x => x.path!="PrintedItem.cs" && x.path!="PrintLog.cs")
				.SelectMany(x => Regex.Matches(x.source,@"PrintedKind\.(\w+)").Select(y => (kind:y.Groups[1].Value,x.path))).Distinct()
				.GroupBy(x => x.kind).Where(x => x.Count()>1 && x.Key!="Claim" && x.Key!="Image" && x.Key!="SignedTreatPlan" && !x.Key.EndsWith("Receipt")).Select(x => x.Key+": "+string.Join(", ",x.Select(y => y.path))).ToList();
			Assert.AreEqual("",string.Join("\r\n",listTwice));
		}

		///<summary>A report whose name is not in PrintedReports is entered by its name, which is right only for what the API does not have.</summary>
		[TestMethod]
		public void TheReportsOfTheProgram_AreKnownByName() {
			List<string> listNotKnown=new List<string>();
			foreach((string path,string source) in GetSources().Where(x => x.source.Contains("new ReportComplex("))) {
				MatchCollection matchCollection=Regex.Matches(source,@"(?:R|r)eportName\s*=\s*(?:Lan\.g\(this,\s*)?""([^""]+)""");
				if(matchCollection.Count==0) {
					matchCollection=Regex.Matches(source,@"AddTitle\(""Title"",\s*(?:Lan\.g\(this,\s*)?""([^""]+)""");
				}
				listNotKnown.AddRange(matchCollection.Select(x => x.Groups[1].Value).Where(x => PrintedReports.GetReport(x)=="").Select(x => path+": "+x));
			}
			CollectionAssert.AreEquivalent(new[] { "FormPayPlan.cs: Payment Plan Terms","FormPayPlanDynamic.cs: Payment Plan Terms","FormXChargeReconcile.cs: Missing",
				"FormXChargeReconcile.cs: Extra Payments" },listNotKnown.Distinct().ToList(),string.Join("; ",listNotKnown));
		}
	}
}
