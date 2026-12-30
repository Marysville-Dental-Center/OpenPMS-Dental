// READS-G10: the reads of the windows and lists (ReadGroup.Windows; tests/ApiTrialTests/ReadsTests.cs has what the three projects of the reads share).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using ApiTrialTests;
using ApiTrialTests.Reads;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

//Its tests run at the same time, each in a database and with a process of its own: one after the other they would take two and a half minutes more.
[assembly: Parallelize(Workers = ApiTrialTests.AssemblySetup.WORKERS, Scope = ExecutionScope.MethodLevel)]

namespace ApiTrialReadsTests {
	[TestClass]
	public class WindowReadsTests:ReadsTests {
		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			MakeDatabases();
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			DropDatabases();
		}

		[TestMethod]
		[DoNotParallelize]//it uses all databases
		public void DirectAgainstDirect_EveryReadAndUser_NoDifference() {
			CompareDirect(ReadGroup.Windows);
		}

		[TestMethod]
		[DoNotParallelize]//it uses all databases
		public void ThroughTheStandIn_EveryReadAndUser_NoDifference_AndTimes() {
			CompareThroughTheStandIn(ReadGroup.Windows);
		}

		#region One fault of each kind
		[TestMethod]
		public void AFieldOfAnAppointment_IsFound() {
			AssertFound(DAY,TrialUser.Administrator,x => x.ActionOnAnswer=(operationId,jsonObject) => {
				foreach(JsonNode? jsonNode in jsonObject["Appointments"]!.AsArray().Where(y => (long?)y!["AptNum"]==8000001)) {
					jsonNode!["Production"]=0.01m;
				}
			},"DIFFERENT",@"result\.Appointments\.productionVal.*8000001");
		}

		[TestMethod]
		public void OneWhoWaits_IsMissing() {
			AssertFound("Appointments.GetPeriodWaitingRoomTable",TrialUser.Administrator,x => x.ActionOnAnswer=(operationId,jsonObject) => jsonObject["Items"]!.AsArray().RemoveAt(1),"Missing.*8000012");
		}

		///<summary>A fault that is known for this build is named as such, and the read is not the same all the same.</summary>
		[TestMethod]
		public void AKnownFault_IsNamed_AndAllowsNothing() {
			string path=Path.GetTempFileName();
			try {
				File.WriteAllText(path,"Appointments.GetPeriodWaitingRoomTable\tMissing\tresult\t\t*\t*\tcorrected in the next kit\r\n");
				using Databases databases=new Databases();
				using ReadsStandIn readsStandIn=new ReadsStandIn(databases.Addresses[0]);
				readsStandIn.ActionOnAnswer=(operationId,jsonObject) => jsonObject["Items"]!.AsArray().RemoveAt(1);
				ReadRun readRun=Run(readsStandIn,"Appointments.GetPeriodWaitingRoomTable",TrialUser.Administrator,path);
				Assert.IsFalse(readRun.IsGood);
				Assert.AreEqual(1,readRun.CountKnown,readRun.ToString());
				StringAssert.Contains(readRun.ToString(),"KNOWN (corrected in the next kit) ");
				//Corrected: the row has to go, so that nothing stays known for good
				readsStandIn.ActionOnAnswer=null;
				readRun=Run(readsStandIn,"Appointments.GetPeriodWaitingRoomTable",pathKnown:path);
				Assert.IsFalse(readRun.IsGood);
				StringAssert.Contains(readRun.ToString(),"A known fault that is gone, take it off KnownFaults/Reads: ");
			}
			finally {
				File.Delete(path);
			}
		}

