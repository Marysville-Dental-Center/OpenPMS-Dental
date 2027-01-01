using CodeBase;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace OpenPmsDentalBusiness {
	public partial class TreatmentPlanModules {
		private static string _translationString="TableTP";

		///<summary>Gets a good chunk of the data used in the TP Module.</summary>
		public static TPModuleData GetModuleData(long patNum,bool doMakeSecLog) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {//Remoting role check here to reduce round-trips to the server.
				return Meth.GetObject<TPModuleData>(MethodBase.GetCurrentMethod(),patNum,doMakeSecLog);
			}
			TPModuleData tpData=GetPatientAndCoverage(patNum,DateTime.Today);
			tpData.ClaimList=Claims.Refresh(tpData.Pat.PatNum);
			tpData.DiscountPlanSub=DiscountPlanSubs.GetSubForPat(patNum);
			tpData.DiscountPlan=DiscountPlans.GetForPats(new List<long>{ patNum }).FirstOrDefault();
			TreatPlanType tpTypeCur=(tpData.DiscountPlanSub==null?TreatPlanType.Insurance:TreatPlanType.Discount);
			tpData.TextPlansNotInStep=TreatPlans.AuditPlans(patNum,tpTypeCur);
			tpData.ListProcedures=Procedures.Refresh(patNum);
			tpData.ListTreatPlans=TreatPlans.GetAllForPat(patNum);
			tpData.ListProcTPs=ProcTPs.Refresh(patNum);
			if(doMakeSecLog) {
				SecurityLogs.MakeLogEntry(EnumPermType.TPModule,patNum,"");
			}
			return tpData;
		}

		///<summary>READS-TP: when this practice's program was updated to version 17.1. The API keeps the list of the updates in memory.</summary>
		public static DateTime GetDateOfVersion17_1() {
			Meth.NoCheckMiddleTierRole();
			Version version=new Version(17,1,0,0);
			return Api.ApiRouting.IsReadInThisBuild(Api.ApiArea.TreatmentPlans) ? UpdateHistories.GetDateForVersion(version,UpdateHistories.GetDeepCopy()) : UpdateHistories.GetDateForVersion(version);
		}

		///<summary>READS-TP: the patient with the family and the coverage, every column of them, for a window or a save that works with them. The module's plans, procedures and claims are not in it.</summary>
		///<param name="dateHist">As of when the insurance history is.</param>
		public static TPModuleData GetPatientAndCoverage(long patNum,DateTime dateHist) {
			Meth.NoCheckMiddleTierRole();
			TPModuleData tpData=new TPModuleData();
			tpData.Fam=Patients.GetFamily(patNum);
			tpData.Pat=tpData.Fam.GetPatient(patNum);
			tpData.PatPlanList=PatPlans.Refresh(patNum);
			if(!PatPlans.IsPatPlanListValid(tpData.PatPlanList)) {
				//PatPlans had invalid references and need to be refreshed.
				tpData.PatPlanList=PatPlans.RefreshRepaired(patNum);
			}
			tpData.SubList=InsSubs.RefreshForFam(tpData.Fam);
			tpData.InsPlanList=InsPlans.RefreshForSubList(tpData.SubList);
			tpData.BenefitList=Benefits.Refresh(tpData.PatPlanList,tpData.SubList);
			tpData.HistList=ClaimProcs.GetHistList(patNum,tpData.BenefitList,tpData.PatPlanList,tpData.InsPlanList,dateHist,tpData.SubList);
			tpData.ListSubstLinks=SubstitutionLinks.GetAllForPlans(tpData.InsPlanList);
			return tpData;
		}

		///<summary>Gets most of the data needed to load the active treatment plan.</summary>
		///<param name="doFillHistList">If false, then LoadActiveTPData.HistList will be null.</param>
		public static LoadActiveTPData GetLoadActiveTpData(Patient pat,long treatPlanNum,List<Benefit> listBenefits,List<PatPlan> listPatPlans,
			List<InsPlan> listInsPlans,DateTime dateTimeTP,List<InsSub> listInsSubs,bool doFillHistList,bool isTreatPlanSortByTooth,
			List<SubstitutionLink> listSubstLinks) 
		{
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {//Remoting role check here to reduce round-trips to the server.
				return Meth.GetObject<LoadActiveTPData>(MethodBase.GetCurrentMethod(),pat,treatPlanNum,listBenefits,listPatPlans,listInsPlans,dateTimeTP,
					listInsSubs,doFillHistList,isTreatPlanSortByTooth,listSubstLinks);
			}
			LoadActiveTPData data=new LoadActiveTPData();
			data.ListTreatPlanAttaches=TreatPlanAttaches.GetAllForTreatPlan(treatPlanNum);
			List<Procedure> listProcs=Procedures.GetManyProc(data.ListTreatPlanAttaches.Select(x=>x.ProcNum).ToList(),false);
			data.listProcForTP=Procedures.SortListByTreatPlanPriority(listProcs.FindAll(x => x.ProcStatus==ProcStat.TP || x.ProcStatus==ProcStat.TPi)
				,isTreatPlanSortByTooth,data.ListTreatPlanAttaches).ToList();
			//One thing to watch out for here is that we must be absolutely sure to include all claimprocs for the procedures listed,
			//regardless of status.  Needed for Procedures.ComputeEstimates.  This should be fine.
			data.ClaimProcList=ClaimProcs.RefreshForTP(pat.PatNum);
			if(doFillHistList) {
				//Procedures on scheduled appointments are estimated as of the appointment date (Open Dental 25.4), so the history reaches back far enough
				//for the earliest of those dates too.
				DateTime dateHist=GetDateForHistList(data.listProcForTP,Appointments.GetAppointmentsForProcs(data.listProcForTP),dateTimeTP);
				data.HistList=ClaimProcs.GetHistList(pat.PatNum,listBenefits,listPatPlans,listInsPlans,-1,dateHist,listInsSubs);
			}
			List<ProcedureCode> listProcedureCodes=new List<ProcedureCode>();
			foreach(Procedure procedure in listProcs) {
				listProcedureCodes.Add(ProcedureCodes.GetProcCode(procedure.CodeNum));
			}
			long discountPlanNum=DiscountPlanSubs.GetDiscountPlanNumForPat(pat.PatNum);
			data.ListFees=Fees.GetListFromObjects(listProcedureCodes,listProcs.Select(x=>x.MedicalCode).ToList(),listProcs.Select(x=>x.ProvNum).ToList(),
				pat.PriProv,pat.SecProv,pat.FeeSched,listInsPlans,listProcs.Select(x=>x.ClinicNum).ToList(),null,//appts can be null because provs already set
				listSubstLinks,discountPlanNum);
			data.BlueBookEstimateData=new BlueBookEstimateData(listInsPlans,listInsSubs,listPatPlans,listProcs,listSubstLinks);
			return data;
		}

		///<summary>Whether the row's code is paid as another one by a plan of the patient. A row of the OpenPMS API says it itself.</summary>
		public static bool HasSubstCodeForTpRow(TpRow row,List<PatPlan> listPatPlans,List<InsSub> listInsSubsAll,List<InsPlan> listInsPlansAll,List<SubstitutionLink> listSubstitutionLinks) {
			Meth.NoCheckMiddleTierRole();
			if(row.HasSubstCode!=null) {
				return row.HasSubstCode.Value;
			}
			//If any patient insplan allows subst codes (if !plan.CodeSubstNone) and the code has a valid substitution code, then indicate the substitution.
			ProcedureCode procedureCode=ProcedureCodes.GetProcCode(row.Code);
			if(!ProcedureCodes.IsValidCode(procedureCode.ProcCode)) {
				//TpRow is not a valid procedure. Return false.
				return false;
			}
			//The lists gotten at the beginning of ContrTreat are not patient specific with the exception of the PatPlanList.
			//Get all patient-specific InsSubs
			List<InsSub> listInsSubs=listInsSubsAll.FindAll(x => listPatPlans.Any(y => y.InsSubNum==x.InsSubNum));
			//Get all patient-specific InsPlans
			List<InsPlan> listInsPlans=listInsPlansAll.FindAll(x => listInsSubs.Any(y => y.PlanNum==x.PlanNum));
			return SubstitutionLinks.HasSubstCodeForProcCode(procedureCode,row.Tth.ToString(),listSubstitutionLinks,listInsPlans);
		}

		public static List<TpRow> GetArchivedTpRows(bool showSubTotals,bool showTotals,TreatPlan treatPlanTemp,List<ProcTP> _listProcTPsSelect,List<Procedure> _listProcedures,bool doPrioritizeTotals=false,
			List<Appointment> listAppointments=null)
		{
			decimal subfee=0;
			decimal suballowed=0;
			decimal subpriIns=0;
			decimal subsecIns=0;
			decimal subdiscount=0;
			decimal subpat=0;
			decimal subTaxEst=0;
			decimal subCatPercUCR=0;
			decimal totFee=0;
			decimal totPriIns=0;
			decimal totSecIns=0;
			decimal totDiscount=0;
			decimal totPat=0;
			decimal totAllowed=0;
			decimal totTaxEst=0;
			decimal totCatPercUCR=0;
			List<TpRow> listTpRows=new List<TpRow>();
			//Archived TPs below this point==============================================================================
			listAppointments??=Appointments.GetAppointmentsForProcs(_listProcedures);
			bool isDone;
			decimal priIns,secIns,allowed,taxAmt,subTaxAmt,totTaxAmt;
			subfee=suballowed=totFee=priIns=secIns=subpriIns=allowed=totPriIns=subsecIns=totSecIns=subdiscount=totDiscount=subpat=totPat=totAllowed=
				taxAmt=subTaxAmt=totTaxAmt=subCatPercUCR=totCatPercUCR=0;
			TpRow row;
			for(int i=0;i<_listProcTPsSelect.Count;i++) {
				row=new TpRow();
				isDone=false;
				long plannedAptNumCur=0;
				long aptNumCur=0;
				ApptStatus apptStatus=ApptStatus.None;
				if(_listProcTPsSelect[i].TagOD==null) {
					_listProcTPsSelect[i].TagOD=0L;
				}
				for(int j=0;j<_listProcedures.Count;j++) {
					if(_listProcedures[j].ProcNum==_listProcTPsSelect[i].ProcNumOrig) {
						if((long)_listProcTPsSelect[i].TagOD==0) {
							_listProcTPsSelect[i].TagOD=_listProcedures[j].ProcNumLab;
						}
						if(_listProcedures[j].ProcStatus==ProcStat.C) {
							isDone=true;
						}
						plannedAptNumCur=_listProcedures[j].PlannedAptNum;
						aptNumCur=_listProcedures[j].AptNum;
						Appointment appointment=listAppointments.FirstOrDefault(x => x.AptNum==aptNumCur);
						if(appointment!=null) {
							apptStatus=appointment.AptStatus;
						}
					}
				}
				if(isDone) {
					row.Done="X";
				}
				row.ProcAbbr=_listProcTPsSelect[i].ProcAbbr;
				row.Priority=Defs.GetName(DefCat.TxPriorities,_listProcTPsSelect[i].Priority);
				row.Tth=_listProcTPsSelect[i].ToothNumTP;
				row.Surf=_listProcTPsSelect[i].Surf;
				row.Code=_listProcTPsSelect[i].ProcCode;
				row.Description=_listProcTPsSelect[i].Descript;
				row.Fee=(decimal)_listProcTPsSelect[i].FeeAmt; //Fee
				row.PriIns=(decimal)_listProcTPsSelect[i].PriInsAmt; //PriIns or DiscountPlan
				row.SecIns=(decimal)_listProcTPsSelect[i].SecInsAmt; //SecIns
				row.FeeAllowed=(decimal)_listProcTPsSelect[i].FeeAllowed;
				row.TaxEst=(decimal)_listProcTPsSelect[i].TaxAmt; //Estimated Tax
				row.ProvNum=_listProcTPsSelect[i].ProvNum;
				row.DateTP=_listProcTPsSelect[i].DateTP;
				row.ClinicNum=_listProcTPsSelect[i].ClinicNum;
				row.Appt=row.Appt=TreatmentPlanModules.GetApptStatusAbbr(plannedAptNumCur,aptNumCur,apptStatus);
				row.CatPercUCR=(decimal)_listProcTPsSelect[i].CatPercUCR;
				//Totals
				subfee+=row.Fee;
				if(CompareDecimal.IsGreaterThan(row.FeeAllowed,-1)) {//-1 means the proc is DoNotBillIns
					suballowed+=row.FeeAllowed;
					totAllowed+=(decimal)_listProcTPsSelect[i].FeeAllowed;
				}
				totFee+=row.Fee;
				subpriIns+=(decimal)_listProcTPsSelect[i].PriInsAmt;
				totPriIns+=treatPlanTemp.TPType==TreatPlanType.Insurance ? (decimal)_listProcTPsSelect[i].PriInsAmt : row.PriIns;
				subsecIns+=(decimal)_listProcTPsSelect[i].SecInsAmt;
				totSecIns+=(decimal)_listProcTPsSelect[i].SecInsAmt;
				row.Discount=(decimal)_listProcTPsSelect[i].Discount; //Discount
				subdiscount+=(decimal)_listProcTPsSelect[i].Discount;
				totDiscount+=(decimal)_listProcTPsSelect[i].Discount;
				row.Pat=(decimal)_listProcTPsSelect[i].PatAmt; //Pat
				subpat+=(decimal)_listProcTPsSelect[i].PatAmt;
				totPat+=(decimal)_listProcTPsSelect[i].PatAmt;
				subTaxEst+=(decimal)_listProcTPsSelect[i].TaxAmt;
				totTaxEst+=(decimal)_listProcTPsSelect[i].TaxAmt;
				subCatPercUCR+=(decimal)_listProcTPsSelect[i].CatPercUCR;
				totCatPercUCR+=(decimal)_listProcTPsSelect[i].CatPercUCR;
				row.Prognosis=_listProcTPsSelect[i].Prognosis; //Prognosis
				row.Dx=_listProcTPsSelect[i].Dx;
				row.ColorText=Defs.GetColorForText(DefCat.TxPriorities,_listProcTPsSelect[i].Priority);
				row.Tag=_listProcTPsSelect[i].Copy();
				row.RowType=TpRowType.TpRow;
				listTpRows.Add(row);
				if(showSubTotals &&
					 (i==_listProcTPsSelect.Count-1 || _listProcTPsSelect[i+1].Priority!=_listProcTPsSelect[i].Priority)) {
					row=new TpRow();
					row.Description=Lans.g(_translationString,"Subtotal");
					row.Fee=subfee;
					row.PriIns=subpriIns;
					row.SecIns=subsecIns;
					row.Discount=subdiscount;
					row.Pat=subpat;
					row.FeeAllowed=suballowed;
					row.TaxEst=subTaxEst;
					row.CatPercUCR=subCatPercUCR;
					row.ColorText=Defs.GetColorForText(DefCat.TxPriorities,_listProcTPsSelect[i].Priority);
					row.Bold=true;
					row.ColorLborder=System.Drawing.Color.Black;
					row.RowType=TpRowType.SubTotal;
					if(doPrioritizeTotals) {
						row.Priority=Defs.GetName(DefCat.TxPriorities,_listProcTPsSelect[i].Priority);
					}
					listTpRows.Add(row);
					subfee=0;
					subpriIns=0;
					subsecIns=0;
					subdiscount=0;
					subpat=0;
					suballowed=0;
					subTaxEst=0;
					subCatPercUCR=0;
				}
			}
			if(showTotals) {
				row=new TpRow();
				row.Description=Lans.g(_translationString,"Total");
				row.Fee=totFee;
				row.PriIns=totPriIns;
				row.SecIns=totSecIns;
				row.Discount=totDiscount;
				row.Pat=totPat;
				row.FeeAllowed=totAllowed;
				row.TaxEst=totTaxEst;
				row.CatPercUCR=totCatPercUCR;
				row.Bold=true;
				row.ColorText=System.Drawing.Color.Black;
				row.RowType=TpRowType.Total;
				listTpRows.Add(row);
			}
			return listTpRows;
		}

		///<summary>The same procedures (the same objects, the Canadian labs too) in the order in which they use up the maximums: by the plan's priorities,
		///then by tooth if the preference TreatPlanSortByTooth says so. The list passed in stays as it is.</summary>
		private static List<Procedure> GetProceduresInEstimateOrder(List<Procedure> listProcedures,List<TreatPlanAttach> listTreatPlanAttaches) {
			Dictionary<long,Procedure> dictionaryProcedures=listProcedures.ToDictionary(x => x.ProcNum);
			return Procedures.SortListByTreatPlanPriority(listProcedures.ToList(),listTreatPlanAttaches).Select(x => dictionaryProcedures[x.ProcNum]).ToList();//it copies the labs
		}

		///<summary>Gets the active treatment plan as a list of ProcTP.  
		///The rows are in the order of _loadActiveTPData.listProcForTP. The estimates and the discount plan's amounts go by the preference
		///TreatPlanSortByTooth, whatever the rows' order.</summary>
		public static List<TpRow> GetActiveTpPlanTpRows(bool showMaxDeductions,bool showDiscounts,bool showSubTotals,bool showTotals,TreatPlan treatPlan,Patient PatientCur,DateTime dateTimeTP,LoadActiveTPData _loadActiveTPData, List<InsPlan> _listInsPlans,
			List<Benefit> _listBenefits,List<PatPlan> _listPatPlans,List<SubstitutionLink> _listSubstitutionLinks,List<InsSub> _listInsSubs, DiscountPlanSub discountPlanSub, 
			DiscountPlan discountPlan, List<Procedure> _listProcedures, ref List<ClaimProc> _listClaimProcs,List<ClaimProcHist> _listClaimProcHists,bool doProritizeTotals=false) 
		{
			Meth.NoCheckMiddleTierRole();
			List<TpRowFacts> listTpRowFacts=GetCurrentRowFacts(treatPlan,PatientCur,dateTimeTP,_loadActiveTPData,_listInsPlans,_listBenefits,_listPatPlans,_listSubstitutionLinks,_listInsSubs,discountPlanSub,discountPlan,_listProcedures,
				ref _listClaimProcs,_listClaimProcHists);
			bool isCategoryPercentage=_listPatPlans.Count>0 && InsPlans.GetPlan(InsSubs.GetSub(_listPatPlans[0].InsSubNum,_listInsSubs).PlanNum,_listInsPlans)?.PlanType=="";
			return MakeCurrentRows(listTpRowFacts,showMaxDeductions,showSubTotals,showTotals,isCategoryPercentage,doProritizeTotals);
		}

		///<summary>What the rows of an active or inactive plan are made of, in the order of _loadActiveTPData.listProcForTP. Computes the estimates, and stores those of the active plan as of today.</summary>
		public static List<TpRowFacts> GetCurrentRowFacts(TreatPlan treatPlan,Patient PatientCur,DateTime dateTimeTP,LoadActiveTPData _loadActiveTPData, List<InsPlan> _listInsPlans,
			List<Benefit> _listBenefits,List<PatPlan> _listPatPlans,List<SubstitutionLink> _listSubstitutionLinks,List<InsSub> _listInsSubs, DiscountPlanSub discountPlanSub, 
			DiscountPlan discountPlan, List<Procedure> _listProcedures, ref List<ClaimProc> _listClaimProcs,List<ClaimProcHist> _listClaimProcHists) 
		{
			Meth.NoCheckMiddleTierRole();
			List<TreatPlanAttach> listTreatPlanAttaches=_loadActiveTPData.ListTreatPlanAttaches;
			List<Procedure> listProceduresForTPs=_loadActiveTPData.listProcForTP;//in the order of the rows
			//The order in which the procedures use up the maximums: the practice's preference, whatever the rows' order (the Sort tab, a printed plan).
			//These amounts are stored and are the same on every computer (owner, 2026-12-27).
			List<Procedure> listProceduresEstimated=GetProceduresInEstimateOrder(listProceduresForTPs,listTreatPlanAttaches);
			List<Appointment> listAppointments=Appointments.GetAppointmentsForProcs(_listProcedures);
			Lookup<FeeKey2,Fee> lookupFees=null;
			if(_loadActiveTPData.ListFees!=null){
				lookupFees=(Lookup<FeeKey2,Fee>)_loadActiveTPData.ListFees.ToLookup(x => new FeeKey2(x.CodeNum,x.FeeSched));
			}
			InsPlan insPlanPri=null;
			if(_listPatPlans.Count>0) { //primary
				InsSub insSubPri=InsSubs.GetSub(_listPatPlans[0].InsSubNum,_listInsSubs);
				insPlanPri=InsPlans.GetPlan(insSubPri.PlanNum,_listInsPlans);
			}
			InsPlan insPlanSec=null;
			if(_listPatPlans.Count>1) { //secondary
				InsSub insSubSec=InsSubs.GetSub(_listPatPlans[1].InsSubNum,_listInsSubs);
				insPlanSec=InsPlans.GetPlan(insSubSec.PlanNum,_listInsPlans);
			}
			List<ClaimProc> listClaimProcsOld=_listClaimProcs.Select(x => x.Copy()).ToList();
			List<ClaimProcHist> listClaimProcHistsLoops=new List<ClaimProcHist>();
			//foreach(Procedure tpProc in listProcForTP){
			//Get data for any OrthoCases that may be linked to procs in listProcForTP
			List<OrthoCase> listOrthoCases=OrthoCases.Refresh(PatientCur.PatNum);
			List<OrthoProcLink> listOrthoProcLinksAllForPat=OrthoProcLinks.GetManyByOrthoCases(listOrthoCases.Select(x=>x.OrthoCaseNum).ToList());
			List<long> listProcNums=_listProcedures.Select(x=>x.ProcNum).ToList();
			List<OrthoProcLink> listOrthoProcLinks=listOrthoProcLinksAllForPat.FindAll(x=>listProcNums.Contains(x.ProcNum));
			List<OrthoSchedule> listOrthoSchedules=new List<OrthoSchedule>();
			List<OrthoPlanLink> listOrthoPlanLinksSchedule=new List<OrthoPlanLink>();
			if(listOrthoProcLinks.Count>0) {
				listOrthoPlanLinksSchedule=OrthoPlanLinks.GetAllForOrthoCasesByType(listOrthoCases.Select(x=>x.OrthoCaseNum).ToList(),OrthoPlanLinkType.OrthoSchedule);
				listOrthoSchedules=OrthoSchedules.GetMany(listOrthoPlanLinksSchedule.Select(x=>x.FKey).ToList());
			}
			OrthoProcLink orthoProcLink=null;
			OrthoCase orthoCase=null;
			OrthoSchedule orthoSchedule=null;
			List<OrthoProcLink> listOrthoProcLinksForOrthoCase=null;
			//Procedures on scheduled appointments are estimated as of the appointment date (Open Dental 25.4); the others as before, as of the TP date
			//picker when frequency checking shows it, else today.
			TpEstimateDates tpEstimateDates=new TpEstimateDates(listAppointments,
				PrefC.GetBool(PrefName.InsChecksFrequency) ? dateTimeTP : DateTime.Today,PatientCur);
			if(PrefC.GetBool(PrefName.InsChecksFrequency)) {
				for(int i=0;i<listProceduresEstimated.Count;i++) {
					listProceduresEstimated[i].ProcDate=tpEstimateDates.GetDateAsOf(listProceduresEstimated[i]);
					if(listProceduresEstimated[i].ProcNumLab!=0){
							//Lab fees will be calculated and added to looplist when its parent is calculated.
							continue;
					}
					orthoProcLink=listOrthoProcLinks.Find(x=>x.ProcNum==listProceduresEstimated[i].ProcNum);
					if(orthoProcLink!=null) { 
						long orthoCaseNum=orthoProcLink.OrthoCaseNum;
						orthoCase=listOrthoCases.Find(x=>x.OrthoCaseNum==orthoCaseNum);
						orthoSchedule=OrthoSchedules.GetForOrthoCase(orthoCaseNum,listOrthoPlanLinksSchedule,listOrthoSchedules);
						listOrthoProcLinksForOrthoCase=listOrthoProcLinksAllForPat.FindAll(x=>x.OrthoCaseNum==orthoCaseNum);
					}
					using(Procedures.ScopeCoverageEndCheck(tpEstimateDates.IsOnScheduledAppointment(listProceduresEstimated[i]))) {
						Procedures.ComputeEstimates(listProceduresEstimated[i],PatientCur.PatNum,ref _listClaimProcs,false,_listInsPlans,_listPatPlans,_listBenefits,
							_listClaimProcHists,listClaimProcHistsLoops,false,
							tpEstimateDates.GetPatientAge(listProceduresEstimated[i]),_listInsSubs,
							null,false,true,_listSubstitutionLinks,false,
							_loadActiveTPData.ListFees,lookupFees,
							orthoProcLink,orthoCase,orthoSchedule,listOrthoProcLinksForOrthoCase,_loadActiveTPData.BlueBookEstimateData);
					}
					//then, add this information to loopList so that the next procedure is aware of it.
					List<ClaimProcHist> listClaimProcHistsToAdd = ClaimProcs.GetHistForProc(_listClaimProcs,listProceduresEstimated[i],listProceduresEstimated[i].CodeNum);
					tpEstimateDates.SetLoopDates(listClaimProcHistsToAdd,listProceduresEstimated[i]);
					listClaimProcHistsLoops.AddRange(listClaimProcHistsToAdd);
				}
				if(Api.ApiClaims.IsClaimsAreaServed()) {//without the API the labs' rows are changed in the list
					SyncCanadianLabs(_listClaimProcs,listProceduresEstimated);
				}
				//We don't want to save the claimprocs if it's a date other than DateTime.Today, since they are calculated using modified date information.
				//Only save to db if this is the active TP.  Inactive TPs should not change what is stored in the db, only what is displayed in the grid.
				if(dateTimeTP==DateTime.Today && treatPlan.TPStatus==TreatPlanStatus.Active) {
					//CLAIMS-MOVE-10 (E4): with the claims area served, the API recomputes and writes the plan's estimates (recomputeClaimEstimates).
					//CLAIMS-MOVE-11 (G30): a scheduled procedure as of its appointment's date (TpEstimateDates), as computed above.
					//CLAIMS-MOVE-12 (F6): a failure is shown and the module goes on (IsServedNow: the API not answering counts as served).
					//CLAIMS-MOVE-12 (F21): this branch computes every procedure as of its date (ProcDate set above) with useProcDateOnProc.
					bool isServed=ClaimsOutsideRouted.IsServedNow();
					if(isServed) {
						ClaimEstimatesRouted.SaveTreatPlanEstimatesShown(PatientCur.PatNum,_listClaimProcs,listProceduresEstimated,
							x => tpEstimateDates.GetDateAsOf(x),useProcDateOnProc:true);
					}
					if(!isServed) {
						ClaimProcs.Synch(ref _listClaimProcs,listClaimProcsOld);
					}
				}
			}
			else { 
				for(int i=0;i<listProceduresEstimated.Count;i++) {
					if(listProceduresEstimated[i].ProcNumLab!=0){
							//Lab fees will be calculated and added to looplist when its parent is calculated.
							continue;
					}
					orthoProcLink=listOrthoProcLinks.Find(x=>x.ProcNum==listProceduresEstimated[i].ProcNum);
					if(orthoProcLink!=null) { 
						long orthoCaseNum=orthoProcLink.OrthoCaseNum;
						orthoCase=listOrthoCases.Find(x=>x.OrthoCaseNum==orthoCaseNum);
						orthoSchedule=OrthoSchedules.GetForOrthoCase(orthoCaseNum,listOrthoPlanLinksSchedule,listOrthoSchedules);
						listOrthoProcLinksForOrthoCase=listOrthoProcLinksAllForPat.FindAll(x=>x.OrthoCaseNum==orthoCaseNum);
					}
					//A scheduled procedure is estimated through a copy dated as of its appointment; procedure dates are not changed here.
					Procedure procedureEst=tpEstimateDates.GetProcedureForEstimate(listProceduresEstimated[i]);
					bool isScheduled=tpEstimateDates.IsOnScheduledAppointment(listProceduresEstimated[i]);
					using(Procedures.ScopeCoverageEndCheck(isScheduled)) {
						Procedures.ComputeEstimates(procedureEst,PatientCur.PatNum,ref _listClaimProcs,false,_listInsPlans,_listPatPlans,_listBenefits,_listClaimProcHists,listClaimProcHistsLoops
							,false,tpEstimateDates.GetPatientAge(listProceduresEstimated[i]),_listInsSubs,
							useProcDateOnProc:isScheduled,
							listSubstLinks:_listSubstitutionLinks,lookupFees:lookupFees,
							orthoProcLink:orthoProcLink,orthoCase:orthoCase,orthoSchedule:orthoSchedule,listOrthoProcLinksForOrthoCase:listOrthoProcLinksForOrthoCase,
							blueBookEstimateData:_loadActiveTPData.BlueBookEstimateData);
					}
					tpEstimateDates.FinishEstimate(listProceduresEstimated[i],procedureEst,_listClaimProcs);
					//then, add this information to loopList so that the next procedure is aware of it.
					List<ClaimProcHist> listClaimProcHistsToAdd=ClaimProcs.GetHistForProc(_listClaimProcs,listProceduresEstimated[i],listProceduresEstimated[i].CodeNum);
					tpEstimateDates.SetLoopDates(listClaimProcHistsToAdd,listProceduresEstimated[i]);
					listClaimProcHistsLoops.AddRange(listClaimProcHistsToAdd);
				}
				if(Api.ApiClaims.IsClaimsAreaServed()) {//without the API the labs' rows are changed in the list
					SyncCanadianLabs(_listClaimProcs,listProceduresEstimated);
				}
				//We don't want to save the claimprocs if it's a date other than DateTime.Today, since they are calculated using modified date information.
				//Only save to db if this is the active TP.  Inactive TPs should not change what is stored in the db, only what is displayed in the grid.
				if(dateTimeTP==DateTime.Today && treatPlan.TPStatus==TreatPlanStatus.Active) {
					//CLAIMS-MOVE-10 (E4): with the claims area served, the API recomputes and writes the plan's estimates (recomputeClaimEstimates).
					//CLAIMS-MOVE-11 (G30): a scheduled procedure as of its appointment's date (TpEstimateDates), as computed above.
					//CLAIMS-MOVE-12 (F6): a failure is shown and the module goes on (IsServedNow: the API not answering counts as served).
					bool isServed=ClaimsOutsideRouted.IsServedNow();
					if(isServed) {
						ClaimEstimatesRouted.SaveTreatPlanEstimatesShown(PatientCur.PatNum,_listClaimProcs,listProceduresEstimated,
							x => tpEstimateDates.IsOnScheduledAppointment(x) ? tpEstimateDates.GetDateAsOf(x) : (DateTime?)null);
					}
					if(!isServed) {
						ClaimProcs.Synch(ref _listClaimProcs,listClaimProcsOld);
					}
				}
			}
			//claimProcList=ClaimProcs.RefreshForTP(PatCur.PatNum);
			InsPlan insPlanPrimary=null;
			if(_listPatPlans.Count>0) {
				InsSub insSubPrimary=InsSubs.GetSub(_listPatPlans[0].InsSubNum,_listInsSubs);
				insPlanPrimary=InsPlans.GetPlan(insSubPrimary.PlanNum,_listInsPlans);
			}
			List<DiscountPlanProc> listDiscountPlanProcs=new List<DiscountPlanProc>();
			if(discountPlanSub!=null && !listProceduresForTPs.IsNullOrEmpty()) {
				listDiscountPlanProcs=DiscountPlans.GetDiscountPlanProc(listProceduresEstimated,discountPlanSub:discountPlanSub,discountPlan:discountPlan);
			}
			List<long> listCodeNums=listProceduresForTPs.Select(x => x.CodeNum).Distinct().ToList(); //List of all CodeNums in the treatmentplan
			List<InsPlanPreference> listInsPlanPreferences=InsPlanPreferences.GetManyForFKeys(listCodeNums,InsPlanPrefFKeyType.ProcCodeNoBillIns,insPlanPrimary);
			List<TpRowFacts> listTpRowFacts=new List<TpRowFacts>();
			for(int i=0;i<listProceduresForTPs.Count;i++) {
				Procedure procedure=listProceduresForTPs[i];
				ProcedureCode procedureCode=ProcedureCodes.GetProcCode(procedure.CodeNum);
				TpRowFacts tpRowFacts=new TpRowFacts(procedure,listTreatPlanAttaches.FirstOrDefault(x => x.ProcNum==procedure.ProcNum).Priority);
				listTpRowFacts.Add(tpRowFacts);
				tpRowFacts.AptStatus=listAppointments.FirstOrDefault(x => x.AptNum==procedure.AptNum)?.AptStatus??ApptStatus.None;
				if(procedureCode.TreatArea==TreatmentArea.Surf) {
					tpRowFacts.SurfShown=ProcLingualClassVs.SurfToDisplay(procedure);//LINGUAL-V: L5 and B5
				}
				//Passing in empty lists to simulate what the fee would be if the patient did not have any insurance.
				tpRowFacts.CatPercUCR=(decimal)Procedures.GetProcFee(PatientCur,new List<PatPlan>(),new List<InsSub>(),new List<InsPlan>(),procedure,listFees:_loadActiveTPData.ListFees);
				tpRowFacts.Fee=(decimal)procedure.ProcFeeTotal;
				tpRowFacts.Tax=(decimal)procedure.TaxAmt;
				tpRowFacts.ProcDiscount=(decimal)procedure.Discount;
				tpRowFacts.WriteOff=(decimal)ClaimProcs.GetTotalWriteOffEstimateDisplay(_listClaimProcs,procedure.ProcNum);
				tpRowFacts.EstimateNotes=ClaimProcs.GetEstimateNotes(procedure.ProcNum,_listClaimProcs);
				tpRowFacts.EstimateDateNote=tpEstimateDates.GetEstimateDateNote(procedure);//Open Dental 25.4
				DiscountPlanProc discountPlanProc=discountPlanSub==null ? null : listDiscountPlanProcs.FirstOrDefault(x => x.ProcNum==procedure.ProcNum);
				if(discountPlanProc!=null) {//none when the subscription's discount plan is missing
					tpRowFacts.DiscountPlanAmt=(decimal)discountPlanProc.DiscountPlanAmt;
					tpRowFacts.IsOverFrequency=discountPlanProc.doesExceedFreqLimit;
					tpRowFacts.IsOverAnnualMax=discountPlanProc.doesExceedAnnualMax;
				}
				ClaimProc claimProcPri=null; //hold the estimates.
				ClaimProc claimProcSec=null;
				if(_listPatPlans.Count>0) { //Primary
					claimProcPri=ClaimProcs.GetEstimate(_listClaimProcs,procedure.ProcNum,insPlanPri.PlanNum,_listPatPlans[0].InsSubNum);
					tpRowFacts.CoveragePri=TpCoverageFacts.Of(claimProcPri,isPrimary:true);
					bool noBillIns=InsPlanPreferences.NoBillIns(procedureCode,listInsPlanPreferences)
						|| procedure.NoBillIns;//The procedure's own decision (Open Dental 25.4).
					if((claimProcPri!=null && claimProcPri.NoBillIns) || (claimProcPri==null && noBillIns)) {
						tpRowFacts.Allowed=-1;
					}
					else {
						Appointment appointmentForProc=listAppointments.Find(x=>x.AptNum==procedure.AptNum);
						if(appointmentForProc==null) {
							appointmentForProc=listAppointments.Find(x=>x.AptNum==procedure.PlannedAptNum); //If a scheduled appt doesn't exist, check for a planned one.
						}
						tpRowFacts.Allowed=ComputeAllowedAmount(procedure,claimProcPri,_listSubstitutionLinks,lookupFees,_listInsPlans,_loadActiveTPData.BlueBookEstimateData,appointmentForProc);
					}
				}
				if(_listPatPlans.Count>1) { //Secondary
					claimProcSec=ClaimProcs.GetEstimate(_listClaimProcs,procedure.ProcNum,insPlanSec.PlanNum,_listPatPlans[1].InsSubNum);
					tpRowFacts.CoverageSec=TpCoverageFacts.Of(claimProcSec,isPrimary:false);
				}
				//PAYER-FREQ (payer-history-frequencies.md 1.5): why insurance is $0 for a frequency limit, as the discount plan's row says it
				tpRowFacts.FrequencyReason=TpFrequencyReason.Get(claimProcPri,claimProcSec,x => Lans.g(_translationString,x));
			}
			return listTpRowFacts;
		}

		///<summary>The rows of an active or inactive plan in the order of listTpRowFacts, with what it adds up to by priority and in all. The one place for the rules of the columns, read from the database or from the OpenPMS
		///API. isCategoryPercentage: the first coverage is of that kind.</summary>
		public static List<TpRow> MakeCurrentRows(List<TpRowFacts> listTpRowFacts,bool showMaxDeductions,bool showSubTotals,bool showTotals,bool isCategoryPercentage,bool doProritizeTotals=false) {
			Meth.NoCheckMiddleTierRole();
			List<TpRow> listTpRows=new List<TpRow>();
			decimal subfee,suballowed,totFee,priIns,secIns,subpriIns,allowed,totPriIns,subsecIns,totSecIns,subdiscount,totDiscount,subpat,totPat,totAllowed
				,taxAmt,subTaxAmt,totTaxAmt,subCatPercUCR,totCatPercUCR;
			subfee=suballowed=totFee=subpriIns=totPriIns=subsecIns=totSecIns=subdiscount=totDiscount=subpat=totPat=totAllowed=
				subTaxAmt=totTaxAmt=subCatPercUCR=totCatPercUCR=0;
			List<DisplayField> listDisplayFields=DisplayFields.GetForCategory(DisplayFieldCategory.TreatmentPlanModule);
			bool doShowDiscountForCatPercent=listDisplayFields.Any(x => x.InternalName==DisplayFields.InternalNames.TreatmentPlanModule.CatPercUCR)
				&& listDisplayFields.Any(x => x.InternalName==DisplayFields.InternalNames.TreatmentPlanModule.Fee);
			for(int i=0;i<listTpRowFacts.Count;i++) {
				TpRowFacts tpRowFacts=listTpRowFacts[i];
				Procedure procedure=tpRowFacts.Proc;
				ProcedureCode procedureCode=ProcedureCodes.GetProcCode(procedure.CodeNum);
				TpRow row=new TpRow();
				row.ProcAbbr=procedureCode.AbbrDesc;
				row.ProvNum=procedure.ProvNum;
				row.DateTP=procedure.DateTP;
				row.ClinicNum=procedure.ClinicNum;
				row.Appt=GetApptStatusAbbr(procedure.PlannedAptNum,procedure.AptNum,tpRowFacts.AptStatus);
				row.CatPercUCR=tpRowFacts.CatPercUCR;
				decimal fee=tpRowFacts.Fee;
				subfee+=fee;
				totFee+=fee;
				#region ShowMaxDed
				string showPriDeduct="";
				string showSecDeduct="";
				priIns=tpRowFacts.DiscountPlanAmt??0;
				if(tpRowFacts.CoveragePri!=null) { //Primary
					priIns=showMaxDeductions ? tpRowFacts.CoveragePri.WithMax : tpRowFacts.CoveragePri.WithoutMax;
					if(showMaxDeductions && tpRowFacts.CoveragePri.Deductible>0) {
						showPriDeduct="\r\n"+Lans.g(_translationString,"Pri Deduct Applied: ")+tpRowFacts.CoveragePri.Deductible.ToStringNetFx("c");
					}
				}
				secIns=0;
				if(tpRowFacts.CoverageSec!=null) { //Secondary
					secIns=showMaxDeductions ? tpRowFacts.CoverageSec.WithMax : tpRowFacts.CoverageSec.WithoutMax;
					if(showMaxDeductions && tpRowFacts.CoverageSec.Deductible>0) {
						showSecDeduct="\r\n"+Lans.g(_translationString,"Sec Deduct Applied: ")+((decimal)tpRowFacts.CoverageSec.Deductible).ToString("c");
					}
				}
				#endregion ShowMaxDed
				allowed=tpRowFacts.Allowed;
				subpriIns+=priIns;
				totPriIns+=priIns;
				subsecIns+=secIns;
				totSecIns+=secIns;
				if(CompareDecimal.IsGreaterThan(allowed,-1)) {//-1 means the proc is DoNotBillIns
					suballowed+=allowed;
					totAllowed+=allowed;
				}
				taxAmt=tpRowFacts.Tax;
				subTaxAmt+=taxAmt;
				totTaxAmt+=taxAmt;
				subCatPercUCR+=row.CatPercUCR;
				totCatPercUCR+=row.CatPercUCR;
				decimal discount=tpRowFacts.WriteOff;
				decimal writeOffDiscount=discount;
				if(doShowDiscountForCatPercent && isCategoryPercentage) {//plan is category percentage
					discount+=Math.Max(row.CatPercUCR-fee,0);
				}
				decimal procDiscount=tpRowFacts.ProcDiscount;
				discount+=procDiscount;
				subdiscount+=discount;
				totDiscount+=discount;
				decimal pat=fee-priIns-secIns-writeOffDiscount-procDiscount+taxAmt;
				if(pat<0) {
					pat=0;
				}
				pat=(showMaxDeductions ? tpRowFacts.PatAmt : tpRowFacts.PatAmtWithoutMax)??pat;
				subpat+=pat;
				totPat+=pat;
				//Fill TpRow object with information.
				row.Priority=Defs.GetName(DefCat.TxPriorities,tpRowFacts.Priority);
				row.Tth=(Tooth.Display(procedure.ToothNum));
				if(procedureCode.TreatArea==TreatmentArea.Surf) {
					row.Surf=tpRowFacts.SurfShown;
				}
				else if(procedureCode.TreatArea==TreatmentArea.Sextant) {
					row.Surf=Tooth.GetSextant(procedure.Surf,(ToothNumberingNomenclature)PrefC.GetInt(PrefName.UseInternationalToothNumbers));
				}
				else {
					row.Surf=(procedure.Surf); //I think this will properly allow UR, L, etc.
				}
				row.Code=procedureCode.ProcCode;
				string descript=ProcedureCodes.GetLaymanTerm(procedure.CodeNum);
				if(procedure.ToothRange!="") {
					descript+=" #"+Tooth.DisplayRange(procedure.ToothRange);
				}
				if(showMaxDeductions) {
					if(tpRowFacts.EstimateNotes!="") {
						descript+="\r\n"+tpRowFacts.EstimateNotes;
					}
					if(tpRowFacts.EstimateDateNote!="") {
						descript+="\r\n"+tpRowFacts.EstimateDateNote;
					}
				}
				row.Description=(descript);
				if(procedure.ProcNumLab!=0) {
					row.Description=$"^ ^ {descript}";
				}
				if(showPriDeduct!="") {
					row.Description+=showPriDeduct;
				}
				if(showSecDeduct!="") {
					row.Description+=showSecDeduct;
				}
				if(tpRowFacts.DiscountPlanAmt!=null) {
					if(tpRowFacts.IsOverFrequency) {
						row.Description+=" - "+Lans.g(_translationString,"Frequency Limitation");
					}
					else if(tpRowFacts.IsOverAnnualMax) {
						row.Description+=" - "+Lans.g(_translationString,"Over Annual Max");
					}
				}
				else {//PAYER-FREQ
					row.Description+=tpRowFacts.FrequencyReason.Suffix;
					row.DescriptionToolTip=tpRowFacts.FrequencyReason.ToolTip;
				}
				row.Prognosis=Defs.GetName(DefCat.Prognosis,PIn.Long(procedure.Prognosis.ToString()));
				row.Dx=Defs.GetValue(DefCat.Diagnosis,PIn.Long(procedure.Dx.ToString()));
				row.Fee=fee;
				row.PriIns=priIns;
				row.SecIns=secIns;
				row.Discount=discount;
				row.Pat=pat;
				row.FeeAllowed=allowed;
				row.TaxEst=taxAmt;
				row.ColorText=Defs.GetColorForText(DefCat.TxPriorities,tpRowFacts.Priority);
				row.HasSubstCode=tpRowFacts.HasSubstCode;
				row.RowType=TpRowType.TpRow;
				listTpRows.Add(row);
				#region subtotal
				if(showSubTotals &&
					 (i==listTpRowFacts.Count-1 || listTpRowFacts[i+1].Priority!=tpRowFacts.Priority)) {
					row=new TpRow();
					row.Description=Lans.g(_translationString,"Subtotal");
					row.Fee=subfee;
					row.PriIns=subpriIns;
					row.SecIns=subsecIns;
					row.Discount=subdiscount;
					row.Pat=subpat;
					row.FeeAllowed=suballowed;
					row.TaxEst=subTaxAmt;
					row.CatPercUCR=subCatPercUCR;
					row.ColorText=Defs.GetColorForText(DefCat.TxPriorities,tpRowFacts.Priority);
					row.Bold=true;
					row.ColorLborder=System.Drawing.Color.Black;
					row.RowType=TpRowType.SubTotal;
					if(doProritizeTotals) {
						row.Priority=Defs.GetName(DefCat.TxPriorities,tpRowFacts.Priority);
					}
					listTpRows.Add(row);
					subfee=0;
					subpriIns=0;
					subsecIns=0;
					subdiscount=0;
					subpat=0;
					suballowed=0;
					subTaxAmt=0;
					subCatPercUCR=0;
				}
				#endregion subtotal
			}
			#region Totals
			if(showTotals) {
				TpRow row=new TpRow();
				row.Description=Lans.g(_translationString,"Total");
				row.Fee=totFee;
				row.PriIns=totPriIns;
				row.SecIns=totSecIns;
				row.Discount=totDiscount;
				row.Pat=totPat;
				row.FeeAllowed=totAllowed;
				row.TaxEst=totTaxAmt;
				row.CatPercUCR=totCatPercUCR;
				row.Bold=true;
				row.ColorText=System.Drawing.Color.Black;
				row.RowType=TpRowType.Total;
				listTpRows.Add(row);
			}
			#endregion Totals
			return listTpRows;
		}



		///<summary>Refreshes Canadian Lab Fee ClaimProcs in listClaimProcs from the Db, and adds any new Canadian Lab Fee ClaimProcs that were 
		///added to Db when computing estimates</summary>
		private static void SyncCanadianLabs(List<ClaimProc> listClaimProcs,List<Procedure> listProceduresTps) {
			//1. Get all lab Cp for lab proc nums from Db
			//2. Copy Db lab Cp to original listClaimProcs (Db updates in ClaimProcs.ComputeBaseEst())
			//3. Add any new lab Cp (Db inserts in ClaimProcs.ComputeBaseEst())
			List<long> listProcNums=listProceduresTps.Where(x => x.ProcNumLab!=0).Select(x => x.ProcNum).ToList();
			if(!CultureInfo.CurrentCulture.Name.EndsWith("CA") || listProcNums.Count==0 ){//Not Canada or no labs to consider.
				return;
			}
			List<long> listClaimProcNumsOrig=listClaimProcs.Where(x => listProcNums.Contains(x.ProcNum)).Select(x => x.ClaimProcNum).ToList();
			//Contains CPs we want to refresh and any that were added. Only look at estimates and cap estimates, see ClaimProcs.RefreshForTP(...)
			List<ClaimProc> listClaimProcsDbLabs=ClaimProcs.RefreshForProcs(listProcNums)
				.Where(x => x.Status.In(ClaimProcStatus.Estimate,ClaimProcStatus.CapEstimate)).ToList();
			for(int i=0;i<listClaimProcs.Count;i++) {
				long claimProcNum=listClaimProcs[i].ClaimProcNum;
				if(!listClaimProcNumsOrig.Contains(claimProcNum)) {
					continue;//listClaimProcs[i] is not associated to a lab
				}
				listClaimProcs[i]=ClaimProcs.GetFromList(listClaimProcsDbLabs,claimProcNum);//Update listClaimProcs to reflect changed values.
			}
			//New estimates could have been added in ClaimProcs.CanadianLabBaseEstHelper(...).
			listClaimProcs.AddRange(listClaimProcsDbLabs.Where(x => !listClaimProcNumsOrig.Contains(x.ClaimProcNum)).ToList());
		}

		private static decimal ComputeAllowedAmount(Procedure procedure,ClaimProc claimProc,List<SubstitutionLink> listSubstitutionLinks,Lookup<FeeKey2,Fee> lookupFees,
			List<InsPlan> listInsPlans,BlueBookEstimateData blueBookEstimateData,Appointment appointment=null)
		{
			//List<Fee> listFees) {
			decimal allowed=0;
			if(claimProc!=null) {				
				if(claimProc.AllowedOverride!=-1) {//check for allowed override
					allowed=(decimal)claimProc.AllowedOverride;
				}
				else {
					allowed=InsPlans.GetAllowedForProc(procedure,claimProc,listInsPlans,listSubstitutionLinks,lookupFees,blueBookEstimateData,appointment);
					if(allowed==-1) {//Carrier does not have an allowed fee entered
						allowed=0;
					}
				}
			}
			return allowed;
		}
		
		///<summary>Returns string that will occupy the procedure's 'Appt' cell in the main grid. 'X' if procedure is on scheduled appointment,
		///'P' if on an unscheduled planned appointment, or a blank string if on no appointments.</summary>
		public static string GetApptStatusAbbr(long plannedAptNum,long aptNum, ApptStatus apptStatus) {
			string result="";
			if(plannedAptNum>0) {
				result="P";
			}
			if(aptNum>0) {
				if(apptStatus==ApptStatus.UnschedList) {
					result="U";
				}
				else {
					result="X";
				}
			}
			return result;
		}
	}

	[Serializable]
	public class TPModuleData {
		public Family Fam;
		public Patient Pat;
		public List<InsSub> SubList;
		public List<InsPlan> InsPlanList;
		public List<PatPlan> PatPlanList;
		public List<Benefit> BenefitList;
		public List<Claim> ClaimList;
		public List<ClaimProcHist> HistList;
		public List<SubstitutionLink> ListSubstLinks;
		public List<Procedure> ListProcedures;
		public List<TreatPlan> ListTreatPlans;
		public List<ProcTP>	ListProcTPs;
		public DiscountPlan DiscountPlan;
		public DiscountPlanSub DiscountPlanSub;
		///<summary>Why the plans may not be up to date, for the title of the plan list (TreatPlans.AuditPlans), or "".</summary>
		public string TextPlansNotInStep="";
		///<summary>READS-TP: the figures of the insurance boxes as of today, told with the answer of the OpenPMS API. Null when they were not: a box then works them out.</summary>
		public List<CoverageLeft> ListCoverages;
		///<summary>With ListCoverages: what the discount plan used, null on a day without one.</summary>
		public double? DiscountPlanUsed;
	}

	[Serializable]
	public class LoadActiveTPData {
		public List<TreatPlanAttach> ListTreatPlanAttaches;
		public List<Procedure> listProcForTP;
		public List<ClaimProc> ClaimProcList;
		public List<ClaimProcHist> HistList;
		//public List<SubstitutionLink> ListSubstLinks;//already handled above, in TPModuleData
		///<summary>Includes fees for all procedurecodes on this plan. Includes fee schedules for providers on this plan, insurance, etc.  Very concise list.</summary>
		public List<Fee> ListFees;
		public BlueBookEstimateData BlueBookEstimateData;
	}

	public class TpRow {
		public string Done;
		public string Priority;
		public string Tth;
		public string Surf;
		public string Code;
		public string Description;
		///<summary>PAYER-FREQ: the description cell's tooltip, each plan's whole frequency-limit note (TpFrequencyReason); empty for none.</summary>
		public string DescriptionToolTip="";
		public string Prognosis;
		public string Dx;
		public string ProcAbbr;
		public decimal Fee;
		public decimal PriIns;
		public decimal SecIns;
		public decimal Discount;
		public decimal Pat;
		public decimal FeeAllowed;
		public System.Drawing.Color ColorText;
		public System.Drawing.Color ColorLborder;
		public bool Bold;
		public object Tag;
		public decimal TaxEst;
		public long ProvNum;
		public DateTime DateTP;
		///<summary>The column Sub, when the OpenPMS API told it with the row; else null.</summary>
		public bool? HasSubstCode;
		public long ClinicNum;
		public string Appt;
		public decimal CatPercUCR;
		public TpRowType RowType;
	}

	public enum TpRowType {
		///<summary>TpRow is linked to a ProcTP.</summary>
		TpRow,
		///<summary>Tp Row is a row simply showing a total.</summary>
		Total,
		///<summary>Tp Row is a row detailing the sub total for a priority group of ProcTPs.</summary>
		SubTotal,
	}
}
