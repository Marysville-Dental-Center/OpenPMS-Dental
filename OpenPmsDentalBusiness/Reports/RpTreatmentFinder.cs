using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using CodeBase;

namespace OpenPmsDentalBusiness {
	public class RpTreatmentFinder {

		///<summary>Gets the DataTable to display for treatment finder report</summary>
		///<param name="listProviders">Include '0' in the list to get for all providers.</param>
		///<param name="listBilling">Include '0' in the list to get for all billing types.</param>
		///<param name="listClinicNums">Pass in an empty list to get for all clinics.</param>
		public static DataTable GetTreatmentFinderList(bool noIns,bool patsWithAppts,int monthStart,DateTime dateFrom,DateTime dateTo,double aboveAmount,
			List<long> listProviders,List<long> listBilling,string code1,string code2,List<long> listClinicNums,bool isProcsGeneral, bool useTreatingProvider) 
		{
			Meth.NoCheckMiddleTierRole();
			Stopwatch sw=null;
			Stopwatch sTotal=null;
			if(ODBuild.IsDebug()) {
				sw=Stopwatch.StartNew();
				sTotal=Stopwatch.StartNew();
			}
			DataTable table=new DataTable();
			//columns that start with lowercase are altered for display rather than being raw data.
			table.Columns.Add("PatNum");
			table.Columns.Add("LName");
			table.Columns.Add("FName");
			table.Columns.Add("contactMethod");
			table.Columns.Add("address");
			table.Columns.Add("City");
			table.Columns.Add("State");
			table.Columns.Add("Zip");
			table.Columns.Add("annualMaxInd");
			table.Columns.Add("annualMaxFam");
			table.Columns.Add("amountUsedInd");
			table.Columns.Add("amountUsedFam");
			table.Columns.Add("amountPendingInd");
			table.Columns.Add("amountPendingFam");
			table.Columns.Add("amountRemainingInd");
			table.Columns.Add("amountRemainingFam");
			table.Columns.Add("treatmentPlan");
			table.Columns.Add("carrierName");
			table.Columns.Add("clinicAbbr");
			//dictionary with Key=PatNum, Value=AmtPlanned
			Dictionary<long,double> dictAmtPlanned=new Dictionary<long,double>();
			using(DataTable tablePlanned=GetDictAmtPlanned(patsWithAppts,dateFrom,dateTo,listProviders,listBilling,code1,code2,listClinicNums,useTreatingProvider)) {
				if(ODBuild.IsDebug()) {
					sw.Stop();
					Console.WriteLine("Get tablePlanned: "+sw.Elapsed.TotalSeconds.ToStringNetFx()+" sec, Rows: "+tablePlanned.Rows.Count);
					sw=Stopwatch.StartNew();
				}
				if(tablePlanned.Rows.Count==0) {
					return table;
				}
				dictAmtPlanned=tablePlanned.Select().ToDictionary(x => PIn.Long(x["PatNum"].ToString()),x => PIn.Double(x["AmtPlanned"].ToString()));
			}
			string patNumStr=string.Join(",",dictAmtPlanned.Keys.Select(x => POut.Long(x)));
			DateTime renewDate=BenefitLogic.ComputeRenewDate(DateTime.Now,monthStart);
			//dictionary with Key=PatPlanNum, Value=Tuple(AmtPending,AmtUsed)
			Dictionary<long,Tuple<double,double>> dictPatInfo=new Dictionary<long,Tuple<double,double>>();
			Dictionary<long,double> dictAnnualMaxLeast=new Dictionary<long,double>();//Key=PatPlanNum: where another maximum than the lowest has the least left
			using(DataTable tablePat=GetPatInfo(isProcsGeneral,renewDate,patNumStr)) {
				dictPatInfo=tablePat.Select().ToDictionary(x => PIn.Long(x["PatPlanNum"].ToString()),
					x => Tuple.Create(PIn.Double(x["AmtPending"].ToString()),PIn.Double(x["AmtUsed"].ToString())));
				dictAnnualMaxLeast=tablePat.Select("AnnualMax<>''").ToDictionary(x => PIn.Long(x["PatPlanNum"].ToString()),x => PIn.Double(x["AnnualMax"].ToString()));
			}
			if(ODBuild.IsDebug()) {
				sw.Stop();
				Console.WriteLine("Get dictPatInfo: "+sw.Elapsed.TotalSeconds.ToStringNetFx()+" sec, Count: "+dictPatInfo.Count);
				sw=Stopwatch.StartNew();
			}
			//dictionary with Key=InsSubNum, Value=Tuple(AmtPending,AmtUsed)
			Dictionary<long,Tuple<double,double>> dictFamInfo=new Dictionary<long,Tuple<double,double>>();
			using(DataTable tableFam=GetFamInfo(isProcsGeneral,renewDate,patNumStr)) {
				dictFamInfo=tableFam.Select().ToDictionary(x => PIn.Long(x["InsSubNum"].ToString()),
					x => Tuple.Create(PIn.Double(x["AmtPending"].ToString()),PIn.Double(x["AmtUsed"].ToString())));
			}
			if(ODBuild.IsDebug()) {
				sw.Stop();
				Console.WriteLine("Get dictFamInfo: "+sw.Elapsed.TotalSeconds.ToStringNetFx()+" sec, Rows: "+dictFamInfo.Count);
				sw=Stopwatch.StartNew();
			}
			//dictionary with Key=PatPlanNum, Value=Tuple(AnnualMaxInd,AnnualMaxFam)
			Dictionary<long,Tuple<double,double>> dictAnnualMax=new Dictionary<long,Tuple<double,double>>();
			using(DataTable tableAnnualMax=GetAnnualMaxInfo(patNumStr)) {
				dictAnnualMax=tableAnnualMax.Select().ToDictionary(x => PIn.Long(x["PatPlanNum"].ToString()),
					x => Tuple.Create(PIn.Double(x["AnnualMaxInd"].ToString()),PIn.Double(x["AnnualMaxFam"].ToString())));
			}
			if(ODBuild.IsDebug()) {
				sw.Stop();
				Console.WriteLine("Get dictAnnualMax: "+sw.Elapsed.TotalSeconds.ToStringNetFx()+" sec, Rows: "+dictAnnualMax.Count);
				sw=Stopwatch.StartNew();
			}
			using(DataTable rawtable=GetTableRaw(noIns,monthStart,patNumStr)) {
				if(ODBuild.IsDebug()) {
					sw.Stop();
					Console.WriteLine("Get RawTable: "+sw.Elapsed.TotalSeconds.ToStringNetFx()+" sec, Rows: "+rawtable.Rows.Count);
					sw=Stopwatch.StartNew();
				}
				DataRow row;
				foreach(DataRow rawRow in rawtable.Rows) {
					row=table.NewRow();
					long patNum=PIn.Long(rawRow["PatNum"].ToString());
					long patPlanNum=PIn.Long(rawRow["PatPlanNum"].ToString());
					long insSubNum=PIn.Long(rawRow["InsSubNum"].ToString());
					double amtPlanned=dictAmtPlanned.TryGetValue(patNum,out amtPlanned)?amtPlanned:0;
					Tuple<double,double> tuplePatInfo=dictPatInfo.TryGetValue(patPlanNum,out tuplePatInfo)?tuplePatInfo:Tuple.Create(0d,0d);
					double patAmtPending=tuplePatInfo.Item1;
					double patAmtUsed=tuplePatInfo.Item2;
					Tuple<double,double> tupleFamInfo=dictFamInfo.TryGetValue(insSubNum,out tupleFamInfo)?tupleFamInfo:Tuple.Create(0d,0d);
					double famAmtPending=tupleFamInfo.Item1;
					double famAmtUsed=tupleFamInfo.Item2;
					Tuple<double,double> tupleAnnualMax=dictAnnualMax.TryGetValue(patPlanNum,out tupleAnnualMax)?tupleAnnualMax:Tuple.Create(-1d,-1d);
					double patAnnualMax=dictAnnualMaxLeast.TryGetValue(patPlanNum,out double annualMaxLeast) ? annualMaxLeast : tupleAnnualMax.Item1;
					double famAnnualMax=tupleAnnualMax.Item2;
					if(aboveAmount>0) {
						if(dictAnnualMax.ContainsKey(patPlanNum)
							&& ((patAnnualMax!=-1 && patAnnualMax-patAmtUsed-patAmtPending<=aboveAmount) || (famAnnualMax!=-1 && famAnnualMax-famAmtUsed-famAmtPending<=aboveAmount)))
						{
							continue;
						}
					}
					row["PatNum"]=patNum;
					row["LName"]=rawRow["LName"].ToString();
					row["FName"]=rawRow["FName"].ToString();
					row["contactMethod"]=GetContactText(PIn.Enum<ContactMethod>(rawRow["PreferRecallMethod"].ToString()),rawRow["HmPhone"].ToString(),rawRow["WkPhone"].ToString(),
						rawRow["WirelessPhone"].ToString(),rawRow["Email"].ToString());
					row["address"]=rawRow["Address"].ToString()+(string.IsNullOrEmpty(rawRow["Address2"].ToString())?"":("\r\n"+rawRow["Address2"].ToString()));
					row["City"]=rawRow["City"].ToString();
					row["State"]=rawRow["State"].ToString();
					row["Zip"]=rawRow["Zip"].ToString();
					row["annualMaxInd"]=patAnnualMax==-1 ? "" : patAnnualMax.ToStringNetFx("N");//-1: no such maximum is entered, so nothing can remain of it either
					row["annualMaxFam"]=famAnnualMax==-1 ? "" : famAnnualMax.ToStringNetFx("N");
					row["amountUsedInd"]=patAmtUsed.ToStringNetFx("N");
					row["amountUsedFam"]=famAmtUsed.ToStringNetFx("N");
					row["amountPendingInd"]=patAmtPending.ToStringNetFx("N");
					row["amountPendingFam"]=famAmtPending.ToStringNetFx("N");
					row["amountRemainingInd"]=patAnnualMax==-1 ? "" : (patAnnualMax-patAmtUsed-patAmtPending).ToStringNetFx("N");
					row["amountRemainingFam"]=famAnnualMax==-1 ? "" : (famAnnualMax-famAmtUsed-famAmtPending).ToStringNetFx("N");
					row["treatmentPlan"]=amtPlanned.ToStringNetFx("N");
					row["carrierName"]=rawRow["carrierName"].ToString();
					if(PrefC.HasClinicsEnabled) {
						row["clinicAbbr"]=rawRow["clinicAbbr"].ToString();
					}
					table.Rows.Add(row);
				}
			}
			if(ODBuild.IsDebug()) {
				sw.Stop();
				sTotal.Stop();
				Console.WriteLine("Finished Filling DataTable: {0}\r\n\tTotal time: {1}\r\n\tRows: {2}",
					(sw.Elapsed.Minutes>0?(sw.Elapsed.Minutes+" min "):"")+(sw.Elapsed.TotalSeconds-sw.Elapsed.Minutes*60).ToStringNetFx()+" sec",
					(sTotal.Elapsed.Minutes>0?(sTotal.Elapsed.Minutes+" min "):"")+(sTotal.Elapsed.TotalSeconds-sTotal.Elapsed.Minutes*60).ToStringNetFx()+" sec",
					table.Rows.Count);
			}
			return table;
		}