		[TestMethod]
		public void AListInAnotherOrder_AndAPreferenceThatIsWithheld_AreFound() {
			AssertFound("List Defs;;List Prefs",TrialUser.Administrator,x => x.ActionOnList=(name,jsonArray) => {
				if(name=="Defs") {
					JsonNode? jsonNode=jsonArray[0];
					jsonArray.RemoveAt(0);
					jsonArray.Add(jsonNode);
				}
				else if(name=="Prefs") {
					JsonObject jsonObject=jsonArray[0]!.DeepClone().AsObject();
					jsonObject["PrefName"]="ArchiveKey";
					jsonArray.Add(jsonObject);
				}
			},"Order.*result","Refused.*ArchiveKey");
		}

		[TestMethod]
		public void WhoMaySeeIt_IsRefused_AndWhoMayNot_IsAnswered() {
			AssertFound("Appointments.GetPeriodApptsTable",TrialUser.FrontDesk,x => x.FuncIsRefused=y => y==ApiOperations.GetAppointmentPeriod.OperationId ? true : (bool?)null,"Refused.*refused");
			AssertFound("Appointments.GetPeriodApptsTable",TrialUser.NoPermission,x => x.FuncIsRefused=y => false,"Refused.*answered");
		}

		[TestMethod]
		public void WhatIsWrittenWhileItIsRead_IsFound() {
			AssertFound("VaccinePats.Refresh",TrialUser.Administrator,x => x.ActionWrite=(operationId,userNum,mySqlConnection) => {
				if(operationId==ApiOperations.GetReferenceData.OperationId) {
					return;
				}
				using MySqlCommand mySqlCommand=new MySqlCommand("INSERT INTO securitylog (PermType,UserNum,LogDateTime,LogText,PatNum) VALUES ("+(int)EnumPermType.ChartModule+","+userNum+",NOW(),'Opened',8000001);"
					+"UPDATE patient SET AskToArriveEarly=AskToArriveEarly+1 WHERE PatNum=8000003",mySqlConnection);
				mySqlCommand.ExecuteNonQuery();
			},"Wrote.*securitylog","Wrote.*patient.*AskToArriveEarly");
		}

		///<summary>One line for each showing, no matter how soon after the one before; a second for the same one is a fault, and so is none.</summary>
		[TestMethod]
		public void AMaskedNumberShown_HasOneLineEachTime() {
			void Write(MySqlConnection mySqlConnection,long userNum) {
				using MySqlCommand mySqlCommand=new MySqlCommand("INSERT INTO securitylog (PermType,UserNum,LogDateTime,LogText,PatNum) VALUES ("+(int)EnumPermType.PatientDOBView+","+userNum+",NOW(),'Date of birth unmasked in Family Module',8000001),("
					+(int)EnumPermType.PatientDOBView+","+userNum+",NOW(),'Date of birth unmasked in Family Module',8000001)",mySqlConnection);
				mySqlCommand.ExecuteNonQuery();
			}
			AssertFound("Patients.ViewBirthdate",TrialUser.Administrator,x => x.ActionWrite=(operationId,userNum,mySqlConnection) => {
				if(operationId==ApiOperations.ShowPatientField.OperationId) {
					Write(mySqlConnection,userNum);
				}
			},"Wrote.*securitylog.*a second one for the same showing");
		}

		///<summary>The relationship goes with the only coverage: some windows take that without asking.</summary>
		[TestMethod]
		public void APlanToChoose_ThatIsMissing_AndAnotherRelationship_AreFound() {
			AssertFound("Select Insurance Plan",TrialUser.Administrator,x => x.ActionOnAnswer=(operationId,jsonObject) => {
				if(((long)jsonObject["PatNum"]!)==8000009) {
					jsonObject["InsSubs"]!.AsArray().RemoveAt(0);
				}
				if(((long)jsonObject["PatNum"]!)==8000011) {
					jsonObject["PatPlans"]![0]!["Relationship"]="Employee";
				}
			},@"PatNum 8000009: Missing result\.Items",@"PatNum 8000011: .*RelatOfOnly");
		}

