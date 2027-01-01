// The harness's lists: what is allowed, held together with the parity tables, and what the result says. No database, no service.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;

namespace ApiTrialTests {
	[TestClass]
	[DoNotParallelize]
	public class ListTests {
		private static readonly Difference _difference=new Difference(DifferenceKind.Value,"procedurelog","Discount","4","5","0","2.5");

		private static AllowedDifference MakeAllowed(string action,string valueB) {
			return new AllowedDifference { Action=action,Kind=DifferenceKind.Value,Table="procedurelog",Column="Discount",ValueA="0",ValueB=valueB,ParityRow="PROC 1" };
		}

		[TestMethod]
		public void Allowed_OnlyWhatItSays() {
			AllowedList allowedList=new AllowedList { Entries={ MakeAllowed("Set Complete","2*") } };
			Assert.AreEqual(0,allowedList.GetNotAllowed("Set Complete",new[] { _difference }).Count);
			Assert.AreEqual(1,allowedList.GetNotAllowed("Delete",new[] { _difference }).Count,"another action");
			Assert.AreEqual(1,allowedList.GetNotAllowed("Set Complete",new[] { new Difference(DifferenceKind.Value,"procedurelog","Discount","4","5","0","3.5") }).Count,"another value");
			Assert.AreEqual(1,allowedList.GetNotAllowed("Set Complete",new[] { new Difference(DifferenceKind.Value,"procedurelog","ProcFee","4","5","0","2.5") }).Count,"another column");
			Assert.AreEqual(0,new AllowedList { Entries={ MakeAllowed("*","2.5") } }.GetNotAllowed("Delete",new[] { _difference }).Count,"any action");
			Assert.AreEqual(0,new AllowedList { Entries={ MakeAllowed("*","#.#") } }.GetNotAllowed("Delete",new[] { _difference }).Count,"any digits");
			Assert.AreEqual(1,new AllowedList { Entries={ MakeAllowed("*","#") } }.GetNotAllowed("Delete",new[] { _difference }).Count,"digits are digits");
			Difference differenceSaid=new Difference(DifferenceKind.Said,"said","","","","Closed with: OK","Closed with: OK; "+SideHost.FAILED+"InvalidOperationException: x");
			AllowedList MakeList(string valueB) => new AllowedList { Entries={ new AllowedDifference { Action="Delete",Kind=DifferenceKind.Said,Table="said",ValueA="*",ValueB=valueB,ParityRow="A 1" } } };
			Assert.AreEqual(1,MakeList("Closed with: OK*").GetNotAllowed("Delete",new[] { differenceSaid }).Count,"a failure is not any text");
			Assert.AreEqual(0,MakeList("*"+SideHost.FAILED+"InvalidOperationException: *").GetNotAllowed("Delete",new[] { differenceSaid }).Count,"an entry that names it");
		}

		///<summary>That the direct side broke is a fault the harness notes itself. Only a row of that very action with those very words explains it.</summary>
		[TestMethod]
		public void AFaultOfTheHarness_IsExplainedByItsOwnRowOnly() {
			const string fault="The direct side broke: nothing is known about the action.";
			static AllowedDifference MakeSaid(string action,string valueA) {
				return new AllowedDifference { Action=action,Kind=DifferenceKind.Said,Table="said",ValueA=valueA,ParityRow="PROC 1" };
			}
			AllowedList allowedList=new AllowedList { Entries={ MakeSaid("*",fault),MakeSaid("Merge","*"),MakeSaid("Delete",fault) } };
			Assert.IsFalse(allowedList.IsFaultExplained("Merge",fault),"any action, or any text");
			Assert.IsFalse(allowedList.Entries.Any(x => x.HasHappened));
			Assert.IsTrue(allowedList.IsFaultExplained("Delete",fault));
			CollectionAssert.AreEqual(new[] { "Delete" },allowedList.Entries.Where(x => x.HasHappened).Select(x => x.Action).ToArray());
		}

		[TestMethod]
		public void Allowed_ThatDidNotHappen_IsReported_WhenItsActionRan() {
			AllowedList allowedList=new AllowedList { Entries={ MakeAllowed("Set Complete","2.5"),MakeAllowed("Delete","2.5"),MakeAllowed("Never run","2.5") } };
			allowedList.GetNotAllowed("Set Complete",new[] { _difference });
			CollectionAssert.AreEqual(new[] { "Delete" },allowedList.GetNotSeen(new[] { "Set Complete","Delete" }).Select(x => x.Action).ToArray());
			allowedList.Entries.Add(MakeAllowed("*","3.5"));
			CollectionAssert.AreEqual(new[] { "Delete","*" },allowedList.GetNotSeen(new[] { "Delete" }).Select(x => x.Action).ToArray());
			CollectionAssert.AreEqual(new[] { "Delete" },allowedList.GetNotSeen(new[] { "Delete" },isPart:true).Select(x => x.Action).ToArray(),"a run of single actions: perhaps another action has it");
		}

		///<summary>The script gives the service's commit and the command that stops and starts it to the harness by two names: with one, the commit was run as a program.</summary>
		[TestMethod]
		public void TheCommitAndTheCommandOfTheService_HaveNamesOfTheirOwn() {
			string script=System.IO.File.ReadAllText(RepoFile.Find("tools","ApiTrial","Run-ApiTrial.ps1"));
			StringAssert.Contains(script,"$env:"+TrialSettings.VARIABLE_BUILD+" = $Service\r\n".Replace("\r\n",script.Contains("\r\n",StringComparison.Ordinal) ? "\r\n" : "\n"));
			StringAssert.Contains(script,"$env:"+ServiceSwitch.VARIABLE+" = $ServiceCommand");
			Assert.AreNotEqual(TrialSettings.VARIABLE_BUILD,ServiceSwitch.VARIABLE);
		}

		///<summary>Which part of the program sends a save: the names of the body's members and never a value, and a lambda under the name of its method.</summary>
		[TestMethod]
		public void WhoSends_HasNamesOnly() {
			Assert.AreEqual("AdjAmt,PatNum",WhoSends.GetMembers(System.Text.Encoding.UTF8.GetBytes("{\"PatNum\":12,\"AdjAmt\":5.5}")));
			Assert.AreEqual("(file)",WhoSends.GetMembers(System.Text.Encoding.UTF8.GetBytes("--boundary")));
			Assert.AreEqual("",WhoSends.GetMembers(null));
			Func<string> func=() => WhoSends.GetName(System.Reflection.MethodBase.GetCurrentMethod()!);
			Assert.AreEqual("ListTests.WhoSends_HasNamesOnly",func());
		}