		///<summary>How the patient wants to be reached: "Hm:555-0100", an e-mail address, or the method's name.</summary>
		public static string GetContactText(ContactMethod contactMethod,string hmPhone,string wkPhone,string wirelessPhone,string email) {
			Meth.NoCheckMiddleTierRole();
			switch(contactMethod) {
				case ContactMethod.None:
					if(PrefC.GetBool(PrefName.RecallUseEmailIfHasEmailAddress) && !string.IsNullOrEmpty(email)) {
						return email;
					}
					return Lans.g("FormRecallList","Hm:")+hmPhone;
				case ContactMethod.HmPhone:
					return Lans.g("FormRecallList","Hm:")+hmPhone;
				case ContactMethod.WkPhone:
					return Lans.g("FormRecallList","Wk:")+wkPhone;
				case ContactMethod.WirelessPh:
					return Lans.g("FormRecallList","Cell:")+wirelessPhone;
				case ContactMethod.Email:
					return email;
				case ContactMethod.Mail:
				case ContactMethod.DoNotCall:
				case ContactMethod.SeeNotes:
					return Lans.g("enumContactMethod",contactMethod.ToString());
				default:
					return "";
			}
		}

		public static DataTable GetDictAmtPlanned(bool patsWithAppts,DateTime dateFrom,DateTime dateTo,List<long> listProvNums,List<long> listBillTypes,
			string code1,string code2,List<long> listClinicNums,bool useTreatingProvider)
		{
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetTable(MethodBase.GetCurrentMethod(),patsWithAppts,dateFrom,dateTo,listProvNums,listBillTypes,code1,code2,listClinicNums,useTreatingProvider);
			}
			string command=$@"SELECT procedurelog.PatNum,SUM(procedurelog.ProcFee*(procedurelog.UnitQty+procedurelog.BaseUnits)) AmtPlanned
				FROM procedurelog
				INNER JOIN patient ON patient.PatNum=procedurelog.PatNum{(string.IsNullOrEmpty(code1)?"":$@"
				INNER JOIN procedurecode ON procedurecode.CodeNum=procedurelog.CodeNum")}
				WHERE procedurelog.ProcStatus={(int)ProcStat.TP}
				AND patient.PatStatus={POut.Int((int)PatientStatus.Patient)}{(string.IsNullOrEmpty(code1)?"":$@"
				AND procedurecode.ProcCode>='{POut.String(code1)}'
				AND procedurecode.ProcCode<='{POut.String(code2)}'")}
				{(dateFrom.Year<=1880?"":$@"AND procedurelog.DateTP>={POut.DateT(dateFrom)}")}
				{((dateTo.Year<=1880 || dateFrom>dateTo)?"":$@"AND procedurelog.DateTP<={POut.DateT(dateTo)}")}
				{(listProvNums.IsNullOrEmpty() || listProvNums.Contains(0)?"":$@"
				AND {(useTreatingProvider?"procedurelog.ProvNum":"patient.PriProv")} IN ({string.Join(",",listProvNums)})")}{(listBillTypes.IsNullOrEmpty() || listBillTypes.Contains(0)?"":$@"
				AND patient.BillingType IN ({string.Join(",",listBillTypes)})")}{(PrefC.HasClinicsEnabled?Clinics.GetAndInClinics("patient.ClinicNum",listClinicNums):"")}{(patsWithAppts?"":$@"
				AND procedurelog.PatNum NOT IN (
					SELECT PatNum FROM appointment
					WHERE appointment.AptStatus={POut.Int((int)ApptStatus.Scheduled)}
					AND appointment.AptDateTime>={DbHelper.Curdate()})")}
				GROUP BY procedurelog.PatNum
				HAVING AmtPlanned>0
				ORDER BY NULL";//Removes filesort reference from query explain
			return Db.GetTable(command);
		}

		///<summary>What insurance paid, and what is pending, for each insurance plan of a patient. It is known that patNumStr is not empty.</summary>
		public static DataTable GetPatInfo(bool isProcsGeneral,DateTime renewDate,string patNumStr) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetTable(MethodBase.GetCurrentMethod(),isProcsGeneral,renewDate,patNumStr);
			}
			return SumCoverage("PatPlanNum",isProcsGeneral,renewDate,$"claimproc.PatNum IN ({patNumStr})",patNumStr);
		}

		///<summary>What each subscriber's insurance paid, and what is pending, for the whole family: also for those of it who are not in patNumStr. It is known that patNumStr is
		///not empty.</summary>
		public static DataTable GetFamInfo(bool isProcsGeneral,DateTime renewDate,string patNumStr) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetTable(MethodBase.GetCurrentMethod(),isProcsGeneral,renewDate,patNumStr);
			}
			return SumCoverage("InsSubNum",isProcsGeneral,renewDate,$"claimproc.InsSubNum IN ({GetSubsStr(patNumStr)})",patNumStr);
		}

		///<summary>The subscribers' insurance of the patients, for IN (...).</summary>
		private static string GetSubsStr(string patNumStr) {
			Meth.NoCheckMiddleTierRole();
			return $"SELECT patplan.InsSubNum FROM patplan WHERE patplan.PatNum IN ({patNumStr})";
		}

		///<summary>Sums by columnKey, PatPlanNum or InsSubNum. What the annual maximum is not for, such as what has a limit of its own, is not taken from it, by the rule of the Treatment Plan
		///(Benefits.IsOfAnnualMax); with isProcsGeneral everything is. condition: whose claimprocs. AnnualMax: only where GetAnnualMaxInfo's is not the person's maximum with the least left.</summary>
		private static DataTable SumCoverage(string columnKey,bool isProcsGeneral,DateTime renewDate,string condition,string patNumStr) {
			Meth.NoCheckMiddleTierRole();
			//A row for each code, as the limits go by codes. Somebody of the family who has the plan no longer still counts for the family.
			string command=$@"SELECT {(columnKey=="PatPlanNum" ? "patplan.PatPlanNum" : "COALESCE(MIN(patplan.PatPlanNum),0) PatPlanNum")},
				claimproc.InsSubNum,COALESCE(inssub.PlanNum,0) PlanNum,COALESCE(procedurecode.ProcCode,'') ProcCode,
				SUM(CASE WHEN claimproc.Status={POut.Enum(ClaimProcStatus.NotReceived)} AND claimproc.InsPayAmt=0 THEN claimproc.InsPayEst ELSE 0 END) AmtPending,
				SUM(CASE WHEN claimproc.Status!={POut.Enum(ClaimProcStatus.NotReceived)} THEN claimproc.InsPayAmt ELSE 0 END) AmtUsed
				FROM claimproc
				{(columnKey=="PatPlanNum" ? "INNER JOIN patplan" : "LEFT JOIN (SELECT MIN(PatPlanNum) PatPlanNum,PatNum,InsSubNum FROM patplan GROUP BY PatNum,InsSubNum) patplan")}
					ON patplan.PatNum=claimproc.PatNum AND patplan.InsSubNum=claimproc.InsSubNum
				LEFT JOIN inssub ON inssub.InsSubNum=claimproc.InsSubNum
				LEFT JOIN procedurelog ON procedurelog.ProcNum=claimproc.ProcNum
				LEFT JOIN procedurecode ON procedurecode.CodeNum=procedurelog.CodeNum
				WHERE claimproc.Status IN ({POut.Enum(ClaimProcStatus.NotReceived)},{POut.Enum(ClaimProcStatus.Received)},{POut.Enum(ClaimProcStatus.Adjustment)},{POut.Enum(ClaimProcStatus.Supplemental)})
				AND claimproc.ProcDate BETWEEN {POut.Date(renewDate)} AND {POut.Date(renewDate.AddYears(1).AddDays(-1))}
				AND {condition}
				GROUP BY {(columnKey=="PatPlanNum" ? "patplan.PatPlanNum" : "claimproc.InsSubNum,claimproc.PatNum")},ProcCode
				ORDER BY NULL";//Removes filesort reference from query explain
			PlanLimits planLimits=isProcsGeneral ? null : new PlanLimits(patNumStr);
			Dictionary<long,(double Pending,double Used)> dictSums=new Dictionary<long,(double Pending,double Used)>();
			Dictionary<long,double> dictAnnualMaxLeast=new Dictionary<long,double>();
			using(DataTable tableByCode=Db.GetTable(command)) {
				if(!isProcsGeneral && columnKey=="PatPlanNum") {
					foreach(IGrouping<long,DataRow> grouping in tableByCode.Select().GroupBy(x => PIn.Long(x["PatPlanNum"].ToString()))) {
						long planNum=PIn.Long(grouping.First()["PlanNum"].ToString());
						if(planLimits.SetLeastLeft(planNum,grouping.Key,grouping.Select(x => (x["ProcCode"].ToString(),PIn.Double(x["AmtPending"].ToString())+PIn.Double(x["AmtUsed"].ToString()))).ToList())) {
							dictAnnualMaxLeast[grouping.Key]=planLimits.GetAnnualMax(planNum,grouping.Key,isFam:false);
						}
					}
				}
				foreach(DataRow row in tableByCode.Rows) {
					if(!isProcsGeneral
						&& !planLimits.IsOfAnnualMax(PIn.Long(row["PlanNum"].ToString()),PIn.Long(row["PatPlanNum"].ToString()),row["ProcCode"].ToString(),
							isFamily:columnKey!="PatPlanNum"))
					{
						continue;
					}
					long key=PIn.Long(row[columnKey].ToString());
					dictSums.TryGetValue(key,out (double Pending,double Used) sums);
					dictSums[key]=(sums.Pending+PIn.Double(row["AmtPending"].ToString()),sums.Used+PIn.Double(row["AmtUsed"].ToString()));
				}
			}
			DataTable table=new DataTable();
			table.Columns.Add(columnKey);
			table.Columns.Add("AmtPending");
			table.Columns.Add("AmtUsed");
			table.Columns.Add("AnnualMax");
			foreach(KeyValuePair<long,(double Pending,double Used)> pair in dictSums) {
				table.Rows.Add(POut.Long(pair.Key),POut.Double(pair.Value.Pending),POut.Double(pair.Value.Used),dictAnnualMaxLeast.TryGetValue(pair.Key,out double annualMax) ? POut.Double(annualMax) : "");
			}
			return table;
		}

		///<summary>The annual maximums of each insurance plan of a patient, as the Treatment Plan shows them (Benefits.GetAnnualMaxDisplay); -1 for one that is not entered. A plan
		///with neither has no row. It is known that patNumStr is not empty.</summary>
		public static DataTable GetAnnualMaxInfo(string patNumStr) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetTable(MethodBase.GetCurrentMethod(),patNumStr);
			}
			PlanLimits planLimits=new PlanLimits(patNumStr);
			DataTable table=new DataTable();
			table.Columns.Add("PatPlanNum");
			table.Columns.Add("AnnualMaxInd");
			table.Columns.Add("AnnualMaxFam");
			string command=$@"SELECT patplan.PatPlanNum,inssub.PlanNum
				FROM patplan
				INNER JOIN inssub ON inssub.InsSubNum=patplan.InsSubNum
				WHERE patplan.PatNum IN ({patNumStr})";
			using(DataTable tablePatPlans=Db.GetTable(command)) {
				foreach(DataRow row in tablePatPlans.Rows) {
					long patPlanNum=PIn.Long(row["PatPlanNum"].ToString());
					long planNum=PIn.Long(row["PlanNum"].ToString());
					double annualMaxInd=planLimits.GetAnnualMax(planNum,patPlanNum,isFam:false);
					double annualMaxFam=planLimits.GetAnnualMax(planNum,patPlanNum,isFam:true);
					if(annualMaxInd!=-1 || annualMaxFam!=-1) {
						table.Rows.Add(POut.Long(patPlanNum),POut.Double(annualMaxInd),POut.Double(annualMaxFam));
					}
				}
			}
			return table;
		}