		///<summary>An amount on the bank's slip, a deposit without a payment that nobody could open any more, a claim's place on its payment, and an outstanding claim of the page before.</summary>
		[TestMethod]
		public void AnInsurancePayment_AndADeposit_ThatAreWrong_AreFound() {
			AssertFound(InsPaymentReads.DEPOSIT,TrialUser.FrontDesk,x => x.ActionOnAnswer=(operationId,jsonObject) => {
				if(jsonObject["Payments"] is JsonArray jsonArray && jsonArray.Count>0) {
					jsonArray[0]!["PayAmt"]=0.01m;
				}
			},"DIFFERENT",@"DepositNum 8000322: .*result\.Payments.*PayAmt");
			AssertFound(InsPaymentReads.DEPOSITS,TrialUser.OneClinic,x => x.ActionOnAnswer=(operationId,jsonObject) => {
				JsonArray jsonArray=jsonObject["Items"]!.AsArray();
				jsonArray.Remove(jsonArray.FirstOrDefault(y => (long)y!["DepositNum"]! ==8000323));
			},"Missing.*8000323");
			AssertFound(InsPaymentReads.PAYMENT,TrialUser.Administrator,x => x.ActionOnAnswer=(operationId,jsonObject) => {
				if(jsonObject["ClaimPaymentNum"] is JsonNode jsonNode && (long)jsonNode==8000321) {//the payment, not the outstanding claims beside it
					jsonObject["Claims"]![1]!["PaymentRow"]=5;
				}
			},@"ClaimPaymentNum 8000321: .*PaymentRow");
			AssertFound(InsPaymentReads.OUTSTANDING,TrialUser.Administrator,x => x.ActionOnAnswer=(operationId,jsonObject) => {
				JsonArray jsonArray=jsonObject["Items"]!.AsArray();
				jsonArray.Remove(jsonArray.FirstOrDefault(y => (long)y!["ClaimNum"]! ==8000324));
			},"Missing.*8000324");
		}

		///<summary>An ERA that only names a claim and is said to be matched with it, and one that is left out.</summary>
		[TestMethod]
		public void TheErasOfAClaim_ThatAreWrong_AreFound() {
			AssertFound(EraWindowReads.OF_CLAIMS,TrialUser.Administrator,x => x.ActionOnAnswer=(operationId,jsonObject) => {
				JsonArray jsonArray=jsonObject["Items"]!.AsArray();
				if(jsonArray.Count==1 && (long)jsonArray[0]!["ClaimNum"]! ==8000803) {
					jsonArray[0]!["IsMatched"]=true;
				}
				if(jsonArray.Count==1 && (long)jsonArray[0]!["ClaimNum"]! ==8000801) {
					jsonArray.RemoveAt(0);
				}
			},@"ClaimNum 8000803: .*IsMatched",@"ClaimNum 8000801: Missing");
		}

		///<summary>What is left of a procedure, a payment that keeps an adjustment where it is, and a recurring charge that failed.</summary>
		[TestMethod]
		public void AnAdjustment_AndARecurringCharge_ThatAreWrong_AreFound() {
			AssertFound(AccountPaymentReads.ADJUSTMENT,TrialUser.FrontDesk,x => x.ActionOnAnswer=(operationId,jsonObject) => {
				if(jsonObject["Procedure"] is JsonObject jsonObjectProcedure) {
					jsonObjectProcedure["PatientPortion"]=0.01m;
				}
				jsonObject["Splits"]!.AsArray().Clear();
			},"DIFFERENT",@"AdjNum 8000331: .*result\.Facts\.Value \(row PatientPortion",@"AdjNum 8000333: .*result\.Splits");
			AssertFound(AccountPaymentReads.HISTORY,TrialUser.Administrator,x => x.ActionOnAnswer=(operationId,jsonObject) => {
				foreach(JsonNode? jsonNode in jsonObject["Items"]!.AsArray().Where(y => (long)y!["RecurringChargeNum"]! ==8000322)) {
					jsonNode!["ChargeStatus"]="ChargeSuccessful";
				}
			},"DIFFERENT","ChargeStatus.*8000322");
		}