		///<summary>An action is run once more on databases that were just reset when it differs in a table that an allowed difference had left different.</summary>
		[TestMethod]
		public void ADifferenceInATableThatWasApartBefore_IsLookedAtOnceMore() {
			Difference differenceRow=new Difference(DifferenceKind.Deleted,"periomeasure","1","","","IntTooth=1","");
			Difference differenceSaid=new Difference(DifferenceKind.Said,"said","","","","deleted: 4","deleted: 2");
			Assert.IsTrue(TrialRun.IsInTablesApart(new[] { differenceSaid,differenceRow },new[] { "periomeasure" }));
			Assert.IsFalse(TrialRun.IsInTablesApart(new[] { differenceSaid,differenceRow },new[] { "perioexam","said" }));
			Assert.IsFalse(TrialRun.IsInTablesApart(new[] { differenceSaid,differenceRow },Array.Empty<string>()));
		}

		///<summary>The row was the same already in one practice, and in another it was not.</summary>
		[TestMethod]
		public void ARowsTimeThatDidNotMove_IsNotMissed_BesideAChangeOfTheRow() {
			AllowedDifference MakeEntry(string table,string column,bool hasHappened) {
				return new AllowedDifference { Action="Fix",Kind=DifferenceKind.Value,Table=table,Column=column,ValueA="*",ValueB="*",ParityRow="PAT 33",HasHappened=hasHappened };
			}
			AllowedList allowedList=new AllowedList { Entries={ MakeEntry("patient","EstBalance",true),MakeEntry("patient","DateTStamp",false),MakeEntry("patient","BalTotal",false),MakeEntry("claim","DateTStamp",false) } };
			CollectionAssert.AreEqual(new[] { "patient.BalTotal","claim.DateTStamp" },allowedList.GetNotSeen(new[] { "Fix" }).Select(x => x.Table+"."+x.Column).ToArray());
		}

		///<summary>A row of the parity tables that is still to be closed allows nothing.</summary>
		[TestMethod]
		public void OnlyABugOrTheOwner_IsAReason() {
			foreach(string verdict in new[] { "BUG 8","BUGS 10, 11 of part 1","OWNER: [question 4](x.md)","OWNER (the same)","bug 9","decision (the same)","the owner's: \"Yes\"" }) {
				Assert.IsTrue(ParityTable.IsReason(verdict),verdict);
			}
			foreach(string verdict in new[] { "to close, by the API (13)","CLOSE, API 2","the same: read alike","To close by the API","","BUG 4, the rest to close by the API" }) {
				Assert.IsFalse(ParityTable.IsReason(verdict),verdict);
			}
			Dictionary<string,string> dictVerdicts=new Dictionary<string,string> { { "PROC 4","OWNER: question 4" },{ "PROC 5","CLOSE (API)" },{ "PROC 46","FOLLOWS FROM 4: nothing was stored" },
				{ "PROC 47","FOLLOWS FROM 5: x" },{ "PROC 48","FOLLOWS FROM 46: x" },{ "APPT 9","FOLLOWS FROM 4: another note's" } };
			CollectionAssert.AreEqual(new[] { "PROC 4","PROC 46" },dictVerdicts.Keys.Where(x => ParityTable.IsReason(x,dictVerdicts)).ToArray());
		}

		[TestMethod]
		public void EveryAllowedDifference_HasItsParityRow_AndAnActionOfItsArea() {
			Dictionary<string,string> dictVerdicts=ParityTable.Read(RepoFile.Find("docs","port-notes"));
			Assert.IsTrue(dictVerdicts.Count>100 && dictVerdicts.ContainsKey("PROC 1") && dictVerdicts.ContainsKey("TASKS 1"),"The parity tables were not read: "+dictVerdicts.Count);
			List<string> listProblems=new List<string>();
			foreach(string path in Directory.GetFiles(RepoFile.Find("tests","ApiTrialTests","Allowed"),"*.tsv")) {
				string area=Path.GetFileNameWithoutExtension(path);
				if(!Actions.ActionLists.Areas.Contains(area)) {
					listProblems.Add(area+": no such area.");
					continue;
				}
				foreach(AllowedDifference allowedDifference in AllowedList.Read(path).Entries) {
					if(!ParityTable.IsReason(allowedDifference.ParityRow,dictVerdicts)) {
						dictVerdicts.TryGetValue(allowedDifference.ParityRow,out string? verdict);
						listProblems.Add(allowedDifference+": "+(verdict==null ? "no such parity row." : "its verdict is no reason: "+verdict));
					}
					if(allowedDifference.Action!="*" && !Actions.ActionLists.Get(area).Actions.Any(x => x.Name==allowedDifference.Action)
						&& !Actions.ActionLists.Get(area).Races.Any(x => x.Name==allowedDifference.Action)) {
						listProblems.Add(allowedDifference+": no such action.");
					}
				}
			}
			Assert.AreEqual(0,listProblems.Count,string.Join("\r\n",listProblems));
		}

