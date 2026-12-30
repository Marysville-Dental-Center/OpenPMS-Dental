// READS-G10: what the claim windows ask for beside a claim's rows (docs/port-notes/READS-RD6.md, part 2): the parts of getClaimEdit and its facts that "Edit Claim" (ClaimWindowReads) does not show, Edit Claim
// Procedure for a stored row and for one that is not saved yet, and the estimate that it shows while somebody types.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using ClaimEditData=OpenPmsDentalBusiness.Api.ClaimsArea.ClaimEditData;
using ClaimProcEditData=OpenPmsDentalBusiness.Api.ClaimsArea.ClaimProcEditData;
using DbAppointment=OpenPmsDentalBusiness.Appointment;
using DbClaim=OpenPmsDentalBusiness.Claim;
using DbClaimProc=OpenPmsDentalBusiness.ClaimProc;
using DbInsPlan=OpenPmsDentalBusiness.InsPlan;
using DbInsSub=OpenPmsDentalBusiness.InsSub;
using DbPatient=OpenPmsDentalBusiness.Patient;
using DbPatPlan=OpenPmsDentalBusiness.PatPlan;
using DbPayPlan=OpenPmsDentalBusiness.PayPlan;
using DbProcedure=OpenPmsDentalBusiness.Procedure;
using EobAttach=OpenPmsDentalBusiness.EobAttach;
using InsBlueBookLog=OpenPmsDentalBusiness.InsBlueBookLog;

namespace ApiTrialTests.Reads {
	public static class ClaimPartReads {
		public const string PARTS="Edit Claim, what it asks for while it is open";
		public const string PLAN_GONE="Edit Claim, whether the plan is gone";
		public const string PROCEDURE="Edit Claim Procedure";
		public const string ESTIMATE="Edit Claim Procedure, the estimate";
		private const string TABLE=ReadResult.NAME+".";
		private const ClaimEditParts PARTS_ASKED=ClaimEditParts.PaymentEntry|ClaimEditParts.OrthoBanding|ClaimEditParts.MedicalEob;
		///<summary>What the estimate changes in a row (ClaimProcEstimate.Apply).</summary>
		private static readonly string[] _arrayColumnsEstimated=new[] { nameof(DbClaimProc.ClaimProcNum),nameof(DbClaimProc.Status),nameof(DbClaimProc.EstimateNote),nameof(DbClaimProc.BaseEst),nameof(DbClaimProc.InsEstTotal),
			nameof(DbClaimProc.AllowedOverride),nameof(DbClaimProc.CopayAmt),nameof(DbClaimProc.CopayOverride),nameof(DbClaimProc.WriteOffEst),nameof(DbClaimProc.WriteOff),nameof(DbClaimProc.DedApplied),nameof(DbClaimProc.DedEst),
			nameof(DbClaimProc.DedEstOverride),nameof(DbClaimProc.Percentage),nameof(DbClaimProc.PercentOverride),nameof(DbClaimProc.PaidOtherIns),nameof(DbClaimProc.NoBillIns) };

		public static IEnumerable<ReadTrial> Get() {
			yield return new ReadTrial(PARTS) { Operations=new[] { ApiOperations.GetClaimEdit },Rights=new[] { EnumPermType.ClaimView },
				Cases=x => ClaimWindowReads.GetClaimNums(x).Select(y => new ReadCase("ClaimNum "+y,() => ShowPartsDirect(y),() => ShowPartsRouted(y)) { Rules=new ReadRules {
					Keys={ [TABLE+"PayPlans"]="PayPlanNum",[TABLE+"DentalClaims"]="ClaimNum",[TABLE+"MedicalEobs"]="EobAttachNum",[TABLE+"Facts"]="Fact" },
					TablesWithoutOrder=new[] { TABLE+"PayPlans" } } }) };//the program's own question asks for none
			//Claims of the other reads have their plans. The window names one that has not, and closes.
			yield return new ReadTrial(PLAN_GONE) { Operations=new[] { ApiOperations.GetClaimEdit },Rights=new[] { EnumPermType.ClaimView },Cases=GetPlanGoneCases };
			yield return new ReadTrial(PROCEDURE) { Operations=new[] { ApiOperations.GetClaimProcEditData,ApiOperations.GetNewClaimProcEditData },
				Rights=new[] { EnumPermType.ClaimView,EnumPermType.InsPayCreate,EnumPermType.ProcEdit,EnumPermType.ProcComplEdit,EnumPermType.ChartModule,EnumPermType.TPModule,EnumPermType.AccountModule,
					EnumPermType.AppointmentsModule },Cases=GetProcedureCases };
			yield return new ReadTrial(ESTIMATE) { Operations=new[] { ApiOperations.PreviewClaimEstimates },
				Rights=new[] { EnumPermType.ClaimView,EnumPermType.TPModule,EnumPermType.ChartModule,EnumPermType.AccountModule,EnumPermType.AppointmentsModule,EnumPermType.ProcEdit,EnumPermType.ProcComplEdit },
				Cases=GetEstimateCases };
		}

