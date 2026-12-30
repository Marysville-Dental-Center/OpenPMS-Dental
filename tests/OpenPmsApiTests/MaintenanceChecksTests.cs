// READS-SETUP (docs/port-notes/READS-SETUP.md, Database Maintenance): the checks and tools of Database Maintenance as the window gets them through the OpenPMS API. No database: one that is asked for would
// throw. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class MaintenanceChecksTests {
		///<summary>The program's checks that the service does not have, told to the staff as such. The last two are for Canada.</summary>
		private static readonly string[] _arrayNotServed=new[] { "MySQLServerOptionsValidate","PreferenceDateDepositsStarted","ClaimProcsWithPartialDuplicates",
			"ProcedurelogNotComplAttachedToComplLabCanada" };
		private AreaKit _areaKit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_areaKit=new AreaKit(ApiArea.SetupLists);
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.SetupLists;
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			_areaKit.Dispose();
		}

		private static JsonObject MakeAnswer(long numberFound,string log,params (string kind,long num,string? name)[] arrayReferences) {
			return new JsonObject { ["NumberFound"]=numberFound,["Log"]=log,["References"]=new JsonArray(arrayReferences.Select(x => (JsonNode)new JsonObject {
				["Kind"]=x.kind,["Num"]=x.num,["Text"]="",["Name"]=x.name,["Withheld"]=x.name==null }).ToArray()) };
		}

		///<summary>Answers every operation of a check, and keeps what was asked.</summary>
		private List<JsonObject> Serve(ApiOperation apiOperation,Func<JsonObject,JsonObject> funcAnswer) {
			List<JsonObject> listBodies=new List<JsonObject>();
			_areaKit.Api.Serve(apiOperation,call => {
				listBodies.Add(call.Body!.DeepClone().AsObject());
				return funcAnswer(call.Body!);
			});
			return listBodies;
		}

		[TestMethod]
		public void EveryCheckOfTheProgram_HasItsOperation_OrIsKnownNotToBeServed() {
			List<string> listProgram=typeof(DatabaseMaintenances).GetMethods(BindingFlags.Public|BindingFlags.Static).Where(x => x.GetCustomAttribute<DbmMethodAttr>()!=null).Select(x => x.Name).ToList();
			List<string> listAsked=MaintenanceChecks.GetAll().SelectMany(x => x.listChecks).Distinct().ToList();
			Assert.IsTrue(listProgram.Count>200,listProgram.Count.ToString());
			CollectionAssert.AreEquivalent(_arrayNotServed,listProgram.Except(listAsked).ToList(),string.Join(", ",listProgram.Except(listAsked)));
			Assert.AreEqual("",string.Join(", ",listAsked.Except(listProgram)),"No check of the program.");
			CollectionAssert.AreEquivalent(new[] { "DatesNoZeros","SpecialCharactersInNotes","TablesWithClinicNumNegative" },
				listAsked.Where(x => MaintenanceChecks.GetOperations(x,DbmMode.Check).Count>1).ToList(),"Only what goes over every table is asked of several.");
			foreach(string check in _arrayNotServed) {
				StringAssert.Contains(MaintenanceChecks.Run(check,DbmMode.Fix,false),"does not have this check");
			}
			Assert.AreEqual(0,_areaKit.TakeRequests().Count);
		}

		[TestMethod]
		public void ACheck_SendsItsModeAndPatient_AndABreakDownNamesTheRecords() {
			List<JsonObject> listBodies=Serve(ApiOperations.RunClaimsMaintenanceCheck,x => MakeAnswer(1,"Patient #12: claim 34 is wrong",("Patient",12,"Sampleton, Alex"),("Claim",34,null),("NewKind",5,"x")));
			Assert.AreEqual("Patient #12: claim 34 is wrong\r\n",MaintenanceChecks.Run("ClaimWriteoffSum",DbmMode.Check,verbose:true,patNum:12));
			Assert.AreEqual("{\"Check\":\"ClaimWriteoffSum\",\"Mode\":\"Check\",\"PatNum\":12,\"Verbose\":true}",listBodies[0].ToJsonString());
			string log=MaintenanceChecks.Run("ClaimWriteoffSum",DbmMode.Breakdown,verbose:false);
			Assert.AreEqual("{\"Check\":\"ClaimWriteoffSum\",\"Mode\":\"Breakdown\"}",listBodies[1].ToJsonString());
			StringAssert.StartsWith(log,"Patient #12: claim 34 is wrong\r\n");
			StringAssert.Contains(log,"   Patient #12: Sampleton, Alex\r\n");
			Assert.IsFalse(log.Contains("Claim #34"),"One that is withheld has no name: "+log);
		}

		[TestMethod]
		public void WhatTheServiceHasElsewhere_OrOnlyInAnotherMode_IsAskedThere() {
			List<JsonObject> listPatients=Serve(ApiOperations.RunPatientsMaintenanceCheck,x => MakeAnswer(0,""));
			List<JsonObject> listClaims=Serve(ApiOperations.RunClaimsMaintenanceCheck,x => MakeAnswer(0,""));
			List<JsonObject> listLedger=Serve(ApiOperations.RunLedgerMaintenanceCheck,x => MakeAnswer(0,""));
			List<JsonObject> listProcedures=Serve(ApiOperations.RunProceduresMaintenanceCheck,x => MakeAnswer(2,"Two found."));
			Assert.AreEqual("",MaintenanceChecks.Run("ClaimPaymentCheckAmt",DbmMode.Breakdown,false));
			Assert.AreEqual(1,listPatients.Count);
			Assert.AreEqual(0,listClaims.Count);
			MaintenanceChecks.Run("ClaimPaymentCheckAmt",DbmMode.Fix,false);
			Assert.AreEqual(1,listClaims.Count);
			MaintenanceChecks.Run("PaySplitAttachedToItself",DbmMode.Breakdown,false);
			Assert.AreEqual("Check",(string)listLedger[0]["Mode"]!);
			Assert.AreEqual("Two found.\r\n",MaintenanceChecks.Run("ProcedurelogFixInvalidToothranges",DbmMode.Breakdown,false));
			Assert.AreEqual("Breakdown",(string)listProcedures[0]["Mode"]!);
		}

		///<summary>The sum over all areas, then each area's own words. One that is refused says why, and the others are asked all the same.</summary>
		[TestMethod]
		public void ACheckOverEveryTable_AsksEachArea_AndTheFixOfSpecialCharactersOnlyCounts() {
			int count=0;
			foreach((_,ApiOperation apiOperation) in MaintenanceChecks.GetOperations("SpecialCharactersInNotes",DbmMode.Fix)) {
				Serve(apiOperation,x => {
					Assert.AreEqual("Check",(string)x["Mode"]!,"Fix is the Spec Char tool's alone.");
					count++;
					if(apiOperation==ApiOperations.RunTasksMaintenanceCheck) {
						throw new FakeSetupListsApi.Refusal(503,"unavailable","Synthetic.");
					}
					return apiOperation==ApiOperations.RunLedgerMaintenanceCheck ? MakeAnswer(3,"3 in payment.PayNote\r\n") : MakeAnswer(0,"");
				});
			}
			string log=MaintenanceChecks.Run("SpecialCharactersInNotes",DbmMode.Fix,verbose:false);
			Assert.IsTrue(count>=7,count.ToString());
			StringAssert.StartsWith(log,"3 total special characters found.");
			StringAssert.Contains(log,"Payments, adjustments and payment plans:\r\n   3 in payment.PayNote\r\n");
			StringAssert.Contains(log,"Tasks, commlogs and alerts: not checked:");
		}

		///<summary>As the program's own: the columns of all areas in one list, each with the keys of its rows.</summary>
		[TestMethod]
		public void TheBreakDownOfTheDates_IsOneListOfColumns() {
			foreach((_,ApiOperation apiOperation) in MaintenanceChecks.GetOperations("DatesNoZeros",DbmMode.Breakdown)) {
				Serve(apiOperation,x => {
					Assert.AreEqual("Breakdown",(string)x["Mode"]!);
					if(apiOperation==ApiOperations.RunTasksMaintenanceCheck) {
						throw new FakeSetupListsApi.Refusal(503,"unavailable","Synthetic.");
					}
					return apiOperation==ApiOperations.RunLedgerMaintenanceCheck ? MakeAnswer(2,"payment.PayDate: Keys (3,4)\r\n")
						: apiOperation==ApiOperations.RunPatientsMaintenanceCheck ? MakeAnswer(1,"patient.DateFirstVisit: Keys (12)") : MakeAnswer(0,"");
				});
			}
			string log=MaintenanceChecks.Run("DatesNoZeros",DbmMode.Breakdown,verbose:false);
			StringAssert.StartsWith(log,"Number of rows with invalid dates found: 3\r\nThe following table.Column(s) have rows with invalid dates:\r\npatient.DateFirstVisit: Keys (12)\r\npayment.PayDate: Keys (3,4)\r\n");
			StringAssert.Contains(log,"Tasks, commlogs and alerts: not checked:");
		}

		[TestMethod]
		public void ACheckThatIsRefused_SaysWhy_AndNoAnswerStopsTheRun() {
			Serve(ApiOperations.RunSetupMaintenanceCheck,x => throw new FakeSetupListsApi.Refusal(403,"permission_denied","Synthetic."));
			StringAssert.StartsWith(MaintenanceChecks.Run("EbillDuplicates",DbmMode.Fix,false),"EbillDuplicates: not fixed: ");
			Serve(ApiOperations.RunSetupMaintenanceCheck,x => new JsonObject { ["NumberFound"]=1 });
			StringAssert.StartsWith(MaintenanceChecks.Run("EbillDuplicates",DbmMode.Fix,false),"EbillDuplicates: not fixed: ","An answer without its text says nothing of what was done.");
			_areaKit.Api.CountAnswersToLose=100;
			Assert.Throws<ApiUnavailableException>(() => MaintenanceChecks.Run("EbillDuplicates",DbmMode.Check,false));
		}

		[TestMethod]
		public void EMail_IsCountedByTheService_AndSaidInTheProgramsWords() {
			List<JsonObject> listBodies=Serve(ApiOperations.RunEmailMaintenance,x => new JsonObject { ["Name"]=(string)x["Name"]!,["Mode"]=(string)x["Mode"]!,["Count"]=4,["Log"]="" });
			Assert.AreEqual("Email attachments attached to both an email and a template found: 4\r\n",MaintenanceChecks.Run("EmailAttachWithTemplateNumAndMessageNum",DbmMode.Check,verbose:true));
			Assert.AreEqual("{\"Name\":\"EmailAttachWithTemplateNumAndMessageNum\",\"Mode\":\"Check\"}",listBodies[0].ToJsonString());
			StringAssert.Contains(MaintenanceChecks.Run("EmailmessageInvalidCharactersInBodyText",DbmMode.Check,false),"Double click to see a break down.");
		}

		///<summary>A check without a row is shown, and nothing is stored by looking. Hiding sends the names.</summary>
		[TestMethod]
		public void TheListOfChecks_HasARowForEach_AndHidesByName() {
			JsonObject list=new JsonObject { ["Items"]=new JsonArray(new JsonObject { ["Check"]="ClaimWriteoffSum",["DateLastRun"]="2026-03-01T08:00:00-08:00",["IsHidden"]=true,["IsOld"]=false },
				new JsonObject { ["Check"]="EbillDuplicates",["DateLastRun"]=null,["IsHidden"]=false,["IsOld"]=true }) };
			_areaKit.Api.Serve(ApiOperations.ListMaintenanceChecks,call => list.DeepClone());
			List<DatabaseMaintenance> listDatabaseMaintenances=DatabaseMaintenances.GetForDisplay(new List<string> { "EbillDuplicates","DatesNoZeros" });
			CollectionAssert.AreEqual(new[] { "ClaimWriteoffSum True False","EbillDuplicates False True","DatesNoZeros False False" },
				listDatabaseMaintenances.Select(x => x.MethodName+" "+x.IsHidden+" "+x.IsOld).ToArray());
			Assert.AreEqual(2026,listDatabaseMaintenances[0].DateLastRun.Year);
			Assert.AreEqual(DateTime.MinValue,listDatabaseMaintenances[2].DateLastRun);
			CollectionAssert.AreEqual(new[] { "GET "+ApiOperations.ListMaintenanceChecks.PathTemplate },_areaKit.TakeRequests());
			List<JsonObject> listBodies=Serve(ApiOperations.UpdateMaintenanceChecks,x => list.DeepClone().AsObject());
			DatabaseMaintenances.SetHidden(listDatabaseMaintenances.Skip(1).ToList(),isHidden:true);
			Assert.AreEqual("{\"Checks\":[\"EbillDuplicates\",\"DatesNoZeros\"],\"IsHidden\":true}",listBodies.Single().ToJsonString());
			DatabaseMaintenances.SaveLogToFile("nothing is written");
		}

		[TestMethod]
		public void TheRuns_AreReadInPages_AndSayHowTheyEnded() {
			List<string> listOffsets=new List<string>();
			_areaKit.Api.Serve(ApiOperations.ListMaintenanceRuns,call => {
				listOffsets.Add(call.Query["From"]+" "+call.Query["To"]+" "+call.Query["Offset"]);
				bool isFirst=call.Query["Offset"]=="0";
				return new JsonObject { ["ServerDateTime"]="2026-03-04T08:00:00-08:00",["Next"]=isFirst ? "2" : null,["Items"]=new JsonArray(
					MakeRun(isFirst ? "Done" : "Failed",isFirst ? "Fix" : "Check",isFirst ? (int?)5 : null,isFirst ? null : "database_unavailable"),MakeRun("NotFinished","Fix",null,null)) };
			});
			List<MaintenanceRun> listMaintenanceRuns=MaintenanceChecks.GetRuns(new DateTime(2026,3,1),new DateTime(2026,3,4));
			CollectionAssert.AreEqual(new[] { "2026-03-01 2026-03-04 0","2026-03-01 2026-03-04 1000" },listOffsets);
			CollectionAssert.AreEqual(new[] { "Fixed: 5","Not finished: it still runs, or it was stopped. Run it again: it finds what is left.","Failed: the server could not reach the database.",
				"Not finished: it still runs, or it was stopped. Run it again: it finds what is left." },listMaintenanceRuns.Select(x => MaintenanceChecks.GetResultText(x)).ToArray());
		}

		///<summary>Staff read words, never a code; one that this build does not know, or none, has words too.</summary>
		[TestMethod]
		public void ARunThatFailed_SaysWhy_InWords() {
			HashSet<string> hashSetTexts=new HashSet<string>();
			foreach(string code in new[] { "database_unavailable","database_right_missing","record_busy","service_stopping","claims_owned_by_program","count_changed","no_image_category","no_billing_type",
				"no_default_provider" })
			{
				string text=MaintenanceChecks.GetResultText(new MaintenanceRun { Outcome="Failed",Mode="Fix",ProblemCode=code });
				StringAssert.StartsWith(text,"Failed: ");
				Assert.IsFalse(text.Contains('_'),text);
				Assert.IsTrue(hashSetTexts.Add(text),text);
			}
			foreach(string? code in new[] { "something_new","",null }) {
				Assert.AreEqual("Failed. The server's log says why.",MaintenanceChecks.GetResultText(new MaintenanceRun { Outcome="Failed",Mode="Fix",ProblemCode=code }));
			}
		}

		private static JsonObject MakeRun(string outcome,string mode,int? numberFound,string? problemCode) {
			return new JsonObject { ["StartedAt"]="2026-03-04T08:00:00-08:00",["EndedAt"]=null,["UserNum"]=7,["ClientNum"]=null,["Operation"]="runSetupMaintenanceCheck",["Check"]="EbillDuplicates",
				["Mode"]=mode,["PatNum"]=null,["Outcome"]=outcome,["NumberFound"]=numberFound,["ProblemCode"]=problemCode };
		}

		///<summary>A tool that takes much away is asked twice: how much there is, and then with that number. The columns of the wiki are left out.</summary>
		[TestMethod]
		public void TheTools_CountFirst_AndSendWhatWasShown() {
			List<JsonObject> listTexts=Serve(ApiOperations.ClearOldTransactionTexts,x => new JsonObject { ["Mode"]=(string)x["Mode"]!,["NumberFound"]=8,["Texts"]=6,["Before"]="2025-03-04",["Log"]="" });
			Assert.AreEqual(6,MaintenanceChecks.ClearOldTransactionTexts(null).Texts);
			MaintenanceChecks.ClearOldTransactionTexts(8);
			CollectionAssert.AreEqual(new[] { "{\"Mode\":\"Check\"}","{\"Mode\":\"Fix\",\"NumberExpected\":8}" },listTexts.Select(x => x.ToJsonString()).ToArray());
			List<JsonObject> listSpace=Serve(ApiOperations.CleanNotesWhiteSpace,x => new JsonObject { ["Mode"]="Fix",["NumberFound"]=1,["Log"]="One trimmed.",["Columns"]=new JsonArray() });
			Assert.AreEqual("One trimmed.\r\n",DatabaseMaintenances.NotesWithTooMuchWhiteSpace(true,DbmMode.Fix));
			Assert.AreEqual(8,listSpace[0]["Columns"]!.AsArray().Count);
			List<JsonObject> listScan=Serve(ApiOperations.CleanInvalidCharacters,x => new JsonObject { ["Mode"]="Scan",["Log"]="",
				["Columns"]=new JsonArray(new JsonObject { ["Column"]="patient.LName",["CountRows"]=2,["CountChars"]=3,["CountRowsSigned"]=0,["CountRowsFixed"]=0,["CountRowsChanged"]=0 }),
				["Previews"]=new JsonArray(new JsonObject { ["Column"]="patient.LName",["PriKey"]=12,["IsSigned"]=false,["CountChars"]=1,["ValueShown"]="Sample[U+0001]" }) });
			List<string> listLabels=DatabaseMaintenances.GetInvalidCharTargets().Select(x => x.Label).ToList();
			Assert.IsFalse(listLabels.Contains("wikipage.PageContent"));
			DbmInvalidCharResult dbmInvalidCharResult=DatabaseMaintenances.InvalidCharsGdiScan(listLabels).Single();
			Assert.AreEqual("patient.LName 2 3 Sample[U+0001]",dbmInvalidCharResult.Label+" "+dbmInvalidCharResult.CountRows+" "+dbmInvalidCharResult.CountChars+" "+dbmInvalidCharResult.ListPreviews.Single().ValueShown);
			Assert.IsTrue(listScan[0]["Columns"]!.AsArray().Count<=20,"The most the service takes.");
			Assert.AreEqual(50,(int)listScan[0]["MaxPreviews"]!);
		}

		[TestMethod]
		public void ConversionPaymentDates_AreCountedByTheService() {
			_areaKit.Api.Serve(ApiOperations.ListConversionIncomeTransfers,call => new JsonObject { ["Items"]=new JsonArray(new[] { "Sampleton",null }.Select(x => (JsonNode)new JsonObject { ["PayNum"]=5,["PatNum"]=12,["PatientName"]=x==null ? null : new JsonObject { ["PatNum"]=12,["LName"]=x,["FName"]="Alex",["MiddleI"]="B",["Preferred"]="Al" },["PayDate"]="2026-02-03",
				["DateEntry"]=null,["IsConversionTransfer"]=true,["SplitCounts"]=new JsonObject { ["AfterConversion"]=0,["Converted"]=2,["PayPlan"]=0,["Unattached"]=1 } }).ToArray()) });
			List<DbmConvPaymentDateRow> listRows=DatabaseMaintenances.GetConversionPaymentDateRows(new DateTime(2026,1,1));
			Assert.AreEqual("Sampleton, Alex|Patient #12",string.Join("|",listRows.Select(x => x.PatientName)),"A patient who is gone has no name.");
			DbmConvPaymentDateRow dbmConvPaymentDateRow=listRows[0];
			Assert.AreEqual(3,dbmConvPaymentDateRow.CountSplits);
			Assert.AreEqual(2,dbmConvPaymentDateRow.CountSplitsConverted);
			Assert.IsTrue(dbmConvPaymentDateRow.IsConversionTransfer);
			Assert.AreEqual(new DateTime(2026,2,3),dbmConvPaymentDateRow.PayDate);
		}
	}
}