		///<summary>Of two at once in Images, one may be refused whichever comes first, when they are told so. What is lost although both were told that they saved is a fault, and stays one.</summary>
		[TestMethod]
		public void TwoAtOnceInImages_ARefusalIsAllowed_AChangeLostWithoutAWord_IsNot() {
			AllowedList allowedList=AllowedList.Read(RepoFile.Find("tests","ApiTrialTests","Allowed","Images.tsv"));
			HashSet<string> hashSetRaces=Actions.ActionLists.Get("Images").Races.Select(x => x.Name).ToHashSet(StringComparer.Ordinal);
			List<AllowedDifference> listOfRaces=allowedList.Entries.Where(x => hashSetRaces.Contains(x.Action)).ToList();
			foreach(AllowedDifference allowedDifference in listOfRaces.Where(x => x.Kind==DifferenceKind.Said)) {
				Assert.IsTrue(new[] { "on another computer","since it was loaded" }.Any(allowedDifference.ValueB.Contains),"Nobody is told: "+allowedDifference);
				Assert.IsFalse(allowedDifference.ValueA.Contains('*'),"What is lost would not show: "+allowedDifference);
			}
			//Of these the rows alone would not show it: what is said afterwards has to.
			foreach(string race in listOfRaces.Where(x => x.Kind==DifferenceKind.Added && x.Table=="securitylog").Select(x => x.Action).Distinct()) {
				Assert.IsTrue(listOfRaces.Where(x => x.Action==race && x.Kind==DifferenceKind.Said).All(x => x.ValueA.Contains("Lines in the Audit Trail: #")),race);
			}
			int CountNotAllowed(string race,string said,string saidRouted,params Difference[] arrayDifferences) {
				return allowedList.GetNotAllowed(race,arrayDifferences.Append(new Difference(DifferenceKind.Said,"said","1","","",said,saidRouted))).Count;
			}
			const string EFORM="Two save one eForm";
			const string eFormSaved="Answers: 3; Lines in the Audit Trail: 3; Saved: True; Saved: True; Window: FrmEFormFillEdit";
			Difference differenceLine=new Difference(DifferenceKind.Added,"securitylog","","7","","PermType=259, UserNum=6, LogDateTime=2026-12-27 23:56:35, LogText=EForm: Health history from 12/26/2026, PatNum=5, CompName=A",
				"");
			Assert.AreEqual(0,CountNotAllowed(EFORM,eFormSaved,"Answers: 3; Lines in the Audit Trail: 2; Message [OK]: This eForm was changed on another computer. Close it and open it again to see the change. -> OK; "
				+"Saved: False; Saved: True; Window: FrmEFormFillEdit",differenceLine));
			Assert.AreEqual(1,CountNotAllowed(EFORM,eFormSaved,"Answers: 3; Lines in the Audit Trail: 2; Saved: True; Saved: True; Window: FrmEFormFillEdit",differenceLine));
			const string SPLIT="One describes a mount while another splits it";
			const string mountGone="Not split because: ; Single: 2; The mount is there: False; The mount: gone";
			Assert.AreEqual(0,CountNotAllowed(SPLIT,mountGone,"Not split because: ; Refused with ApiDeletedElsewhereException: This mount was deleted on another computer.; Single: 2; The mount is there: False"));
			Assert.AreEqual(1,CountNotAllowed(SPLIT,mountGone,"Not split because: ; Single: 2; The mount is there: False"));
			const string TURN="One describes a picture while another turns it";
			const string bothDone="Description: One; Lines in the Audit Trail: 4; Turned: 90; Window: FrmDocInfo";
			const string told="Message [OK]: This image was changed on another computer. Close it and open it again to see the change. -> OK; ";
			Difference differenceTurned=new Difference(DifferenceKind.Value,"document","DegreesRotated","7","8","90","0");
			Assert.AreEqual(0,CountNotAllowed(TURN,bothDone,"Description: One; Lines in the Audit Trail: 3; "+told+"Turned: 0; Window: FrmDocInfo",differenceTurned));
			Assert.AreEqual(1,CountNotAllowed(TURN,bothDone,"Description: One; Lines in the Audit Trail: 4; Turned: 0; Window: FrmDocInfo",differenceTurned));
			Assert.AreEqual(1,CountNotAllowed(TURN,bothDone,"Description: First; Lines in the Audit Trail: 3; "+told+"Turned: 0; Window: FrmDocInfo",differenceTurned),"One was refused, and the other's is lost.");
		}

		///<summary>Named beside a failure; an entry whose fault is gone fails.</summary>
		[TestMethod]
		public void KnownFaults_AreNamed_AndNoticedWhenGone() {
			KnownFaults knownFaults=new KnownFaults("abc") { Entries={ new KnownFault { Area="*",OperationId="setUserOdPrefs",Status="400",What="refuses" },
				new KnownFault { Area="Patients",OperationId="*",Status="5*",What="old rows" },new KnownFault { Area="*",OperationId="*",Status="500",What="anywhere" } } };
			string note="to look at, it explains nothing by itself: ";
			CollectionAssert.AreEqual(new[] { note+"a known fault of the service at abc: setUserOdPrefs 400: refuses" },knownFaults.Find("Tasks","x",new[] { "getTask 200 r1","setUserOdPrefs 400 r2" }));
			CollectionAssert.AreEqual(new[] { note+"a known fault of the service at abc: * 5*: old rows",note+"a known fault of the service at abc: * 500: anywhere" },
				knownFaults.Find("Patients","x",new[] { "getPatient 500 r1" }));
			Assert.AreEqual(0,knownFaults.GetGone("Tasks",new[] { "getTask 200 r1" }).Count,"Not called: nothing is known.");
			Assert.AreEqual(0,knownFaults.GetGone("Tasks",new[] { "setUserOdPrefs 200 r1","setUserOdPrefs 400 r2" }).Count);
			StringAssert.Contains(string.Join("|",knownFaults.GetGone("Tasks",new[] { "setUserOdPrefs 200 r1" })),"gone, take it off KnownFaults/abc.tsv: setUserOdPrefs");
			StringAssert.Contains(string.Join("|",knownFaults.GetGone("Patients",new[] { "getPatient 200 r1" })),"old rows");
			KnownFaults knownFaultsSometimes=new KnownFaults("abc") { Entries={ new KnownFault { Area="*",OperationId="splitClaim",Status="409?",What="after a stop" } } };
			Assert.AreEqual(1,knownFaultsSometimes.Find("Tasks","x",new[] { "splitClaim 409 r1" }).Count);
			Assert.AreEqual(0,knownFaultsSometimes.Find("Tasks","x",new[] { "splitClaim 200 r1" }).Count);
			Assert.AreEqual(0,knownFaultsSometimes.GetGone("Tasks",new[] { "splitClaim 200 r1" }).Count,"Another case: nothing is known.");
			KnownFaults knownFaultsEmpty=new KnownFaults("abc") { Entries={ new KnownFault { Area="Tasks",OperationId="*",Status=KnownFaults.EMPTY_FORMS,What="old rows keep 0000-00-00" } } };
			Assert.AreEqual(0,knownFaultsEmpty.GetGone("Tasks",new[] { "getTask 200 r1" }).Count,"No answer shows it: the values do.");
		}