		[TestMethod]
		public void AnOrthoClaim_ACase_AndAChart_ThatAreWrong_AreFound() {
			AssertFound(OrthoReads.CLAIMS,TrialUser.Administrator,x => x.ActionOnAnswer=(operationId,jsonObject) => {
				foreach(JsonNode? jsonNode in jsonObject["Items"]!.AsArray().Where(y => (long)y!["PatPlanNum"]! ==8000401)) {
					jsonNode!["SentCount"]=7;
				}
			},"DIFFERENT","NumSent.*8000401");
			AssertFound(OrthoReads.CASE,TrialUser.FrontDesk,x => x.ActionOnAnswer=(operationId,jsonObject) => {
				if(jsonObject["Procedures"]!.AsArray().Count>0) {
					jsonObject["Procedures"]!.AsArray().RemoveAt(1);
				}
				jsonObject["HasSecondaryInsurance"]=false;
			},"DIFFERENT",@"OrthoCaseNum 8000401: .*result\.Procedures",@"result\.Facts\.Value \(row HasSecondaryInsurance");
			AssertFound(OrthoReads.CHART,TrialUser.Administrator,x => x.ActionOnAnswer=(operationId,jsonObject) => {
				foreach(JsonNode? jsonNode in jsonObject["Rows"]!.AsArray().SelectMany(y => y!["Cells"]!.AsArray())) {
					jsonNode!["FieldValue"]="Another";
				}
				jsonObject["Lock"]!["Holder"]="Free";
			},"DIFFERENT",@"result\.Cells\.FieldValue",@"PatNum 8000401.*result\.Facts\.Value \(row UserNumLocked");
		}

		///<summary>A payment on a plan that is missing, a charge's day, and what is left of a procedure.</summary>
		[TestMethod]
		public void APaymentPlan_AndItsCredits_ThatAreWrong_AreFound() {
			AssertFound(PayPlanTrialReads.PLAN,TrialUser.FrontDesk,x => x.ActionOnAnswer=(operationId,jsonObject) => {
				if((long)jsonObject["PayPlan"]!["PayPlanNum"]! ==8000331) {
					jsonObject["Splits"]!.AsArray().RemoveAt(0);
					jsonObject["Charges"]![0]!["ChargeDate"]="2026-01-01";
				}
			},"DIFFERENT",@"PayPlanNum 8000331: .*result\.Charges.*ChargeDate",@"PayPlanNum 8000331: .*result\.Payments",@"PayPlanNum 8000331: .*AmountPaid");
			AssertFound(PayPlanTrialReads.CREDITS,TrialUser.Administrator,x => x.ActionOnAnswer=(operationId,jsonObject) => {
				foreach(JsonNode? jsonNode in jsonObject["Charges"]!.AsArray().Where(y => (long)y!["ProcNum"]! ==8000131)) {
					jsonNode!["LeftAttached"]=1.01m;
				}
			},"DIFFERENT",@"PayPlanNum 8000331, only what is attached: .*RemainingBefore");
		}

		[TestMethod]
		public void AnOperationThatTheServiceDoesNotList_IsSaid() {
			AssertFound("VaccinePats.Refresh",TrialUser.Administrator,x => x.LeaveOut("listVaccinePats"),"NOT SERVED VaccinePats.Refresh: the service does not list listVaccinePats");
		}
		#endregion One fault of each kind