		#region Edit Claim
		private static DataSet ShowPartsDirect(long claimNum) {
			DbClaim claim=Claims.GetClaim(claimNum);
			Family family=Patients.GetFamily(claim.PatNum);
			ClaimEdit.LoadData loadData=ClaimEdit.GetLoadData(Patients.GetPat(claim.PatNum),family,claim);
			List<DbClaimProc> listClaimProcs=loadData.ListClaimProcs.FindAll(x => x.ClaimNum==claimNum);
			ClaimMedicalEob claimMedicalEob=new ClaimMedicalEob(new List<(long claimNum,DateTime dateService,string carrierName)>(),new List<EobAttach>());
			if(ClaimAttaches.IsMedicalEobPromptEnabled() && ClaimAttaches.IsMedicalClaim(claim)) {//as MedicalEobL.PromptToAttachMedicalEob
				List<(long claimNum,DateTime dateService,string carrierName)> listDental=ClaimAttaches.GetDentalClaimsForMedicalEob(claim,listClaimProcs)
					.ConvertAll(x => (x.ClaimNum,x.DateService,Carriers.GetName(InsPlans.RefreshOne(x.PlanNum)?.CarrierNum??0)));
				claimMedicalEob=new ClaimMedicalEob(listDental,listDental.Count==0 ? new List<EobAttach>() : ClaimAttaches.GetMedicalEobAttaches(claimNum));
			}
			return ShowParts(PayPlans.GetValidInsPayPlans(claim.PatNum,claim.PlanNum,claim.InsSubNum,claimNum),claimMedicalEob,Claims.GetOrthoBandingClaim(claim.PatNum,claim.PlanNum)?.ClaimNum??0,
				ClaimPayments.GetClaimPaymentsWithEobAttach(listClaimProcs.Where(x => x.ClaimPaymentNum!=0).Select(x => x.ClaimPaymentNum).ToList()).Select(x => x.ClaimPaymentNum),
				Etrans835Attaches.GetForClaimNums(claimNum).Select(x => x.EtransNum),Claims.GetQueueList(claimNum,claim.ClinicNum,0).FirstOrDefault()?.ClearinghouseNum??0,
				GetPlanTexts(claim,x => InsPlans.GetDescript(x.planNum,family,loadData.ListInsPlans,x.insSubNum,loadData.ListInsSubs)));
		}

		private static DataSet ShowPartsRouted(long claimNum) {
			ClaimEditData claimEditData=ClaimReads.Read(claimNum,PARTS_ASKED)??throw new InvalidOperationException("Claim "+claimNum+" is gone.");
			return ShowParts(claimEditData.ListPayPlans!,claimEditData.MedicalEob!,claimEditData.ClaimNumOrthoBanding,claimEditData.ListClaimPaymentNumsWithEob,claimEditData.ListEraEtransNums,
				claimEditData.Sending.HqClearinghouseNum??0,GetPlanTexts(claimEditData.Claim,x => InsPlans.GetDescript(x.planNum,new Family(),claimEditData.LoadData.ListInsPlans,x.insSubNum,claimEditData.LoadData.ListInsSubs,
					y => claimEditData.ListPeople.FirstOrDefault(z => z.PatNum==y)??new DbPatient())));
		}

		///<summary>What names the claim's plan and the other coverage's, with their subscribers.</summary>
		private static string GetPlanTexts(DbClaim claim,Func<(long planNum,long insSubNum),string> funcGetText) {
			return funcGetText((claim.PlanNum,claim.InsSubNum))+(claim.PlanNum2==0 ? "" : "; "+funcGetText((claim.PlanNum2,claim.InsSubNum2)));
		}