		///<summary>What only the reads leave behind, or leave to the next save, is no difference with the reads on. One word more in it is one, and so is the other side.</summary>
		[TestMethod]
		public void WhatOnlyTheReadsWrite_IsOfReads_AndNothingElse() {
			const string NOTE="PatNum=8000904, OrthoMonthsTreatOverride=-1, SecDateTEntry=2026-12-30 17:20:22, SecDateTEdit=2026-12-30 17:20:22";
			const string OPENED="PermType=5, UserNum=6000002, LogDateTime=2026-12-30 17:13:48, PatNum=39800002, CompName=TRIAL-COMPUTER";
			Assert.IsTrue(new Difference(DifferenceKind.Added,"securitylog","","","48800030","",OPENED).IsOfReads);
			Assert.IsTrue(new Difference(DifferenceKind.Added,"patientnote","","8000904","",NOTE,"").IsOfReads);
			Assert.IsTrue(new Difference(DifferenceKind.Value,"patient","ImageFolder","8000904","39800002","ExampleRobin8000904","").IsOfReads);
			const string MISSING="Message [OK, Cancel]: Cannot send claim until missing/invalid data is fixed:\r\nBilling Prov FName,Billing Prov NPI";
			Assert.IsTrue(new Difference(DifferenceKind.Said,"said","2","","",MISSING,MISSING.Replace(",Billing",", Billing")).IsOfReads);
			Assert.IsFalse(new Difference(DifferenceKind.Said,"said","2","","",MISSING,MISSING+", Clinic zip").IsOfReads);
			Assert.IsFalse(new Difference(DifferenceKind.Added,"securitylog","","7002508","",OPENED,"").IsOfReads,"The service left a line out.");
			Assert.IsFalse(new Difference(DifferenceKind.Added,"securitylog","","","48800030","",OPENED+", LogText=A treatment plan was changed.").IsOfReads);
			Assert.IsFalse(new Difference(DifferenceKind.Added,"securitylog","","","48800030","",OPENED.Replace("PermType=5","PermType=38")).IsOfReads);
			Assert.IsFalse(new Difference(DifferenceKind.Added,"patientnote","","8000904","",NOTE+", Medical=Sample","").IsOfReads);
			Assert.IsFalse(new Difference(DifferenceKind.Added,"patientnote","","","8000904","",NOTE).IsOfReads);
			Assert.IsFalse(new Difference(DifferenceKind.Value,"patient","ImageFolder","8000904","39800002","ExampleRobin8000904","Other").IsOfReads);
			Assert.IsFalse(new Difference(DifferenceKind.Value,"patient","LName","8000904","39800002","Example","").IsOfReads);
			Assert.IsTrue(new Difference(DifferenceKind.Value,"securitylog","LogSource","7002507","48800009","0","100").IsOfReads);
			Assert.IsFalse(new Difference(DifferenceKind.Value,"securitylog","LogSource","7002507","48800009","0","23").IsOfReads);
		}

		///<summary>A fault explains only the differences it names, only in its action and only when it was met; one difference that nothing explains, and the action is not known.</summary>
		[TestMethod]
		public void AnAction_IsKnown_OnlyWhenEveryDifferenceIsExplained() {
			KnownFaults knownFaults=new KnownFaults("abc") { Entries={
				new KnownFault { Area="Patients",OperationId="deleteReferral",Status="204?",What="sent again",Differences=new[] { "Request request: direct [], routed [* sent again *]" } },
				new KnownFault { Area="Patients",Action="Saved [old *",OperationId="*",Status="2*",What="order",Differences=new[] { "~Value patient.Note *" } } } };
			Difference differenceAgain=new Difference(DifferenceKind.Request,"request","","","","","deleteReferral 204 r1 sent again with the same key gave another answer");
			Difference differenceSignal=new Difference(DifferenceKind.Signal,"signalod","","","","","FKeyType=Undefined, IType=93");
			Difference differenceOrder=new Difference(DifferenceKind.Value,"patient","Note","1","1","a, b","b, a");
			Difference differenceOther=new Difference(DifferenceKind.Value,"patient","Note","1","1","a, b","b, c");
			string[] arrayRequests=new[] { "deleteReferral 204 r1" };
			Assert.AreEqual("deleteReferral 204?: sent again",knownFaults.Explain("Patients","Deleted",arrayRequests,differenceAgain));
			Assert.AreEqual("",knownFaults.Explain("Patients","Deleted",new[] { "deleteReferral 409 r1" },differenceAgain),"The fault was not met.");
			Assert.AreEqual("",knownFaults.Explain("Tasks","Deleted",arrayRequests,differenceAgain));
			Assert.AreEqual("",knownFaults.Explain("Patients","Deleted",arrayRequests,differenceSignal),"Another difference of the same operation.");
			Assert.AreEqual("",knownFaults.Explain("Patients","Deleted",arrayRequests,differenceOrder),"Another action.");
			Assert.AreNotEqual("",knownFaults.Explain("Patients","Saved [old 7]",arrayRequests,differenceOrder));
			Assert.AreEqual("",knownFaults.Explain("Patients","Saved [old 7]",arrayRequests,differenceOther),"Not only the order.");
			Assert.AreNotEqual("",knownFaults.Explain("Patients","Saved [old 7]",arrayRequests,new Difference(DifferenceKind.Value,"patient","Note","1","1","eForm #12: a, b","eForm #7: b, a")),
				"Each side has its own number of the form.");
			ActionResult actionResult=new ActionResult { Name="Deleted",DifferencesNotAllowed={ differenceAgain,differenceSignal },Explanations={ { differenceAgain,"sent again" } } };
			TrialResult trialResult=new TrialResult("Patients",new[] { "referral" },true) { Actions={ actionResult } };
			StringAssert.Contains(actionResult.ToString(),"DIFFERENT, 1 of 2 unexplained");
			StringAssert.Contains(actionResult.ToString(),"UNEXPLAINED Signal signalod");
			StringAssert.Contains(trialResult.ToString(),"Different actions 1: in 0 a known fault explains every difference, 1 with a difference that nothing explains: Deleted (1)");
			actionResult.Explanations.Add(differenceSignal,"the signal");
			StringAssert.Contains(actionResult.ToString(),"DIFFERENT in a known way");
			StringAssert.Contains(trialResult.ToString(),"Different actions 1: in 1 a known fault explains every difference, 0 with a difference that nothing explains");
			Assert.IsFalse(trialResult.IsGood,"Known is not allowed.");
		}

