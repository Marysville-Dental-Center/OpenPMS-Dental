// The insurance setup and fees area (docs/specs/api-insurance-setup.md; port note MA-ROUTE-INS): the rows its actions stand on and the windows they press.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	///<summary>Plans, coverage and lists that the actions of the area start from. All direct, the same on both sides.</summary>
	internal static class InsuranceSetupRows {
		public const string CROWN="D2740";
		public const string CLEANING="D1110";
		public const string FILLING="D2392";
		public const string CARRIER="Example Dental Plan";

		///<summary>A patient with a crown and a cleaning planned, and no insurance.</summary>
		public static void ArrangePatient(TrialContext trialContext) {
			Patient patient=Rows.NewPatient();
			trialContext.Keys["patient"]=patient.PatNum;
			trialContext.Keys["procedure"]=ProcedureT.CreateProcedure(patient,CROWN,ProcStat.TP,"3",1200,clinicNum:Rows.CLINIC).ProcNum;
			trialContext.Keys["cleaning"]=ProcedureT.CreateProcedure(patient,CLEANING,ProcStat.TP,"",95,clinicNum:Rows.CLINIC).ProcNum;
		}

		///<summary>The patient with a plan of their own: half of a crown, all of a cleaning, $1500 a year and $50 to pay first; the estimates are there.</summary>
		public static void ArrangePlan(TrialContext trialContext) {
			ArrangePatient(trialContext);
			Cover(trialContext,trialContext.Keys["patient"],CARRIER,"");
		}

		///<summary>A plan of two subscribers in two families, each with a crown planned.</summary>
		public static void ArrangeSharedPlan(TrialContext trialContext) {
			ArrangePlan(trialContext);
			Patient patient=Rows.NewPatient("Another","Chris");
			trialContext.Keys["second_patient"]=patient.PatNum;
			trialContext.Keys["second_procedure"]=ProcedureT.CreateProcedure(patient,CROWN,ProcStat.TP,"14",1200,clinicNum:Rows.CLINIC).ProcNum;
			Join(trialContext,patient.PatNum,trialContext.Keys["plan"],"5678","second_");
		}

		///<summary>Two plans that nothing but the name tells apart, each with a subscriber.</summary>
		public static void ArrangeTwoPlans(TrialContext trialContext) {
			ArrangePlan(trialContext);
			Patient patient=Rows.NewPatient("Another","Chris");
			trialContext.Keys["second_patient"]=patient.PatNum;
			trialContext.Keys["second_procedure"]=ProcedureT.CreateProcedure(patient,CROWN,ProcStat.TP,"14",1200,clinicNum:Rows.CLINIC).ProcNum;
			Cover(trialContext,patient.PatNum,CARRIER+" East","second_",40);
		}

		///<summary>prefix: of the names in Keys (plan, inssub, patplan, carrier).</summary>
		public static void Cover(TrialContext trialContext,long patNum,string carrierName,string prefix,int percentCrown=50,int ordinal=1,string planType="",long feeSchedNum=0) {
			Patient patient=Patients.GetPat(patNum);
			InsuranceInfo insuranceInfo=InsuranceT.AddInsurance(patient,carrierName,planType,feeSchedNum,ordinal,subscriberID:"1234");
			long planNum=insuranceInfo.ListInsPlans[0].PlanNum;
			BenefitT.CreateCategoryPercent(planNum,EbenefitCategory.Crowns,percentCrown);
			BenefitT.CreateCategoryPercent(planNum,EbenefitCategory.RoutinePreventive,100);
			BenefitT.CreateAnnualMax(planNum,BenefitCoverageLevel.Individual,1500);
			BenefitT.CreateDeductibleGeneral(planNum,BenefitCoverageLevel.Individual,50);
			trialContext.Keys[prefix+"plan"]=planNum;
			trialContext.Keys[prefix+"inssub"]=insuranceInfo.ListInsSubs[0].InsSubNum;
			trialContext.Keys[prefix+"patplan"]=insuranceInfo.ListPatPlans[0].PatPlanNum;
			trialContext.Keys[prefix+"carrier"]=insuranceInfo.ListCarriers[0].CarrierNum;
			Estimate(patNum);
		}

		///<summary>Another subscriber of a plan.</summary>
		public static void Join(TrialContext trialContext,long patNum,long planNum,string subscriberID,string prefix) {
			InsSub insSub=InsSubT.CreateInsSub(patNum,planNum,subscriberID);
			trialContext.Keys[prefix+"inssub"]=insSub.InsSubNum;
			trialContext.Keys[prefix+"patplan"]=PatPlanT.CreatePatPlan((byte)(PatPlans.Refresh(patNum).Count+1),patNum,insSub.InsSubNum).PatPlanNum;
			Estimate(patNum);
		}

		///<summary>Another plan with the values of an old one as they are stored.</summary>
		public static void CopyPlan(TrialContext trialContext) {
			string columns=DataCore.GetScalar("SELECT GROUP_CONCAT(COLUMN_NAME ORDER BY ORDINAL_POSITION) FROM information_schema.COLUMNS "
				+"WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='insplan' AND COLUMN_NAME<>'PlanNum'");
			trialContext.Keys["copy"]=DataCore.NonQ("INSERT INTO insplan ("+columns+") SELECT "+columns+" FROM insplan WHERE PlanNum="+POut.Long(trialContext.Keys["insplan"]),true);
		}

		///<summary>The estimates of all procedures and the mark of an insured patient, as after any save of insurance.</summary>
		public static void Estimate(long patNum) {
			Patient patient=Patients.GetPat(patNum);
			List<InsSub> listInsSubs=InsSubs.RefreshForFam(Patients.GetFamily(patNum));
			List<PatPlan> listPatPlans=PatPlans.Refresh(patNum);
			ProcedureT.ComputeEstimates(patient,listPatPlans,InsPlans.RefreshForSubList(listInsSubs),listInsSubs,Benefits.Refresh(listPatPlans,listInsSubs));
			Patients.SetHasIns(patNum);
		}

		///<summary>All that the patient has now, for the rows of a claim.</summary>
		public static InsuranceInfo GetInsurance(long patNum) {
			InsuranceInfo insuranceInfo=new InsuranceInfo { Pat=Patients.GetPat(patNum) };
			insuranceInfo.ListPatPlans=PatPlans.Refresh(patNum);
			insuranceInfo.ListInsSubs=InsSubs.RefreshForFam(Patients.GetFamily(patNum));
			insuranceInfo.ListInsPlans=InsPlans.RefreshForSubList(insuranceInfo.ListInsSubs);
			insuranceInfo.ListBenefits=Benefits.Refresh(insuranceInfo.ListPatPlans,insuranceInfo.ListInsSubs);
			insuranceInfo.ListAllProcs=Procedures.Refresh(patNum);
			insuranceInfo.ListAllClaimProcs=ClaimProcs.Refresh(patNum);
			return insuranceInfo;
		}

		public static long NewFeeSched(FeeScheduleType feeScheduleType,string description,double feeCrown,double feeCleaning,bool isGlobal=true) {
			FeeSched feeSched=new FeeSched { Description=description,FeeSchedType=feeScheduleType,IsGlobal=isGlobal,ItemOrder=FeeScheds.GetCount() };
			FeeScheds.Insert(feeSched);
			FeeScheds.RefreshCache();
			FeeT.CreateFee(feeSched.FeeSchedNum,CodeNum(CROWN),feeCrown);
			FeeT.CreateFee(feeSched.FeeSchedNum,CodeNum(CLEANING),feeCleaning);
			return feeSched.FeeSchedNum;
		}

		///<summary>For a race: its two orders and both at once run in one database, each with schedules of its own, which get the same place in the list.</summary>
		public static void ArrangeInRace(TrialContext trialContext,Action<TrialContext> arrange) {
			arrange(trialContext);
			foreach(string key in new[] { "feesched","other" }) {
				if(trialContext.Keys.ContainsKey(key)) {
					DataCore.NonQ("UPDATE feesched SET ItemOrder=1000 WHERE FeeSchedNum="+POut.Long(trialContext.Keys[key]));
					//As old as fees are: a change is known by its time, in whole seconds.
					DataCore.NonQ("UPDATE fee SET SecDateTEdit="+POut.DateT(DateTime.Today.AddDays(-1))+" WHERE FeeSched="+POut.Long(trialContext.Keys[key]));
				}
			}
			FeeScheds.RefreshCache();
		}

		///<summary>Coverage goes without a line in the log: a line that names a row that was gone before the action began would count as a start that is not alike.</summary>
		public static void TakeCoverage(long patPlanNum) {
			DataCore.NonQ("DELETE FROM patplan WHERE PatPlanNum="+POut.Long(patPlanNum));
			DataCore.NonQ("DELETE FROM insverify WHERE VerifyType="+POut.Int((int)VerifyTypes.PatientEnrollment)+" AND FKey="+POut.Long(patPlanNum));
			DataCore.NonQ("DELETE FROM benefit WHERE PatPlanNum="+POut.Long(patPlanNum));
			DataCore.NonQ("DELETE FROM inseditpatlog WHERE LogType="+POut.Int((int)InsEditPatLogType.PatPlan)+" AND FKey="+POut.Long(patPlanNum));
		}

		///<summary>A subscription and its coverage go, without a line in the log.</summary>
		public static void TakeSubscription(long insSubNum) {
			PatPlans.GetListByInsSubNums(new List<long> { insSubNum }).ForEach(x => TakeCoverage(x.PatPlanNum));
			DataCore.NonQ("DELETE FROM inssub WHERE InsSubNum="+POut.Long(insSubNum));
			DataCore.NonQ("DELETE FROM inseditpatlog WHERE LogType="+POut.Int((int)InsEditPatLogType.Subscriber)+" AND FKey="+POut.Long(insSubNum));
		}

		public static long CodeNum(string procCode) {
			return ProcedureCodes.GetCodeNum(procCode);
		}

		public static TrialAction Make(string name,EnumPermType permission,Action<TrialContext> arrange,Action<TrialContext> act) {
			return new TrialAction(name,arrange,act) { Permission=permission };
		}

		///<summary>One that only setup may do.</summary>
		public static TrialAction MakeSetup(string name,EnumPermType permission,Action<TrialContext> arrange,Action<TrialContext> act) {
			return new TrialAction(name,arrange,act) { Permission=permission,User=TrialUser.Administrator };
		}

		///<summary>One of the plan window or the Family module. A plan's save asks for each right only when its part changes, and a dropped row cannot be found any more, so the rows of
		///insurance are put back before somebody without the right sends the same.</summary>
		public static TrialAction MakeCoverage(string name,EnumPermType permission,Action<TrialContext> arrange,Action<TrialContext> act) {
			return Make(name,permission,arrange,act).PutBack();
		}

		public static TrialAction MakeSetupCoverage(string name,EnumPermType permission,Action<TrialContext> arrange,Action<TrialContext> act) {
			return MakeSetup(name,permission,arrange,act).PutBack();
		}

		private static readonly string[] _arrayInsuranceTables={ "insplan","inssub","patplan","benefit","substitutionlink","insverify","discountplansub" };

		///<summary>The insurance rows are again as they were before the action, for who may not do it.</summary>
		public static TrialAction PutBack(this TrialAction trialAction) {
			TrialAction trialActionNew=new TrialAction(trialAction.Name,x => {
				trialAction.Arrange(x);
				x.Kept["insurance"]=_arrayInsuranceTables.ToDictionary(y => y,ReadRows);
			},trialAction.Act) {
				User=trialAction.User,Permission=trialAction.Permission,PermissionBefore=trialAction.PermissionBefore,DaysAgo=trialAction.DaysAgo,KindsOf=trialAction.KindsOf,
				ChangesNothing=trialAction.ChangesNothing,Read=trialAction.Read,Between=trialAction.Between
			};
			trialActionNew.ChangeBack=x => {
				foreach(KeyValuePair<string,Dictionary<string,string[]>> pair in (Dictionary<string,Dictionary<string,string[]>>)x.Kept["insurance"]!) {
					WriteRows(pair.Key,pair.Value);
				}
			};
			return trialActionNew;
		}

		///<summary>The columns of a table, its key first.</summary>
		private static string[] ReadColumns(string table) {
			return DataCore.GetTable("SELECT COLUMN_NAME FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='"+POut.String(table)+"' "
				+"ORDER BY COLUMN_KEY<>'PRI',ORDINAL_POSITION").Select().Select(x => x[0].ToString()!).ToArray();
		}

		///<summary>All rows by their key, each value as it is written in SQL, so that a zero date or a NULL stays one.</summary>
		private static Dictionary<string,string[]> ReadRows(string table) {
			string[] arrayColumns=ReadColumns(table);
			return DataCore.GetTable("SELECT "+string.Join(",",arrayColumns.Select(x => "CAST(QUOTE("+x+") AS CHAR) AS "+x))+" FROM "+table).Select()
				.Select(x => x.ItemArray.Select(y => y!.ToString()!).ToArray()).ToDictionary(x => x[0],StringComparer.Ordinal);
		}

		private static void WriteRows(string table,Dictionary<string,string[]> dictRows) {
			string[] arrayColumns=ReadColumns(table);
			Dictionary<string,string[]> dictRowsNow=ReadRows(table);
			foreach(string key in dictRowsNow.Keys.Where(x => !dictRows.ContainsKey(x))) {
				DataCore.NonQ("DELETE FROM "+table+" WHERE "+arrayColumns[0]+"="+key);
			}
			foreach(string[] arrayValues in dictRows.Values) {
				if(!dictRowsNow.TryGetValue(arrayValues[0],out string[]? arrayValuesNow)) {
					DataCore.NonQ("INSERT INTO "+table+" ("+string.Join(",",arrayColumns)+") VALUES ("+string.Join(",",arrayValues)+")");
					continue;
				}
				List<string> listChanged=Enumerable.Range(1,arrayColumns.Length-1).Where(x => arrayValues[x]!=arrayValuesNow[x]).Select(x => arrayColumns[x]+"="+arrayValues[x]).ToList();
				if(listChanged.Count>0) {
					DataCore.NonQ("UPDATE "+table+" SET "+string.Join(",",listChanged)+" WHERE "+arrayColumns[0]+"="+arrayValues[0]);
				}
			}
		}

		///<summary>Nothing changes, and that is the point.</summary>
		public static TrialAction Idle(this TrialAction trialAction,string because) {
			trialAction.ChangesNothing=because;
			return trialAction;
		}

		///<summary>Whoever is signed in may send the operation, as the specification says.</summary>
		public static TrialAction Open(this TrialAction trialAction,string operationId) {
			trialAction.OpenToAnybody=new[] { operationId };
			return trialAction;
		}

		///<summary>The action runs on each old row of the table.</summary>
		public static TrialAction On(this TrialAction trialAction,string table) {
			trialAction.KindsOf=table;
			return trialAction;
		}

		///<summary>Between what the window read and the action, somebody else does something.</summary>
		public static TrialAction While(this TrialAction trialAction,Action<TrialContext> read,Action<TrialContext> between) {
			trialAction.Read=read;
			trialAction.Between=between;
			return trialAction;
		}

		#region Windows
		///<summary>Picks the plan in Select Insurance Plan. One that is gone cannot be picked, and the window is closed.</summary>
		public static void PickPlan(object window,long planNum) {
			Type(window,"textCarrier","");
			Type(window,"textEmployer","");
			Type(window,"textPlanNum",planNum.ToString());
			Press(window,"butRefresh_Click");
			DataTable table=Get<DataTable>(window,"_table");
			for(int i=0;i<table.Rows.Count;i++) {
				if(PIn.Long(table.Rows[i]["PlanNum"].ToString())==planNum) {
					Get<WpfControls.UI.Grid>(window,"gridMain").SetSelected(i,true);
					Press(window,"butOK_Click");
					return;
				}
			}
		}

		///<summary>Edit Insurance Plan from the Family module, on one coverage. close: the button at the end; "" when action pressed one, or to close the window with its X. Returns
		///what the window answered.</summary>
		public static DialogResult EditCoverage(TrialContext trialContext,Action<Form> action,string close="butSave_Click",string patPlan="patplan") {
			using FormInsPlan? formInsPlan=NewPlanWindow(trialContext,patPlan);
			return formInsPlan==null ? DialogResult.None : ShowPlan(trialContext,formInsPlan,action,close);
		}

		///<summary>Edit Insurance Plan as the Family module makes it. Null, and said, for coverage whose subscription or plan is gone.</summary>
		public static FormInsPlan? NewPlanWindow(TrialContext trialContext,string patPlan="patplan") {
			PatPlan patPlanEdited=PatPlans.GetByPatPlanNum(trialContext.Keys[patPlan]);
			InsSub? insSub=InsSubs.GetOne(patPlanEdited.InsSubNum);
			InsPlan? insPlan=insSub==null ? null : InsPlans.GetPlan(insSub.PlanNum,null);
			if(insPlan==null) {
				trialContext.Say("The plan is gone",insSub==null ? "with its subscription" : "");
				return null;
			}
			return new FormInsPlan(insPlan,patPlanEdited,insSub);
		}

		///<summary>Edit Insurance Plan from the list of all plans.</summary>
		public static void EditPlan(TrialContext trialContext,Action<Form> action,string close="butSave_Click",string plan="plan") {
			using FormInsPlan formInsPlan=new FormInsPlan(InsPlans.GetPlan(trialContext.Keys[plan],null),null,null);
			ShowPlan(trialContext,formInsPlan,action,close);
		}

		private static DialogResult ShowPlan(TrialContext trialContext,FormInsPlan formInsPlan,Action<Form> action,string close) {
			OnPlan(trialContext,action,close);
			DialogResult dialogResult=formInsPlan.ShowDialog();
			trialContext.Say("Closed with",dialogResult);
			return dialogResult;
		}

		public static void OnPlan(TrialContext trialContext,Action<Form> action,string close="butSave_Click") {
			trialContext.Windows[nameof(FormInsPlan)]=form => {
				action(form);
				if(close!="") {
					Press(form,close);
				}
			};
		}

		///<summary>Does in the window what action does, and shows it.</summary>
		public static void Show(TrialContext trialContext,Form formShown,Action<Form> action) {
			using Form form=formShown;
			trialContext.Windows[form.GetType().Name]=action;
			trialContext.Say("Closed with",form.ShowDialog());
		}

		///<summary>The benefits of the plan that Edit Insurance Plan shows.</summary>
		public static void EditBenefits(TrialContext trialContext,Form formInsPlan,Action<Form> action) {
			trialContext.Windows[nameof(FormInsBenefits)]=form => {
				action(form);
				Press(form,"butSave_Click");
			};
			Press(formInsPlan,"gridBenefits_DoubleClick");
		}

		///<summary>The Family module, showing the patient.</summary>
		public static void InFamily(TrialContext trialContext,Action<ControlFamily> action,string patient="patient") {
			using ControlFamily controlFamily=new ControlFamily();
			controlFamily.InitializeOnStartup();
			controlFamily.ModuleSelected(trialContext.Keys[patient]);
			WindowParts.WaitForReads();
			action(controlFamily);
		}

		///<summary>What the Account shows only with the orthodontic features on. The preference is as before afterwards.</summary>
		public static void WithOrtho(Action action) {
			const string PREFERENCE=" WHERE PrefName='OrthoEnabled'";
			string before=DataCore.GetScalar("SELECT ValueString FROM preference"+PREFERENCE);
			try {
				DataCore.NonQ("UPDATE preference SET ValueString='1'"+PREFERENCE);
				Prefs.RefreshCache();
				action();
			}
			finally {
				DataCore.NonQ("UPDATE preference SET ValueString='"+POut.String(before)+"'"+PREFERENCE);
				Prefs.RefreshCache();
			}
		}

		///<summary>What only a practice in Canada does: the program goes by the region of the computer, the API by the practice's.</summary>
		public static void InCanada(Action action) {
			const string PREFERENCE=" WHERE PrefName='LanguageAndRegion'";
			string region=DataCore.GetScalar("SELECT ValueString FROM preference"+PREFERENCE);
			CultureInfo cultureInfo=CultureInfo.CurrentCulture;
			try {
				DataCore.NonQ("UPDATE preference SET ValueString='en-CA'"+PREFERENCE);
				CultureInfo.CurrentCulture=new CultureInfo("en-CA");
				action();
			}
			finally {
				CultureInfo.CurrentCulture=cultureInfo;
				DataCore.NonQ("UPDATE preference SET ValueString='"+POut.String(region)+"'"+PREFERENCE);
			}
		}

		///<summary>Selects the rows of a grid whose tag is one of them.</summary>
		public static void SelectRows(Form form,string grid,Func<object,bool> isRow) {
			GridOD gridOD=Get<GridOD>(form,grid);
			gridOD.SetAll(false);
			for(int i=0;i<gridOD.ListGridRows.Count;i++) {
				if(isRow(gridOD.ListGridRows[i].Tag)) {
					gridOD.SetSelected(i,true);
				}
			}
		}

		public static ODGridClickEventArgs Click(int col,int row) {
			return new ODGridClickEventArgs(col,row,MouseButtons.Left);
		}
		#endregion Windows
	}
}