		private static DataSet ShowParts(IEnumerable<DbPayPlan> listPayPlans,ClaimMedicalEob claimMedicalEob,long claimNumBanding,IEnumerable<long> claimPaymentNumsWithEob,IEnumerable<long> etransNums,long clearinghouseNum,
			string planTexts)
		{
			string ToText(IEnumerable<long> nums) => string.Join(",",nums.Distinct().OrderBy(x => x));
			DataSet dataSet=new DataSet();
			DataTable table=new DataTable("Facts") { Columns={ "Fact","Value" } };//first: every claim has them
			table.Rows.Add("the claim that an ortho payment goes to",claimNumBanding.ToString());
			table.Rows.Add("payments with a scanned EOB",ToText(claimPaymentNumsWithEob));
			table.Rows.Add("ERAs that are matched with it",ToText(etransNums));
			table.Rows.Add("clearinghouse",clearinghouseNum.ToString());
			table.Rows.Add("plans",planTexts);
			dataSet.Tables.Add(table);
			dataSet.Tables.Add(FamilyReads.MakeRows<DbPayPlan>("PayPlans",listPayPlans));
			table=new DataTable("DentalClaims") { Columns={ "ClaimNum","DateService","Carrier" } };
			foreach((long claimNum,DateTime dateService,string carrierName) in claimMedicalEob.ListDentalClaims) {
				table.Rows.Add(claimNum.ToString(),dateService.ToString("yyyy-MM-dd"),carrierName);
			}
			dataSet.Tables.Add(table);
			table=new DataTable("MedicalEobs") { Columns={ "EobAttachNum","FileName" } };
			claimMedicalEob.ListEobAttaches.ToList().ForEach(x => table.Rows.Add(x.EobAttachNum.ToString(),x.FileName));
			dataSet.Tables.Add(table);
			return dataSet;
		}

		private static IEnumerable<ReadCase> GetPlanGoneCases(ReadData readData) {
			const string FROM="SELECT claim.ClaimNum FROM claim INNER JOIN patient ON patient.PatNum=claim.PatNum LEFT JOIN insplan ON insplan.PlanNum=claim.PlanNum LEFT JOIN inssub ON inssub.InsSubNum=claim.InsSubNum WHERE ";
			List<long> listClaimNums=readData.GetNums(FROM+"insplan.PlanNum IS NULL ORDER BY claim.ClaimNum DESC LIMIT 2");
			listClaimNums.AddRange(readData.GetNums(FROM+"insplan.PlanNum IS NOT NULL AND inssub.InsSubNum IS NULL ORDER BY claim.ClaimNum DESC LIMIT 2"));
			listClaimNums.AddRange(readData.GetNums(FROM+"insplan.PlanNum IS NOT NULL AND inssub.InsSubNum IS NOT NULL ORDER BY claim.ClaimNum DESC LIMIT 1"));
			return listClaimNums.Select(x => new ReadCase("ClaimNum "+x,() => {
				DbClaim claim=Claims.GetClaim(x);
				return InsPlans.RefreshOne(claim.PlanNum)==null || InsSubs.GetOne(claim.InsSubNum)==null;
			},() => (ClaimReads.Read(x)??throw new InvalidOperationException("Claim "+x+" is gone.")).IsPlanGone));
		}
		#endregion Edit Claim

		#region Edit Claim Procedure
		///<summary>What the window gets from the one that opens it, and what it reads itself without the API.</summary>
		private sealed class RowSurroundings {
			public Family Family { get; }
			public DbPatient Patient { get; }
			public List<DbInsSub> ListInsSubs { get; }
			public List<DbInsPlan> ListInsPlans { get; }
			public List<DbPatPlan> ListPatPlans { get; }
			public List<SubstitutionLink> ListSubstitutionLinks { get; }
			public DbInsPlan InsPlan { get; }
			public DbProcedure? Procedure { get; }
			public BlueBookEstimateData BlueBookEstimateData { get; }

			public RowSurroundings(DbClaimProc claimProc) {
				Family=Patients.GetFamily(claimProc.PatNum);
				Patient=Patients.GetPat(claimProc.PatNum);
				ListInsSubs=InsSubs.RefreshForFam(Family);
				ListInsPlans=InsPlans.RefreshForSubList(ListInsSubs);
				ListPatPlans=PatPlans.Refresh(claimProc.PatNum);
				ListSubstitutionLinks=SubstitutionLinks.GetAllForPlans(ListInsPlans);
				InsPlan=InsPlans.GetPlan(claimProc.PlanNum,ListInsPlans);
				Procedure=claimProc.ProcNum==0 ? null : Procedures.GetOneProc(claimProc.ProcNum,false);
				BlueBookEstimateData=new BlueBookEstimateData(ListInsPlans,ListInsSubs,ListPatPlans,Procedure==null ? new List<DbProcedure>() : new List<DbProcedure> { Procedure },ListSubstitutionLinks);
			}