		///<summary>What only the list outside the repository explains is counted under a heading of its own, and the result says so also when it explains nothing.</summary>
		[TestMethod]
		public void APrivateList_IsCountedByItself() {
			string path=Path.Combine(Path.GetTempPath(),"opms-api-trial-list-"+Guid.NewGuid().ToString("N")+".tsv");
			try {
				File.WriteAllText(path,"# a list\r\nPatients\t*\tsaveExample\t200?\tan example\tSignal signalod*\r\n");
				KnownFaults knownFaults=KnownFaults.Read("no such build",path);
				Difference difference=new Difference(DifferenceKind.Signal,"signalod","","","","","IType=93");
				KnownFault knownFault=knownFaults.FindFor("Patients","Saved",new[] { "saveExample 200 r1" },difference)!;
				Assert.IsTrue(knownFaults.HasPrivateList && knownFault.IsPrivate);
				Assert.AreEqual("private list: saveExample 200?: an example",knownFault.ToString());
				ActionResult actionResult=new ActionResult { Name="Saved",DifferencesNotAllowed={ difference },Explanations={ { difference,knownFault.ToString() } },ExplainedByPrivateList={ difference } };
				TrialResult trialResult=new TrialResult("Patients",new[] { "referral" },true) { HasPrivateList=true,Actions={ actionResult } };
				StringAssert.Contains(actionResult.ToString(),"DIFFERENT in a known way, explained by the private list");
				StringAssert.Contains(trialResult.ToString(),"NOT QUIET, explained by the private list: 1: Saved (1)");
				StringAssert.Contains(trialResult.ToString(),"; unexplained 0; explained by the private list 1; problems");
				Assert.IsFalse(trialResult.IsGood);
				StringAssert.Contains(new TrialResult("Patients",new[] { "referral" },true) { HasPrivateList=true }.ToString(),"explained by the private list: 0");
				Assert.IsFalse(new TrialResult("Patients",new[] { "referral" },true).ToString().Contains("private list"));
			}
			finally {
				File.Delete(path);
			}
			Assert.IsFalse(KnownFaults.Read("no such build").HasPrivateList);
			Assert.ThrowsExactly<FileNotFoundException>(() => KnownFaults.Read("no such build",path),"A path that is wrong is not taken for an empty list.");
		}

		///<summary>Two at once: of the two orders the one that a known fault explains is nearer, also when it differs in more.</summary>
		[TestMethod]
		public void TwoAtOnce_TheNearerOrder_IsTheOneWithLessUnexplained() {
			KnownFaults knownFaults=new KnownFaults("abc") { Entries={ new KnownFault { Area="Claims",OperationId="saveClaimEdit",Status="200?",What="no line",Differences=new[] { "Added securitylog *" } } } };
			List<Difference> listKnown=new[] { "5","6" }.Select(x => new Difference(DifferenceKind.Added,"securitylog","",x,"","LogText=Claim saved","")).ToList();
			List<Difference> listOther=new List<Difference> { new Difference(DifferenceKind.Value,"claim","ClaimFee","1","1","80","90") };
			string[] arrayRequests=new[] { "saveClaimEdit 200 r1" };
			Assert.AreSame(listKnown,knownFaults.GetNearer("Claims","Two at once",arrayRequests,listOther,listKnown));
			Assert.AreSame(listKnown,knownFaults.GetNearer("Claims","Two at once",arrayRequests,listKnown,listOther));
			Assert.AreSame(listOther,knownFaults.GetNearer("Claims","Two at once",new string[0],listKnown,listOther),"The fault was not met.");
		}

		///<summary>The list's own words for a time that only one side wrote are those of the report.</summary>
		[TestMethod]
		public void KnownFaults_ATimeOnlyOneSideWrote_IsMetByTheListsWords() {
			Difference difference=new Difference(DifferenceKind.Value,"procedurelog","DateTStamp","5","5","2026-12-25 04:00:00","2026-12-26 02:21:52",Comparer.HINT_ONE_SIDE_WROTE);
			Assert.AreNotEqual("",KnownFaults.Read("67266a27").Explain("Procedures","Database Maintenance fixes ProcedurelogFixInvalidToothranges",new[] { "runProceduresMaintenanceCheck 200 r1" },
				difference));
		}

		///<summary>A new row through the API with the empty value where the class starts with another is told as that; a row that was there before is not.</summary>
		[TestMethod]
		public void AColumnLeftEmpty_IsToldWithTheClassesDefault() {
			ClassDefaults classDefaults=new ClassDefaults(new[] { new[] { "patient","BillingCycleDay","class","1" },new[] { "patient","SecDateEntry","insert","now" } });
			TableShape tableShape=new TableShape("patient",new[] { "PatNum","City","BillingCycleDay" },new[] { "PatNum" },true);
			TableRows Make(params string[][] rows) {
				return new TableRows(tableShape,rows.Select(x => new Row(tableShape,x)));
			}
			SideResult sideResult=new SideResult();
			sideResult.Add(Make(new[] { "1","","0" }),Make(new[] { "1","","0" },new[] { "2","","0" },new[] { "3","","5" }));
			string Tell(Difference difference) {
				return classDefaults.AddHints(new[] { difference },sideResult).Single().Hint;
			}
			StringAssert.Contains(Tell(new Difference(DifferenceKind.Value,"patient","BillingCycleDay","9","2","1","0")),"BillingCycleDay is empty, the class starts with 1");
			StringAssert.Contains(Tell(new Difference(DifferenceKind.Added,"patient","","","2","","PatNum=2")),"the class starts with 1");
			Assert.AreEqual("",Tell(new Difference(DifferenceKind.Value,"patient","City","9","2","Salem","")),"The class says nothing about it.");
			Assert.AreEqual("",Tell(new Difference(DifferenceKind.Value,"patient","BillingCycleDay","1","1","1","0")),"Not a new row.");
			Assert.AreEqual("",Tell(new Difference(DifferenceKind.Value,"patient","BillingCycleDay","9","3","1","5")),"Not empty.");
			CollectionAssert.AreEqual(new[] { "patient" },classDefaults.GetTables(new[] { "patient","popup" }).ToArray());
		}

