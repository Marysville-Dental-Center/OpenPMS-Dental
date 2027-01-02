// READS-INS, piece 5 (docs/port-notes/READS-INS.md): Plans for Family, Insurance History, the subscriptions of Add Insurance, Select Insurance Plan and the review of a pending insurance, each read once from a
// scratch database and once from the stand-in of the API: the same rows; what each asks; a plan that is gone; no answer. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using BPROCTests;
using CodeBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using OpenPmsDentalBusiness.Eclaims;
using OpenPmsDentalBusiness.Api.Rows;
using static OpenPmsApi.Tests.ListWindowRig;
using Carrier=OpenPmsDentalBusiness.Carrier;
using ClaimProc=OpenPmsDentalBusiness.ClaimProc;
using Etrans=OpenPmsDentalBusiness.Etrans;
using CodeGroup=OpenPmsDentalBusiness.CodeGroup;
using Crud=OpenPmsDentalBusiness.Crud;
using InsPending=OpenPmsDentalBusiness.InsPending;
using InsPlan=OpenPmsDentalBusiness.InsPlan;
using InsSub=OpenPmsDentalBusiness.InsSub;
using Patient=OpenPmsDentalBusiness.Patient;
using PatPlan=OpenPmsDentalBusiness.PatPlan;
using Procedure=OpenPmsDentalBusiness.Procedure;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class InsuranceCoverageTests {
		private const string API="/api/v1";
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static string _folderTemp="";
		private static long _patNum;
		private static long _patNumChild;
		private static long _planNum;
		private static long _planNumOther;
		private static long _carrierNum;
		private static long _insSubNum;
		private static long _insSubNumUnused;
		private static long _codeNum;
		private static long _insPendingNum;

		#region The practice
		private static long AddPatient(string fName,long guarantor) {
			Patient patient=new Patient { LName="Sampleton",FName=fName,Guarantor=guarantor,Birthdate=new DateTime(1980,5,6) };
			patient.PatNum=Crud.PatientCrud.Insert(patient);
			if(guarantor==0) {
				DataCore.NonQ("UPDATE patient SET Guarantor=PatNum WHERE PatNum="+patient.PatNum);
			}
			return patient.PatNum;
		}

		private static void AddProcedure(ProcStat procStat,DateTime date,long insSubNum,params ClaimProcStatus[] arrayStatuses) {
			long procNum=Crud.ProcedureCrud.Insert(new Procedure { PatNum=_patNum,CodeNum=_codeNum,ProcStatus=procStat,ProcDate=date,Surf="",ToothNum="",ToothRange="" });
			foreach(ClaimProcStatus claimProcStatus in arrayStatuses) {
				Crud.ClaimProcCrud.Insert(new ClaimProc { PatNum=_patNum,ProcNum=procNum,InsSubNum=insSubNum,PlanNum=_planNum,Status=claimProcStatus,ProcDate=date });
			}
		}

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!Prefs.DictIsNull()) {
				Prefs.ClearCache();//the tests without a database may have filled it with a few values
			}
			_folderTemp=Directory.CreateTempSubdirectory("OpmsInsCoverage").FullName;
			LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			Cache.Refresh(InvalidType.AllLocal);
			_carrierNum=Crud.CarrierCrud.Insert(new Carrier { CarrierName="Covered Example",Address="",Address2="",City="",State="",Zip="",Phone="",ElectID="",CDAnetVersion="",TIN="" });
			_planNum=Crud.InsPlanCrud.Insert(new InsPlan { CarrierNum=_carrierNum,GroupNum="G7",GroupName="",PlanType="",PlanNote="",TrojanID="",DivisionNo="" });
			_planNumOther=Crud.InsPlanCrud.Insert(new InsPlan { CarrierNum=_carrierNum,GroupNum="",GroupName="",PlanType="",PlanNote="",TrojanID="",DivisionNo="" });
			_patNum=AddPatient("Sam",0);
			_patNumChild=AddPatient("Kim",_patNum);
			_insSubNum=Crud.InsSubCrud.Insert(new InsSub { PlanNum=_planNum,Subscriber=_patNum,SubscriberID="S1",BenefitNotes="",SubscNote="",DateEffective=new DateTime(2026,1,1) });
			_insSubNumUnused=Crud.InsSubCrud.Insert(new InsSub { PlanNum=_planNumOther,Subscriber=_patNum,SubscriberID="S2",BenefitNotes="",SubscNote="",DateEffective=new DateTime(2025,1,1),DateTerm=new DateTime(2025,12,31) });
			foreach(long patNum in new[] { _patNum,_patNumChild }) {
				Crud.PatPlanCrud.Insert(new PatPlan { PatNum=patNum,Ordinal=1,InsSubNum=_insSubNum });
			}
			_codeNum=Crud.ProcedureCodeCrud.Insert(new ProcedureCode { ProcCode="T1110",Descript="Sample cleaning",AbbrDesc="Clean",ProcCat=Defs.GetDefsForCategory(DefCat.ProcCodeCats,true)[0].DefNum });
			DataCore.NonQ("UPDATE codegroup SET ShowInHistory=0");
			CodeGroups.Insert(new CodeGroup { GroupName="Cleaning",ProcCodes="T1110",ItemOrder=900,ShowInHistory=true,HistProcCode="T1110" });
			AddProcedure(ProcStat.EO,new DateTime(2025,3,4),_insSubNum,ClaimProcStatus.InsHist);
			AddProcedure(ProcStat.C,new DateTime(2026,2,3),_insSubNum,ClaimProcStatus.Received,ClaimProcStatus.Supplemental);
			AddProcedure(ProcStat.TP,new DateTime(2026,4,5),_insSubNum,ClaimProcStatus.Received);//not done
			AddProcedure(ProcStat.EO,new DateTime(2026,5,6),_insSubNumUnused,ClaimProcStatus.InsHist);//of another subscription
			AddProcedure(ProcStat.C,new DateTime(2026,6,7),_insSubNum,ClaimProcStatus.Estimate);//not paid
			foreach(long patNum in new[] { _patNum,_patNumChild }) {//the last is the child's
				_insPendingNum=Crud.InsPendingCrud.Insert(new InsPending { PatNum=patNum,PatNumSubscriber=_patNum,Relationship=patNum==_patNum ? Relat.Self : Relat.Child,CarrierName="Covered Example",Phone="",GroupName="",
					GroupNum="G7",Employer="",SubscriberID="S1" });
			}
			Cache.Refresh(InvalidType.AllLocal);
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
				LocalWindowSizes.PathOverride=null;
				Directory.Delete(_folderTemp,recursive:true);
			}
			Prefs.ClearCache();//the other tests of this assembly have no database
			Security.CurUser=null;
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
		}

		private static ListWindowRig MakeRig(bool isApi) {
			ListWindowRig rig=new ListWindowRig(_dbName,ApiArea.InsuranceSetup,isApi);
			if(isApi) {
				Serve<InsSub>(rig,"inssubs","SELECT * FROM inssub WHERE Subscriber=",x => x["Subscriber"]);
				Serve<InsPlan>(rig,"insplans","SELECT * FROM insplan WHERE ",x => x.TryGetValue("CarrierNum",out string? carrierNum) ? "CarrierNum="+carrierNum : "PlanNum IN("+x["PlanNums"]+")");
				Serve<PatPlan>(rig,"patplans","SELECT * FROM patplan WHERE ",x => x.TryGetValue("PatNum",out string? patNum) ? "PatNum="+patNum : "InsSubNum IN("+x["InsSubNums"]+")");
				Serve<InsPending>(rig,"inspendings","SELECT * FROM inspending WHERE PatNum IN(",x => x["PatNums"]+")");
				Serve<Patient>(rig,"patients","SELECT * FROM patient WHERE Guarantor=",x => x["Guarantor"]);
				rig.Practice.DictLists[API+"/patients/"+_patNumChild]=_ => ApiRowValues.ToJson(ApiRowTables.Get<Patient>(),Crud.PatientCrud.SelectOne(_patNumChild));
				rig.Practice.DictLists[API+"/inspendings/"+_insPendingNum]=_ => ApiRowValues.ToJson(ApiRowTables.Get<InsPending>(),Crud.InsPendingCrud.SelectOne(_insPendingNum));
				rig.Practice.DictLists[API+"/patients/"+_patNum+"/InsPlansToChoose"]=_ => MakeChoices(isPlanGone:false);
			}
			return rig;
		}

		///<summary>The rows of a table that a command finds, as the API gives them.</summary>
		private static void Serve<T>(ListWindowRig rig,string path,string command,Func<Dictionary<string,string>,string> funcWhere) where T:TableBase {
			rig.Practice.DictLists[API+"/"+path]=dictQuery => ListsPractice.MakePage(dictQuery,Read<T>(command+funcWhere(dictQuery)).Select(x => ApiRowValues.ToJson(ApiRowTables.Get<T>(),x)).ToList());
		}

		private static IEnumerable<TableBase> Read<T>(string command) {
			if(typeof(T)==typeof(InsSub)) {
				return Crud.InsSubCrud.SelectMany(command);
			}
			if(typeof(T)==typeof(InsPlan)) {
				return Crud.InsPlanCrud.SelectMany(command);
			}
			if(typeof(T)==typeof(PatPlan)) {
				return Crud.PatPlanCrud.SelectMany(command);
			}
			if(typeof(T)==typeof(InsPending)) {
				return Crud.InsPendingCrud.SelectMany(command);
			}
			return Crud.PatientCrud.SelectMany(command);
		}

		private static JsonObject MakeChoices(bool isPlanGone) {
			JsonObject MakeSub(long insSubNum,long planNum,string dateEffective,string? dateTerm,int count,bool isGone) => new JsonObject { ["InsSubNum"]=insSubNum,["PlanNum"]=planNum,["Subscriber"]=_patNum,
				["SubscriberName"]=new JsonObject { ["PatNum"]=_patNum,["LName"]="Sampleton",["FName"]="Sam",["Preferred"]="",["MiddleI"]="" },["CarrierNum"]=isGone ? null : (JsonNode)_carrierNum,
				["CarrierName"]=isGone ? "" : "Covered Example",["ClaimFormNum"]=null,["IsMedical"]=false,["DateEffective"]=dateEffective,["DateTerm"]=dateTerm,["IsOfPatient"]=count>0,["PatPlanCount"]=count,
				["IsPlanGone"]=isGone,["IsPlanHidden"]=false };
			return new JsonObject { ["PatNum"]=_patNum,["PatPlans"]=new JsonArray(new JsonObject { ["PatPlanNum"]=1,["Ordinal"]=1,["InsSubNum"]=_insSubNum,["Relationship"]="Self" }),
				["InsSubs"]=new JsonArray(MakeSub(_insSubNumUnused,_planNumOther,"2025-01-01","2025-12-31",0,isPlanGone),MakeSub(_insSubNum,_planNum,"2026-01-01",null,2,false)),
				["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(_patNum,_patNumChild) },["ServerDateTime"]="2026-09-01T09:00:00-07:00" };
		}
		#endregion The practice

		#region Plans for Family
		private static FormPlansForFamily MakePlansForFamily() {
			return new FormPlansForFamily { FamilyCur=new Family(new List<Patient> { new Patient { PatNum=_patNum,Guarantor=_patNum,LName="Sampleton",FName="Sam" } }) };
		}

		[TestMethod]
		public void PlansForFamily_IsTheSame_WithOneQuestion() {
			(List<string> listRows,string asked)=CompareBoth(MakeRig,MakePlansForFamily,"FormPlansForFamily_Load","gridMain","FillGrid",x => { },API+"/patients/"+_patNum+"/InsPlansToChoose",_ => MakeChoices(isPlanGone:false));
			CollectionAssert.AreEqual(new[] { "Sampleton, Sam|Covered Example|"+new DateTime(2025,1,1).ToString("d")+"|"+new DateTime(2025,12,31).ToString("d")+"|0",
				"Sampleton, Sam|Covered Example|"+new DateTime(2026,1,1).ToString("d")+"||2" },listRows);
			Assert.AreEqual("/patients/"+_patNum+"/InsPlansToChoose",asked);
		}

		///<summary>The API repairs it, and the list is read again; one that could not be repaired is shown, and does not open.</summary>
		[TestMethod]
		public void PlansForFamily_APlanThatIsGone_IsRepairedFirst() {
			using ListWindowRig rig=MakeRig(isApi:true);
			rig.Practice.DictLists[API+"/patients/"+_patNum+"/InsPlansToChoose"]=_ => MakeChoices(isPlanGone:true);
			List<string> listMessages=InWindow(MakePlansForFamily,"FormPlansForFamily_Load",form => {
				string question="/patients/"+_patNum+"/InsPlansToChoose";
				string asked=rig.TakeAsked();
				Assert.AreEqual(question+"\nPOST /inssubs/"+_insSubNumUnused+"/RepairPlan\n"+question,asked);
				GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
				Assert.AreEqual(2,grid.ListGridRows.Count);
				Assert.AreEqual("",grid.ListGridRows[0].Cells[1].Text);
				WindowRig.CallWith(form,"gridMain_CellDoubleClick",new ODGridClickEventArgs(0,0,MouseButtons.Left));
			});
			Assert.AreEqual(1,listMessages.Count,string.Join("/",listMessages));
			StringAssert.Contains(listMessages[0],"no longer exists");
		}

		[TestMethod]
		public void PlansForFamily_WithoutAnAnswer_SaysSoAndCloses() {
			using ListWindowRig rig=MakeRig(isApi:true);
			rig.Practice.IsDown=true;
			List<string> listMessages=InWindow(MakePlansForFamily,"FormPlansForFamily_Load",form => Assert.AreEqual(DialogResult.Cancel,form.DialogResult));
			Assert.AreEqual(1,listMessages.Count,string.Join("/",listMessages));
		}
		#endregion Plans for Family

		#region Insurance History
		private const string HISTORY=API+"/procedurelogs/InsuranceHistory/Edit";

		///<summary>The two dates of the one row: the procedures that are done or were done elsewhere, with a row of history or a payment on the coverage.</summary>
		private static JsonObject MakeHistory(params long[] arrayCodeGroupNums) {
			List<Procedure> listProcedures=Crud.ProcedureCrud.SelectMany("SELECT * FROM procedurelog WHERE ProcStatus IN("+(int)ProcStat.C+","+(int)ProcStat.EO+") AND ProcNum IN(SELECT ProcNum FROM claimproc WHERE InsSubNum="
				+_insSubNum+" AND Status IN("+(int)ClaimProcStatus.InsHist+","+(int)ClaimProcStatus.Received+")) ORDER BY ProcDate DESC");
			return ScreenPractice.ToNode(new ProcedureInsuranceHistoryEdit { PatNum=_patNum,InsSubNum=_insSubNum,PlanNum=_planNum,CarrierName="Covered Example",GroupNum="G7",
				Covers=new Covers { PatNums=new List<long> { _patNum } },Rows=arrayCodeGroupNums.Select(x => new ProcedureInsuranceHistoryRow { CodeGroupNum=x,Description="Cleaning",HistProcCode="T1110",HasValidHistProcCode=true,
					Dates=listProcedures.Select(y => new ProcedureInsuranceHistoryDate { ProcNum=y.ProcNum,ProcStatus=y.ProcStatus.ToString(),CodeNum=y.CodeNum,ProcCode="T1110",ProcDate=DateOnly.FromDateTime(y.ProcDate),
						DateEntryC=DateOnly.FromDateTime(y.DateEntryC),MayChange=y.ProcStatus==ProcStat.EO,MayRemove=y.ProcStatus==ProcStat.EO,IsInsHist=y.ProcStatus==ProcStat.EO }).ToList() }).ToList() });
		}

		private static ListWindowRig MakeHistoryRig(bool isApi,params long[] arrayCodeGroupNums) {
			ListWindowRig rig=MakeRig(isApi);
			if(isApi) {
				ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.InsuranceSetup || x==ApiArea.Procedures;//the window's saves are the procedures'
				rig.Practice.DictLists[HISTORY]=_ => MakeHistory(arrayCodeGroupNums);
			}
			return rig;
		}

		private static string GetDates(FormInsHistSetup form) {
			return string.Join("|",form.Controls.OfType<TextBox>().Where(x => x.Name.StartsWith("textDate")).OrderBy(x => x.Name).Select(x => x.Text+(x.ReadOnly ? " done" : "")));
		}

		[TestMethod]
		public void InsuranceHistory_IsTheSame_WithOneQuestion() {
			string[] arrayTexts=new string[2];
			List<InsHistCategory> listInsHistCategories=new List<InsHistCategory>();
			for(int i=0;i<2;i++) {
				using ListWindowRig rig=MakeHistoryRig(isApi:i==1,listInsHistCategories.Select(x => x.CodeGroupNum).ToArray());
				listInsHistCategories=InsHistCategories.GetAll();
				InWindow(() => new FormInsHistSetup(_patNum,Crud.InsSubCrud.SelectOne(_insSubNum)),"FormInsHistSetup_Load",form => {
					arrayTexts[i]=GetDates(form);
					InsHistShown insHistShown=WindowRig.Get<InsHistShown>(form,"_insHistShown");
					arrayTexts[i]+=" "+string.Join("|",insHistShown.DictProceduresByRow.Values.Single().Select(x => x.PatNum+" "+x.ProcNum+" "+x.ProcStatus+" "+x.CodeNum+" "+x.DateEntryC.ToString("yyyy-MM-dd")))
						+" "+insHistShown.HashSetRowsWithoutCode.Count;
				});
				if(i==1) {
					Assert.AreEqual("/procedurelogs/InsuranceHistory/Edit?PatNum="+_patNum+"&InsSubNum="+_insSubNum,rig.TakeAsked());
				}
			}
			StringAssert.StartsWith(arrayTexts[0],new DateTime(2026,2,3).ToShortDateString()+" done|"+new DateTime(2025,3,4).ToShortDateString()+" ");
			Assert.AreEqual(arrayTexts[0],arrayTexts[1]);
		}

		///<summary>A date typed in a row that is not the one stored would be of another service.</summary>
		[TestMethod]
		public void InsuranceHistory_WhoseRowsAreOthersNow_SaysSoAndCloses() {
			using ListWindowRig rig=MakeHistoryRig(isApi:true,8000001,8000002);
			List<string> listMessages=InWindow(() => new FormInsHistSetup(_patNum,new InsSub { InsSubNum=_insSubNum }),"FormInsHistSetup_Load",form => Assert.AreEqual(DialogResult.Cancel,form.DialogResult));
			Assert.AreEqual(1,listMessages.Count,string.Join("/",listMessages));
			StringAssert.Contains(listMessages[0],"code groups");
		}

		[TestMethod]
		public void InsuranceHistory_WithoutAnAnswer_SaysSoAndCloses() {
			using ListWindowRig rig=MakeHistoryRig(isApi:true);
			rig.Practice.IsDown=true;
			List<string> listMessages=InWindow(() => new FormInsHistSetup(_patNum,new InsSub { InsSubNum=_insSubNum }),"FormInsHistSetup_Load",form => Assert.AreEqual(DialogResult.Cancel,form.DialogResult));
			Assert.AreEqual(1,listMessages.Count,string.Join("/",listMessages));
		}
		#endregion Insurance History

		#region Add Insurance
		private static string ToText(SubscriberPlan subscriberPlan) {
			return subscriberPlan.InsSubNum+" "+subscriberPlan.CarrierName+" "+subscriberPlan.GroupNum+" "+subscriberPlan.IsPlanGone+" "+string.Join(",",subscriberPlan.PatNumsCovered.OrderBy(x => x));
		}

		[TestMethod]
		public void SubscriptionsToAdd_AreTheSame() {
			string[] arrayTexts=new string[2];
			for(int i=0;i<2;i++) {
				using ListWindowRig rig=MakeRig(isApi:i==1);
				arrayTexts[i]=string.Join(" / ",SubscriberPlans.Read(_patNum).Select(ToText));
				Assert.AreEqual(0,SubscriberPlans.Read(_patNumChild).Count);
				if(i==1) {
					string asked=rig.TakeAsked().Replace("&Limit=1000","");
					Assert.AreEqual("/inssubs?Subscriber="+_patNum+"\n/insplans?PlanNums="+_planNum+","+_planNumOther+"\n/patplans?InsSubNums="+_insSubNum+","+_insSubNumUnused+"\n/inssubs?Subscriber="+_patNumChild,asked);
				}
			}
			Assert.AreEqual(_insSubNum+" Covered Example G7 False "+_patNum+","+_patNumChild+" / "+_insSubNumUnused+" Covered Example  False ",arrayTexts[0]);
			Assert.AreEqual(arrayTexts[0],arrayTexts[1]);
		}

		///<summary>What the patient has already is refused, the other one is taken; "(not in use)" as before.</summary>
		[TestMethod]
		public void SubscriptionToAdd_IsChosen_UnlessThePatientHasIt() {
			using ListWindowRig rig=MakeRig(isApi:true);
			List<SubscriberPlan> listSubscriberPlans=SubscriberPlans.Read(_patNum);
			long insSubNumChosen=0;
			string lines="";
			List<string> listMessages=WindowRig.Run(() => {
				FrmInsSelectSubscr frmInsSelectSubscr=new FrmInsSelectSubscr(listSubscriberPlans,_patNumChild);
				WindowRig.Call(frmInsSelectSubscr,"FrmInsSelectSubscr_Load");
				WpfControls.UI.ListBox listPlans=WindowRig.Get<WpfControls.UI.ListBox>(frmInsSelectSubscr,"listPlans");
				lines=string.Join("/",Enumerable.Range(0,listPlans.Items.Count).Select(x => listPlans.Items.GetListBoxItemAt(x).Text));
				listPlans.SelectedIndex=0;
				WindowRig.Call(frmInsSelectSubscr,"butOK_Click");
				Assert.AreEqual(0,frmInsSelectSubscr.SelectedInsSubNum);
				listPlans.SelectedIndex=1;
				WindowRig.Call(frmInsSelectSubscr,"ChooseSelected");
				insSubNumChosen=frmInsSelectSubscr.SelectedInsSubNum;
			});
			Assert.AreEqual("Covered Example group:G7/Covered Example (not in use)",lines);
			Assert.AreEqual(_insSubNumUnused,insSubNumChosen);
			Assert.AreEqual(1,listMessages.Count,string.Join("/",listMessages));
			StringAssert.Contains(listMessages[0],"This patient already has this plan attached.");
		}
		#endregion Add Insurance

		#region Select Insurance Plan
		private const string PLANS=API+"/insplans/Shown";

		private static JsonObject MakePlansShown(Dictionary<string,string> dictQuery) {
			string groupNum=dictQuery.GetValueOrDefault("GroupNum","");
			JsonObject jsonObject=ListsPractice.MakePage(dictQuery,new[] { (_planNum,"G7",2),(_planNumOther,"",0) }.Where(x => x.Item2.Contains(groupNum)).Select(x => ScreenPractice.ToNode(new InsPlanShown { PlanNum=x.Item1,ETag="\"1\"",
				CarrierNum=_carrierNum,CarrierName="Covered Example",GroupNum=x.Item2,GroupName="",SubscriberCount=1,PlanType="",Address="",City="",State="",Zip="",Phone="",ElectID="",TrojanID="",
				NoSendElect=nameof(NoSendElectType.SendElect) })).ToList());
			jsonObject["Covers"]=new JsonObject { ["PatNums"]=new JsonArray() };
			return jsonObject;
		}

		///<summary>What is typed is asked for in the background; the list before takes no click until the answer is there; the plan chosen is read whole.</summary>
		[TestMethod]
		public void SelectInsurancePlan_AsksInTheBackground_AndTakesThePlanAsItIsNow() {
			using ListWindowRig rig=MakeRig(isApi:true);
			rig.Practice.DictLists[PLANS]=MakePlansShown;
			InsPlan? insPlanSelected=null;
			List<string> listMessages=WindowRig.Run(() => {
				FrmInsPlanSelect frmInsPlanSelect=new FrmInsPlanSelect();
				WindowRig.Call(frmInsPlanSelect,"FrmInsPlanSelect_Load");
				WpfControls.UI.Grid gridMain=WindowRig.Get<WpfControls.UI.Grid>(frmInsPlanSelect,"gridMain");
				Assert.AreEqual(0,gridMain.ListGridRows.Count,"The window does not wait.");
				WaitUntil(() => gridMain.ListGridRows.Count==2,"the list");
				Assert.AreEqual("/insplans/Shown?Limit=200",rig.TakeAsked().Replace("OrderBy=Employer&",""));
				using(System.Threading.ManualResetEventSlim manualResetEventSlim=new System.Threading.ManualResetEventSlim()) {
					rig.Practice.HoldReads=manualResetEventSlim;
					WindowRig.Get<WpfControls.UI.TextBox>(frmInsPlanSelect,"textGroupNum").Text="G7";
					WindowRig.Call(frmInsPlanSelect,"Search");
					gridMain.SetSelected(1,true);
					WindowRig.Call(frmInsPlanSelect,"butOK_Click");
					Assert.IsNull(frmInsPlanSelect.InsPlanSelected,"The list of the question before.");
					rig.Practice.HoldReads=null;
					manualResetEventSlim.Set();
				}
				WaitUntil(() => gridMain.ListGridRows.Count==1,"the list for the group number");
				Pump();
				gridMain.SetSelected(0,true);
				rig.TakeAsked();
				WindowRig.Call(frmInsPlanSelect,"butOK_Click");
				insPlanSelected=frmInsPlanSelect.InsPlanSelected;
			});
			Assert.AreEqual(0,listMessages.Count,string.Join("/",listMessages));
			Assert.AreEqual(_planNum,insPlanSelected!.PlanNum);
			Assert.AreEqual(_carrierNum,insPlanSelected.CarrierNum);
		}

		///<summary>The plan chosen stays chosen when the list comes in another order. It was the row's place that stayed, and OK took the plan that stood there now.</summary>
		[TestMethod]
		public void SelectInsurancePlan_KeepsThePlanChosen_NotItsPlace() {
			using ListWindowRig rig=MakeRig(isApi:true);
			bool isReversed=false;
			rig.Practice.DictLists[PLANS]=dictQuery => {
				JsonObject jsonObject=MakePlansShown(dictQuery);
				if(isReversed) {
					JsonArray jsonArray=(JsonArray)jsonObject["Items"]!;
					JsonNode? jsonNode=jsonArray[0];
					jsonArray.RemoveAt(0);
					jsonArray.Add(jsonNode);
				}
				return jsonObject;
			};
			WindowRig.Run(() => {
				FrmInsPlanSelect frmInsPlanSelect=new FrmInsPlanSelect();
				WindowRig.Call(frmInsPlanSelect,"FrmInsPlanSelect_Load");
				WpfControls.UI.Grid gridMain=WindowRig.Get<WpfControls.UI.Grid>(frmInsPlanSelect,"gridMain");
				WaitUntil(() => gridMain.ListGridRows.Count==2,"the list");
				Pump();
				gridMain.SetSelected(0,true);
				string planNum=(string)gridMain.ListGridRows[0].Tag;
				isReversed=true;
				WindowRig.Call(frmInsPlanSelect,"butRefresh_Click");
				WaitUntil(() => gridMain.ListGridRows.Count==2 && (string)gridMain.ListGridRows[1].Tag==planNum,"the list in the other order");
				Pump();
				Assert.AreEqual("1",string.Join(",",gridMain.SelectedIndices));
				WindowRig.Call(frmInsPlanSelect,"butOK_Click");
				Assert.AreEqual(planNum,frmInsPlanSelect.InsPlanSelected.PlanNum.ToString());
			});
		}

		[TestMethod]
		public void SelectInsurancePlan_WithoutAnAnswer_SaysWhyInPlaceOfTheList() {
			using ListWindowRig rig=MakeRig(isApi:true);
			rig.Practice.DictLists[PLANS]=MakePlansShown;
			rig.Practice.IsDown=true;
			WindowRig.Run(() => {
				FrmInsPlanSelect frmInsPlanSelect=new FrmInsPlanSelect();
				WindowRig.Call(frmInsPlanSelect,"FrmInsPlanSelect_Load");
				WpfControls.UI.Label labelNotice=WindowRig.Get<WpfControls.UI.Label>(frmInsPlanSelect,"labelNotice");
				WaitUntil(() => labelNotice.Visible && labelNotice.Text.Contains("Refresh tries again."),"the reason");
				rig.Practice.IsDown=false;
				WindowRig.Call(frmInsPlanSelect,"butRefresh_Click");
				WaitUntil(() => WindowRig.Get<WpfControls.UI.Grid>(frmInsPlanSelect,"gridMain").ListGridRows.Count==2,"the list");
				Pump();
				Assert.IsFalse(labelNotice.Visible);
			});
		}
		#endregion Select Insurance Plan

		#region The review of a pending insurance
		[TestMethod]
		public void PendingInsurance_ShowsTheSame() {
			string[] arrayTexts=new string[2];
			for(int i=0;i<2;i++) {
				using ListWindowRig rig=MakeRig(isApi:i==1);
				List<string> listMessages=WindowRig.Run(() => {
					FrmInsPendingReview frmInsPendingReview=new FrmInsPendingReview(_insPendingNum);
					WindowRig.Call(frmInsPendingReview,"FrmInsPendingReview_Load");
					string GetLines(string name) {
						WpfControls.UI.ListBox listBox=WindowRig.Get<WpfControls.UI.ListBox>(frmInsPendingReview,name);
						return string.Join("/",Enumerable.Range(0,listBox.Items.Count).Select(x => listBox.Items.GetListBoxItemAt(x).Text));
					}
					arrayTexts[i]=WindowRig.Get<WpfControls.UI.TextBox>(frmInsPendingReview,"textPatient").Text+"|"+WindowRig.Get<WpfControls.UI.ComboBox>(frmInsPendingReview,"comboSubscriber").GetSelected<Patient>().GetNameFL()
						+"|"+WindowRig.Get<WpfControls.UI.TextVInt>(frmInsPendingReview,"textVIntOrdinalConvert").Value+"|"+GetLines("listCarriers")+"|"+GetLines("listPlans")+"|"+GetLines("listAlso")
						+"|"+WindowRig.Get<WpfControls.UI.Label>(frmInsPendingReview,"labelSubscription").Text;
				});
				Assert.AreEqual(0,listMessages.Count,string.Join("/",listMessages));
			}
			StringAssert.StartsWith(arrayTexts[0],"Kim Sampleton|Sam Sampleton|2|");
			StringAssert.Contains(arrayTexts[0],"Group G7");
			StringAssert.EndsWith(arrayTexts[0],"The subscriber's existing subscription, ID S1");
			Assert.AreEqual(arrayTexts[0],arrayTexts[1]);
		}

		///<summary>Without the carrier's plans nothing can be converted, not to a new plan either: it could be there already.</summary>
		[TestMethod]
		public void PendingInsurance_WithoutThePlans_OffersNoNewOne() {
			using ListWindowRig rig=MakeRig(isApi:true);
			WindowRig.Run(() => {
				FrmInsPendingReview frmInsPendingReview=new FrmInsPendingReview(_insPendingNum);
				WindowRig.Call(frmInsPendingReview,"FrmInsPendingReview_Load");
				rig.Practice.IsDown=true;
				WindowRig.Call(frmInsPendingReview,"checkAllPlans_Click");
				Assert.AreEqual(0,WindowRig.Get<WpfControls.UI.ListBox>(frmInsPendingReview,"listPlans").Items.Count);
				rig.Practice.IsDown=false;
				rig.TakeAsked();
				WindowRig.Call(frmInsPendingReview,"butConvert_Click");
				Assert.AreEqual("",rig.TakeAsked());
			});
		}
		#endregion The review of a pending insurance

		///<summary>It says so, whether the claim is to be mailed, and reads nothing from the database.</summary>
		[TestMethod]
		public void TheFormOfACanadianAnswer_WithoutAnAnswerOfTheApi_SaysThatItCannotBeShown() {
			using ListWindowRig rig=MakeRig(isApi:true);
			ApiRouting.FuncIsReadRoutedOverride=x => true;
			rig.Practice.IsDown=true;
			string[] arrayMessages={ MakeAcknowledgement(formId:"03",status:"A"),MakeAcknowledgement(formId:"05",status:"A"),MakeAcknowledgement(formId:"05",status:"R"),"No message" };
			List<string> listShown=WindowRig.Run(() => {
				foreach(string message in arrayMessages) {
					using FormCCDPrint formCCDPrint=new FormCCDPrint(new Etrans { PatNum=_patNum },message,false);
				}
			});
			Assert.AreEqual(8,listShown.Count,"for each why it could not be read, and what that means");
			listShown=listShown.FindAll(x => x.Contains("The form of the carrier's answer could not be shown."));
			Assert.AreEqual(4,listShown.Count);
			const string mailed="The carrier has requested this claim be sent in the mail using a printed claim form. Print it from the Edit Claim window.";
			CollectionAssert.AreEqual(new[] { false,true,false,false },listShown.Select(x => x.Contains(mailed)).ToArray(),"a rejected claim is not mailed");
			StringAssert.Contains(listShown[3],"could not be read");
		}

		///<summary>The answer to a claim (version 04, transaction 11) with nothing in it but the form it asks for and its status.</summary>
		private static string MakeAcknowledgement(string formId,string status) {
			CCDFieldInputter ccdFieldInputter=new CCDFieldInputter();
			Dictionary<string,string> dictValues=new Dictionary<string,string> { ["A02"]="000001",["A03"]="04",["A04"]="11",["G05"]=status,["G06"]="00",["G31"]="00",["G42"]=formId };
			return string.Concat(new[] { "A01","A02","A03","A04","A05","A07","A11","B01","B02","G01","G05","G06","G07","G04","G27","G31","G39","G42" }
				.Select(x => dictValues.GetValueOrDefault(x,"").PadRight(new CCDField(x,"11",false).GetRequiredLength(ccdFieldInputter),'0')));
		}

		#region Trojan
		///<summary>The report of the plans that Trojan is about to delete, with those whose subscriber is on the plan, and the plan whose note staff choose.</summary>
		[TestMethod]
		public void PlansOfTrojansFile_AreTheSame_BothWays() {
			DataCore.NonQ("UPDATE insplan SET TrojanID='T77' WHERE PlanNum="+_planNum);
			DataCore.NonQ("UPDATE insplan SET TrojanID='T78' WHERE PlanNum="+_planNumOther);//nobody is on it
			DataCore.NonQ("UPDATE patient SET SSN='000123456',Birthdate='1980-02-03' WHERE PatNum="+_patNum);
			try {
				Collection<string[]> collectionRecords=new Collection<string[]>(new[] { "T77","t77 ","T78","T79","" }.Select(x => new[] { x,"P","","T","","","","The group ended" }).ToList());
				string[] arrayTexts=new string[2];
				for(int i=0;i<2;i++) {
					using ListWindowRig rig=MakeRig(isApi:i==1);
					if(i==1) {
						Serve<InsPlan>(rig,"insplans","SELECT * FROM insplan WHERE TrojanID='",x => x["TrojanID"]+"'");
						Serve<InsSub>(rig,"inssubs","SELECT * FROM inssub WHERE PlanNum=",x => x["PlanNum"]);
						Serve<Patient>(rig,"patients","SELECT * FROM patient WHERE PatNum IN(",x => x["PatNums"]+")");
						rig.Practice.DictLists[API+"/patients/"+_patNum]=_ => ApiRowValues.ToJson(ApiRowTables.Get<Patient>(),Crud.PatientCrud.SelectOne(_patNum));
					}
					using DataTable table=TrojanQueries.GetPendingDeletionTable(collectionRecords);
					arrayTexts[i]=string.Join("\n",table.Rows.Cast<DataRow>().Select(x => string.Join("|",x.ItemArray)))+"\n"+TrojanQueries.GetPlanWithTrojanID("T77").PlanNum+" "+(TrojanQueries.GetPlanWithTrojanID("T79")==null)
						+" "+string.Join(",",table.Columns.Cast<DataColumn>().Take(6).Select(x => x.ColumnName));
				}
				StringAssert.StartsWith(arrayTexts[0],"Sam|Sampleton|Sam|Sampleton|000123456|");
				StringAssert.Contains(arrayTexts[0],"|G7|S1|T77|||Covered Example|\n"+_planNum+" True FName,LName,");
				Assert.AreEqual(arrayTexts[0],arrayTexts[1]);
			}
			finally {
				DataCore.NonQ("UPDATE insplan SET TrojanID=''");
				DataCore.NonQ("UPDATE patient SET SSN='',Birthdate='0001-01-01' WHERE PatNum="+_patNum);
			}
		}

		[TestMethod]
		public void ABirthdateInTrojansReport_IsADate_AMask_OrEmpty() {
			Assert.AreEqual(new DateTime(1980,2,3).ToShortDateString(),FormPrintTrojan.GetBirthdateText(new DateTime(1980,2,3)));
			Assert.AreEqual("",FormPrintTrojan.GetBirthdateText(DateTime.MinValue));
			Assert.AreEqual("",FormPrintTrojan.GetBirthdateText(""));
			Assert.AreEqual(Patients.GetBirthdateMask(),FormPrintTrojan.GetBirthdateText(Patients.GetBirthdateMask()));
		}
		#endregion Trojan
	}
}