			///<summary>As ComputeAmounts, for a window that a claim opens: what the patient used of the benefits does not count.</summary>
			public void Estimate(DbClaimProc claimProc) {
				long patPlanNum=PatPlans.GetPatPlanNum(claimProc.InsSubNum,ListPatPlans);
				ClaimProcs.ComputeBaseEst(claimProc,Procedure,InsPlan,patPlanNum,Benefits.GetForPlanOrPatPlan(claimProc.PlanNum,patPlanNum),null,null,ListPatPlans,ClaimProcs.GetPaidOtherInsTotal(claimProc,ListPatPlans),
					ClaimProcs.GetPaidOtherInsBaseEst(claimProc,ListPatPlans),Patient.Age,ClaimProcs.GetWriteOffOtherIns(claimProc,ListPatPlans),ListInsPlans,ListInsSubs,ListSubstitutionLinks,false,null,
					doCheckCanadianLabs:false,blueBookEstimateData:BlueBookEstimateData);
			}
		}

		///<summary>As the window asks for the estimate (FormClaimProc.IsEstimated).</summary>
		private static bool IsEstimated(DbClaimProc claimProc,DbProcedure? procedure) {
			return procedure!=null && procedure.ProcNumLab==0 && !claimProc.IsTransfer && !claimProc.IsOverpay
				&& (!claimProc.NoBillIns || claimProc.Status==ClaimProcStatus.CapEstimate || claimProc.Status==ClaimProcStatus.CapComplete);
		}

		///<summary>A few of each status, on a claim and on none, with a payment, with an entry of the blue book, a row by total and a second plan's. All of them of a coverage that the patient has: Edit Claim gives the window no
		///others that it could show.</summary>
		private static List<DbClaimProc> GetRows(ReadData readData) {
			const string FROM="SELECT claimproc.ClaimProcNum FROM claimproc INNER JOIN patient ON patient.PatNum=claimproc.PatNum INNER JOIN insplan ON insplan.PlanNum=claimproc.PlanNum INNER JOIN inssub ON inssub.InsSubNum="
				+"claimproc.InsSubNum AND inssub.PlanNum=insplan.PlanNum INNER JOIN patplan ON patplan.PatNum=claimproc.PatNum AND patplan.InsSubNum=claimproc.InsSubNum "
				+"LEFT JOIN claim ON claim.ClaimNum=claimproc.ClaimNum LEFT JOIN procedurelog ON procedurelog.ProcNum=claimproc.ProcNum WHERE (claimproc.ClaimNum=0 OR claim.ClaimNum IS NOT NULL) "
				+"AND (claimproc.ProcNum=0 OR (procedurelog.ProcNum IS NOT NULL AND procedurelog.CodeNum>0)) AND claimproc.Status!=3 AND claimproc.IsOverpay=0 AND ";//3: an adjustment has a window of its own
			List<long> listClaimProcNums=new List<long>();
			void Add(string where) => listClaimProcNums.AddRange(readData.GetNums(FROM+where));
			foreach(ClaimProcStatus claimProcStatus in Enum.GetValues<ClaimProcStatus>().Where(x => x!=ClaimProcStatus.Adjustment)) {
				Add("claimproc.ProcNum>0 AND claimproc.Status="+POut.Int((int)claimProcStatus)+" ORDER BY claimproc.ClaimProcNum DESC LIMIT 2");
			}
			Add("claimproc.ProcNum>0 AND claimproc.ClaimNum=0 ORDER BY claimproc.ClaimProcNum DESC LIMIT 2");
			Add("claimproc.ClaimPaymentNum>0 ORDER BY claimproc.ClaimProcNum DESC LIMIT 1");
			Add("claimproc.ProcNum=0 AND claimproc.ClaimNum>0 ORDER BY claimproc.ClaimProcNum DESC LIMIT 2");
			Add("patplan.Ordinal=2 AND claimproc.ProcNum>0 ORDER BY claimproc.ClaimProcNum DESC LIMIT 2");
			Add("insplan.PlanType='p' AND claimproc.ProcNum>0 ORDER BY claimproc.ClaimProcNum DESC LIMIT 2");
			Add("insplan.AllowedFeeSched>0 AND claimproc.ProcNum>0 ORDER BY claimproc.ClaimProcNum DESC LIMIT 1");
			Add("claimproc.NoBillIns=1 AND claimproc.ProcNum>0 ORDER BY claimproc.ClaimProcNum DESC LIMIT 1");
			Add("claimproc.ClaimProcNum IN (SELECT ClaimProcNum FROM insbluebooklog) ORDER BY claimproc.ClaimProcNum DESC LIMIT 1");
			return listClaimProcNums.Distinct().Select(x => ClaimProcs.GetOneClaimProc(x)).ToList();
		}