		///<summary>An old row's 0000-00-00 or NULL that stays is known as a class: told once for each table, counted, and still a difference.</summary>
		[TestMethod]
		public void EmptyValuesInAnotherForm_AreToldOnceForEachTable() {
			ActionResult actionResult=new ActionResult { Name="Saved",AreEmptyFormsKnown=true };
			foreach((string column,string valueA,string valueB) in new[] { ("DateEntry","0001-01-01 00:00:00","0000-00-00 00:00:00"),("ProcDate","0001-01-01","NULL"),("Remarks","","NULL") }) {
				actionResult.DifferencesNotAllowed.Add(new Difference(DifferenceKind.Value,"claimproc",column,"1","2",valueA,valueB));
			}
			StringAssert.Contains(actionResult.ToString(),"known: empty values of claimproc stay as they were stored, 3: DateEntry, ProcDate, Remarks");
			Assert.IsFalse(actionResult.ToString().Contains("Value claimproc"),actionResult.ToString());
			TrialResult trialResult=new TrialResult("Procedures",new[] { "claimproc" },true) { Actions={ actionResult } };
			StringAssert.Contains(trialResult.ToString(),"3 in 1 actions, in claimproc");
			Assert.IsFalse(trialResult.IsGood,"Known is not allowed.");
			actionResult.DifferencesNotAllowed.Add(new Difference(DifferenceKind.Value,"claimproc","DateCP","1","2","2026-01-02","0000-00-00"));
			StringAssert.Contains(actionResult.ToString(),"Value claimproc.DateCP");
			Assert.IsFalse(new Difference(DifferenceKind.Value,"claimproc","Remarks","1","2","NULL","").IsEmptyForm,"The other way round: not the class.");
		}

		[TestMethod]
		public void KnownFaults_NameOperationsAndAreas_ThatThereAre() {
			foreach(string path in Directory.GetFiles(RepoFile.Find("tests","ApiTrialTests","KnownFaults"),"*.tsv")) {
				foreach(KnownFault knownFault in KnownFaults.Read(Path.GetFileNameWithoutExtension(path)).Entries) {
					Assert.IsTrue(knownFault.OperationId=="*" || RequestRecorder._arrayOperations.Any(x => x.OperationId==knownFault.OperationId),knownFault.ToString());
					Assert.IsTrue(knownFault.Area=="*" || Actions.ActionLists.Areas.Contains(knownFault.Area),knownFault.ToString());
				}
			}
		}

		///<summary>What the program's own table classes say about their columns.</summary>
		[TestMethod]
		public void TableClasses_TellReferencesAndTimes() {
			TableShape[] arrayShapes=new[] {
				new TableShape("patient",new[] { "PatNum" },new[] { "PatNum" },true),new TableShape("procedurelog",new[] { "ProcNum","CodeNum","SecDateEntry" },new[] { "ProcNum" },true),
				new TableShape("procnote",new[] { "ProcNoteNum","ProcNum","EntryDateTime","Note" },new[] { "ProcNoteNum" },true),new TableShape("appointment",new[] { "AptNum","PatNum" },new[] { "AptNum" },true),
				new TableShape("histappointment",new[] { "HistApptNum","PatNum","AptNum" },new[] { "HistApptNum" },true),
				new TableShape("disease",new[] { "DiseaseNum","ProbStatus" },new[] { "DiseaseNum" },true),new TableShape("icd9",new[] { "ICD9Num" },new[] { "ICD9Num" },true),
				new TableShape("procmultivisit",new[] { "ProcMultiVisitNum","SecDateTEntry","PatNum" },new[] { "ProcMultiVisitNum" },true),
				new TableShape("providererx",new[] { "ProviderErxNum","PatNum","NationalProviderID" },new[] { "ProviderErxNum" },true) };
			ColumnRules columnRules=new ColumnRules();
			columnRules.AddFromClasses(RepoFile.Find("OpenPmsDentalBusiness","TableTypes"),arrayShapes.ToDictionary(x => x.Name));
			string Tell(string table,string column) {
				TableShape tableShape=arrayShapes.Single(x => x.Name==table);
				ColumnRule columnRule=columnRules.Get(tableShape,tableShape.GetPosition(column),new Row(tableShape,new string?[tableShape.Columns.Count]));
				return (columnRule.Kind+" "+string.Join(",",columnRule.Tables)).Trim();
			}
			Assert.AreEqual("Reference procedurelog",Tell("procnote","ProcNum"));
			Assert.AreEqual("Time",Tell("procnote","EntryDateTime"));
			Assert.AreEqual("Plain",Tell("procnote","Note"));
			Assert.AreEqual("Time",Tell("procedurelog","SecDateEntry"));
			Assert.AreEqual("Plain",Tell("procedurelog","CodeNum"),"Its table is not among these.");
			Assert.AreEqual("Reference patient",Tell("histappointment","PatNum"),"Copied from Appointment.");
			Assert.AreEqual("Reference appointment",Tell("histappointment","AptNum"),"The appointment's own number, copied.");
			Assert.AreEqual("Reference patient",Tell("providererx","PatNum"),"A property with its field behind it.");
			Assert.AreEqual("Plain",Tell("providererx","NationalProviderID"));
			Assert.AreEqual("Plain",Tell("disease","ProbStatus"),"The column before it, taken out as a comment, named another table.");
			Assert.AreEqual("Reference patient",Tell("procmultivisit","PatNum"),"The class holds it as a property.");
			Assert.AreEqual("Time",Tell("procmultivisit","SecDateTEntry"),"The same.");
			Assert.AreEqual("Plain",Tell("providererx","NationalProviderID"),"What is said of the property before it is not said of this one.");
		}

		///<summary>A run would stop at its start.</summary>
		[TestMethod]
		public void EveryTableOfColumnsTsv_IsInANewDatabase() {
			HashSet<string> hashSetTables=new HashSet<string>(Regex.Matches(File.ReadAllText(RepoFile.Find("db","init","new-database.sql")),@"CREATE TABLE (?:IF NOT EXISTS )?`(\w+)`")
				.Select(x => x.Groups[1].Value),StringComparer.OrdinalIgnoreCase);
			Assert.IsTrue(hashSetTables.Contains("patient"));
			Assert.AreEqual("",string.Join("\n",Tsv.Read(RepoFile.Find("tests","ApiTrialTests","Columns.tsv"),6)
				.SelectMany(x => x[4].Split(',').Prepend(x[0]).Where(y => y!="" && !hashSetTables.Contains(y)).Select(y => x[0]+"."+x[1]+": "+y))));
		}

