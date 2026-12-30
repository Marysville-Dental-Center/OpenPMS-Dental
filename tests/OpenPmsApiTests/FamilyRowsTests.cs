// PLAIN-READS (docs/port-notes/PLAIN-READS.md): what the Family module's windows ask beside the module's own answer, through the OpenPMS API: guardians, a super family, who was merged into whom, and what a refused
// delete or a taken e-mail address says. No database exists in this suite: a reader that asks it fails. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using Guardian=OpenPmsDentalBusiness.Guardian;
using GuardianRelationship=OpenPmsDentalBusiness.GuardianRelationship;
using Patient=OpenPmsDentalBusiness.Patient;
using PatientStatus=OpenPmsDentalBusiness.PatientStatus;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class FamilyRowsTests {
		private static JsonObject MakePatient(string fName) {
			return new JsonObject { ["LName"]="Sampleton",["FName"]=fName,["PatStatus"]="Patient" };
		}

		private static long Add(PlainRowsKit plainRowsKit,string fName,string patStatus="Patient",long superFamily=0,long guarantor=0) {
			long patNum=plainRowsKit.Add<Patient>(MakePatient(fName));
			ApiRowTable apiRowTable=ApiRowTables.Get<Patient>();
			plainRowsKit.Rows.ChangeElsewhere(apiRowTable,patNum,"PatStatus",patStatus);
			plainRowsKit.Rows.ChangeElsewhere(apiRowTable,patNum,"Guarantor",guarantor==0 ? patNum : guarantor);
			plainRowsKit.Rows.ChangeElsewhere(apiRowTable,patNum,"SuperFamily",superFamily==0 ? null : (JsonNode?)superFamily);
			return patNum;
		}

		[TestMethod]
		public void Guardians_ComeByTheirRelationship_InOneQuestion() {
			using PlainRowsKit plainRowsKit=new PlainRowsKit(ApiArea.Patients);
			foreach((long patNumChild,long patNumGuardian,GuardianRelationship guardianRelationship) in new[] { (7L,1L,GuardianRelationship.Stepfather),(7L,2L,GuardianRelationship.Father),(8L,3L,GuardianRelationship.Mother) }) {
				plainRowsKit.Add<Guardian>(new JsonObject { ["PatNumChild"]=patNumChild,["PatNumGuardian"]=patNumGuardian,["Relationship"]=guardianRelationship.ToString(),["IsGuardian"]=true });
			}
			plainRowsKit.TakeRequests();
			CollectionAssert.AreEqual(new[] { GuardianRelationship.Father,GuardianRelationship.Stepfather }.OrderBy(x => x).ToList(),Guardians.Refresh(7).Select(x => x.Relationship).ToList());
			CollectionAssert.AreEqual(new[] { "GET /guardians?PatNumChild=7" },plainRowsKit.TakeRequests());
			Assert.AreEqual(0,Guardians.Refresh(0).Count);
			Assert.AreEqual(0,plainRowsKit.TakeRequests().Count,"nothing is asked for nobody");
		}

		[TestMethod]
		public void ASuperFamily_IsWithoutDeletedOnes_AndItsGuarantorsAreOfIt() {
			using PlainRowsKit plainRowsKit=new PlainRowsKit(ApiArea.Patients);
			long patNumHead=Add(plainRowsKit,"Hope",superFamily:40),patNumChild=Add(plainRowsKit,"Cal",superFamily:40,guarantor:patNumHead);
			Add(plainRowsKit,"Dee","Deleted",superFamily:40);
			Add(plainRowsKit,"Olga");
			CollectionAssert.AreEqual(new[] { patNumHead,patNumChild },Patients.GetBySuperFamily(40).Select(x => x.PatNum).ToList());
			CollectionAssert.AreEqual(new[] { patNumHead },Patients.GetSuperFamilyGuarantors(40).Select(x => x.PatNum).ToList());
			plainRowsKit.TakeRequests();
			Assert.AreEqual(0,Patients.GetBySuperFamily(0).Count);
			Assert.AreEqual(0,plainRowsKit.TakeRequests().Count);
		}

		[TestMethod]
		public void PayorTypes_PendingInsurance_AndRestrictions_ComeInTheirOrder() {
			using PlainRowsKit plainRowsKit=new PlainRowsKit(ApiArea.Patients);
			foreach(string dateStart in new[] { "2026-05-01","2024-01-01" }) {
				plainRowsKit.Add<OpenPmsDentalBusiness.PayorType>(new JsonObject { ["PatNum"]=7,["DateStart"]=dateStart,["SopCode"]="1" });
			}
			foreach((long patNum,int ordinal) in new[] { (8L,1),(7L,2),(7L,1) }) {
				plainRowsKit.Add<OpenPmsDentalBusiness.InsPending>(new JsonObject { ["PatNum"]=patNum,["Ordinal"]=ordinal,["CarrierName"]="Fictional Dental" });
			}
			plainRowsKit.Add<OpenPmsDentalBusiness.PatRestriction>(new JsonObject { ["PatNum"]=7,["PatRestrictType"]=nameof(PatRestrict.ApptSchedule) });
			plainRowsKit.TakeRequests();
			CollectionAssert.AreEqual(new[] { 2024,2026 },PayorTypes.GetPatientData(7).Select(x => x.DateStart.Year).ToList());
			Assert.AreEqual(2026,PayorTypes.GetCurrentType(7).DateStart.Year);
			Assert.IsNull(PayorTypes.GetCurrentType(9));
			CollectionAssert.AreEqual(new[] { "7:1","7:2","8:1" },InsPendings.GetForPats(new List<long> { 8,7 }).Select(x => x.PatNum+":"+x.Ordinal).ToList());
			Assert.AreEqual(2,InsPendings.GetForPat(7).Count);
			Assert.IsTrue(PatRestrictions.IsRestricted(7,PatRestrict.ApptSchedule));
			Assert.IsFalse(PatRestrictions.IsRestricted(8,PatRestrict.ApptSchedule));
		}

		///<summary>Nobody has no name, no family and no links, and the API is not asked for them.</summary>
		[TestMethod]
		public void Nobody_IsNotAskedFor() {
			using PlainRowsKit plainRowsKit=new PlainRowsKit(ApiArea.Patients,ApiArea.InsuranceSetup);
			Assert.AreEqual(0,Patients.GetLim(0).PatNum);
			Assert.AreEqual(0,OpenPmsDentalBusiness.Family.GetLim(0).PatNum);
			Assert.AreEqual(0,Patients.GetFamilies(null).Count+Patients.GetFamilies(new List<long>()).Count+PatientLinks.GetMergeLinks(new List<long>()).Count);
			Assert.AreEqual(0,InsPlans.RefreshForSubList(null).Count+InsPlans.RefreshForSubList(new List<OpenPmsDentalBusiness.InsSub>()).Count);
			Assert.AreEqual("",string.Join("\n",plainRowsKit.TakeRequests()));
		}

		///<summary>What a popup said before, the oldest first: one question; the window says why when there is no answer, and is empty. A new popup has none, and nobody is asked.</summary>
		[TestMethod]
		public void TheFormerTextsOfAPopup_AreOneQuestion() {
			using PlainRowsKit plainRowsKit=new PlainRowsKit(ApiArea.Patients);
			long Add(string text,long popupNumArchive,string dateTimeEntry) => plainRowsKit.Add<OpenPmsDentalBusiness.Popup>(new JsonObject { ["PatNum"]=5,["Description"]=text,["PopupLevel"]="Patient",
				["IsArchived"]=popupNumArchive!=0,["PopupNumArchive"]=popupNumArchive==0 ? null : (JsonNode?)popupNumArchive,["DateTimeEntry"]=dateTimeEntry });
			long popupNum=Add("Now",0,"2026-09-01T10:00:00-07:00");
			Add("Second",popupNum,"2026-10-01T10:00:00-07:00");
			Add("First",popupNum,"2026-09-15T10:00:00-07:00");
			Add("Of another",popupNum+100,"2026-09-16T10:00:00-07:00");
			OpenPmsDentalBusiness.Popup popup=new OpenPmsDentalBusiness.Popup { PopupNum=popupNum,PatNum=5,Description="Now" };
			List<string> listRefusals=new List<string>();
			string Open() {
				string texts="";
				List<string> listMessages=BPROCTests.WindowRig.Run(() => {
					OpenPmsDental.FrmPopupAudit frmPopupAudit=new OpenPmsDental.FrmPopupAudit { PopupCur=popup };
					BPROCTests.WindowRig.Call(frmPopupAudit,"FrmPopupAudit_Load");
					texts=string.Join(",",BPROCTests.WindowRig.Get<WpfControls.UI.Grid>(frmPopupAudit,"gridPopupAudit").ListGridRows.Select(x => ((OpenPmsDentalBusiness.Popup)x.Tag).Description));
				});
				Assert.AreEqual("",string.Join(" | ",listMessages));
				return texts;
			}
			OpenPmsDental.SetupListsL.ActionShowOverride=listRefusals.Add;
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(ApiPracticeTime.FromName("America/Los_Angeles").TimeZone,true);
			try {
				plainRowsKit.TakeRequests();
				Assert.AreEqual("First,Second",Open());
				CollectionAssert.AreEqual(new[] { "GET /popups?PopupNumArchive="+popupNum },plainRowsKit.TakeRequests());
				Assert.AreEqual(0,Popups.GetArchivesForPopup(0).Count);
				Assert.AreEqual(0,plainRowsKit.TakeRequests().Count);
				Assert.AreEqual(0,listRefusals.Count);
				plainRowsKit.Server.FuncRaw=_ => new FakeRawAnswer { Status=403,ContentType="application/problem+json",
					Body=System.Text.Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"Not allowed.\",\"status\":403,\"code\":\"forbidden\"}") };
				Assert.AreEqual("",Open());
				Assert.AreEqual(1,listRefusals.Count);
			}
			finally {
				OpenPmsDental.SetupListsL.ActionShowOverride=null;
				PracticeClock.FuncGetPracticeTimeOverride=null;
			}
		}

		///<summary>A merge archives the chart it is made from: of a family only those are asked for, one by one, since the API has the answer for one patient.</summary>
		[TestMethod]
		public void WhoWasMerged_IsAskedForTheArchivedOnesOfAFamily() {
			using PlainRowsKit plainRowsKit=new PlainRowsKit(ApiArea.Patients);
			long patNumKept=Add(plainRowsKit,"Anna"),patNumMerged=Add(plainRowsKit,"Anne","Archived"),patNumArchived=Add(plainRowsKit,"Arno","Archived");
			FakeSetupListsApi fakeSetupListsApi=new FakeSetupListsApi();
			plainRowsKit.Server.SetupLists=fakeSetupListsApi;
			foreach(long patNum in new[] { patNumKept,patNumMerged,patNumArchived }) {
				bool isMerged=patNum==patNumMerged;
				fakeSetupListsApi.Documents["/patients/"+patNum+"/MergedInto"]=new JsonObject { ["PatNum"]=patNum,["IsMerged"]=isMerged,["Into"]=isMerged ? new JsonArray(
					new JsonObject { ["PatNum"]=patNumKept,["LName"]="Sampleton",["FName"]="Anna",["MiddleI"]="",["Preferred"]="" }) : new JsonArray() };
			}
			plainRowsKit.TakeRequests();
			List<long> listPatNums=new List<long> { patNumKept,patNumMerged,patNumArchived };
			List<OpenPmsDentalBusiness.PatientLink> listPatientLinks=PatientLinks.GetMergeLinks(listPatNums);
			CollectionAssert.AreEqual(new[] { patNumMerged },listPatNums.FindAll(x => PatientLinks.WasPatientMerged(x,listPatientLinks)));
			CollectionAssert.AreEqual(new[] { patNumKept },listPatientLinks.Select(x => x.PatNumTo).ToList());
			CollectionAssert.AreEqual(new[] { "GET /patients/"+patNumMerged+"/MergedInto","GET /patients/"+patNumArchived+"/MergedInto" },
				plainRowsKit.TakeRequests().Where(x => x.EndsWith("/MergedInto")).ToList());
			Assert.AreEqual(patNumKept,PatientLinks.GetPatNumMergedInto(patNumMerged));
			Assert.IsFalse(PatientLinks.WasPatientMerged(patNumKept),"one patient is asked for whatever the status");
			fakeSetupListsApi.Delete("/patients/"+(patNumArchived+100)+"/MergedInto");
			Assert.IsFalse(PatientLinks.WasPatientMerged(patNumArchived+100),"a number that nobody has any more");
		}

		///<summary>The lines are the program's, in the API's order; the count stands with the two kinds that always had it; a kind that this program doesn't know is shown as it comes.</summary>
		[TestMethod]
		public void WhatStopsADelete_HasTheProgramsWords() {
			using PatientsKit patientsKit=new PatientsKit();
			patientsKit.AddDocument(ApiRowTables.Get<Patient>(),ApiRowTables.Get<Patient>().Update!,new Patient { PatNum=10,LName="Sampleton",FName="Alex",Guarantor=10,PatStatus=PatientStatus.Patient });
			patientsKit.Lists.Serve(ApiOperations.DeletePatient,call => throw new FakeSetupListsApi.Refusal(409,"in_use","You cannot delete this patient without first deleting the following data:",x => {
				x["Kinds"]=new JsonArray(new[] { ("Procedures",3),("Payment plans",1),("eForms",2),("Images",4),("Attached Clones",1),("Something newer",1) }
					.Select(y => (JsonNode?)new JsonObject { ["Kind"]=y.Item1,["Count"]=y.Item2 }).ToArray());
			}),call => "/patients/10");
			ApiInUseException apiInUseException=Assert.ThrowsExactly<ApiInUseException>(() => Patients.DeleteFromFamily(new Patient { PatNum=10,LName="Sampleton",FName="Alex",Guarantor=10 }));
			CollectionAssert.AreEqual(new[] { "Procedures","Payment plans","eForms: 2","Images: 4","Attached Clones","Something newer" },Patients.GetDeleteBlockers(apiInUseException));
		}

		///<summary>Read through the API nobody is looked up in the database: the refusal names the other patient, or the message stays general.</summary>
		[TestMethod]
		public void ATakenEMailAddress_NamesWhomTheApiNames() {
			using PatientsKit patientsKit=new PatientsKit();
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Patients;
			try {
				foreach(bool isNamed in new[] { true,false }) {
					patientsKit.Lists.RefusalNext=new FakeSetupListsApi.Refusal(409,"email_taken","Another chart already holds this email",x => {
						if(isNamed) {
							x["references"]=new JsonArray(new JsonObject { ["kind"]="Patient",["num"]=12,["text"]="Another chart",["name"]="Example, Dora" });
						}
					});
					patientsKit.Lists.Serve(ApiOperations.SyncPatientClones,call => new JsonObject());
					string message=Assert.ThrowsExactly<ODException>(() => OpenPmsDentalBusiness.Api.PatientsArea.FamilySaves.SyncClones(10)).Message;
					StringAssert.StartsWith(message,"This e-mail address is already on another patient's chart");
					Assert.AreEqual(isNamed,message.Contains("Example, Dora"),message);
				}
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
		}
	}
}
