using CodeBase;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data;
using System.Linq;
using System.Reflection;
using OpenPmsDentalBusiness;
using System.IO;
using System.Windows.Forms;
using OpenPmsDentalBusiness.Api.InsuranceSetup;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class FeeScheds{
		#region Get Methods
		///<summary>Gets the fee sched from the first insplan, the patient, or the provider in that order.  Uses provNumProc if>0, otherwise pat.PriProv.
		///Either returns a fee schedule (fk to definition.DefNum) or 0.</summary>
		public static long GetFeeSched(Patient patient,List<InsPlan> listInsPlans,List<PatPlan> listPatPlans,List<InsSub> listInsSubs,long provNumProc) {
			Meth.NoCheckMiddleTierRole();
			//there's not really a good place to put this function, so it's here.
			long priPlanFeeSched=0;
			PatPlan patPlanPri = listPatPlans.FirstOrDefault(x => x.Ordinal==1);
			if(patPlanPri!=null) {
				long planNum=InsSubs.GetSub(patPlanPri.InsSubNum,listInsSubs).PlanNum;
				InsPlan insPlan=InsPlans.GetPlan(planNum,listInsPlans);
				if(insPlan!=null) {
					priPlanFeeSched=insPlan.FeeSched;
				}
			}
			return GetFeeSched(priPlanFeeSched,patient.FeeSched,provNumProc!=0?provNumProc:patient.PriProv);//use provNumProc, but if 0 then default to pat.PriProv
		}

		///<summary>A simpler version of the same function above.  The required numbers can be obtained in a fairly simple query.
		///Might return a 0 if the primary provider does not have a fee schedule set.</summary>
		public static long GetFeeSched(long priPlanFeeSched,long patFeeSched,long provNumProc) {
			Meth.NoCheckMiddleTierRole();
			long provFeeSched=(Providers.GetFirstOrDefault(x => x.ProvNum==provNumProc)??new Provider()).FeeSched;//defaults to 0
			return new[] { priPlanFeeSched,patFeeSched,provFeeSched }.FirstOrDefault(x => x>0);//defaults to 0 if all fee scheds are 0
		}

		///<summary>Gets the fee schedule from the primary MEDICAL insurance plan, 
		///the first insurance plan, the patient, or the provider in that order.</summary>
		public static long GetMedFeeSched(Patient patient,List<InsPlan> listInsPlans,List<PatPlan> listPatPlans,List<InsSub> listInsSubs,long provNumProc) {
			Meth.NoCheckMiddleTierRole();
			if(PatPlans.GetInsSubNum(listPatPlans,1) != 0){
				//Pick the medinsplan with the ordinal closest to zero
				int planOrdinal=10; //This is a hack, but I doubt anyone would have more than 10 plans
				bool hasMedIns=false; //Keep track of whether we found a medical insurance plan, if not use dental insurance fee schedule.
				InsSub insSub;
				for(int i=0;i<listPatPlans.Count;i++){
					insSub=InsSubs.GetSub(listPatPlans[i].InsSubNum,listInsSubs);
					if(listPatPlans[i].Ordinal<planOrdinal && InsPlans.GetPlan(insSub.PlanNum,listInsPlans)?.IsMedical==true) {//null: gone
						planOrdinal=listPatPlans[i].Ordinal;
						hasMedIns=true;
					}
				}
				if(!hasMedIns) { //If this patient doesn't have medical insurance (under ordinal 10)
					return GetFeeSched(patient,listInsPlans,listPatPlans,listInsSubs,provNumProc);  //Use dental insurance fee schedule
				}
				insSub=InsSubs.GetSub(PatPlans.GetInsSubNum(listPatPlans,planOrdinal),listInsSubs);
				InsPlan insPlan=InsPlans.GetPlan(insSub.PlanNum, listInsPlans);
				if (insPlan!=null){
					return insPlan.FeeSched;
				}
			}
			if(patient.FeeSched!=0){
				return patient.FeeSched;
			} 
			if(patient.PriProv==0){
				return Providers.GetFirst(true).FeeSched;
			} 
			Provider providerFirst=Providers.GetFirst();//Used in order to preserve old behavior...  If this fails, then old code would have failed.
			Provider provider=Providers.GetFirstOrDefault(x => x.ProvNum==patient.PriProv)??providerFirst;
			return provider.FeeSched;
		}

		///<summary>Gets one FeeSched object from the database using the primary key. Returns null if not found.</summary>
		public static FeeSched GetOneFeeSched(long feeSchedNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<FeeSched>(MethodBase.GetCurrentMethod(),feeSchedNum);
			}
			return Crud.FeeSchedCrud.SelectOne(feeSchedNum);
		}
		#endregion

		#region Misc Methods
		///<summary>Copies one fee schedule to one or more fee schedules.  clinicNumFrom, provNumFrom, and toProvNum can be zero.  Set listClinicNumsTo to copy to multiple clinic overrides.  If this list is null or empty, clinicNum 0 will be used.
		///The fees in effect today in the "from" schedule are copied, and every copied fee gets dateEffective as its start date (before 1880 means
		///always in effect). Rows of the "to" combination that start on or after dateEffective are replaced, the new ones written before the others go; rows that start earlier are kept, so
		///copying next year's fees in with a future date does not touch the current fees. With no date every row of the "to" combination is replaced,
		///as before effective dates existed.</summary>
		public static void CopyFeeSchedule(FeeSched feeSchedFrom,long clinicNumFrom,long provNumFrom,FeeSched feeSchedTo,List<long> listClinicNumsTo,long provNumTo,
			DateTime dateEffective=default(DateTime))
		{
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),feeSchedFrom,clinicNumFrom,provNumFrom,feeSchedTo,listClinicNumsTo,provNumTo,dateEffective);
				return;
			}
			InsuranceCalls.CheckDirect("FeeScheds.CopyFeeSchedule");
			if(listClinicNumsTo==null) {
				listClinicNumsTo=new List<long>();
			}
			if(listClinicNumsTo.Count==0) {
				listClinicNumsTo.Add(0);
			}
			dateEffective=(dateEffective.Year<1880 ? Fees.DateEffectiveAlways : dateEffective.Date);
			//api-insurance-setup.md, bug 43: the tables have no transactions, so the copied fees are written first, each with its log entry, and only then are the fees deleted
			//that have none in their place. A copy that stops (cancel, error, lost connection) leaves the "to" combination with every fee it had, or its new one.
			List<Fee> listFeesOld=new List<Fee>();//as they were before the copy, of every clinic: a fee schedule group writes its other clinics with the first
			for(int i=0;i<listClinicNumsTo.Count;i++){
				listFeesOld.AddRange(Fees.GetListExactAllDates(feeSchedTo.FeeSchedNum,listClinicNumsTo[i],provNumTo)
					.FindAll(x => x.DateEffective.Date>=dateEffective));
			}
			List<Fee> listFeesNew=Fees.GetListExact(feeSchedFrom.FeeSchedNum,clinicNumFrom,provNumFrom);
			int blockValue=0;
			int blockMax=(listFeesNew.Count * listClinicNumsTo.Count);
			for(int i=0;i<listClinicNumsTo.Count;i++) {
				if(listFeesNew.IsNullOrEmpty()) {
					string logTextEmpty="Fee Schedule \""+feeSchedFrom.Description+"\" copied to Fee Schedule \""+feeSchedTo.Description+"\".\r\n";
					logTextEmpty+="  Note: Fee Schedule \""+feeSchedFrom.Description+"\" was empty and has overwritten Fee Schedule \""+feeSchedTo.Description+"\".";
					SecurityLogs.MakeLogEntry(EnumPermType.FeeSchedEdit,0,logTextEmpty);
				}
				//Read for each clinic: in a fee schedule group, writing the fee for one clinic already wrote it for the other clinics of the group.
				List<Fee> listFeesNow=Fees.GetListExactAllDates(feeSchedTo.FeeSchedNum,listClinicNumsTo[i],provNumTo);
				for(int j=0;j<listFeesNew.Count;j++) {
					Fee feeNew=listFeesNew[j].Copy();
					feeNew.FeeNum=0;
					feeNew.ProvNum=provNumTo;
					feeNew.ClinicNum=listClinicNumsTo[i];
					feeNew.FeeSched=feeSchedTo.FeeSchedNum;
					feeNew.DateEffective=dateEffective;
					ODCancellation.ThrowIfCancellationRequested();//The user cancelled: no further fee.
					ODCancellation.RunUncancellable(() => CopyFee(feeNew,feeSchedFrom,feeSchedTo,listFeesOld,listFeesNow));
					ODEvent.Fire(ODEventType.ProgressBar,
						new ProgressBarHelper(Lans.g("FormFeeSchedTools","Copying fees, please wait")+"...",blockValue:blockValue,blockMax:blockMax,
						progressStyle:ProgBarStyle.Blocks));
					blockValue++;
				}
				ODCancellation.ThrowIfCancellationRequested();
				ODCancellation.RunUncancellable(() => DeleteFeesNotCopied(feeSchedTo.FeeSchedNum,listClinicNumsTo[i],provNumTo,dateEffective,listFeesNew));
			}
		}

		///<summary>Writes one fee of a copy at its place, with the log entry. A fee that is there already, with the same amount and start date, keeps its number and has no entry.
		///listFeesOld: what the places had before the copy. listFeesNow: what this clinic has now, of all dates; a fee that is added goes into it.</summary>
		private static void CopyFee(Fee feeNew,FeeSched feeSchedFrom,FeeSched feeSchedTo,List<Fee> listFeesOld,List<Fee> listFeesNow) {
			//Ordered by start date: the one the entry names as replaced.
			List<Fee> listFeesOldOfCode=listFeesOld.FindAll(x => x.ClinicNum==feeNew.ClinicNum && x.CodeNum==feeNew.CodeNum).OrderBy(x => x.DateEffective).ToList();
			//By exactly its start date, not the fee in effect on a day: a dated fee that has begun hides the one without a date there. An earlier fee stays.
			Fee feeExisting=Fees.GetFeeExactDate(listFeesNow,feeNew.CodeNum,feeNew.FeeSched,feeNew.ClinicNum,feeNew.ProvNum,feeNew.DateEffective);
			if(feeExisting==null) {
				Fees.Insert(feeNew);
				listFeesNow.Add(feeNew);
			}
			else if(!CompareDouble.IsEqual(feeExisting.Amount,feeNew.Amount)) {
				feeExisting.Amount=feeNew.Amount;
				Fees.Update(feeExisting);
			}
			else if(listFeesOldOfCode.Exists(x => x.FeeNum==feeExisting.FeeNum && CompareDouble.IsEqual(x.Amount,feeNew.Amount))) {
				return;//as it was before the copy
			}
			string logText="Fee Schedule \""+feeSchedFrom.Description+"\" copied to Fee Schedule \""+feeSchedTo.Description+"\", ";
			if(feeNew.ClinicNum!=0){
				logText+="To Clinic \""+Clinics.GetDesc(feeNew.ClinicNum)+"\", ";
			}
			logText+="Proc Code \""+ProcedureCodes.GetProcCode(feeNew.CodeNum).ProcCode+"\", Fee \""+feeNew.Amount.ToStringNetFx()+"\""+Fees.GetDateEffectiveLogText(feeNew.DateEffective)+", ";
			if(listFeesOldOfCode.Count>0) {
				logText+="Replacing Previous Fee \""+listFeesOldOfCode[0].Amount.ToStringNetFx()+"\"";
			}
			SecurityLogs.MakeLogEntry(EnumPermType.FeeSchedEdit,0,logText);
		}

		///<summary>The end of a copy to one clinic: the fees there that start on or after dateEffective and are none of the copied ones go, and the second of two rows for one code
		///and date.</summary>
		private static void DeleteFeesNotCopied(long feeSchedNum,long clinicNum,long provNum,DateTime dateEffective,List<Fee> listFeesCopied) {
			Dictionary<long,double> dictAmounts=listFeesCopied.GroupBy(x => x.CodeNum).ToDictionary(x => x.Key,x => x.Last().Amount);
			List<long> listFeeNums=new List<long>();
			foreach(IGrouping<long,Fee> grouping in Fees.GetListExactAllDates(feeSchedNum,clinicNum,provNum).FindAll(x => x.DateEffective.Date>=dateEffective).GroupBy(x => x.CodeNum)) {
				List<Fee> listFeesAtDate=grouping.Where(x => x.DateEffective.Date==dateEffective).ToList();
				Fee feeCopied=null;
				if(dictAmounts.TryGetValue(grouping.Key,out double amount)) {
					feeCopied=listFeesAtDate.Find(x => CompareDouble.IsEqual(x.Amount,amount))??listFeesAtDate.FirstOrDefault();
				}
				listFeeNums.AddRange(grouping.Where(x => x!=feeCopied).Select(x => x.FeeNum));
			}
			Fees.DeleteMany(listFeeNums,doCheckFeeSchedGroups:false);//the other clinics of a group are copied to themselves
		}

		///<summary>Exports a fee schedule.  Called only in FormFeeSchedTools. Fires FeeSchedEvents for a progress bar.
		///Writes the fees in effect today. With doIncludeFutureFees, a fifth column holds the start date (yyyy-MM-dd, blank for a fee that is always
		///in effect) and every later change of a code's fee gets a line of its own with its start date. Fees.ImportFees reads both formats.</summary>
		public static void ExportFeeSchedule(long feeSchedNum,long clinicNum,long provNum,string fileName,bool doIncludeFutureFees=false) {
			Meth.NoCheckMiddleTierRole();
			//CreateText will overwrite any content if the file already exists.
			using StreamWriter streamWriter=File.CreateText(fileName);
			//Get every single procedure code from the cache which will already be ordered by ProcCat and then ProcCode.
			//Even if the code does not have a fee, include it in the export because that will trigger a 'deletion' when importing over other schedules.
			int rowNum=0;
			List<ProcedureCode> listProcedureCodes=ProcedureCodes.GetListDeep();
			List<Fee> listFees=Fees.GetListForScheds(feeSchedNum,clinicNum,provNum);//gets best matches, all start dates
			bool isGlobal=IsGlobal(feeSchedNum);
			FeeIndex feeIndex=new FeeIndex(listFees,DateTime.Today);
			Dictionary<long,List<Fee>> dictFeesByCode=listFees.GroupBy(x => x.CodeNum).ToDictionary(x => x.Key,x => x.ToList());
			for(int i=0;i<listProcedureCodes.Count;i++) {
				//Get the best matching fee (not exact match) for the current selections.
				Fee fee=feeIndex.GetFee(listProcedureCodes[i].CodeNum,feeSchedNum,clinicNum,provNum,isGlobal);
				WriteExportLine(streamWriter,listProcedureCodes[i],fee,doIncludeFutureFees,fee?.DateEffective??DateTime.MinValue);
				if(doIncludeFutureFees && dictFeesByCode.TryGetValue(listProcedureCodes[i].CodeNum,out List<Fee> listFeesCode)) {
					List<Fee> listFeesFuture=Fees.GetFutureChanges(listFeesCode,listProcedureCodes[i].CodeNum,feeSchedNum,clinicNum,provNum,isGlobal,DateTime.Today);
					for(int f=0;f<listFeesFuture.Count;f++) {
						WriteExportLine(streamWriter,listProcedureCodes[i],listFeesFuture[f],true,listFeesFuture[f].DateEffective);
					}
				}
				double percent=((rowNum*1.0)/listProcedureCodes.Count*100);
				ODEvent.Fire(ODEventType.ProgressBar,new ProgressBarHelper(
					"Exporting fees, please wait...",percent.ToStringNetFx(),blockValue:(int)percent,progressStyle:ProgBarStyle.Blocks));
				rowNum++;
			}
		}

		///<summary>One line of a fee export: code, amount (blank for no fee or a blank override), abbreviation, description, and with dates the start
		///date (blank when always in effect).</summary>
		private static void WriteExportLine(StreamWriter streamWriter,ProcedureCode procedureCode,Fee fee,bool doWriteDate,DateTime dateEffective) {
			streamWriter.Write(procedureCode.ProcCode+"\t");
			if(fee!=null && fee.Amount!=-1) {
				streamWriter.Write(fee.Amount.ToStringNetFx("n"));
			}
			streamWriter.Write("\t");
			streamWriter.Write(procedureCode.AbbrDesc+"\t");
			if(!doWriteDate) {
				streamWriter.WriteLine(procedureCode.Descript);
				return;
			}
			streamWriter.Write(procedureCode.Descript+"\t");
			streamWriter.WriteLine(dateEffective.Year<1880 ? "" : dateEffective.ToString("yyyy-MM-dd"));
		}

		///<summary>Used for moving feesched items to a new location within the feesched list.</summary>
		public static void RepositionFeeSched(FeeSched feeSched,int newItemOrder) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),feeSched,newItemOrder);
				return;
			}
			if(InsuranceCalls.IsRouted()) {//MA-ROUTE-INS
				//The list without the schedule, then the schedule at its new place: what the statements below do to a list without gaps.
				List<FeeSched> listFeeScheds=GetDeepCopy().OrderBy(x => x.ItemOrder).ToList();
				FeeSched feeSchedMoved=listFeeScheds.Find(x => x.FeeSchedNum==feeSched.FeeSchedNum);
				if(feeSchedMoved==null) {
					return;
				}
				listFeeScheds.Remove(feeSchedMoved);
				listFeeScheds.Insert(Math.Min(newItemOrder,listFeeScheds.Count),feeSchedMoved);
				FeeCalls.SetOrder(listFeeScheds);
				return;
			}
			string command;
			//change specific row in question.
			command="UPDATE feesched SET ItemOrder="+POut.Int(newItemOrder)+" WHERE FeeSchedNum="+POut.Long(feeSched.FeeSchedNum);
			Db.NonQ(command);
			//decrement items below old pos to close the gap, except the one we're moving
			command="UPDATE feesched SET ItemOrder=ItemOrder-1 WHERE ItemOrder >"+POut.Int(feeSched.ItemOrder)
				+" AND FeeSchedNum !="+POut.Long(feeSched.FeeSchedNum);
			Db.NonQ(command);
			//increment items (move down) at or below new pos, except the one we're moving
			command="UPDATE feesched SET ItemOrder=ItemOrder+1 WHERE ItemOrder >= "+POut.Int(newItemOrder)
			 +" AND FeeSchedNum !="+POut.Long(feeSched.FeeSchedNum);
			Db.NonQ(command);
		}

		///<summary>Two fee schedules trade their places in the list. feeSched is the one that moves.</summary>
		public static void SwapItemOrder(FeeSched feeSched,FeeSched feeSchedOther) {
			Meth.NoCheckMiddleTierRole();
			if(InsuranceCalls.IsRouted()) {//MA-ROUTE-INS
				FeeCalls.Swap(feeSched,feeSchedOther);
				return;
			}
			int oldItemOrder=feeSched.ItemOrder;
			feeSched.ItemOrder=feeSchedOther.ItemOrder;
			Update(feeSched);
			feeSchedOther.ItemOrder=oldItemOrder;
			Update(feeSchedOther);
		}

		///<summary>Used for sorting feesched based on FeeSchedType followed by Description.</summary>
		public static void SortFeeSched() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod());
				return;
			}
			if(InsuranceCalls.IsRouted()) {//MA-ROUTE-INS
				FeeCalls.SetOrder(GetDeepCopy().OrderBy(x => x.FeeSchedType).ThenBy(x => x.Description,StringComparer.OrdinalIgnoreCase));
				return;
			}
			//Jordan Bad pattern
			string command=@"UPDATE feesched,(SELECT @neworder:=-1) a,
				(SELECT FeeSchedNum,(@neworder := @neworder+1) AS NewOrderCol
				FROM feesched
				ORDER BY FeeSchedType,Description) AS feesched2
				SET feesched.ItemOrder=feesched2.NewOrderCol
				WHERE feesched.FeeSchedNum=feesched2.FeeSchedNum";
			Db.NonQ(command);
		}

		///<summary>Used for checking to make sure that the feesched ItemOrder column is in sequential order.</summary>
		public static void CorrectFeeSchedOrder() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod());
				return;
			}
			if(InsuranceCalls.IsRouted()) {//MA-ROUTE-INS
				FeeCalls.SetOrder(GetDeepCopy().OrderBy(x => x.ItemOrder));
				return;
			}
			//Jordan Bad pattern
			string command=@"UPDATE feesched,(SELECT @neworder:=-1) a,
				(SELECT FeeSchedNum,(@neworder := @neworder+1) AS NewOrderCol
				FROM feesched
				ORDER BY ItemOrder) AS feesched2
				SET feesched.ItemOrder=feesched2.NewOrderCol
				WHERE feesched.FeeSchedNum=feesched2.FeeSchedNum";
			Db.NonQ(command);
		}

		///<summary>Updates write-off estimated for claimprocs for the passed in clinics. Called only in FormFeeSchedTools, located here to allow unit
		///testing. Requires an ODProgressExtended to display UI updates.  If clinics are enabled and the user is not clinic restricted and chooses to run
		///for all clinics, set doUpdatePrevClinicPref to true so that the ClinicNums will be stored in the preference table as they are finished to allow
		///for pausing/resuming the process.</summary>
		public static long GlobalUpdateWriteoffs(List<long> listClinicNumsWriteoff,ODProgressExtended progressExtended,bool doUpdatePrevClinicPref=false) {
			Meth.NoCheckMiddleTierRole();
			if(InsuranceCalls.IsRouted()) {//MA-ROUTE-INS
				return GlobalUpdateWriteoffsRouted(listClinicNumsWriteoff,progressExtended,doUpdatePrevClinicPref);
			}
			long totalWriteoffsUpdated=0;
			List<Fee> listFeesHQ=Fees.GetByClinicNum(0);//All HQ fees
			Dictionary<long,List<Procedure>> dictPatProcs;
			List<FamProc> listFamProcs;
			List<Fee> listFeesHQandClinic;
			Lookup<FeeKey2,Fee> lookupFeesByCodeAndSched;
			List<InsSub> listInsSubs;
			List<InsPlan> listInsPlans;
			List<PatPlan> listPatPlans;
			List<Benefit> listBenefits;
			List<Action> listActions;
			//Get all objects needed to check if procedures are linked to an orthocase here to avoid querying in loops.
			List<OrthoProcLink> listOrthoProcLinksAll=new List<OrthoProcLink>();
			Dictionary<long,OrthoProcLink> dictOrthoProcLinksAll=new Dictionary<long,OrthoProcLink>();
			Dictionary<long,OrthoCase> dictOrthoCases=new Dictionary<long,OrthoCase>();
			Dictionary<long,OrthoSchedule> dictOrthoSchedules=new Dictionary<long,OrthoSchedule>();
			OrthoCases.GetDataForAllProcLinks(ref listOrthoProcLinksAll,ref dictOrthoProcLinksAll,ref dictOrthoCases,ref dictOrthoSchedules);
			OrthoProcLink orthoProcLink=null;
			OrthoCase orthoCase=null;
			OrthoSchedule orthoSchedule=null;
			List<OrthoProcLink> listOrthoProcLinksForOrthoCase=null;
			for(int i=0;i<listClinicNumsWriteoff.Count;i++) {
				progressExtended.Fire(ODEventType.FeeSched,new ProgressBarHelper(Clinics.GetAbbr(listClinicNumsWriteoff[i]),"0%",0,100,ProgBarStyle.Blocks,"WriteoffProgress"));
				long rowCurIndex = 0; //reset for each clinic.
				long countNotPlanned=0;//of these, not treatment planned any more when their patient's turn came
				object lockObj=new object();//used to lock rowCurIndex so the threads will correctly increment the count
				progressExtended.Fire(ODEventType.FeeSched,new ProgressBarHelper(Lans.g("FeeSchedEvent","Getting list to update writeoffs..."),
						progressBarEventType: ProgBarEventType.TextMsg));
				listFeesHQandClinic=listFeesHQ;
				if(PrefC.HasClinicsEnabled && listClinicNumsWriteoff[i]>0) {//listFeesHQ is already the fees for ClinicNum 0, only add to list if > 0
					listFeesHQandClinic.AddRange(Fees.GetByClinicNum(listClinicNumsWriteoff[i]));//could be empty for some clinics that don't use overrides
				}
				lookupFeesByCodeAndSched=(Lookup<FeeKey2,Fee>)listFeesHQandClinic.ToLookup(x => new FeeKey2(x.CodeNum,x.FeeSched));
				List<Procedure> listProceduresTp;
				if(PrefC.HasClinicsEnabled) {
					listProceduresTp=Procedures.GetAllTp(listClinicNumsWriteoff[i]);
				}
				else {//clinics not enabled
					listProceduresTp=Procedures.GetAllTp();
				}
				dictPatProcs=listProceduresTp
					.GroupBy(x => x.PatNum)
					.ToDictionary(x => x.Key,x => Procedures.SortListByTreatPlanPriority(x.ToList()));
				#region Has Paused or Cancelled
				while(true) {
					if(!progressExtended.IsPaused) {
						break;
					}
					progressExtended.AllowResume();
					if(progressExtended.IsCanceled) {
						break;
					}
				}
				if(progressExtended.IsCanceled) {
					break;
				}
				#endregion Has Paused or Cancelled
				if(dictPatProcs.Count==0) {
					continue;
				}
				int procCount=dictPatProcs.Sum(x => x.Value.Count);
				listFamProcs=Patients.GetFamilies(dictPatProcs.Keys.ToList()).Where(x => x.Guarantor!=null)
					.Select(x => new FamProc {
						GuarNum=x.Guarantor.PatNum,
						ListPatProcs=x.ListPats.Select(y => new PatProc {
							PatNum=y.PatNum,
							Age=y.Age,
							ListProcs=dictPatProcs.TryGetValue(y.PatNum,out List<Procedure> listProcsCurr)?listProcsCurr:new List<Procedure>()
						}).ToList()
					}).ToList();
				listPatPlans=PatPlans.GetPatPlansForPats(dictPatProcs.Keys.ToList());
				listInsSubs=InsSubs.GetListInsSubs(dictPatProcs.Keys.ToList());
				List<long> listInsSubNums=listInsSubs.Select(x => x.InsSubNum).ToList();
				listInsSubs.AddRange(InsSubs.GetMany(listPatPlans.Select(x => x.InsSubNum).Distinct().Where(x => !listInsSubNums.Contains(x)).ToList()));
				listInsSubs=listInsSubs.DistinctBy(x => x.InsSubNum).ToList();
				listInsPlans=InsPlans.RefreshForSubList(listInsSubs);
				listBenefits=Benefits.GetAllForPatPlans(listPatPlans,listInsSubs);
				#region Has Paused or Cancelled
				while(true) {
					if(!progressExtended.IsPaused) {
						break;
					}
					progressExtended.AllowResume();
					if(progressExtended.IsCanceled) {
						break;
					}
				}
				if(progressExtended.IsCanceled) {
					break;
				}
				#endregion Has Paused or Cancelled
				progressExtended.Fire(ODEventType.FeeSched,new ProgressBarHelper(Lans.g("FeeSchedEvent","Updating write-off estimates for patients..."),
						progressBarEventType: ProgBarEventType.TextMsg));
				listActions=listFamProcs.Select(x => new Action(() => {
					#region Has Cancelled
					if(progressExtended.IsCanceled) {
						return;
					}
					#endregion Has Cancelled
					List<long> listPatNums=x.ListPatProcs.Select(y => y.PatNum).ToList();
					List<DiscountPlanSub> listDiscountPlanSubs=DiscountPlanSubs.GetSubsForPats(listPatNums);
					List<long> listInsSubNumsPatPlanCur=listPatPlans.Where(y => listPatNums.Contains(y.PatNum)).Select(y => y.InsSubNum).ToList();
					List<InsSub> listInsSubsCur=listInsSubs.FindAll(y => listPatNums.Contains(y.Subscriber) || listInsSubNumsPatPlanCur.Contains(y.InsSubNum));
					List<long> listInsSubPlanNumsCur=listInsSubsCur.Select(y => y.PlanNum).ToList();
					List<InsPlan> listInsPlansCur=listInsPlans.FindAll(y => listInsSubPlanNumsCur.Contains(y.PlanNum));
					List<SubstitutionLink> listSubstitutionLinks=SubstitutionLinks.GetAllForPlans(listInsPlansCur);
					List<PatPlan> listPatPlansCur;
					List<Benefit> listBenefitsCur;
					List<PatProc> listPatProcs=x.ListPatProcs;
					for(int j=0;j<listPatProcs.Count;j++) {//foreach patient in the family
						if(listPatProcs[j].ListProcs.IsNullOrEmpty()) {
							continue;
						}
						DiscountPlanSubs.UpdateAssociatedDiscountPlanAmts(listDiscountPlanSubs.FindAll(x=>x.PatNum==listPatProcs[j].PatNum));
						listPatPlansCur=listPatPlans.FindAll(y => y.PatNum==listPatProcs[j].PatNum);
						List<long> listInsPlanNumsCur=listInsPlansCur.Select(y => y.PlanNum).ToList();
						List<long> listPatPlanNumsCur=listPatPlansCur.Select(y => y.PatPlanNum).ToList();
						listBenefitsCur=listBenefits
							.FindAll(y => listInsPlanNumsCur.Contains(y.PlanNum) || listPatPlanNumsCur.Contains(y.PatPlanNum));
						listBenefitsCur.Sort();
						//api-insurance-setup.md, bug 47: the clinic's procedures were read before the first patient, which can be hours ago. As they are now: one that was completed,
						//or put on a claim, since then keeps its estimate.
						List<Procedure> listProcedures=Procedures.GetStillPlanned(listPatProcs[j].ListProcs);
						int countGone=listPatProcs[j].ListProcs.Count-listProcedures.Count;
						lock(lockObj) {
							rowCurIndex+=countGone;//looked at, for the progress and the clinic to go on from
							countNotPlanned+=countGone;
						}
						if(listProcedures.Count==0) {
							continue;
						}
						List<ClaimProc> listClaimProcsCur=ClaimProcs.GetForProcs(listProcedures.Select(y => y.ProcNum).ToList());
						BlueBookEstimateData blueBookEstimateData=new BlueBookEstimateData(listInsPlansCur,listInsSubsCur,listPatPlansCur,listProcedures,listSubstitutionLinks);
						for(int k=0;k<listProcedures.Count;k++) {//foreach proc for this patient
							OrthoCases.FillOrthoCaseObjectsForProc(listProcedures[k].ProcNum,ref orthoProcLink,ref orthoCase,ref orthoSchedule
								,ref listOrthoProcLinksForOrthoCase,dictOrthoProcLinksAll,dictOrthoCases,dictOrthoSchedules,listOrthoProcLinksAll);
							Procedures.ComputeEstimates(listProcedures[k],listPatProcs[j].PatNum,ref listClaimProcsCur,false,listInsPlansCur,listPatPlansCur,listBenefitsCur,
								null,null,true,listPatProcs[j].Age,listInsSubsCur,listSubstLinks:listSubstitutionLinks,lookupFees:lookupFeesByCodeAndSched,
								orthoProcLink:orthoProcLink,orthoCase:orthoCase,orthoSchedule:orthoSchedule,listOrthoProcLinksForOrthoCase:listOrthoProcLinksForOrthoCase,
								blueBookEstimateData:blueBookEstimateData);
							double percentage=0;
							lock(lockObj) {
								percentage=Math.Ceiling(((double)(++rowCurIndex)/procCount)*100);
							}
							progressExtended.Fire(ODEventType.FeeSched,
								new ProgressBarHelper(Clinics.GetAbbr(listClinicNumsWriteoff[i]),(int)percentage+"%",(int)percentage,100,ProgBarStyle.Blocks,"WriteoffProgress"));
						}
					}
				})).ToList();
				ODThread.RunParallel(listActions,TimeSpan.FromHours(3),
					onException:new ODThread.ExceptionDelegate((ex) => {
						//Notify the user what went wrong via the text box.
						progressExtended.Fire(ODEventType.FeeSched,new ProgressBarHelper("Error updating writeoffs: "+ex.Message,
							progressBarEventType:ProgBarEventType.TextMsg));
					})
				);
				if(listClinicNumsWriteoff.Count>1) {//only show if more than one clinic
					progressExtended.Fire(ODEventType.FeeSched,
						new ProgressBarHelper((rowCurIndex-countNotPlanned)+" "+Lans.g("FeeSchedTools","procedures processed from")+" "+Clinics.GetAbbr(listClinicNumsWriteoff[i]),
							progressBarEventType:ProgBarEventType.TextMsg));
				}
				totalWriteoffsUpdated+=rowCurIndex-countNotPlanned;
				if(doUpdatePrevClinicPref && rowCurIndex==procCount) {
					//if storing previously completed clinic and we actually completed this clinic's procs, update the pref
					if(listClinicNumsWriteoff.Last()==listClinicNumsWriteoff[i]) {
						//if this is the last clinic in the list, clear the last clinic pref so the next time it will run for all clinics
						Prefs.UpdateString(PrefName.GlobalUpdateWriteOffLastClinicCompleted,"");
					}
					else {
						Prefs.UpdateString(PrefName.GlobalUpdateWriteOffLastClinicCompleted,POut.Long(listClinicNumsWriteoff[i]));
					}
					Signalods.SetInvalid(InvalidType.Prefs);
				}
				#region Has Cancelled
				if(progressExtended.IsCanceled) {
					break;
				}
				#endregion Has Cancelled
			}
			progressExtended.OnProgressDone();
			progressExtended.Fire(ODEventType.FeeSched,new ProgressBarHelper("Writeoffs updated. "+totalWriteoffsUpdated+" procedures processed.\r\nDone.",
				progressBarEventType: ProgBarEventType.TextMsg));
			return totalWriteoffsUpdated;
		}

		///<summary>MA-ROUTE-INS: the same clinic by clinic, each a run of the API. A pause stops the run between two patients, and the clinic is begun again when the user goes
		///on. The preference for a later run is written here, as above.</summary>
		private static long GlobalUpdateWriteoffsRouted(List<long> listClinicNumsWriteoff,ODProgressExtended progressExtended,bool doUpdatePrevClinicPref) {
			long totalWriteoffsUpdated=0;
			for(int i=0;i<listClinicNumsWriteoff.Count;i++) {
				string clinicAbbr=Clinics.GetAbbr(listClinicNumsWriteoff[i]);
				void ShowPercent(int percent) => progressExtended.Fire(ODEventType.FeeSched,
					new ProgressBarHelper(clinicAbbr,percent+"%",percent,100,ProgBarStyle.Blocks,"WriteoffProgress"));
				ShowPercent(0);
				progressExtended.Fire(ODEventType.FeeSched,new ProgressBarHelper(Lans.g("FeeSchedEvent","Updating write-off estimates for patients..."),
					progressBarEventType:ProgBarEventType.TextMsg));
				long? countProcs=null;
				while(countProcs==null && !progressExtended.IsCanceled) {
					if(progressExtended.IsPaused) {
						progressExtended.AllowResume();
						System.Threading.Thread.Sleep(100);
						continue;
					}
					countProcs=FeeTools.UpdateWriteoffsOfClinic(listClinicNumsWriteoff[i],ShowPercent,() => progressExtended.IsPaused || progressExtended.IsCanceled);
				}
				if(countProcs==null) {
					break;//cancelled
				}
				ShowPercent(100);
				if(listClinicNumsWriteoff.Count>1) {
					progressExtended.Fire(ODEventType.FeeSched,new ProgressBarHelper(countProcs+" "+Lans.g("FeeSchedTools","procedures processed from")+" "+clinicAbbr,
						progressBarEventType:ProgBarEventType.TextMsg));
				}
				totalWriteoffsUpdated+=countProcs.Value;
				if(doUpdatePrevClinicPref && countProcs>0) {
					bool isLast=i==listClinicNumsWriteoff.Count-1;
					Prefs.UpdateString(PrefName.GlobalUpdateWriteOffLastClinicCompleted,isLast ? "" : POut.Long(listClinicNumsWriteoff[i]));
					Signalods.SetInvalid(InvalidType.Prefs);
				}
				if(progressExtended.IsCanceled) {
					break;
				}
			}
			progressExtended.OnProgressDone();
			progressExtended.Fire(ODEventType.FeeSched,new ProgressBarHelper("Writeoffs updated. "+totalWriteoffsUpdated+" procedures processed.\r\nDone.",
				progressBarEventType:ProgBarEventType.TextMsg));
			return totalWriteoffsUpdated;
		}

		#endregion

		#region CachePattern

		private class FeeSchedCache : CacheListAbs<FeeSched> {
			protected override List<FeeSched> GetCacheFromDb() {
				string command="SELECT * FROM feesched ORDER BY ItemOrder";
				return Crud.FeeSchedCrud.SelectMany(command);
			}
			protected override List<FeeSched> TableToList(DataTable dataTable) {
				return Crud.FeeSchedCrud.TableToList(dataTable);
			}
			protected override FeeSched Copy(FeeSched feeSched) {
				return feeSched.Copy();
			}
			protected override DataTable ListToTable(List<FeeSched> listFeeScheds) {
				return Crud.FeeSchedCrud.ListToTable(listFeeScheds,"FeeSched");
			}
			protected override void FillCacheIfNeeded() {
				FeeScheds.GetTableFromCache(false);
			}
			protected override bool IsInListShort(FeeSched feeSched) {
				return !feeSched.IsHidden;
			}
		}

		///<summary>The object that accesses the cache in a thread-safe manner.</summary>
		private static FeeSchedCache _feeSchedCache=new FeeSchedCache();

		public static int GetCount(bool isShort=false) {
			return _feeSchedCache.GetCount(isShort);
		}

		public static List<FeeSched> GetDeepCopy(bool isShort=false) {
			return _feeSchedCache.GetDeepCopy(isShort);
		}

		public static FeeSched GetFirst(bool isShort=true) {
			return _feeSchedCache.GetFirst(isShort);
		}

		public static FeeSched GetFirst(Func<FeeSched,bool> match,bool isShort=true) {
			return _feeSchedCache.GetFirst(match,isShort);
		}

		public static FeeSched GetFirstOrDefault(Func<FeeSched,bool> match,bool isShort=false) {
			return _feeSchedCache.GetFirstOrDefault(match,isShort);
		}

		public static List<FeeSched> GetWhere(Predicate<FeeSched> match,bool isShort=false) {
			return _feeSchedCache.GetWhere(match,isShort);
		}

		///<summary>Refreshes the cache and returns it as a DataTable. This will refresh the ClientWeb's cache and the ServerWeb's cache.</summary>
		public static DataTable RefreshCache() {
			return GetTableFromCache(true);
		}

		///<summary>Fills the local cache with the passed in DataTable.</summary>
		public static void FillCacheFromTable(DataTable dataTable) {
			_feeSchedCache.FillCacheFromTable(dataTable);
		}

		///<summary>Always refreshes the ClientWeb's cache.</summary>
		public static DataTable GetTableFromCache(bool doRefreshCache) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				DataTable table=Meth.GetTable(MethodBase.GetCurrentMethod(),doRefreshCache);
				_feeSchedCache.FillCacheFromTable(table);
				return table;
			}
			return _feeSchedCache.GetTableFromCache(doRefreshCache);
		}

		public static void ClearCache() {
			_feeSchedCache.ClearCache();
		}
		#endregion Cache Pattern

		///<summary></summary>
		public static long Insert(FeeSched feeSched) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				feeSched.FeeSchedNum=Meth.GetLong(MethodBase.GetCurrentMethod(),feeSched);
				return feeSched.FeeSchedNum;
			}
			if(InsuranceCalls.IsRouted()) {//MA-ROUTE-INS
				return InsuranceCalls.Rows<FeeSched>().Insert(feeSched);
			}
			//Security.CurUser.UserNum gets set on MT by the DtoProcessor so it matches the user from the client WS.
			feeSched.SecUserNumEntry=Security.CurUser.UserNum;
			return Crud.FeeSchedCrud.Insert(feeSched);
		}

		///<summary>The same for a window that keeps the row as it was loaded: through the OpenPMS API, a change made elsewhere meanwhile is then refused instead of
		///overwritten.</summary>
		public static void Update(FeeSched feeSched,FeeSched feeSchedOld) {
			Meth.NoCheckMiddleTierRole();
			if(InsuranceCalls.IsRouted()) {//MA-ROUTE-INS
				InsuranceCalls.Rows<FeeSched>().Update(feeSched,feeSchedOld);
				return;
			}
			Update(feeSched);
		}

		///<summary></summary>
		public static void Update(FeeSched feeSched) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),feeSched);
				return;
			}
			if(InsuranceCalls.IsRouted()) {//MA-ROUTE-INS
				InsuranceCalls.Rows<FeeSched>().Update(feeSched);
				return;
			}
			Crud.FeeSchedCrud.Update(feeSched);
		}

		///<summary>Inserts, updates, or deletes database rows to match supplied list.</summary>
		public static bool Sync(List<FeeSched> listFeeSchedsNew,List<FeeSched> listFeeSchedsOld) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod(),listFeeSchedsNew,listFeeSchedsOld);
			}
			InsuranceCalls.CheckDirect("FeeScheds.Sync");
			//Security.CurUser.UserNum gets set on MT by the DtoProcessor so it matches the user from the client WS.
			return Crud.FeeSchedCrud.Sync(listFeeSchedsNew,listFeeSchedsOld,Security.CurUser.UserNum);
		}

		///<summary>Returns the description of the fee schedule.  Appends (hidden) if the fee schedule has been hidden.</summary>
		public static string GetDescription(long feeSchedNum) {
			Meth.NoCheckMiddleTierRole();
			string feeSchedDesc="";
			FeeSched feeSched=GetFirstOrDefault(x => x.FeeSchedNum==feeSchedNum);
			if(feeSched!=null) {
				feeSchedDesc=feeSched.Description+(feeSched.IsHidden ? " ("+Lans.g("FeeScheds","hidden")+")" : "");
			}
			return feeSchedDesc;
		}

		///<summary>Returns whether the FeeSched is hidden.  Defaults to true if not found.</summary>
		public static bool GetIsHidden(long feeSchedNum) {
			Meth.NoCheckMiddleTierRole();
			FeeSched feeSched=GetFirstOrDefault(x => x.FeeSchedNum==feeSchedNum);
			return (feeSched==null ? true : feeSched.IsHidden);
		}

		///<summary>Returns whether the FeeSched has IsGlobal set to true.  Defaults to false if not found.</summary>
		public static bool IsGlobal(long feeSchedNum) {
			Meth.NoCheckMiddleTierRole();
			FeeSched feeSched=GetFirstOrDefault(x => x.FeeSchedNum==feeSchedNum);
			return (feeSched==null ? false : feeSched.IsGlobal);
		}

		///<summary>Will return null if exact name not found.</summary>
		public static FeeSched GetByExactName(string description){
			Meth.NoCheckMiddleTierRole();
			return GetFirstOrDefault(x => x.Description==description);
		}

		///<summary>Will return null if exact name not found.</summary>
		public static FeeSched GetByExactName(string description,FeeScheduleType feeScheduleType){
			Meth.NoCheckMiddleTierRole();
			return GetFirstOrDefault(x => x.FeeSchedType==feeScheduleType && x.Description==description);
		}

		///<summary>Used to find FeeScheds of a certain type from within a given list.</summary>
		public static List<FeeSched> GetListForType(FeeScheduleType feeScheduleType,bool includeHidden,List<FeeSched> listFeeScheds=null) {
			Meth.NoCheckMiddleTierRole();
			listFeeScheds=listFeeScheds??GetDeepCopy();
			List<FeeSched> listFeeSchedsRet=new List<FeeSched>();
			for(int i=0;i<listFeeScheds.Count;i++) {
				if(!includeHidden && listFeeScheds[i].IsHidden){
					continue;
				}
				if(listFeeScheds[i].FeeSchedType==feeScheduleType){
					listFeeSchedsRet.Add(listFeeScheds[i]);
				}
			}
			return listFeeSchedsRet;
		}

		///<summary>Deletes FeeScheds that are hidden and not attached to any insurance plans.  Returns the number of deleted fee scheds.</summary>
		public static long CleanupAllowedScheds() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetLong(MethodBase.GetCurrentMethod());
			}
			if(InsuranceCalls.IsRouted()) {//MA-ROUTE-INS
				return FeeCalls.CleanUp();
			}
			long countDeleted;
			//Detach allowed FeeSchedules from any hidden InsPlans.
			string command="UPDATE insplan "
				+"SET AllowedFeeSched=0 "
				+"WHERE IsHidden=1";
			Db.NonQ(command);
			//Delete unattached FeeSchedules.
			command="DELETE FROM feesched "
				+"WHERE FeeSchedNum NOT IN (SELECT AllowedFeeSched FROM insplan) "
				+"AND FeeSchedType="+POut.Int((int)FeeScheduleType.OutNetwork);
			countDeleted=Db.NonQ(command);
			//Delete all orphaned fees.
			command="SELECT FeeNum FROM fee "
				+"WHERE FeeSched NOT IN (SELECT FeeSchedNum FROM feesched)";
			List<long> listFeeNums=Db.GetListLong(command);
			Fees.DeleteMany(listFeeNums);
			//The notes of deleted fee schedules go with them.
			FeeSchedNotes.DeleteOrphans();
			return countDeleted;
		}

		///<summary>Hides FeeScheds that are not hidden and not in use by anything. Returns the number of fee scheds that were hidden.</summary>
		public static long HideUnusedScheds() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetLong(MethodBase.GetCurrentMethod());
			}
			if(InsuranceCalls.IsRouted()) {//MA-ROUTE-INS
				return FeeCalls.HideUnused();
			}
			ODEvent.Fire(ODEventType.HideUnusedFeeSchedules,Lans.g("FormFeeScheds","Finding unused fee schedules..."));
			string command= @"SELECT feesched.FeeSchedNum 
				FROM feesched
				WHERE feesched.IsHidden=0
				AND NOT EXISTS (SELECT FeeSched FROM insplan WHERE insplan.FeeSched = feesched.FeeSchedNum)
				AND NOT EXISTS (SELECT FeeSched FROM provider WHERE provider.FeeSched = feesched.FeeSchedNum)
				AND NOT EXISTS (SELECT AllowedFeeSched FROM insplan WHERE insplan.AllowedFeeSched = feesched.FeeSchedNum)
				AND NOT EXISTS (SELECT CopayFeeSched FROM insplan WHERE insplan.CopayFeeSched = feesched.FeeSchedNum)
				AND NOT EXISTS (SELECT ManualFeeSchedNum FROM insplan WHERE insplan.ManualFeeSchedNum = feesched.FeeSchedNum)
				AND NOT EXISTS (SELECT FeeSchedNum FROM discountplan WHERE discountplan.FeeSchedNum = feesched.FeeSchedNum)
				AND NOT EXISTS (SELECT FeeSched FROM patient WHERE patient.FeeSched = feesched.FeeSchedNum)";
			List<long> listFeeSchedNums=Db.GetListLong(command);
			if(listFeeSchedNums.Count==0) {
				return 0;
			}
			ODEvent.Fire(ODEventType.HideUnusedFeeSchedules,Lans.g("FormFeeScheds","Hiding unused fee schedules..."));
			command="UPDATE feesched SET IsHidden=1 WHERE FeeSchedNum IN("+string.Join(",",listFeeSchedNums.Select(x => POut.Long(x)))+")";
			long rowsChanged=Db.NonQ(command);
			return rowsChanged;
		}

		private class FamProc {
			public long GuarNum;
			public List<PatProc> ListPatProcs=new List<PatProc>();
		}

		private class PatProc {
			public long PatNum;
			public int Age;
			public List<Procedure> ListProcs=new List<Procedure>();
		}
	}
}