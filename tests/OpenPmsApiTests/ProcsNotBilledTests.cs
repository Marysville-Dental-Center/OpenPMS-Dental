// READS-REPORTS (docs/port-notes/READS-REPORTS.md, "New Claims in Procedures Not Billed"): which procedures go on one claim, by what the report's answer says of them; and the window's New Claims through the stand-in
// of the API: one request for each group, nothing else asked, and what staff see of it. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using BPROCTests;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ReportsArea;
using OpenPmsTestsShared;
using Crud=OpenPmsDentalBusiness.Crud;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ProcsNotBilledGroupsTests {
		private static readonly DateTime _day=new DateTime(2026,3,5);

		private static ProcOfNotBilled Proc(long procNum,long patNum=1,string made="",string coverages="Primary",long clinicNum=0,string place="Office",string diagnoses="",bool isSelected=true,int day=0) {
			string[] Split(string text) => text.Split(',',StringSplitOptions.RemoveEmptyEntries);
			return new ProcOfNotBilled { ProcNum=procNum,PatNum=patNum,ClaimsMade=Split(made),Coverages=Split(coverages),ClinicNum=clinicNum,PlaceService=place,DiagnosticCodes=Split(diagnoses),IsSelected=isSelected,
				Date=_day.AddDays(day) };
		}

		///<summary>For each group the patient, the procedures, the claims that are there (P, S, T) and how many can come.</summary>
		private static string Show(List<ProcsNotBilledGroup> listGroups) {
			return string.Join("; ",listGroups.Select(x => x.PatNum+": "+string.Join(",",x.ProcNums)+(x.HasPriClaim ? " P" : "")+(x.HasSecClaim ? " S" : "")+(x.HasTertiaryClaim ? " T" : "")+" -> "+x.CountClaims));
		}

		private static string Make(bool isAutoGroup,params ProcOfNotBilled[] arrayProcs) {
			return Show(ProcsNotBilledGroups.Make(arrayProcs,DateTime.MinValue,isAutoGroup,isByClinic:true,isByPlace:true));
		}

		[TestMethod]
		public void AutoGroups_HaveTheSameClaims_EachItsOwn() {
			ProcOfNotBilled[] arrayProcs={ Proc(1,made:"Primary",coverages:"Primary,Secondary"),Proc(2,coverages:"Primary,Secondary"),Proc(3,made:"Primary",coverages:"Primary,Secondary"),Proc(4,patNum:2),
				Proc(5,patNum:2,made:"Primary,Secondary",coverages:"Primary,Secondary,Tertiary") };
			Assert.AreEqual("1: 1,3 P -> 1; 1: 2 -> 2; 2: 4 -> 1; 2: 5 P S -> 1",Make(true,arrayProcs));
			//without them a patient's procedures go together, and every claim is asked for
			Assert.AreEqual("1: 1,2,3 -> 1; 2: 4,5 -> 1",Make(false,arrayProcs));
		}

		[TestMethod]
		public void AutoGroups_ByClinic_OrElseByPlaceOfService() {
			ProcOfNotBilled[] arrayProcs={ Proc(1,clinicNum:3,place:"Office"),Proc(2,clinicNum:4,place:"Office"),Proc(3,clinicNum:3,place:"PatientsHome") };
			string Group(bool isAutoGroup,bool isByClinic,bool isByPlace) => Show(ProcsNotBilledGroups.Make(arrayProcs,DateTime.MinValue,isAutoGroup,isByClinic,isByPlace));
			Assert.AreEqual("1: 1,3 -> 0; 1: 2 -> 1",Group(true,true,true),"by clinic alone: two places on one claim are refused, so none is counted");
			Assert.AreEqual("1: 1,2 -> 1; 1: 3 -> 1",Group(true,false,true),"without clinics nobody asks for the clinic");
			Assert.AreEqual("1: 1,2,3 -> 1",Group(true,false,false),"nor for the place while Public Health is hidden");
			Assert.AreEqual("1: 1,2,3 -> 0",Group(false,true,true));
		}

		///<summary>At most 4 different diagnoses on a dental claim and 12 on a medical one; in Canada 7 procedures.</summary>
		[TestMethod]
		public void WhatDoesNotFitOnAClaim_GoesOnTheNext() {
			Assert.AreEqual("1: 1,2,3 -> 1; 1: 4 -> 1",Make(false,Proc(1,diagnoses:"K021,K022"),Proc(2,diagnoses:"K022,K023"),Proc(3,diagnoses:"K024"),Proc(4,diagnoses:"K025")));
			Assert.AreEqual("1: 1,2 -> 1",Make(false,Proc(1,coverages:"Medical",diagnoses:"A1,A2,A3,A4"),Proc(2,coverages:"Medical",diagnoses:"B1,B2,B3,B4")));
			Assert.AreEqual("1: 1 -> 1; 1: 2 -> 1",Make(false,Proc(1,coverages:"Primary,Medical",diagnoses:"A1,A2,A3,A4"),Proc(2,coverages:"Primary,Medical",diagnoses:"B1,B2,B3,B4")));
			Assert.AreEqual("1: 1,2,3,4,5,6,7 -> 1; 1: 8 -> 1",Show(ProcsNotBilledGroups.Make(Enumerable.Range(1,8).Select(x => Proc(x)).ToList(),DateTime.MinValue,true,true,true,procsMax:7)));
		}

		[TestMethod]
		public void NotSelected_OrLocked_IsLeftOut_AndAPatientsRowsNeedNotStandTogether() {
			ProcOfNotBilled[] arrayProcs={ Proc(1),Proc(2,patNum:2),Proc(3),Proc(4,isSelected:false),Proc(5,day:-1),Proc(6,day:-2) };
			Assert.AreEqual("1: 1,3 -> 1; 2: 2 -> 1",Show(ProcsNotBilledGroups.Make(arrayProcs,_day.AddDays(-1),true,true,true)),"the lock date itself is locked");
			Assert.AreEqual("",Show(ProcsNotBilledGroups.Make(arrayProcs,_day,true,true,true)));
		}
	}

	[TestClass]
	public class ProcsNotBilledWindowTests {
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!Prefs.DictIsNull()) {
				Prefs.ClearCache();//the tests without a database may have filled it with a few values
			}
			ScratchDb.Create(_dbName);
			Prefs.UpdateBoolNoCache(PrefName.EasyNoClinics,true);
			Prefs.UpdateStringNoCache(PrefName.ClearinghouseDefaultDent,"1");
			long userGroupNum=Crud.UserGroupCrud.Insert(new UserGroup { Description="Billing" });
			foreach(EnumPermType permType in new[] { EnumPermType.NewClaimsProcNotBilled,EnumPermType.ClaimView,EnumPermType.Reports }) {
				Crud.GroupPermissionCrud.Insert(new GroupPermission { UserGroupNum=userGroupNum,PermType=permType });
			}
			long userNum=Crud.UserodCrud.Insert(new Userod { UserName="billing" });
			Crud.UserGroupAttachCrud.Insert(new UserGroupAttach { UserNum=userNum,UserGroupNum=userGroupNum });
			Cache.Refresh(InvalidType.AllLocal);
			Security.CurUser=Userods.GetUser(userNum);
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
			}
			Prefs.ClearCache();//the other tests of this assembly have no database
			Security.CurUser=null;
		}

		private FakeApiServer _server=null!;
		private ApiTransport _transport=null!;
		///<summary>What the report was asked for.</summary>
		private readonly List<string> _listReports=new List<string>();

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			_server=ApiTestKit.StartServer();
			_server.Claims=new FakeClaimsApi();
			_transport=ApiTestKit.CreateTransport(_server.Address,new List<string>());
			ApiSession apiSession=ApiSession.Open(_transport,TimeProvider.System,Security.CurUser.UserNum,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiClaims.FuncGetSessionOverride=() => apiSession;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims;
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Reports;
			ReportRuns.FuncAnswerOverride=(report,reportRunRequest) => {
				_listReports.Add(report);
				ReportStandInTable table=new ReportStandInTable("Procedures","","ProcNum:Procedure","PatNum:Patient","Patient:Text","IsInProcess:YesNo","Date:Date","Descript:Text","PlaceService:Text","Fee:Money:Sum",
					"DiagnosticCodes:Text:List","Coverages:Text:List","ClaimsMade:Text:List");
				void Add(long procNum,long patNum,string? name,string coverages,string claimsMade) => table.Add(procNum,patNum,name,false,DateTime.Today,"Exam","Office",50m,new string[0],coverages.Split(','),
					claimsMade.Split(',',StringSplitOptions.RemoveEmptyEntries));
				Add(1,101,"Sample, Ann","Primary,Secondary","Primary");
				Add(2,101,"Sample, Ann","Primary,Secondary","");
				Add(3,102,"Sample, Bob","Primary","");
				Add(4,103,null,"Primary","");
				return ReportStandIn.ToRun(ReportStandIn.MakeRun(report,new[] { table }));
			};
		}

		[TestCleanup]
		public void TestCleanup() {
			ReportRuns.FuncAnswerOverride=null;
			ApiRouting.FuncIsReadRoutedOverride=null;
			ApiRouting.FuncIsRoutedOverride=null;
			ApiClaims.FuncGetSessionOverride=null;
			_transport?.Dispose();
			_server?.Dispose();
		}

		///<summary>All rows chosen, New Claims pressed, each question answered with OK. The texts of the boxes that came.</summary>
		private static List<string> PressNewClaims(bool isAutoGroup) {
			return WindowRig.Run(() => {
				using Control controlMain=new Control();
				using FormRpProcNotBilledIns form=new FormRpProcNotBilledIns(controlMain);
				WindowRig.Call(form,"FormProcNotAttach_Load");
				WindowRig.Get<OpenPmsDental.UI.CheckBox>(form,"checkAutoGroupProcs").Checked=isAutoGroup;
				WindowRig.Get<GridOD>(form,"gridMain").SetAll(true);
				WindowRig.Call(form,"butNewClaims_Click");
			},form => {
				System.Windows.Forms.Button? button=form.Controls.Find("butOK",true).OfType<System.Windows.Forms.Button>().FirstOrDefault();
				button?.BeginInvoke(new Action(() => button.PerformClick()));
				return button!=null;
			});
		}

		private static ClaimCreateResult MakeResult(params long[] arrayClaimNums) {
			return new ClaimCreateResult { Claims=arrayClaimNums.Select(x => new OpenPmsDentalBusiness.Api.Claim { ClaimNum=x }).ToList() };
		}

		private List<string> GetAsked() {
			return _server.Claims!.Calls.Select(x => {
				JsonNode body=x.BodyJson!;
				return x.OperationId+" "+body["Source"]+" "+body["ClaimType"]+" "+body["PatNum"]+": "+string.Join(",",body["ProcNums"]!.AsArray())+(body["HasPriClaim"]==null ? "" : " P")+(body["HasSecClaim"]==null ? "" : " S");
			}).ToList();
		}

		[TestMethod]
		public void NewClaims_IsOneRequestForEachGroup_AndNothingElse() {
			_server.Claims!.AnswerJson("createClaimsFromProcedures",MakeResult(81));
			_server.Claims!.AnswerJson("createClaimsFromProcedures",MakeResult(82,83));
			_server.Claims!.AnswerProblem("createClaimsFromProcedures",422,ApiClaims.CodeClaimNotMade,"No claim was made.",detail:"The plan is not billed.");
			List<string> listMessages=PressNewClaims(isAutoGroup:true);
			string all=string.Join("\n",listMessages);
			CollectionAssert.AreEqual(new[] { "createClaimsFromProcedures ProcNotBilled P 101: 1 P","createClaimsFromProcedures ProcNotBilled P 101: 2","createClaimsFromProcedures ProcNotBilled P 102: 3" },GetAsked(),all);
			CollectionAssert.AreEqual(new[] { "ProcsNotBilled","ProcsNotBilled" },_listReports,"when it opened, and after the claims");
			Assert.AreEqual(4,listMessages.Count,all);
			StringAssert.Contains(listMessages[0],"No claim is made for a procedure whose patient no longer exists.");
			StringAssert.Contains(listMessages[1],"will create up to 4 claims");
			StringAssert.Contains(listMessages[2],"102 Sample, Bob - Claim Error: ");
			StringAssert.Contains(listMessages[2],"The plan is not billed.");
			StringAssert.Contains(listMessages[3],"Number of claims created: 3");
		}

		///<summary>Two errors of one patient: the name stands once.</summary>
		[TestMethod]
		public void ErrorsOfOnePatient_StandUnderOneName() {
			_server.Claims!.AnswerProblem("createClaimsFromProcedures",422,ApiClaims.CodeClaimNotMade,"No claim was made.",detail:"The plan is not billed.");
			List<string> listMessages=PressNewClaims(isAutoGroup:true);
			string text=listMessages.Single(x => x.Contains("Claim Error"));
			Assert.AreEqual(2,text.Split("Sample, Ann").Length,text);
			Assert.AreEqual(2,text.Split("Sample, Bob").Length,text);
			Assert.AreEqual(4,text.Split("The plan is not billed.").Length,text);
			StringAssert.Contains(listMessages.Last(),"Number of claims created: 0");
		}
	}
}