		///<summary>The limits in the benefits of the plans, and of single patients, read once for all of the list. What they mean is asked of Benefits, where the Treatment Plan and
		///the Account ask it too, so that the three show the same.</summary>
		private class PlanLimits {
			private readonly Dictionary<long,List<Benefit>> _dictByPlan;
			private readonly Dictionary<long,List<Benefit>> _dictByPatPlan;
			private readonly Dictionary<long,List<Benefit>> _dictLeastLeft=new Dictionary<long,List<Benefit>>();
			private readonly Dictionary<(long PlanNum,long PatPlanNum,string ProcCode,bool IsFamily),bool> _dictAnswers=new Dictionary<(long PlanNum,long PatPlanNum,string ProcCode,bool IsFamily),bool>();

			///<summary>For the patients of patNumStr and everybody else with the same subscribers' insurance.</summary>
			public PlanLimits(string patNumStr) {
				string whereLimit=$@"AND benefit.BenefitType={POut.Enum(InsBenefitType.Limitations)}
					AND benefit.QuantityQualifier={POut.Enum(BenefitQuantity.None)}";
				_dictByPlan=BenefitYearlyMaxes.Fill(Crud.BenefitCrud.SelectMany($@"SELECT benefit.* FROM benefit
					WHERE benefit.PlanNum!=0 AND benefit.PlanNum IN (SELECT inssub.PlanNum FROM inssub WHERE inssub.InsSubNum IN ({GetSubsStr(patNumStr)})) {whereLimit}"))
					.GroupBy(x => x.PlanNum).ToDictionary(x => x.Key,x => x.ToList());
				_dictByPatPlan=BenefitYearlyMaxes.Fill(Crud.BenefitCrud.SelectMany($@"SELECT benefit.* FROM benefit
					WHERE benefit.PatPlanNum!=0 AND benefit.PatPlanNum IN (SELECT pp.PatPlanNum FROM patplan pp WHERE pp.InsSubNum IN ({GetSubsStr(patNumStr)})) {whereLimit}"))
					.GroupBy(x => x.PatPlanNum).ToDictionary(x => x.Key,x => x.ToList());
			}

			///<summary>Of two annual maximums of the person, the one with less left counts from now on (Benefits.GetBenefitsWithLeastLeft). False when that is the lower one, as without payments.</summary>
			public bool SetLeastLeft(long planNum,long patPlanNum,List<(string ProcCode,double Amount)> listTaken) {
				List<Benefit> listBenefits=GetBenefits(planNum,patPlanNum);
				List<Benefit> listBenefitsLeast=Benefits.GetBenefitsWithLeastLeft(listBenefits,planNum,patPlanNum,
					listBenefitsOne => listTaken.Where(x => Benefits.IsOfAnnualMax(listBenefitsOne,planNum,patPlanNum,x.ProcCode)).Sum(x => x.Amount));
				if(ReferenceEquals(listBenefitsLeast,listBenefits)) {
					return false;
				}
				_dictLeastLeft[patPlanNum]=listBenefitsLeast;
				return true;
			}

			private List<Benefit> GetBenefits(long planNum,long patPlanNum) {
				if(_dictLeastLeft.TryGetValue(patPlanNum,out List<Benefit> listBenefitsLeast)) {
					return listBenefitsLeast;
				}
				List<Benefit> listBenefits=new List<Benefit>();
				if(_dictByPlan.TryGetValue(planNum,out List<Benefit> listOfPlan)) {
					listBenefits.AddRange(listOfPlan);
				}
				if(_dictByPatPlan.TryGetValue(patPlanNum,out List<Benefit> listOfPatPlan)) {
					listBenefits.AddRange(listOfPatPlan);
				}
				return listBenefits;
			}

			public double GetAnnualMax(long planNum,long patPlanNum,bool isFam) {
				return Benefits.GetAnnualMaxDisplay(GetBenefits(planNum,patPlanNum),planNum,patPlanNum,isFam);
			}

			public bool IsOfAnnualMax(long planNum,long patPlanNum,string procCode,bool isFamily) {
				long patPlanNumKey=_dictByPatPlan.ContainsKey(patPlanNum) || _dictLeastLeft.ContainsKey(patPlanNum) ? patPlanNum : 0;//without benefits of their own the answer is the plan's
				if(!_dictAnswers.TryGetValue((planNum,patPlanNumKey,procCode,isFamily),out bool isOfAnnualMax)) {
					isOfAnnualMax=Benefits.IsOfAnnualMax(GetBenefits(planNum,patPlanNum),planNum,patPlanNum,procCode,isFamily);
					_dictAnswers.Add((planNum,patPlanNumKey,procCode,isFamily),isOfAnnualMax);
				}
				return isOfAnnualMax;
			}
		}

		///<summary>It is known that patNumStr is not empty</summary>
		public static DataTable GetTableRaw(bool noIns,int monthStart,string patNumStr) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetTable(MethodBase.GetCurrentMethod(),noIns,monthStart,patNumStr);
			}
			string command=$@"SELECT patient.PatNum,patient.LName,patient.FName,patient.Email,patient.HmPhone,patient.WirelessPhone,patient.WkPhone,
				patient.PreferRecallMethod,patient.Address,patient.Address2,patient.City,patient.State,patient.Zip,patient.PriProv,patient.BillingType,
				patplan.PatPlanNum,inssub.InsSubNum,inssub.PlanNum,COALESCE(carrier.CarrierName,'') carrierName,COALESCE(clinic.Abbr,'Unassigned') clinicAbbr
				FROM patient
				LEFT JOIN patplan ON patient.PatNum=patplan.PatNum
				LEFT JOIN inssub ON patplan.InsSubNum=inssub.InsSubNum
				LEFT JOIN insplan ON insplan.PlanNum=inssub.PlanNum
				LEFT JOIN carrier ON insplan.CarrierNum=carrier.CarrierNum
				LEFT JOIN clinic ON clinic.ClinicNum=patient.ClinicNum
				WHERE patient.PatStatus={POut.Int((int)PatientStatus.Patient)}
				AND patient.PatNum IN ({patNumStr}){(noIns?"":$@"
				AND patplan.Ordinal=1 AND insplan.MonthRenew={POut.Int(monthStart)}")}";
			return Db.GetTable(command);
		}

	}
}