		private static IEnumerable<ReadCase> GetProcedureCases(ReadData readData) {
			List<DbClaimProc> listClaimProcs=GetRows(readData);
			foreach(DbClaimProc claimProc in listClaimProcs) {
				yield return MakeProcedureCase("ClaimProcNum "+claimProc.ClaimProcNum,claimProc);
			}
			//The row of a further payment on the same procedure, and one by total, as the payment windows make them
			foreach(DbClaimProc claimProc in listClaimProcs.Where(x => x.ClaimNum>0 && x.ProcNum>0).GroupBy(x => x.ClaimNum).Select(x => x.First()).Take(3)) {
				foreach(long procNum in new[] { claimProc.ProcNum,0 }) {
					yield return MakeProcedureCase("not saved yet, ClaimNum "+claimProc.ClaimNum+", ProcNum "+procNum,new DbClaimProc { PatNum=claimProc.PatNum,ClaimNum=claimProc.ClaimNum,InsSubNum=claimProc.InsSubNum,
						PlanNum=claimProc.PlanNum,ProcNum=procNum,ProvNum=claimProc.ProvNum,ClinicNum=claimProc.ClinicNum,Status=ClaimProcStatus.Supplemental,ProcDate=claimProc.ProcDate,AllowedOverride=-1,CopayAmt=-1,
						CopayOverride=-1,Percentage=-1,PercentOverride=-1,DedEst=-1,DedEstOverride=-1,PaidOtherIns=-1,PaidOtherInsOverride=-1,InsEstTotalOverride=-1,WriteOffEst=-1,WriteOffEstOverride=-1 });
				}
			}
		}

		private static ReadCase MakeProcedureCase(string name,DbClaimProc claimProc) {
			long patNumSubscriber=InsSubs.GetOne(claimProc.InsSubNum).Subscriber;
			return new ReadCase(name,() => ShowRowDirect(claimProc.Copy(),patNumSubscriber),() => ShowRowRouted(claimProc.Copy(),patNumSubscriber)) { Rules=new ReadRules {
				Keys={ [TABLE+"Facts"]="Fact",[TABLE+"Claim"]="ClaimNum",[TABLE+"Procedure"]="ProcNum",[TABLE+"OtherClaimProcs"]="ClaimProcNum",[TABLE+"PayPlans"]="PayPlanNum",[TABLE+"BlueBookLogs"]="InsBlueBookLogNum" },
				TablesWithoutOrder=new[] { TABLE+"OtherClaimProcs",TABLE+"PayPlans" } } };//only what is among them counts, and the plans are asked for without an order
		}