		///<summary>Every way asks and is answered, over one connection each; the last way needs a machine that the stand-in does not have.</summary>
		[TestMethod]
		public void WhereTheTimeGoes_EveryWayIsMeasured_OnOneConnection() {
			using Databases databases=new Databases();
			using ReadsStandIn readsStandIn=new ReadsStandIn(databases.Addresses[0]);
			string text=ReadRun.RunParts(readsStandIn.Address,ReadRun.NamesOfParts.Where(x => !x.StartsWith("Family",StringComparison.Ordinal)).ToArray(),readsStandIn.PathSettings);//the stand-in does not answer that one
			TestContext.WriteLine(text);
			Assert.AreEqual("",string.Join("\r\n",readsStandIn.Problems));
			string[] arrayLines=text.Split("\r\n");
			foreach((string way,int count) in new[] { (CallParts.WAY_PROGRAM,2),(CallParts.WAY_ANSWER_KEPT,2),(CallParts.WAY_WITHOUT_RECORDER,2),(CallParts.WAY_HANDLER,3),(CallParts.WAY_BARE,3) }) {
				string[][] arrayFound=arrayLines.Where(x => x.StartsWith(way+"\t",StringComparison.Ordinal)).Select(x => x.Split('\t')).ToArray();
				Assert.AreEqual(count,arrayFound.Length,way);
				Assert.IsTrue(arrayFound.All(x => x.Length>14),way);
				Assert.IsTrue(arrayFound.All(x => x[13]=="" || x[13]=="1"),way+": more than one connection");
			}
			Assert.AreEqual(3,arrayLines.Count(x => x.StartsWith(CallParts.WAY_CURL_INSIDE+"\tnot measured",StringComparison.Ordinal)));
		}

		#region The lists while the event stream runs
		private FollowAnswer Follow(Action<ReadsStandIn>? action=null) {
			using Databases databases=new Databases();
			using ReadsStandIn readsStandIn=new ReadsStandIn(databases.Addresses[0]);
			action?.Invoke(readsStandIn);
			FollowAnswer followAnswer=ReadRun.Follow(readsStandIn.Address,readsStandIn.PathSettings);
			TestContext.WriteLine(followAnswer.ToString());
			Assert.AreEqual("",string.Join("\r\n",readsStandIn.Problems));
			return followAnswer;
		}

		[TestMethod]
		public void TheLists_FollowTheEventStream() {
			FollowAnswer followAnswer=Follow();
			Assert.AreEqual(0,followAnswer.Problems.Count,followAnswer.ToString());
			StringAssert.Contains(followAnswer.ToString(),"After a reset the 3 lists held were asked for again");
		}

		[TestMethod]
		public void AChangeThatNoEventTells_IsFound() {
			StringAssert.Matches(Follow(x => x.Events.IsSilent=true).ToString(),new Regex("somebody else added did not reach the list.*no event told of it"));
		}

		[TestMethod]
		public void AResetAgainAndAgain_IsFound() {
			StringAssert.Matches(Follow(x => x.Events.IsResetRepeated=true).ToString(),new Regex("One reset was due, and [0-9]+ came"));
		}

		[TestMethod]
		public void AListLeftOutOfTheAnswer_FailsLoudly() {
			string answer=Follow(x => x.ActionOnLists=jsonArray => {//only after the reset, when they are held already
				if(x.Events.IsResetSent) {
					jsonArray.Remove(jsonArray.FirstOrDefault(y => (string?)y!["Name"]=="Sites"));
				}
			}).ToString();
			StringAssert.Matches(answer,new Regex("getReferenceData for .*Sites.* failed with .*Sites"));
		}

		///<summary>An answer from before the change comes after it, as from a server's other thread: it is found, and it takes nothing away.</summary>
		[TestMethod]
		public void AnAnswerOlderThanTheEvent_IsFound_AndTakesNothingAway() {
			string answer=Follow(x => {
				x.FuncAsOfLess=() => x.Events.IsResetSent ? 50 : 0;
				x.ActionOnLists=jsonArray => {
					if(x.Events.IsResetSent && jsonArray.FirstOrDefault(y => (string?)y!["Name"]=="Defs") is JsonObject jsonObject) {
						jsonObject["Version"]="older";
						jsonObject["Rows"]=new JsonArray();
					}
				};
			}).ToString();
			StringAssert.Contains(answer,"is older than the one before it");
			Assert.IsFalse(answer.Contains("newer rows were taken away",StringComparison.Ordinal),answer);
		}
		#endregion The lists while the event stream runs
	}
}