		[TestMethod]
		public void EveryAction_HasANameOfItsOwn_AndEveryArea_ItsTables() {
			foreach(string area in Actions.ActionLists.Areas) {
				List<string> listNames=Actions.ActionLists.Get(area).Actions.Select(x => x.Name).Concat(Actions.ActionLists.Get(area).Races.Select(x => x.Name)).ToList();
				Assert.AreEqual(listNames.Count,listNames.Distinct().Count(),area+": two actions have one name.");
				Assert.IsTrue(area==Actions.ActionLists.HARNESS || Actions.ActionLists.GetTables(area).Count>0,area+": its track has no tables in DirectWriters.tsv.");
			}
		}

		///<summary>What was compared and what was not are said apart, and an area without a comparison is not good.</summary>
		[TestMethod]
		public void TheResult_SaysWhatWasNotCompared() {
			TrialResult trialResult=new TrialResult("Procedures",new[] { "procedurelog","procnote" });
			Assert.IsFalse(trialResult.IsGood,"nothing ran");
			trialResult.Actions.Add(new ActionResult { Name="A question" });
			Assert.IsFalse(trialResult.IsGood,"nothing compared");
			trialResult.Actions.Add(new ActionResult { Name="Set Complete",TablesChanged=new List<string> { "procedurelog","signalod" } });
			trialResult.Actions.Add(new ActionResult { Name="A lab's link",SkippedBecause="needs a laboratory's account" });
			Assert.IsTrue(trialResult.IsGood);
			StringAssert.Contains(trialResult.ToString(),"Actions run 2, skipped 1; tables compared with changes 2; tables of the area not touched 1: procnote");
			ActionResult actionResult=new ActionResult { Name="A button that is off",HasChangedNothing=true };
			trialResult.Actions.Add(actionResult);
			Assert.IsFalse(trialResult.IsGood,"Two sides that do nothing are always the same.");
			StringAssert.Contains(trialResult.ToString(),"PROBLEM it did nothing on either side, and does not say why (TrialAction.ChangesNothing): A button that is off");
			actionResult.ChangesNothingBecause="the window is cancelled";
			Assert.IsTrue(trialResult.IsGood);
			StringAssert.Contains(trialResult.ToString(),"Changed nothing on either side 1, so only what is said was compared: 1 the window is cancelled");
			trialResult.Actions[1].HasChangedBoth=true;
			trialResult.Actions[1].DifferencesNotAllowed.Add(_difference);
			StringAssert.Contains(trialResult.ToString(),"COUNTS changed something on both sides 1; on one side only 1; nothing, with a reason 1, without one 0; skipped 1 (1 needs a laboratory's account); unexplained 1; problems 0");
			Assert.IsFalse(trialResult.IsGood);
		}

		///<summary>An action whose window lost what it needs does nothing on both sides, or only writes the place of the window: equal, and nothing is proven.</summary>
		[TestMethod]
		public void AnActionThatChangedNothingOnTheDirectSide_IsVoid() {
			SortedDictionary<string,int> Rows(params string[] arrayTables) {
				return new SortedDictionary<string,int>(arrayTables.ToDictionary(x => x,x => 1),StringComparer.Ordinal);
			}
			Assert.AreEqual("the direct side changed nothing",ActionResult.GetVoidReason(Rows(),false,false));
			Assert.AreEqual("the direct side changed only computerpref, securitylog",ActionResult.GetVoidReason(Rows("securitylog","computerpref"),false,false));
			Assert.AreEqual("",ActionResult.GetVoidReason(Rows("computerpref","patient"),false,false));
			Assert.AreEqual("",ActionResult.GetVoidReason(Rows(),true,false),"A file is a change too.");
			Assert.AreEqual("the direct side failed",ActionResult.GetVoidReason(Rows("patient"),false,true));
			TrialResult trialResult=new TrialResult("PatientMerge",new[] { "patient" });
			trialResult.Actions.Add(new ActionResult { Name="Merged",HasChangedBoth=true,RowsChangedDirect=Rows("patient"),TablesChanged=new List<string> { "patient" } });
			Assert.IsFalse(trialResult.ToString().Contains("VOID",StringComparison.Ordinal));
			StringAssert.Contains(trialResult.ToString(),"direct rows: patient 1");
			trialResult.Actions.Add(new ActionResult { Name="Merged by nobody",VoidBecause="the direct side changed nothing" });
			StringAssert.Contains(trialResult.ToString(),"  VOID 1, they prove nothing: Merged by nobody (the direct side changed nothing)");
		}