		private static DataSet ShowRowDirect(DbClaimProc claimProc,long patNumSubscriber) {
			RowSurroundings rowSurroundings=new RowSurroundings(claimProc);
			DbProcedure? procedure=rowSurroundings.Procedure;
			string[] arrayFees=new string[0];
			string blueBookText="";
			if(procedure!=null) {
				DbClaimProc claimProcEstimated=claimProc.Copy();
				if(IsEstimated(claimProc,procedure)) {
					rowSurroundings.Estimate(claimProcEstimated);
				}
				blueBookText=claimProc.ClaimProcNum==0 ? "" : rowSurroundings.BlueBookEstimateData.CreateInsBlueBookLog(claimProcEstimated,false)?.Description??"";
				arrayFees=GetFeesDirect(claimProc,procedure,rowSurroundings);
			}
			return ShowRow(claimProc.ClaimNum==0 ? null : Claims.GetClaim(claimProc.ClaimNum),procedure,
				claimProc.ClaimNum==0 ? new List<DbClaimProc>() : ClaimProcs.RefreshForClaims(new List<long> { claimProc.ClaimNum }).FindAll(x => x.ClaimProcNum!=claimProc.ClaimProcNum),
				PayPlans.GetValidInsPayPlans(claimProc.PatNum,claimProc.PlanNum,claimProc.InsSubNum,claimProc.ClaimNum),
				claimProc.ClaimProcNum==0 ? new List<InsBlueBookLog>() : InsBlueBookLogs.GetAllByClaimProcNum(claimProc.ClaimProcNum),blueBookText,arrayFees,
				claimProc.ProcNum!=0 && OrthoProcLinks.IsProcLinked(claimProc.ProcNum),
				claimProc.ClaimNum==0 || claimProc.ProcNum==0 ? 0 : ClaimProcs.GetClaimWriteOffTotal(claimProc.ClaimNum,claimProc.ProcNum,new List<DbClaimProc> { claimProc }),
				Patients.GetLim(patNumSubscriber).GetNameFL());
		}

		///<summary>As FormClaimProc.FillInitialAmounts and FillAllowed.</summary>
		private static string[] GetFeesDirect(DbClaimProc claimProc,DbProcedure procedure,RowSurroundings rowSurroundings) {
			DbInsPlan insPlan=rowSurroundings.InsPlan;
			long feeSchedNum=FeeScheds.GetFeeSched(rowSurroundings.Patient,rowSurroundings.ListInsPlans,rowSurroundings.ListPatPlans,rowSurroundings.ListInsSubs,procedure.ProvNum);
			if(insPlan.PlanType=="p" && procedure.ProcFee!=Fees.GetAmount0(procedure.CodeNum,feeSchedNum,procedure.ClinicNum,procedure.ProvNum)) {
				feeSchedNum=Providers.GetProv(Patients.GetProvNum(rowSurroundings.Patient)).FeeSched;
			}
			long codeNumSubst=procedure.CodeNum;
			if(SubstitutionLinks.HasSubstCodeForPlan(insPlan,procedure.CodeNum,rowSurroundings.ListSubstitutionLinks)) {
				codeNumSubst=ProcedureCodes.GetSubstituteCodeNum(ProcedureCodes.GetStringProcCode(procedure.CodeNum),procedure.ToothNum,insPlan.PlanNum,rowSurroundings.ListSubstitutionLinks);
			}
			DbAppointment? appointment=procedure.AptNum!=0 ? Appointments.GetOneApt(procedure.AptNum) : procedure.PlannedAptNum!=0 ? Appointments.GetOneApt(procedure.PlannedAptNum) : null;
			decimal allowed=InsPlans.GetAllowedForProc(procedure,claimProc,rowSurroundings.ListInsPlans,rowSurroundings.ListSubstitutionLinks,null,rowSurroundings.BlueBookEstimateData,appointment);
			return new[] { FeeScheds.GetDescription(feeSchedNum),codeNumSubst==procedure.CodeNum ? "" : ProcedureCodes.GetStringProcCode(codeNumSubst),insPlan.PlanType=="p" ? FeeScheds.GetDescription(insPlan.FeeSched) : "---",
				insPlan.PlanType!="p" && insPlan.AllowedFeeSched!=0 && !rowSurroundings.BlueBookEstimateData.IsValidForEstimate(claimProc,false) ? FeeScheds.GetDescription(insPlan.AllowedFeeSched) : "---",
				allowed==-1 ? "" : allowed.ToString("f") };
		}

