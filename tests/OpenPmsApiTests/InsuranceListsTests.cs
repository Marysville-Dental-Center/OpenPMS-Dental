// READS-INS, pieces 3 and 4 (docs/port-notes/READS-INS.md): Insurance Plans, the plans with a procedure code's overrides, Check Insurance Plan Fees, Carriers, and the change logs of a plan and of a coverage, each
// window read once from a scratch database and once from the stand-in of the API: the same cells; what each asks; the limit and Get All; a list that follows; the plans that are combined. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Threading;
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
using OpenPmsDentalBusiness.Api.Rows;
using static OpenPmsApi.Tests.ListWindowRig;
using Benefit=OpenPmsDentalBusiness.Benefit;
using Crud=OpenPmsDentalBusiness.Crud;
using InsPlan=OpenPmsDentalBusiness.InsPlan;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class InsuranceListsTests {
		private const string PLANS="/api/v1/insplans/Shown";
		private const string CARRIERS="/api/v1/carriers/Shown";
		private const string CODE="T0120";
		private static readonly string _dbName=ScratchDb.NewName();
		private static readonly DateTime _dateVerified=new DateTime(2026,3,4);
		private static string? _skipReason;
		private static string _folderTemp="";
		private static long _codeNum;
		private static long _patPlanNum;
		private static long _insSubNum;
		private static readonly Dictionary<string,long> _dictCarriers=new Dictionary<string,long>();
		private static readonly Dictionary<string,long> _dictPlans=new Dictionary<string,long>();
		private static readonly Dictionary<string,long> _dictFeeScheds=new Dictionary<string,long>();

		#region The practice
		private static void AddCarrier(string name,Action<Carrier> action) {
			Carrier carrier=new Carrier { CarrierName=name,Address="1 Example St",Address2="",City="Sampleville",State="WA",Zip="98000",Phone="(555)555-0101",ElectID="06126",CDAnetVersion="",TIN="" };
			action(carrier);
			_dictCarriers[name]=Crud.CarrierCrud.Insert(carrier);
		}

		private static void AddPlan(string groupNum,string carrierName,long employerNum,Action<InsPlan> action) {
			InsPlan insPlan=new InsPlan { CarrierNum=_dictCarriers[carrierName],EmployerNum=employerNum,GroupNum=groupNum,GroupName="Group "+groupNum,PlanType="",PlanNote="",TrojanID="",DivisionNo="",
				FeeSched=_dictFeeScheds["Standard"] };
			action(insPlan);
			_dictPlans[groupNum]=Crud.InsPlanCrud.Insert(insPlan);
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
			_folderTemp=Directory.CreateTempSubdirectory("OpmsInsLists").FullName;
			LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			Cache.Refresh(InvalidType.AllLocal);
			foreach((string name,FeeScheduleType feeScheduleType) in new[] { ("Standard",FeeScheduleType.Normal),("Network",FeeScheduleType.Normal),("Copay",FeeScheduleType.CoPay) }) {
				_dictFeeScheds[name]=Crud.FeeSchedCrud.Insert(new FeeSched { Description=name,FeeSchedType=feeScheduleType });
			}
			AddCarrier("Listed Alpha",x => { });
			AddCarrier("Listed Beta",x => { x.NoSendElect=NoSendElectType.NoSendElect;x.Phone="(555)555-0102";x.ElectID="00001"; });
			AddCarrier("Listed Gamma",x => x.IsHidden=true);
			long employerNum=Crud.EmployerCrud.Insert(new Employer { EmpName="Example Works",Address="",Address2="",City="",State="",Zip="",Phone="" });
			AddPlan("30","Listed Alpha",0,x => { x.PlanType="p";x.CopayFeeSched=_dictFeeScheds["Copay"];x.FeeSched=_dictFeeScheds["Network"]; });
			AddPlan("20","Listed Alpha",employerNum,x => { });
			AddPlan("10","Listed Beta",employerNum,x => x.PlanType="f");
			AddPlan("40","Listed Beta",0,x => x.IsHidden=true);
			_codeNum=Crud.ProcedureCodeCrud.Insert(new ProcedureCode { ProcCode=CODE,Descript="Sample exam",AbbrDesc="Exam",ProcCat=Defs.GetDefsForCategory(DefCat.ProcCodeCats,true)[0].DefNum });
			Crud.InsPlanPreferenceCrud.Insert(new InsPlanPreference { PlanNum=_dictPlans["20"],FKey=_codeNum,FKeyType=InsPlanPrefFKeyType.ProcCodeNoBillIns,ValueString=((int)NoBillInsOverride.BillToIns).ToString() });
			_insSubNum=Crud.InsSubCrud.Insert(new InsSub { PlanNum=_dictPlans["20"],Subscriber=9000010,SubscriberID="S1",BenefitNotes="",SubscNote="" });
			_patPlanNum=Crud.PatPlanCrud.Insert(new PatPlan { PatNum=9000010,Ordinal=1,InsSubNum=_insSubNum });
			AddLogs();
			Cache.Refresh(InvalidType.AllLocal);
		}

		///<summary>Of yesterday and today, with a name in place of a number, and a verification, which has no row in either log.</summary>
		private static void AddLogs() {
			void Add(string table,string key,long num,int days,int logType,long fKey,string fieldName,string oldValue,string newValue) => DataCore.NonQ("INSERT INTO "+table+" ("+key
				+",FieldName,OldValue,NewValue,UserNum,LogType,FKey,ParentKey,Description,DateTStamp) VALUES("+num+",'"+fieldName+"','"+oldValue+"','"+newValue+"',1,"+logType+","+fKey+",0,'Example',"
				+POut.DateT(DateTime.Today.AddDays(-days).AddHours(10))+")");
			long planNum=_dictPlans["20"];
			Add("inseditlog","InsEditLogNum",9000001,3,(int)InsEditLogType.InsPlan,planNum,"GroupNum","19","20");
			Add("inseditlog","InsEditLogNum",9000002,2,(int)InsEditLogType.InsPlan,planNum,"FeeSched","0",_dictFeeScheds["Standard"].ToString());
			Add("inseditlog","InsEditLogNum",9000003,400,(int)InsEditLogType.InsPlan,planNum,"GroupNum","18","19");
			Add("inseditpatlog","InsEditPatLogNum",9000001,3,(int)InsEditPatLogType.PatPlan,_patPlanNum,"Ordinal","2","1");
			Add("inseditpatlog","InsEditPatLogNum",9000002,2,(int)InsEditPatLogType.Subscriber,_insSubNum,"SubscriberID","S0","S1");
			foreach((VerifyTypes verifyTypes,long fKey) in new[] { (VerifyTypes.InsuranceBenefit,planNum),(VerifyTypes.PatientEnrollment,_patPlanNum) }) {
				long insVerifyHistNum=Crud.InsVerifyHistCrud.Insert(new InsVerifyHist { VerifyType=verifyTypes,FKey=fKey,VerifyUserNum=1,DateLastVerified=_dateVerified,Note="" });
				DataCore.NonQ("UPDATE insverifyhist SET SecDateTEdit="+POut.DateT(DateTime.Today.AddDays(-1).AddHours(9))+" WHERE InsVerifyHistNum="+insVerifyHistNum);
			}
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

		///<summary>The program with one of the two ways to read.</summary>
		private static ListWindowRig MakeRig(bool isApi) {
			return new ListWindowRig(_dbName,ApiArea.InsuranceSetup,isApi);
		}
		#endregion The practice

		#region The answers
		private static long? ToKey(long key) => key==0 ? (long?)null : key;

		///<summary>By their group numbers, in this order, as many on a page as were asked for.</summary>
		private static JsonObject MakePlans(Dictionary<string,string> dictQuery,int countPage,params string[] arrayGroupNums) {
			JsonObject jsonObject=ListsPractice.MakePage(dictQuery,arrayGroupNums.Select(x => {
				InsPlan insPlan=Crud.InsPlanCrud.SelectOne(_dictPlans[x]);
				Carrier carrier=Crud.CarrierCrud.SelectOne(insPlan.CarrierNum);
				return ScreenPractice.ToNode(new InsPlanShown { PlanNum=insPlan.PlanNum,ETag="\"p"+x+"\"",CarrierNum=carrier.CarrierNum,CarrierName=carrier.CarrierName,Phone=carrier.Phone,Address=carrier.Address,
					City=carrier.City,State=carrier.State,Zip=carrier.Zip,ElectID=carrier.ElectID,NoSendElect=carrier.NoSendElect.ToString(),IsCDA=carrier.IsCDA,EmployerNum=ToKey(insPlan.EmployerNum),
					EmpName=insPlan.EmployerNum==0 ? null : Employers.GetName(insPlan.EmployerNum),GroupNum=insPlan.GroupNum,GroupName=insPlan.GroupName,PlanType=insPlan.PlanType,IsHidden=insPlan.IsHidden,
					TrojanID=insPlan.TrojanID,FeeSched=ToKey(insPlan.FeeSched),CopayFeeSched=ToKey(insPlan.CopayFeeSched),AllowedFeeSched=ToKey(insPlan.AllowedFeeSched),
					ManualFeeSchedNum=ToKey(insPlan.ManualFeeSchedNum),IsBlueBookEnabled=insPlan.IsBlueBookEnabled,SubscriberCount=x=="20" ? 1 : 0,
					NoBillIns=dictQuery.ContainsKey("CodeNum") && x=="20" ? ((int)NoBillInsOverride.BillToIns).ToString() : null });
			}).ToList(),countPage);
			jsonObject["Covers"]=new JsonObject { ["PatNums"]=new JsonArray() };
			return jsonObject;
		}

		private static JsonObject MakeCarriers(Dictionary<string,string> dictQuery,params string[] arrayNames) {
			JsonObject jsonObject=ListsPractice.MakePage(dictQuery,arrayNames.Select(x => {
				Carrier carrier=Crud.CarrierCrud.SelectOne(_dictCarriers[x]);
				return ScreenPractice.ToNode(new CarrierShown { CarrierNum=carrier.CarrierNum,ETag="\"c"+carrier.CarrierNum+"\"",CarrierName=carrier.CarrierName,Phone=carrier.Phone,Address=carrier.Address,
					Address2=carrier.Address2,City=carrier.City,State=carrier.State,Zip=carrier.Zip,ElectID=carrier.ElectID,IsHidden=carrier.IsHidden,IsCDA=carrier.IsCDA,PlanCount=x=="Listed Gamma" ? 0 : 2 });
			}).ToList());
			jsonObject["Covers"]=new JsonObject { ["PatNums"]=new JsonArray() };
			return jsonObject;
		}

		///<summary>The days asked for, of all that there are. A verification comes with a day as the API writes it, and without a number.</summary>
		private static JsonObject MakeChanges(Dictionary<string,string> dictQuery,string nameKey,IEnumerable<(long? num,DateTime dateTime,string logType,long fKey,string fieldName,string oldValue,string newValue)> rows) {
			DateTime dateFrom=DateTime.Parse(dictQuery["DateFrom"]);
			DateTime dateTo=DateTime.Parse(dictQuery["DateTo"]).AddDays(1);
			JsonObject jsonObject=ListsPractice.MakePage(dictQuery,rows.Where(x => x.dateTime>=dateFrom && x.dateTime<dateTo).Select(x => new JsonObject { [nameKey]=x.num,
				["DateTStamp"]=new DateTimeOffset(x.dateTime).ToString("yyyy-MM-ddTHH:mm:sszzz"),["UserNum"]=1,["LogType"]=x.logType,["FKey"]=x.fKey,["ParentKey"]=0,["Description"]=x.num==null ? "" : "Example",
				["FieldName"]=x.fieldName,["OldValue"]=x.oldValue,["NewValue"]=x.newValue }).ToList());
			jsonObject["Covers"]=new JsonObject { ["PatNums"]=new JsonArray() };
			return jsonObject;
		}
		#endregion The answers

		#region The same in both ways to read
		private static void SetText(Form form,string name,string text) {
			WindowRig.Get<Control>(form,name).Text=text;
		}

		[TestMethod]
		public void InsurancePlans_AreTheSame_ByCarrierAndByEmployer() {
			foreach((bool isByEmployer,string[] arrayGroupNums) in new[] { (false,new[] { "30","20","10" }),(true,new[] { "20","10","30" }) }) {
				(List<string> listRows,string asked)=CompareBoth(MakeRig,() => new FormInsPlans(),"FormInsTemplates_Load","gridMain","RefreshGrid",x => {
					SetText(x,"textCarrier","listed");
					WindowRig.Get<RadioButton>(x,isByEmployer ? "radioOrderEmp" : "radioOrderCarrier").Checked=true;
				},PLANS,x => MakePlans(x,1000,arrayGroupNums));
				Assert.AreEqual(3,listRows.Count);
				CollectionAssert.AreEqual(arrayGroupNums.Select(x => "Group "+x).ToList(),listRows.Select(x => x.Split('|')[8]).ToList());
				StringAssert.StartsWith(listRows[Array.IndexOf(arrayGroupNums,"10")],"Example Works|Listed Beta|(555)555-0102|1 Example St|Sampleville|WA|98000|10|Group 10|X|00001|0|X");
				Assert.AreEqual("/insplans/Shown?CarrierName=listed"+(isByEmployer ? "&OrderBy=Employer" : "")+"&Limit=200",asked);
			}
			//The API leaves out the blanks around what is typed; so does the question, else the same would be asked again
			Assert.AreEqual("CarrierName=listed&Limit=200",InsuranceLists.AskPlans(false,""," listed ","","","","",false,false).ToString());
		}

		[TestMethod]
		public void PlansWithOverrides_AreTheSame_InOneCall() {
			(List<string> listRows,string asked)=CompareBoth(MakeRig,() => new FormInsPlansOverrides(_codeNum),"FormInsTemplates_Load","gridMain","radioOrderCarrier_Click",x => {
				WindowRig.Get<RadioButton>(x,"radioOrderCarrier").Checked=true;
				SetText(x,"textCarrier","listed");
			},PLANS,x => MakePlans(x,1000,"30","20","10"));
			Assert.AreEqual("|Listed Alpha|30|Group 30|0|",listRows[0]);
			Assert.AreEqual("Example Works|Listed Alpha|20|Group 20|1|"+NoBillInsOverride.BillToIns.GetDescription(),listRows[1]);
			Assert.AreEqual("/insplans/Shown?CarrierName=listed&CodeNum="+_codeNum+"&Limit=200",asked);
		}

		[TestMethod]
		public void CheckInsurancePlanFees_IsTheSame_ForTheTypeOfFeeSchedule() {
			(List<string> listRows,string asked)=CompareBoth(MakeRig,() => new FormFeesForIns(),"FormFeesForIns_Load","gridMain","FillGrid",x => {
				SetText(x,"textCarrier","listed");
				SetText(x,"textCarrierNot","gamma");
			},PLANS,x => MakePlans(x,1000,"30","20","40","10"));
			CollectionAssert.AreEqual(new[] { "|Listed Alpha|30|Group 30|PPO|Network","Example Works|Listed Alpha|20|Group 20|Cat%|Standard","|Listed Beta|40|Group 40|Cat%|Standard",
				"Example Works|Listed Beta|10|Group 10|FlatCopay|Standard" },listRows.ToArray());
			Assert.AreEqual("/insplans/Shown?CarrierName=listed&CarrierNameNot=gamma&WithHidden=true&FeeSchedType=Normal",asked);
			(listRows,asked)=CompareBoth(MakeRig,() => new FormFeesForIns(),"FormFeesForIns_Load","gridMain","FillGrid",x => {
				SetText(x,"textCarrier","listed");
				WindowRig.Get<OpenPmsDental.UI.ListBox>(x,"listType").SelectedIndex=(int)FeeScheduleType.CoPay;
				WindowRig.Call(x,"ResetSelections");
				WindowRig.Get<OpenPmsDental.UI.ComboBox>(x,"comboFeeSchedWith").SelectedIndex=FeeScheds.GetListForType(FeeScheduleType.CoPay,false).FindIndex(y => y.FeeSchedNum==_dictFeeScheds["Copay"])+1;
				WindowRig.Get<OpenPmsDental.UI.ComboBox>(x,"comboInsPlanTypeWith").SelectedIndex=1;
			},PLANS,x => MakePlans(x,1000,"30"));
			Assert.AreEqual("|Listed Alpha|30|Group 30|PPO|Copay",listRows.Single());
			Assert.AreEqual("/insplans/Shown?CarrierName=listed&WithHidden=true&PlanType=PpoPercentage&FeeSchedType=CoPay&FeeSchedNum="+_dictFeeScheds["Copay"],asked);
		}

		[TestMethod]
		public void Carriers_AreTheSame() {
			(List<string> listRows,string asked)=CompareBoth(MakeRig,() => new FormCarriers(),"FormCarriers_Load","gridMain","FillGrid",x => {
				SetText(x,"textCarrier","listed");
				SetText(x,"textPhone","(555)555-01");
				WindowRig.Get<OpenPmsDental.UI.CheckBox>(x,"checkShowHidden").Checked=true;
			},CARRIERS,x => MakeCarriers(x,"Listed Alpha","Listed Beta","Listed Gamma"));
			Assert.AreEqual(3,listRows.Count);
			StringAssert.StartsWith(listRows[1],"Listed Beta|(555)555-0102|");
			Assert.AreEqual("/carriers/Shown?CarrierName=listed&Phone=55555501&WithHidden=true",asked);
		}

		private static string ToDay(DateTime dateTime) => dateTime.ToString("yyyy-MM-dd");

		///<summary>The names in place of the numbers, and the day of a verification as this computer writes it.</summary>
		[TestMethod]
		public void ChangesOfAPlan_AreTheSame() {
			long planNum=_dictPlans["20"];
			string path="/insplans/"+planNum+"/Changes";
			(List<string> listRows,string asked)=CompareBoth(MakeRig,() => new FormInsEditLogs(Crud.InsPlanCrud.SelectOne(planNum),new List<Benefit>()),"FormInsEditLogs_Load","gridMain","FillGrid",
				x => SetText(x,"textDateFrom",DateTime.Today.AddDays(-9).ToShortDateString()),"/api/v1"+path,x => MakeChanges(x,"InsEditLogNum",new (long?,DateTime,string,long,string,string,string)[] {
					(9000003,DateTime.Today.AddDays(-400).AddHours(10),"InsPlan",planNum,"GroupNum","18","19"),(9000001,DateTime.Today.AddDays(-3).AddHours(10),"InsPlan",planNum,"GroupNum","19","20"),
					(9000002,DateTime.Today.AddDays(-2).AddHours(10),"InsPlan",planNum,"FeeSched","0",_dictFeeScheds["Standard"].ToString()),
					(null,DateTime.Today.AddDays(-1).AddHours(9),"InsPlan",planNum,"DateLastVerified","NEW","2026-03-04") }));
			Assert.AreEqual(3,listRows.Count,string.Join("\n",listRows));
			StringAssert.EndsWith(listRows[1],"|FeeSched|0|Standard");
			StringAssert.EndsWith(listRows[2],"|Benefits Last Verified|NEW|"+_dateVerified.ToShortDateString());
			Assert.AreEqual(path+"?DateFrom="+ToDay(DateTime.Today.AddDays(-9))+"&DateTo="+ToDay(DateTime.Today),asked);
		}

		[TestMethod]
		public void ChangesOfACoverage_AreTheSame() {
			string path="/patplans/"+_patPlanNum+"/Changes";
			(List<string> listRows,string asked)=CompareBoth(MakeRig,() => new FormInsEditPatLog(Crud.PatPlanCrud.SelectOne(_patPlanNum)),"FormInsEditLogs_Load","gridMain","FillGrid",
				x => WindowRig.Get<ODDateRangePicker>(x,"dateRangePicker").SetDateTimeFrom(DateTime.Today.AddDays(-8)),"/api/v1"+path,x => MakeChanges(x,"InsEditPatLogNum",new (long?,DateTime,string,long,string,string,string)[] {
					(9000001,DateTime.Today.AddDays(-3).AddHours(10),"PatPlan",_patPlanNum,"Ordinal","2","1"),(9000002,DateTime.Today.AddDays(-2).AddHours(10),"Subscriber",_insSubNum,"SubscriberID","S0","S1"),
					(null,DateTime.Today.AddDays(-1).AddHours(9),"PatPlan",_patPlanNum,"DateLastVerified","NEW","2026-03-04") }));
			Assert.AreEqual(3,listRows.Count,string.Join("\n",listRows));
			StringAssert.EndsWith(listRows[2],"|Eligibility Last Verified|NEW|"+_dateVerified.ToShortDateString());
			Assert.AreEqual(path+"?DateFrom="+ToDay(DateTime.Today.AddDays(-8))+"&DateTo="+ToDay(DateTime.Today),asked);
		}
		#endregion The same in both ways to read

		#region An open list
		///<summary>Only the first page comes, until somebody asks for all.</summary>
		[TestMethod]
		public void InsurancePlans_TheFirstOnes_AndGetAll() {
			using ListWindowRig rig=MakeRig(isApi:true);
			rig.Practice.DictLists[PLANS]=x => MakePlans(x,2,"30","20","10");
			InWindow(() => new FormInsPlans(),"FormInsTemplates_Load",form => {
				GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
				WaitUntil(() => grid.ListGridRows.Count==2,"the first page");
				Pump(300);
				Assert.AreEqual("/insplans/Shown?OrderBy=Employer&Limit=200",rig.TakeAsked());
				WindowRig.Call(form,"butGetAll_Click");
				WaitUntil(() => grid.ListGridRows.Count==3,"all of them");
				Assert.AreEqual("/insplans/Shown?OrderBy=Employer\n/insplans/Shown?OrderBy=Employer&Offset=2",rig.TakeAsked());
			});
		}

		///<summary>This window has no Refresh: what changed elsewhere is there by itself, with the same plan chosen, wherever it stands now.</summary>
		[TestMethod]
		public void InsurancePlans_FollowWhatHappens_WithTheSamePlanChosen() {
			using ListWindowRig rig=MakeRig(isApi:true);
			string[] arrayGroupNums={ "30","20" };
			rig.Practice.DictLists[PLANS]=x => MakePlans(x,1000,arrayGroupNums);
			InWindow(() => new FormInsPlans(),"FormInsTemplates_Load",form => {
				GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
				string title=grid.Title;
				WaitUntil(() => grid.ListGridRows.Count==2,"the list");
				Pump();
				grid.SetSelected(1,true);
				arrayGroupNums=new[] { "10","30","20" };
				rig.Happens("insplan.created",0);
				WaitUntil(() => grid.ListGridRows.Count==3,"the new list");
				CollectionAssert.AreEqual(new[] { 2 },grid.SelectedIndices);
				Assert.AreEqual(title,grid.Title);
			});
		}

		///<summary>All plans of the list are changed at once, so nothing is done with one that is not there.</summary>
		[TestMethod]
		public void CheckInsurancePlanFees_WhileItLoads_ChangesNothing() {
			using ListWindowRig rig=MakeRig(isApi:true);
			rig.Practice.DictLists[PLANS]=x => MakePlans(x,1000,"30");
			List<string> listMessages=InWindow(() => new FormFeesForIns(),"FormFeesForIns_Load",form => {
				GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
				WaitUntil(() => grid.ListGridRows.Count==1,"the list");
				using(ManualResetEventSlim manualResetEventSlim=new ManualResetEventSlim()) {
					rig.Practice.HoldReads=manualResetEventSlim;
					SetText(form,"textCarrier","beta");
					WindowRig.Call(form,"FillGrid");
					WindowRig.Call(form,"butChangeFeeSchedule_Click");
					rig.Practice.HoldReads=null;
					manualResetEventSlim.Set();
					Pump(500);
				}
			});
			Assert.AreEqual(1,listMessages.Count,string.Join("/",listMessages));
			StringAssert.Contains(listMessages[0],"The list is still loading.");
			Assert.IsFalse(rig.TakeAsked().Contains("POST"));
		}

		///<summary>As from the database: what was chosen stays chosen under other filters too.</summary>
		[TestMethod]
		public void Carriers_StayChosen_WithAnotherFilterAndAnotherList() {
			using ListWindowRig rig=MakeRig(isApi:true);
			rig.Practice.DictLists[CARRIERS]=x => x.ContainsKey("CarrierName") ? MakeCarriers(x,"Listed Beta") : MakeCarriers(x,"Listed Alpha","Listed Beta");
			InWindow(() => new FormCarriers(),"FormCarriers_Load",form => {
				GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
				WaitUntil(() => grid.ListGridRows.Count==2,"the list");
				grid.SetSelected(1,true);
				SetText(form,"textCarrier","beta");
				WindowRig.Call(form,"FillGrid");
				WaitUntil(() => grid.ListGridRows.Count==1,"the filtered list");
				CollectionAssert.AreEqual(new[] { 0 },grid.SelectedIndices);
				rig.Happens("carrier.updated",0);
				Pump(500);
				CollectionAssert.AreEqual(new[] { 0 },grid.SelectedIndices);
			});
		}
		#endregion An open list

		#region The plans that are combined
		private static JsonObject MakeRows<T>(IEnumerable<T> rows) where T:TableBase {
			return new JsonObject { ["Items"]=new JsonArray(rows.Select(x => {
				JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<T>(),x);
				jsonObject["ETag"]="\"r1\"";
				return (JsonNode?)jsonObject;
			}).ToArray()),["Next"]=null,["ServerDateTime"]="2026-12-28T09:00:00Z" };
		}

		private static JsonObject MakePlanRows(Dictionary<string,string> dictQuery,params string[] arrayGone) {
			return MakeRows(dictQuery["PlanNums"].Split(',').Select(long.Parse).Where(x => !arrayGone.Any(y => _dictPlans[y]==x)).OrderBy(x => x).Select(Crud.InsPlanCrud.SelectOne));
		}

		///<summary>One call for the plans that are chosen. One that is gone is said, and the list comes anew.</summary>
		[TestMethod]
		public void Merge_ReadsThePlansInOneCall_AndSaysThatOneIsGone() {
			foreach(string gone in new[] { "","20" }) {
				using ListWindowRig rig=MakeRig(isApi:true);
				rig.Practice.DictLists[PLANS]=x => MakePlans(x,1000,"30","20");
				rig.Practice.DictLists["/api/v1/insplans"]=x => gone=="" ? MakePlanRows(x) : MakePlanRows(x,gone);
				string asked="";
				List<string> listMessages=InWindow(() => new FormInsPlans(),"FormInsTemplates_Load",form => {
					GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
					WaitUntil(() => grid.ListGridRows.Count==2,"the list");
					Pump();
					rig.TakeAsked();
					grid.SetAll(true);
					WindowRig.Call(form,"butMerge_Click");
					Pump(300);
					asked=rig.TakeAsked();
				});
				string plans="/insplans?PlanNums="+string.Join(",",new[] { "30","20" }.Select(x => _dictPlans[x]));
				if(gone=="") {
					StringAssert.StartsWith(asked,plans);
					Assert.AreEqual(1,asked.Split('\n').Length,asked);
					Assert.AreEqual(1,listMessages.Count,string.Join("/",listMessages));
				}
				else {
					StringAssert.EndsWith(asked,"\n/insplans/Shown?OrderBy=Employer&Limit=200");
					Assert.AreEqual(1,listMessages.Count,string.Join("/",listMessages));
				}
			}
		}

		///<summary>A plan that is edited from the window for combining is shown, compared and combined as it was saved. It stayed as it was when the window opened, both ways to read.</summary>
		[TestMethod]
		public void Combine_APlanThatWasEdited_IsThereAsItWasSaved() {
			foreach(bool isApi in new[] { false,true }) {
				using ListWindowRig rig=MakeRig(isApi);
				if(isApi) {
					rig.Practice.DictLists["/api/v1/insplans"]=x => MakePlanRows(x);
				}
				InsPlan insPlanOld=Crud.InsPlanCrud.SelectOne(_dictPlans["20"]);
				insPlanOld.GroupName="Before";
				insPlanOld.NumberSubscribers=5;
				InWindow(() => new FormInsPlansMerge { InsPlanArrayAll=new[] { Crud.InsPlanCrud.SelectOne(_dictPlans["30"]),insPlanOld } },"FormInsPlansMerge_Load",form => {
					GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
					StringAssert.Contains(GetRows(grid)[1],"Before");
					typeof(FormInsPlansMerge).GetMethod("RefreshPlan",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(form,new object[] { 1 });
					StringAssert.Contains(GetRows(grid)[1],"Group 20");
					Assert.AreEqual("Group 20",form.InsPlanArrayAll[1].GroupName);
					Assert.AreEqual(5,form.InsPlanArrayAll[1].NumberSubscribers);
				});
			}
		}

		///<summary>The benefits of all plans that are combined, those of a coverage left out, in one call; and how many plans have no subscriber.</summary>
		[TestMethod]
		public void WhatIsCompared_AndHowManyAreUnused() {
			using ListWindowRig rig=MakeRig(isApi:true);
			Benefit MakeBenefit(long benefitNum,long planNum,long patPlanNum) => InsuranceKit.Filled(new Benefit { BenefitNum=benefitNum,PlanNum=planNum,PatPlanNum=patPlanNum,Percent=80,MonetaryAmt=-1 });
			rig.Practice.DictLists["/api/v1/benefits"]=x => MakeRows(new[] { MakeBenefit(1,11,0),MakeBenefit(2,12,0),MakeBenefit(3,12,7) });
			rig.Practice.DictLists["/api/v1/insplans/Unused"]=x => new JsonObject { ["Count"]=3 };
			Dictionary<long,List<Benefit>> dictBenefits=InsPlanMergeMismatches.GetBenefitsForPlans(new List<long> { 11,12 });
			Assert.AreEqual("1|2",string.Join("|",dictBenefits.OrderBy(x => x.Key).Select(x => string.Join(",",x.Value.Select(y => y.BenefitNum)))));
			string asked=rig.TakeAsked();
			StringAssert.StartsWith(asked,"/benefits?PlanNums=11,12");
			Assert.IsFalse(asked.Contains('\n'),asked);
			Assert.AreEqual(3,InsPlans.UnusedGetCount());
			Assert.AreEqual("/insplans/Unused",rig.TakeAsked());
		}
		#endregion The plans that are combined
	}
}