		///<summary>Two sides that are both the program itself are the same in every action: such a run is no pass, and the first line under the title says so.</summary>
		[TestMethod]
		public void ARunPastTheApi_IsNoPass() {
			TrialResult Make(string user,params string[] arrayOperationIds) {
				TrialResult trialResultNew=new TrialResult("Appointments",new[] { "appointment" },true) { User=user };
				trialResultNew.OperationIds.UnionWith(arrayOperationIds);
				trialResultNew.Actions.Add(new ActionResult { Name="Made",HasChangedBoth=true,TablesChanged=new List<string> { "appointment" } });
				return trialResultNew;
			}
			string own=TrialResult.GetOwnOperations(ApiArea.Appointments)[0];
			Assert.IsTrue(Make("",own).IsGood);
			foreach(TrialResult trialResult in new[] { Make(""),Make("",TrialResult.GetOwnOperations(ApiArea.Patients)[0]),Make("trial.dayslimit") }) {
				Assert.IsFalse(trialResult.IsGood);
				StringAssert.StartsWith(trialResult.ToString().Split("\r\n")[1],"  PROBLEM NOT ROUTED: no operation of Appointments was called.");
				StringAssert.Contains(trialResult.ToString(),"; problems 1");
			}
			TrialResult trialResultRefused=Make("trial.nopermission");
			trialResultRefused.Actions[0].Requests.Add(own+" 403 r1");
			Assert.AreEqual(0,trialResultRefused.GetAreasNotCalled().Count,"Refused is asked.");
			TrialResult trialResultTwo=Make("",own);
			trialResultTwo.AreasTested.Add(ApiArea.Patients);
			Assert.IsFalse(trialResultTwo.IsGood,"Each area by itself.");
			CollectionAssert.AreEqual(new[] { ApiArea.Patients },trialResultTwo.GetAreasNotCalled());
			trialResultTwo.AreasWithoutOperations=new Dictionary<ApiArea,string> { { ApiArea.Patients,"it only reads the lists" } };
			Assert.IsTrue(trialResultTwo.IsGood);
			StringAssert.Contains(trialResultTwo.ToString(),"No operation of Patients has to be called: it only reads the lists");
			TrialResult trialResultClosed=new TrialResult("Appointments",new[] { "appointment" },true) { User="trial.nopermission" };
			trialResultClosed.Actions.Add(new ActionResult { Name="Made",HasChangedNothing=true,ChangesNothingBecause=TrialResult.NOT_ALLOWED });
			Assert.IsTrue(trialResultClosed.IsGood,"Nothing of it can be begun.");
			trialResultClosed.Actions.Add(new ActionResult { Name="Paid",TablesChanged=new List<string> { "payment" },Requests={ "savePayment 200 r2" } });
			Assert.AreEqual(0,trialResultClosed.GetAreasNotCalled().Count,"All that the user may do of it is a neighbour's.");
			trialResultClosed.Actions[1].Requests.Clear();
			Assert.AreEqual(1,trialResultClosed.GetAreasNotCalled().Count,"The neighbour was not asked.");
			Assert.IsTrue(new TrialResult("Appointments",new[] { "appointment" }) { Actions={ new ActionResult { TablesChanged=new List<string> { "appointment" } } } }.IsGood,"direct against direct");
		}

		[TestMethod]
		public void ARunPastTheApi_IsStoppedEarly() {
			TrialResult trialResult=new TrialResult("Appointments",new[] { "appointment" },true);
			for(int i=0;i<TrialResult.MAX_CHANGES_WITHOUT_REQUEST;i++) {
				Assert.IsFalse(trialResult.IsNothingAsked(),"after "+i);
				trialResult.Actions.Add(new ActionResult { Name="Cancelled",HasChangedNothing=true });
				trialResult.Actions.Add(new ActionResult { Name="Made",HasChangedBoth=true });
			}
			Assert.IsTrue(trialResult.IsNothingAsked());
			trialResult.Actions[^1].Requests.Add("createAppointment 409 r1");
			Assert.IsFalse(trialResult.IsNothingAsked(),"It was asked, and refused.");
		}

		///<summary>What such a run costs an hour of the kit to show: an area's own API area is on in its row.</summary>
		[TestMethod]
		public void EveryAreaUnderTest_IsOnOnTheRoutedSide() {
			foreach(string area in Actions.ActionLists.Areas.Where(x => x!=Actions.ActionLists.HARNESS)) {
				Actions.ActionList actionList=Actions.ActionLists.Get(area);
				Assert.IsTrue(Enum.TryParse(area,out ApiArea apiArea),area+" is no area of ApiArea.");
				List<ApiArea> listMissing=actionList.AreasTestedToo.Prepend(apiArea).Except(actionList.AreasRouted).ToList();
				Assert.AreEqual(0,listMissing.Count,area+": not on in its row of ActionLists.cs: "+string.Join(", ",listMissing));
				Assert.IsFalse(actionList.AreasWithoutOperations.Values.Any(string.IsNullOrWhiteSpace),area+": an exception without a reason.");
			}
		}

		[TestMethod]
		public void WordsOfActions_CanBeSeveral() {
			Assert.IsTrue(TrialRun.IsAskedFor("Set Complete",""));
			Assert.IsTrue(TrialRun.IsAskedFor("Set Complete","a recall;;set comp"));
			Assert.IsTrue(TrialRun.IsAskedFor("An old row is deleted","a recall;;An old row is deleted [zero-date"));
			Assert.IsFalse(TrialRun.IsAskedFor("Set Complete","a recall;;An old row is deleted [zero-date"));
		}

		///<summary>Both windows of a race are open, or the second one finds it done; what each of them says still counts.</summary>
		[TestMethod]
		public void AWindowOfARace_CountsOnce() {
			Assert.AreEqual("Closed with: OK; Closed with: OK; Window: FormA; Window: FormB",
				TrialRun.JoinSaid(new[] { "Window: FormB","Window: FormA","Closed with: OK","Window: FormA","Closed with: OK" }));
		}

		///<summary>A race ends in one of several right ways, and a part of an action's old rows does not have what is allowed for another one.</summary>
		[TestMethod]
		public void WhatIsAllowed_NeedNotHappenInARace_NorInAPartOfTheOldRows() {
			Actions.ActionList actionList=new Actions.ActionList("",Array.Empty<ApiArea>(),Array.Empty<TrialAction>(),
				new[] { new TrialRace("Two delete one recall",x => { },x => { },x => { },x => { }) });
			Assert.IsTrue(TrialRun.MustHappen(actionList,"","An old row is deleted"));
			Assert.IsTrue(TrialRun.MustHappen(actionList,"a recall;;old row","An old row is deleted"));
			Assert.IsFalse(TrialRun.MustHappen(actionList,"a recall;;An old row is deleted [zero-date","An old row is deleted"));
			Assert.IsFalse(TrialRun.MustHappen(actionList,"","Two delete one recall"));
		}

		///<summary>Without the right to the module nothing of its area can be begun: that is a good run of that user, but not of another action's silence.</summary>
		[TestMethod]
		public void AnAreaClosedToTheUserOfTheRun_IsGood() {
			TrialResult trialResult=new TrialResult("Procedures",new[] { "procedurelog" }) { User="trial.nopermission" };
			Assert.IsFalse(trialResult.IsGood,"nothing ran");
			trialResult.Actions.Add(new ActionResult { Name="Set Complete",HasChangedNothing=true,ChangesNothingBecause=TrialResult.NOT_ALLOWED });
			Assert.IsTrue(trialResult.IsGood);
			trialResult.Actions.Add(new ActionResult { Name="Edit Procedure is cancelled",HasChangedNothing=true,ChangesNothingBecause="the window is cancelled" });
			Assert.IsFalse(trialResult.IsGood,"nothing compared");
		}
	}
}