		private static DataSet ShowRowRouted(DbClaimProc claimProc,long patNumSubscriber) {
			ClaimProcEditQuestion claimProcEditQuestion=new ClaimProcEditQuestion(claimProc);
			ClaimProcEditData claimProcEditData=new ClaimProcEditData(claimProcEditQuestion,
				OpenPmsDentalBusiness.Api.SetupLists.SetupListCalls.Send<System.Text.Json.Nodes.JsonObject>(claimProcEditQuestion.MakeCall()).Value!);
			ClaimProcEditDataFees? fees=claimProcEditData.Fees;
			//As FormClaimProc.FillFeeScheds and FillAllowed
			string[] arrayFees=fees==null ? new string[0] : new[] { FeeScheds.GetDescription(fees.FeeSched??0),fees.SubstCodeNum==null ? "" : ProcedureCodes.GetStringProcCode(fees.SubstCodeNum.Value),
				fees.PpoFeeSched==null ? "---" : FeeScheds.GetDescription(fees.PpoFeeSched.Value),fees.AllowedFeeSched==null ? "---" : FeeScheds.GetDescription(fees.AllowedFeeSched.Value),
				fees.CarrierAllowed?.ToString("f")??"" };
			//Of a row that is not saved the program's window has a text only after it has worked the estimate out from what is typed: not compared
			return ShowRow(claimProcEditData.Claim,claimProcEditData.Procedure,claimProcEditData.ListOtherClaimProcsOfClaim,claimProcEditData.ListPayPlans,claimProcEditData.ListInsBlueBookLogs,
				claimProc.ClaimProcNum==0 ? "" : claimProcEditData.BlueBookText??"",arrayFees,claimProcEditData.IsOrthoLinked,claimProc.ProcNum==0 ? 0 : claimProcEditData.GetWriteOffOfOthers(claimProc.ProcNum),
				claimProcEditData.ListPeople.FirstOrDefault(x => x.PatNum==patNumSubscriber)?.GetNameFL()??"");
		}

		private static DataSet ShowRow(DbClaim? claim,DbProcedure? procedure,IEnumerable<DbClaimProc> otherClaimProcs,IEnumerable<DbPayPlan> payPlans,IEnumerable<InsBlueBookLog> insBlueBookLogs,string blueBookText,
			string[] arrayFees,bool isOrthoLinked,double writeOffOfOthers,string subscriberName)
		{
			DataSet dataSet=new DataSet();
			DataTable table=new DataTable("Facts") { Columns={ "Fact","Value" } };
			table.Rows.Add("subscriber",subscriberName);
			table.Rows.Add("belongs to an ortho case",isOrthoLinked.ToString());
			table.Rows.Add("written off by the other rows",writeOffOfOthers.ToString("F2"));
			table.Rows.Add("what the blue book would write",blueBookText);
			string[] arrayNames=new[] { "fee schedule","code that is paid in its place","schedule of the PPO","schedule of what is allowed","allowed by the carrier" };
			for(int i=0;i<arrayFees.Length;i++) {
				table.Rows.Add(arrayNames[i],arrayFees[i]);
			}
			dataSet.Tables.Add(table);
			dataSet.Tables.Add(FamilyReads.MakeRows("Claim",new[] { claim }));
			dataSet.Tables.Add(FamilyReads.MakeRows("Procedure",new[] { procedure }));
			dataSet.Tables.Add(FamilyReads.MakeRows<DbClaimProc>("OtherClaimProcs",otherClaimProcs));
			dataSet.Tables.Add(FamilyReads.MakeRows<DbPayPlan>("PayPlans",payPlans));
			dataSet.Tables.Add(FamilyReads.MakeRows<InsBlueBookLog>("BlueBookLogs",insBlueBookLogs));
			return dataSet;
		}

		private static IEnumerable<ReadCase> GetEstimateCases(ReadData readData) {
			foreach(DbClaimProc claimProc in GetRows(readData).Where(x => x.ProcNum>0)) {
				if(!IsEstimated(claimProc,Procedures.GetOneProc(claimProc.ProcNum,false))) {
					continue;
				}
				//As it is stored, and with a percentage and a deductible that somebody types
				DbClaimProc claimProcTyped=claimProc.Copy();
				claimProcTyped.PercentOverride=35;
				claimProcTyped.DedEstOverride=10;
				foreach((string name,DbClaimProc row) in new[] { ("",claimProc),(", with a percentage and a deductible",claimProcTyped) }) {
					yield return new ReadCase("ClaimProcNum "+claimProc.ClaimProcNum+name,() => {
						DbClaimProc claimProcEstimated=row.Copy();
						new RowSurroundings(claimProcEstimated).Estimate(claimProcEstimated);
						return FamilyReads.MakeRows("Estimate",new[] { claimProcEstimated },_arrayColumnsEstimated);
					},() => {
						DbClaimProc claimProcEstimated=row.Copy();
						ClaimProcEstimate.Apply(ClaimProcEstimate.Read(ClaimProcEstimate.MakeCall(claimProcEstimated,null,isHistory:false)),claimProcEstimated);
						return FamilyReads.MakeRows("Estimate",new[] { claimProcEstimated },_arrayColumnsEstimated);
					});
				}
			}
		}
		#endregion Edit Claim Procedure
	}
}
