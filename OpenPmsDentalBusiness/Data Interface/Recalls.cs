using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Xml;
using CodeBase;
using DataConnectionBase;
using OpenPmsDentalBusiness.WebTypes.WebSched.TimeSlot;
using OpenPmsDentalBusiness.Api.PatientsArea;

namespace OpenPmsDentalBusiness {

	///<summary></summary>
	public class Recalls {
		///<summary>More than one prophy or perio recall, of which a patient should have only one: the dates go wrong otherwise.</summary>
		public static bool HasSeveralSpecial(List<Recall> listRecalls) {
			return listRecalls.Count(x => x.RecallTypeNum==RecallTypes.ProphyType || x.RecallTypeNum==RecallTypes.PerioType)>1;
		}

		#region Test Variables
		///<summary>Should only be used for testing. Set to true to run all the actions of Web Sched Recall synchronously.</summary>
		public static bool RunWebSchedSynchronously;
		#endregion

		#region Get Methods
		///<summary>Returns a list of PatNums of patients with conflicting Recall type.
		///A conflicting recall type is when a patient is scheduled for a perio recall but their recall type is set to prophy and vice versa.
		///Only checks for Prophy and Perio recall types.</summary>
		public static List<long> GetConflictingPatNums(List<long> listPatNums) {
			Meth.NoCheckMiddleTierRole();
			List<long> retVal=new List<long>();
			Dictionary<long,List<Procedure>> dictProcsOnFutureApts=new Dictionary<long, List<Procedure>>();
			List<RecallType> listRecallTypePractice=RecallTypes.GetActive().FindAll(x => RecallTypes.IsSpecialRecallType(x.RecallTypeNum));
			List<ProcedureCode> listRecallProcsPractice=ProcedureCodes.GetFromCommaDelimitedList(
				string.Join(",",listRecallTypePractice.Select(x=>x.Procedures).ToList().Union(RecallTypes.GetProcs(RecallTypes.ChildProphyType))));
			//List of practice recall TP procedures on future scheduled appointments for the listPatNums.
			List<Procedure> listProcsOnFutureApts=Procedures.GetProcsAttachedToFutureAppt(listPatNums,
				listRecallProcsPractice.Select(x => x.CodeNum).ToList());
			//Dictionary of PatNums and List of Procedures.
			dictProcsOnFutureApts=listProcsOnFutureApts.GroupBy(x => x.PatNum)
				.ToDictionary(x => x.Key,x => x.ToList());
			//Check for conflicting recall types
			//A conflicting recall type is when a patient is scheduled for a perio recall procedure but their recall type is set to prophy and vice versa.
			//Only Checks for Prophy and Perio recall types.
			List<Recall> listRecalls=Recalls.GetList(listPatNums);
			List<Patient> listPats=Patients.GetMultPats(listProcsOnFutureApts.Select(x=>x.PatNum).ToList()).ToList();
			foreach(KeyValuePair<long,List<Procedure>> pat in dictProcsOnFutureApts) {
				List<ProcedureCode> listOppositeRecallProcs=new List<ProcedureCode>();
				List<Recall> listRecallPat=listRecalls.FindAll(x => x.PatNum==pat.Key);
				Patient patCur=listPats.FirstOrDefault(x=>x.PatNum==pat.Key);
				if(listRecallPat.Count==0 || patCur==null) {
					continue;
				}
				if(listRecallPat.Select(x => x.RecallTypeNum).ToList().Contains(RecallTypes.ProphyType)) {
					//Patient has Prophy recall type set. Get procs for Perio recall type.
					listOppositeRecallProcs=ProcedureCodes.GetFromCommaDelimitedList(
						string.Join(",",RecallTypes.GetProcs(RecallTypes.PerioType)));
				}
				else {
					//Patient has Perio recall type set. Get procs for Prophy recall type.
					if(Recalls.IsChildRecall(patCur,pat.Value.Select(x=>x.ProcDate).ToList().Max())) {
						//Patients a child, check only ChildProphyType procedures.
						listOppositeRecallProcs=ProcedureCodes.GetFromCommaDelimitedList(string.Join(",",RecallTypes.GetProcs(RecallTypes.ChildProphyType)));
					}
					else {
						listOppositeRecallProcs=ProcedureCodes.GetFromCommaDelimitedList(string.Join(",",RecallTypes.GetProcs(RecallTypes.ProphyType)));
					}
				}
				List<long> listCodeNumsOppositeRecallType=listOppositeRecallProcs.Select(x=>x.CodeNum).ToList();
				List<long> listCodeNumsOnFutureApt=pat.Value.Select(x=>x.CodeNum).ToList();
				//Recall confliction exists when the patient's future scheduled TP procedures contain all of the procedures of the conflicting recall type.
				//LB7: a type without procedures is on no appointment.
				if(listCodeNumsOppositeRecallType.Count>0 && listCodeNumsOppositeRecallType.All(x => listCodeNumsOnFutureApt.Contains(x))) {
					//PatNum has conflicting recall type. 
					retVal.Add(pat.Key);
				}
			}
			return retVal;
		}
		#endregion

		///<summary>Gets all recalls for the supplied patients, usually a family or single pat.  Result might have a length of zero.  
		///Each recall will also have the DateScheduled filled by pulling that info from other tables.</summary>
		public static List<Recall> GetList(List<long> listPatNums) {
			if(listPatNums==null || listPatNums.Count<=0) {
				return new List<Recall>();
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Recall>>(MethodBase.GetCurrentMethod(),listPatNums);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Recalls)) {//PLAIN-READS
				List<long> listKeys=listPatNums.Where(x => x>0).Distinct().ToList();
				return listKeys.Count==0 ? new List<Recall>() : Api.Rows.ApiRows.List(new Api.Rows.RecallFilter { PatNums=listKeys });
			}
			string command="SELECT * FROM recall WHERE recall.PatNum IN ("+string.Join(",",listPatNums)+")";
			return Crud.RecallCrud.SelectMany(command);
		}

		public static List<Recall> GetList(long patNum) {
			Meth.NoCheckMiddleTierRole();
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Recalls)) {
				return Api.ApiRecalls.GetForPat(patNum);
			}
			List<long> patNums=new List<long>();
			patNums.Add(patNum);
			return GetList(patNums);
		}

		/// <summary></summary>
		public static List<Recall> GetList(List<Patient> patients){
			Meth.NoCheckMiddleTierRole();
			List<long> patNums=new List<long>();
			for(int i=0;i<patients.Count;i++){
				patNums.Add(patients[i].PatNum);
			}
			return GetList(patNums);
		}

		///<summary>Gets a list of recalls from the datbase. Used for API.</summary>
		public static List<Recall> GetRecallsForApi(int limit,int offset,long patNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Recall>>(MethodBase.GetCurrentMethod(),limit,offset,patNum);
			}
			string command="SELECT * FROM recall ";
			if(patNum>0) {
				command+="WHERE recall.PatNum="+POut.Long(patNum)+" ";
			}
			command+="ORDER BY recallnum "//Ensure order for limit and offset.
				+"LIMIT "+POut.Int(offset)+", "+POut.Int(limit);
			return Crud.RecallCrud.SelectMany(command);
		}

		public static Recall GetRecall(long recallNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<Recall>(MethodBase.GetCurrentMethod(),recallNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Recalls)) {//PLAIN-READS
				return recallNum<=0 ? null : Api.Rows.ApiRows.Get<Recall>(recallNum);
			}
			return Crud.RecallCrud.SelectOne(recallNum);
		}

		///<summary>Gets a list of recalls that are past due for the patients passed in. A recall is considered past due if the the DateDue is before 
		///today and the DateScheduled is blank.</summary>
		public static List<Recall> GetPastDueForPats(DateTime dateStart,List<long> listPatNums) {
			if(listPatNums==null || listPatNums.Count<=0) {
				return new List<Recall>();
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Recall>>(MethodBase.GetCurrentMethod(),dateStart,listPatNums);
			}
			DateTime dateMin=new DateTime(1880,1,1);
			string command="SELECT * FROM recall "+
				"WHERE PatNum IN ("+string.Join(",",listPatNums)+") "+
				"AND DateDue<"+POut.Date(DateTime.Today)+" "+
				"AND DateDue>"+POut.Date(dateMin)+" "+
				$"AND (DateScheduled>{POut.DateT(dateStart)} OR DateScheduled<{POut.Date(dateMin)})";
			return Crud.RecallCrud.SelectMany(command);
		}

		///<summary>Will return a recall or null. Pass in a list of recalls for the patient to save a database call.</summary>
		public static Recall GetRecallProphyOrPerio(long patNum,bool excludeScheduled=false,List<Recall> listRecalls=null) {
			Meth.NoCheckMiddleTierRole();
			listRecalls=listRecalls??GetList(patNum);
			return listRecalls.Where(x => x.PatNum==patNum)
				.Where(x => x.RecallTypeNum.In(RecallTypes.ProphyType,RecallTypes.PerioType))
				.Where(x => excludeScheduled ? x.DateScheduled.Year < 1880 : true)
				.FirstOrDefault();
		}

		///<summary>Will return true if perio or prophy is scheduled. Pass in a list of recalls for the patient to save a database call.</summary>
		public static bool HasProphyOrPerioScheduled(long patNum,List<Recall> listRecalls=null) {
			Meth.NoCheckMiddleTierRole();
			listRecalls=listRecalls??GetList(patNum);
			return listRecalls.Any(x => x.PatNum==patNum 
				&& x.RecallTypeNum.In(RecallTypes.ProphyType,RecallTypes.PerioType) 
				&& x.DateScheduled.Year > 1880);
		}

		///<summary>Returns true if recall passed in is either a Perio or Prophy type.</summary>
		public static bool IsRecallProphyOrPerio(Recall recall) {
			Meth.NoCheckMiddleTierRole();
			if(recall==null) {
				return false;
			}
			return recall.RecallTypeNum.In(RecallTypes.ProphyType,RecallTypes.PerioType);
		}

		///<summary>Returns the recall time pattern for the patient and the specific recall passed in.
		///Loops through all recalls passed in and adds any due recall procedures to the time pattern if recallCur is a special recall type.
		///Set listRecalls to a list of all potential recalls for this patient that MIGHT need to be automatically scheduled for this current appointment.
		///Also, this method will manipulate listProcStrs if any additional procedures are added.</summary>
		public static string GetRecallTimePattern(Recall recallCur,List<Recall> listRecalls,Patient patCur,List<string> listProcStrs) {
			Meth.NoCheckMiddleTierRole();//Also, listProcStrs is used like an "out" or "ref" parameter.
			List<RecallType> listRecallTypes=RecallTypes.GetDeepCopy();
			string recallPattern=RecallTypes.GetTimePattern(recallCur.RecallTypeNum);
			if(recallCur.TimePatternOverride!="") {
				recallPattern=recallCur.TimePatternOverride;
			}
			if(RecallTypes.IsSpecialRecallType(recallCur.RecallTypeNum) && IsChildRecall(patCur,recallCur.DateDue)) {
				//Loop through all recall types for a set up ChildProphyType.
				//If the office has a ChildProphyType set up, we will treat all
				//ChildProphyType and ProphyTypes for children as though they were a ChildProphyType
				for(int i=0;i<listRecallTypes.Count;i++) {
					if(listRecallTypes[i].RecallTypeNum==RecallTypes.ChildProphyType 
						&& (recallCur.RecallTypeNum == RecallTypes.ChildProphyType || recallCur.RecallTypeNum == RecallTypes.ProphyType)) 
					{
						List<string> childprocs=RecallTypes.GetProcs(listRecallTypes[i].RecallTypeNum);
						if(childprocs.Count>0) {
							listProcStrs.Clear();
							listProcStrs.AddRange(childprocs);//overrides adult procs.
						}
						string childpattern=RecallTypes.GetTimePattern(listRecallTypes[i].RecallTypeNum);
						if(childpattern!="" && recallCur.TimePatternOverride=="") {
							recallPattern=childpattern;//overrides adult pattern.
						}
					}
				}
			}
			List<string> listProcPatterns=new List<string>() { recallPattern };
			//Add films------------------------------------------------------------------------------------------------------
			if(RecallTypes.IsSpecialRecallType(recallCur.RecallTypeNum)) {//if this is a prophy or perio
				for(int i=0;i<listRecalls.Count;i++) {
					if(recallCur.RecallNum==listRecalls[i].RecallNum) {
						continue;//already handled.
					}
					if(listRecalls[i].IsDisabled) {
						continue;
					}
					if(listRecalls[i].DateDue.Year<1880) {
						continue;
					}
					if(listRecalls[i].DateDue>recallCur.DateDue//if film due date is after prophy due date
						&& listRecalls[i].DateDue>DateTime.Today)//and not overdue
					{
						continue;
					}
					//There is now a flag that users can set on their recall types that dictates if this recall type should be added to this special recall.
					RecallType recallType=listRecallTypes.FirstOrDefault(x => x.RecallTypeNum==listRecalls[i].RecallTypeNum);
					if(recallType==null || !recallType.AppendToSpecial) {
						continue;//Recall type not found or the off has flagged this "manual" recall type to NOT be automatically appended to special recalls.
					}
					listProcStrs.AddRange(RecallTypes.GetProcs(listRecalls[i].RecallTypeNum));
					if(listRecalls[i].TimePatternOverride=="") {
						listProcPatterns.Add(RecallTypes.GetTimePattern(listRecalls[i].RecallTypeNum));
					}
					else {
						listProcPatterns.Add(listRecalls[i].TimePatternOverride);
					}
				}
			}
			return Appointments.GetApptTimePatternFromProcPatterns(listProcPatterns);
		}

		///<summary> Checks the patient's birth date in regards to the age they will be when the recall is due. 
		///E.g. if pt's 12th birthday falls after recall date.</summary>
		public static bool IsChildRecall(Patient patCur,DateTime recallDue) {
			return (OpenPmsDentalBusiness.Api.PatientsArea.PatientRows.WithHiddenValues(patCur,OpenPmsDentalBusiness.Api.PatientsArea.HiddenValuesFor.AgeOnADay).Birthdate.AddYears(PrefC.GetInt(PrefName.RecallAgeAdult)) > ((recallDue>DateTime.Today) ? recallDue : DateTime.Today));
		}

		public static List<Recall> GetChangedSince(DateTime changedSince) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Recall>>(MethodBase.GetCurrentMethod(),changedSince);
			} 
			string command="SELECT * FROM recall WHERE DateTStamp > "+POut.DateT(changedSince);
			return Crud.RecallCrud.SelectMany(command);
		}

		///<summary>Used by FromRecallList, FormASAP, AutoComm, and ODAPI to get list of patients with outstanding recalls.
		///Leave provNum or siteNum = 0 in order to avoid filtering on those columns.
		///If provNum > 0 then looks for both provider match in either PriProv or SecProv.
		///An empty listClinicNums will get all clinics (Clinics.GetClinicNumsLimit). 
		///codeRangeStart and codeRangeEnd will only be used if isAsap=true.</summary>
		public static DataTable GetRecallList(
			DateTime fromDate,DateTime toDate,bool groupByFamilies,long provNum,List<long> listClinicNums,long siteNum,
			RecallListSort sortBy,RecallListShowNumberReminders showReminders,long maxReminders,bool isAsap=false,string codeRangeStart="",string codeRangeEnd="",
			bool doShowReminded=false,List<RecallType> listRecallTypes=null,bool isForWebSched=false) 
		{
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetTable(MethodBase.GetCurrentMethod(),fromDate,toDate,groupByFamilies,provNum,listClinicNums,siteNum,
					sortBy,showReminders,maxReminders,isAsap,codeRangeStart,codeRangeEnd,doShowReminded,listRecallTypes,isForWebSched);
			}
			#region Logging
			Stopwatch sw=new Stopwatch();
			Stopwatch swTotal=new Stopwatch();
			swTotal.Restart();
			string info=$"Start: {DateTime.Now.ToString(Logger.DATETIME_FORMAT)}\r\n  groupByFamilies={groupByFamilies}\r\n  provNum={provNum}"+
				$"\r\n  provName={Providers.GetAbbr(provNum)}\r\n  clinicNums={string.Join(",",listClinicNums)}\r\n  clinicNames={string.Join(",",listClinicNums.Select(x => Clinics.GetAbbr(x)))}"+
				$"\r\n  siteNum={siteNum}\r\n  sortBy={sortBy}\r\n  showReminders={showReminders}\r\n  isAsap={isAsap}"+
				$"\r\n  fromDate={fromDate.ToString("MM/dd/yy")}\r\n  toDate={toDate.ToString("MM/dd/yy")}";
            string verbose="INFO";
			Action<string,string,int> logQuery=new Action<string,string,int>((queryName,queryCommand,numRows) => {
				sw.Stop();
				info+=$"\r\nQUERY {sw.Elapsed.TotalSeconds.ToStringNetFx("0.00")}s {queryName} {numRows} rows";
				verbose+=$"\r\nQUERY {sw.Elapsed.TotalSeconds.ToStringNetFx("0.00")}s {queryName} {numRows} rows\r\n{queryCommand}";
			});
			Action<string> logOther=new Action<string>((line) => {
				sw.Stop();
				info+=$"\r\nOTHER {sw.Elapsed.TotalSeconds.ToStringNetFx("0.00")}s {line} ";
			});
			#endregion
			string command=
				//Recall.
				"SELECT recall.RecallNum,recall.PatNum,recall.DateDue,recall.DatePrevious,recall.RecallInterval,recall.RecallStatus,recall.Note,"
				+"recall.DisableUntilBalance,recall.DisableUntilDate,recalltype.Description recalltype,recall.Priority,recall.RecallTypeNum, "
				//Patient.
				+"patient.PatNum,patient.LName,patient.FName,patient.Preferred,patient.Birthdate,patient.HmPhone,patient.WkPhone,"
				+"patient.WirelessPhone,patient.Email,patient.ClinicNum,patient.PreferRecallMethod,patient.BillingType,"
				//Guarantor.
				+"patient.Guarantor,patguar.LName guarLName,patguar.FName guarFName,patguar.Email guarEmail,patguar.InsEst,patguar.BalTotal,"
				//Insurance Carrier.
				+"GROUP_CONCAT(carrier.CarrierName ORDER BY patplan.Ordinal,patplan.PatPlanNum SEPARATOR ',\r\n') AS CarrierName ";//LB5: the primary first
			if(isAsap) {
				#region ASAP Query String
				command+=
					"FROM recall "
					+"INNER JOIN patient ON recall.PatNum=patient.PatNum "
					+"INNER JOIN patient patguar ON patient.Guarantor=patguar.PatNum "
					+"INNER JOIN recalltype ON recall.RecallTypeNum=recalltype.RecallTypeNum "
					//The below query lines had to be added because the recall and ASAP grid and query are intertwined but the ASAP grid does not pull carrier data
					+"LEFT JOIN patplan ON patient.PatNum=patplan.PatNum "
					+"LEFT JOIN inssub ON patplan.InsSubNum=inssub.InsSubNum "
					+"LEFT JOIN insplan ON inssub.PlanNum=insplan.PlanNum "
					+"LEFT JOIN carrier ON insplan.CarrierNum=carrier.CarrierNum ";
				if(!string.IsNullOrEmpty(codeRangeStart)) {
					command+="INNER JOIN (SELECT DISTINCT(RecallTypeNum) recallTypeNum FROM recalltrigger "
						+"INNER JOIN procedurecode ON procedurecode.CodeNum=recalltrigger.CodeNum "
						+"WHERE procedurecode.ProcCode BETWEEN '"+POut.String(codeRangeStart)+"' AND '"+POut.String(codeRangeEnd)+"'"
						+") coderange ON coderange.RecallTypeNum=recalltype.RecallTypeNum ";
				}
				command+=
					"WHERE recall.DateDue BETWEEN "+POut.Date(fromDate)+" AND "+POut.Date(toDate)+" "
					+"AND "+DbHelper.Year("recall.DateScheduled")+" < 1880 "
					+"AND recall.IsDisabled=0 "//as the recall list
					+"AND recall.Priority="+POut.Int((int)ApptPriority.ASAP)+" ";
				#endregion
			}
			else {
				#region RECALL Query String
				command+=
					"FROM recall "
					+"INNER JOIN patient ON recall.PatNum=patient.PatNum "
					+"INNER JOIN patient patguar ON patient.Guarantor=patguar.PatNum "
					+"INNER JOIN recalltype ON recall.RecallTypeNum=recalltype.RecallTypeNum "
					+"LEFT JOIN patplan ON patient.PatNum=patplan.PatNum "
					+"LEFT JOIN inssub ON patplan.InsSubNum=inssub.InsSubNum "
					+"LEFT JOIN insplan ON inssub.PlanNum=insplan.PlanNum "
					+"LEFT JOIN carrier ON insplan.CarrierNum=carrier.CarrierNum "
					+"WHERE recall.DateDue BETWEEN "+POut.Date(fromDate)+" AND "+POut.Date(toDate)+" "
					+"AND recall.IsDisabled=0 ";
				List<string> listRecallTypesCur=PrefC.GetString(PrefName.RecallTypesShowingInList).Split(",",StringSplitOptions.RemoveEmptyEntries).ToList();
				if(!listRecallTypes.IsNullOrEmpty()) {
					if(!listRecallTypesCur.IsNullOrEmpty()) {
						listRecallTypesCur=listRecallTypesCur.Intersect(listRecallTypes.Select(x => POut.Long(x.RecallTypeNum))).ToList();
					}
					else {
						listRecallTypesCur=listRecallTypes.Select(x => POut.Long(x.RecallTypeNum)).ToList();
					}
				}
				if(!listRecallTypesCur.IsNullOrEmpty()) {
					command+=$"AND recall.RecallTypeNum IN({string.Join(",",listRecallTypesCur)}) ";
				}
				if(PrefC.GetBool(PrefName.RecallExcludeIfAnyFutureAppt)) {
					command+="AND NOT EXISTS(SELECT * FROM appointment "
						+"WHERE appointment.PatNum=recall.PatNum "
						+"AND appointment.AptDateTime>"+DbHelper.Curdate()+" "//early this morning
						+"AND appointment.AptStatus="+POut.Int((int)ApptStatus.Scheduled)+") ";
				}
				else {
					command+="AND "+DbHelper.IsDateEmpty("recall.DateScheduled")+" "; //Only show rows where no future recall appointment.
				}
				#endregion
			}
			#region Patient Filter
			command+="AND patient.PatStatus="+POut.Int((int)PatientStatus.Patient)+" ";
			if(provNum>0) {
				command+="AND (patient.PriProv="+POut.Long(provNum)+" OR patient.SecProv="+POut.Long(provNum)+") ";
			}
			command+=Clinics.GetAndInClinics("patient.ClinicNum",listClinicNums);
			if(siteNum>0) {
				command+="AND patient.SiteNum="+POut.Long(siteNum)+" ";
			}
			command+="GROUP BY recall.RecallNum";
			#endregion
			DataTable table=MakeRecallListTable();
			List<DataRow> rows=new List<DataRow>();
			#region Run Queries and Create Dictionaries
			#region Recall query
			sw.Restart();
			DataTable rawRecallTable=Db.GetTable(command);
			logQuery("recallTable",command,rawRecallTable.Rows.Count);
			#endregion Recall query
			if(rawRecallTable.Rows.Count<1) {
				return table;//No recalls, no need to proceed any further.
			}
			//Sort recalls into dictionary of PatNum to List<DataRow>, one DataRow for each recall. 
			//Excludes recalls that are disabled.
			sw.Restart();
			Dictionary<long,List<DataRow>> dictRecallRows=rawRecallTable.Rows.OfType<DataRow>()
				.GroupBy(x => PIn.Long(x["PatNum"].ToString()))
				//Multiple recalls per patient.
				.ToDictionary(x => x.Key,x => x.ToList());
			logOther($"dictRecallRows {dictRecallRows.Count} rows");
			//Create dict of PatNum to DataRow continaing pat/guarantor data, one row per patnum.
			sw.Restart();
			Dictionary<long,DataRow> dictPatientRows=rawRecallTable.Rows.OfType<DataRow>()
				.GroupBy(x => PIn.Long(x["PatNum"].ToString()))
				//Just take the first patient from each group.
				.ToDictionary(x => x.Key,x => x.First());
			logOther($"dictPatientRows {dictPatientRows.Count} rows");
			//Create dict Guarantor to max DateDue for all family member recalls in the date range
			sw.Restart();
			Dictionary<long,DateTime> dictGuarMaxDateDue=rawRecallTable.Rows.OfType<DataRow>()
				.GroupBy(x => PIn.Long(x["Guarantor"].ToString()),x => PIn.Long(x["PatNum"].ToString())) //get key=guarantor PatNum, value=family member PatNums
				.ToDictionary(x => x.Key,x => x.Where(y => dictRecallRows.ContainsKey(y)) //where there is a recall for the family member
					.SelectMany(y => dictRecallRows[y] //SelectMany because a patient may have more than one recalltype due
						.Select(z => PIn.Date(z["DateDue"].ToString()))).Max());//Select max DateDue for all recalls for all family members
			logOther($"dictGuarMaxDateDue {dictGuarMaxDateDue.Count} rows");
			//Check the commlog table to find any reminders have been sent to these patients.
			command="SELECT PatNum,CommDateTime,CommSource "
				+"FROM commlog "
				+"WHERE CommType="+POut.Long(Commlogs.GetTypeAuto(CommItemTypeAuto.RECALL))+" "
				+"AND PatNum IN ("+string.Join(",",dictPatientRows.Keys)+")";
			sw.Restart();
			//Create dictionary of key=PatNum, value=List of CommDateTime.Date for that patient
			//Grouping by CommDateTime and CommSource allows us to differentiate between manually generated recall commlogs and WebSchedRecall commlogs.
			//For example, if AutoCommWebSchedRecall sends an automated email and sms and a user then mails a post card, this will count as 2 'recall reminders',
			//the WebSchedRecalls are considered 1 reminder, and the user generated post card is 1 reminder.
			Dictionary<long,List<DateTime>> dictCommlogs=Db.GetTable(command).Select()
				.GroupBy(x => PIn.Long(x["PatNum"].ToString()),x => new { CommDate=PIn.Date(x["CommDateTime"].ToString()).Date,CommSource=PIn.Enum<CommItemSource>(x["CommSource"].ToString()) })
				.ToDictionary(x => x.Key,x => x.Distinct().Select(y => y.CommDate).ToList());
			logQuery("dictCommlogs",command,dictCommlogs.Values.Sum(x => x.Count()));
			#endregion Run Queries and Create Dictionaries
			List<DateTime> listDatesRemindersSent;
			DataRow rowPat;
			DateTime dateDue;
			DateTime datePrevious;
			DateTime dateRemind;
			int numberOfReminders;
			long patNum;
			long guarNum;
			double familyBalance;
			DataRow row;
			#region Create List of Rows for Return Table
			//loop through the patients in the recall dictionary
			sw.Restart();
			foreach(KeyValuePair<long,List<DataRow>> kvp in dictRecallRows) {
				patNum=kvp.Key;
				if(!dictPatientRows.ContainsKey(patNum)) {//patient.PatStatus wasn't 'Patient'
					continue;
				}
				rowPat=dictPatientRows[patNum];
				guarNum=PIn.Long(rowPat["Guarantor"].ToString());
				if(!dictCommlogs.TryGetValue(patNum,out listDatesRemindersSent)) {
					listDatesRemindersSent=new List<DateTime>();
				}
				familyBalance=PIn.Double(rowPat["BalTotal"].ToString());//from the guarantor's patient table
				if(!PrefC.GetBool(PrefName.BalancesDontSubtractIns)) {//typical
					familyBalance-=PIn.Double(rowPat["InsEst"].ToString());
				}
				//loop through the recalls for each patient
				foreach(DataRow rowCur in kvp.Value) {
					dateDue=PIn.Date(rowCur["DateDue"].ToString());
					datePrevious=PIn.Date(rowCur["DatePrevious"].ToString());
					//get list of all reminder dates where the date is after datePrevious for this recall
					List<DateTime> listDTReminders=listDatesRemindersSent.Where(x => x>datePrevious).ToList();
					numberOfReminders=listDTReminders.Count;//one for each day and source after datePrevious, as in GetAddrTableRaw
					dateRemind=listDTReminders.DefaultIfEmpty(DateTime.MinValue).Max();
					if(!DoIncludeRecall(numberOfReminders,dateRemind,showReminders,PIn.Double(rowCur["DisableUntilBalance"].ToString()),
						PIn.Date(rowCur["DisableUntilDate"].ToString()),familyBalance,isAsap,doShowReminded,maxReminders,isForWebSched))
					{
						continue;
					}
					#region Create Row
					row=table.NewRow();
					row["age"]=Patients.DateToAge(PIn.Date(rowPat["Birthdate"].ToString())).ToString();
					row["billingType"]=Defs.GetName(DefCat.BillingTypes,PIn.Long(rowPat["BillingType"].ToString()));
					row["carrierName"]=rowCur["carrierName"].ToString();
					row["ClinicNum"]=PIn.Long(rowPat["ClinicNum"].ToString());
					row["contactMethod"]=GetContactFromMethod(PIn.Enum<ContactMethod>(rowPat["PreferRecallMethod"].ToString()),groupByFamilies
						,rowPat["HmPhone"].ToString(),rowPat["WkPhone"].ToString(),rowPat["WirelessPhone"].ToString(),rowPat["guarEmail"].ToString()
						,rowPat["Email"].ToString());
					row["dateLastReminder"]="";
					if(dateRemind.Year>1880) {
						row["dateLastReminder"]=dateRemind.ToShortDateString();
					}
					row["DateDue"]=dateDue;
					if(dateDue.Year>1880) {
						row["dueDate"]=dateDue.ToShortDateString();
					}
					if(groupByFamilies) {
						row["Email"]=rowPat["guarEmail"].ToString();
					}
					else {
						row["Email"]=rowPat["Email"].ToString();
					}
					row["PatNum"]=patNum.ToString();
					row["FName"]=rowPat["FName"].ToString();
					row["LName"]=rowPat["LName"].ToString();
					row["patientName"]=Patients.GetNameLF(rowPat["LName"].ToString(),rowPat["FName"].ToString(),rowPat["Preferred"].ToString(),"");
					row["Guarantor"]=guarNum.ToString();
					row["guarFName"]=rowPat["guarFName"].ToString();
					row["guarLName"]=rowPat["guarLName"].ToString();
					row["Priority"]=rowCur["Priority"].ToString();
					row["maxDateDue"]=DateTime.MinValue;
					if(dictGuarMaxDateDue.ContainsKey(guarNum)) {
						row["maxDateDue"]=dictGuarMaxDateDue[guarNum];
					}
					row["Note"]=rowCur["Note"].ToString();
					row["numberOfReminders"]="";
					if(numberOfReminders>0) {
						row["numberOfReminders"]=numberOfReminders.ToString();
					}
					row["PreferRecallMethod"]=rowPat["PreferRecallMethod"].ToString();
					row["recallInterval"]=(new Interval(PIn.Int(rowCur["RecallInterval"].ToString()))).ToString();
					row["RecallNum"]=rowCur["RecallNum"].ToString();
					row["recallType"]=rowCur["recalltype"].ToString();
					row["RecallTypeNum"]=rowCur["RecallTypeNum"].ToString();
					row["RecallStatus"]=rowCur["RecallStatus"].ToString();
					row["status"]=Defs.GetName(DefCat.RecallUnschedStatus,PIn.Long(rowCur["RecallStatus"].ToString()));
					row["WirelessPhone"]=rowPat["WirelessPhone"].ToString();
					#endregion Create Row
					rows.Add(row);
				}
			}
			logOther($"createRows {rows.Count} rows");
			#endregion Create List of Rows for Return Table
			RecallComparer comparer=new RecallComparer();
			comparer.GroupByFamilies=groupByFamilies;
			comparer.SortBy=sortBy;
			sw.Restart();
			rows.Sort(comparer);
			logOther($"sortRows {rows.Count} rows");
			sw.Restart();
			rows.ForEach(x => table.Rows.Add(x));
			logOther($"addRows {table.Rows.Count} rows");
			swTotal.Stop();
			if(ODBuild.IsDebug()) {
				Logger.WriteLine($"\r\n----------SUMMARY TOTAL {swTotal.Elapsed.TotalSeconds.ToStringNetFx("0.00")}s\r\n{info}\r\n\r\n","FillRecallTableInfo");
				Logger.WriteLine($"\r\n----------INFO TOTAL {swTotal.Elapsed.TotalSeconds.ToStringNetFx("0.00")}s\r\n{info}\r\n\r\n----------\r\n{verbose}\r\n\r\n","FillRecallTableVerbose");
			}
			return table;
		}

		///<summary>The columns of GetRecallList.</summary>
		public static DataTable MakeRecallListTable() {
			Meth.NoCheckMiddleTierRole();
			DataTable table=new DataTable();
			//columns that start with lowercase are altered for display rather than being raw data.
			table.Columns.Add("age");
			table.Columns.Add("billingType");
			table.Columns.Add("carrierName");
			table.Columns.Add("contactMethod");//text representation for display
			table.Columns.Add("ClinicNum");
			table.Columns.Add("dateLastReminder");
			table.Columns.Add("DateDue",typeof(DateTime));
			table.Columns.Add("dueDate");//blank if minVal
			table.Columns.Add("Email");
			table.Columns.Add("FName");
			table.Columns.Add("Guarantor");
			table.Columns.Add("guarFName");
			table.Columns.Add("guarLName");
			table.Columns.Add("LName");
			table.Columns.Add("maxDateDue",typeof(DateTime));
			table.Columns.Add("Note");
			table.Columns.Add("numberOfReminders");
			table.Columns.Add("patientName");
			table.Columns.Add("PatNum");
			table.Columns.Add("PreferRecallMethod");
			table.Columns.Add("recallInterval");
			table.Columns.Add("RecallNum");
			table.Columns.Add("recallType");
			table.Columns.Add("RecallTypeNum");
			table.Columns.Add("RecallStatus");
			table.Columns.Add("status");
			table.Columns.Add("WirelessPhone");
			table.Columns.Add("Priority");
			return table;
		}

		///<summary>Determines the contact method for the given patient and returns a string with an appropriate representation of that contact method.
		///</summary>
		public static string GetContactFromMethod(ContactMethod contMeth,bool isGroupByFamilies,string hmPhone,string wkPhone,string wirelessPhone
			,string guarEmail,string email) 
		{
			string contactMethod;
			switch(contMeth) {
				case ContactMethod.HmPhone:
					contactMethod=Lans.g("FormRecallList","Hm")+":"+hmPhone;
					break;
				case ContactMethod.WkPhone:
					contactMethod=Lans.g("FormRecallList","Wk")+":"+wkPhone;
					break;
				case ContactMethod.WirelessPh:
					contactMethod=Lans.g("FormRecallList","Cell")+":"+wirelessPhone;
					break;
				case ContactMethod.TextMessage:
					contactMethod=Lans.g("FormRecallList","Text")+":"+wirelessPhone;
					break;
				case ContactMethod.Email:
					if(isGroupByFamilies) {
						contactMethod=guarEmail;//always use guarantor email if grouped by fam
					}
					else {
						contactMethod=email;
					}
					break;
				case ContactMethod.Mail:
					contactMethod=Lans.g("FormRecallList","Mail");
					break;
				case ContactMethod.DoNotCall:
				case ContactMethod.SeeNotes:
					contactMethod=Lans.g("enumContactMethod",contMeth.GetDescription());
					break;
				case ContactMethod.None:
				default:
					if(PrefC.GetBool(PrefName.RecallUseEmailIfHasEmailAddress)) {//if user wants to use email if there is an email address
						if(isGroupByFamilies && guarEmail!="") {
							contactMethod=guarEmail;
							break;
						}
						else if(!isGroupByFamilies && email!="") {
							contactMethod=email;
							break;
						}
					}
					//no email, or user doesn't want to use email even if there is one, default to using HmPhone
					contactMethod=Lans.g("FormRecallList","Hm")+":"+hmPhone;
					break;
			}
			return contactMethod;
		}

		///<summary>Returns true if a recall reminder should be sent for this patient based on the passed in arguments.</summary>
		private static bool DoIncludeRecall(int numberOfReminders,DateTime dateRemind,RecallListShowNumberReminders showReminders
			,double disableUntilBalance,DateTime disableUntilDate,double familyBalance,bool isAsap,bool doShowReminded,long maxReminders,bool isForWebSched=false)
		{
			//filter by disable until date and balance
			if(disableUntilDate>DateTime.Today) {
				return false;
			}
			if(disableUntilBalance>0 && familyBalance>disableUntilBalance) {
				return false;
			}
			if(showReminders==RecallListShowNumberReminders.All) {
				//don't skip, add all to list
			}
			else if(showReminders<RecallListShowNumberReminders.SixPlus) {
				if(numberOfReminders!=((int)showReminders-1)) {//if numberOfReminders!=enum value cast to int -1 to account for All being 0
					return false;
				}
			}
			else if(showReminders==RecallListShowNumberReminders.SixPlus) {
				if(numberOfReminders<((int)showReminders-1)) {//numberOfReminders<6 (SixPlus is index 7 since All=0 and Zero=1, so -1)
					return false;
				}
			}
			if(isAsap || doShowReminded) {
				//The ASAP list and Include reminded includes recalls regardless of the time since the last reminder and regardless of the max number of reminders.
				return true;
			}
			//filter by number of reminders, if numberOfReminders==0, always show
			return !HasTooManyReminders(numberOfReminders,dateRemind,maxReminders,isForWebSched);
		}

		///<summary>Determines if the given numberOfReminders would exceed the allowed amount of Recall reminders, either by recall interval preference
		///or by PrefName.RecallMaxNumberReminders.</summary>
		public static bool HasTooManyReminders(int numberOfReminders,DateTime dateRemind,long maxReminders,bool isForWebSched=false) {
			if(numberOfReminders==1) {
				//For WebSchedRecalls, treat value of 0 as -1. Essentially don't send.
				if(isForWebSched && PrefC.GetInt(PrefName.RecallShowIfDaysFirstReminder)==0) {
					return true;
				}
				if(PrefC.GetInt(PrefName.RecallShowIfDaysFirstReminder)==-1) {
					return true;
				}
				if(dateRemind.AddDays(PrefC.GetInt(PrefName.RecallShowIfDaysFirstReminder)).Date>DateTime_.Today) {
					return true;
				}
			}
			else if(numberOfReminders>1) {
				//For WebSchedRecalls, treat value of 0 as -1. Essentially don't send.
				if(isForWebSched && PrefC.GetInt(PrefName.RecallShowIfDaysSecondReminder)==0) {
					return true;
				}
				if(PrefC.GetInt(PrefName.RecallShowIfDaysSecondReminder)==-1) {
					return true;
				}
				if(dateRemind.AddDays(PrefC.GetInt(PrefName.RecallShowIfDaysSecondReminder)).Date>DateTime_.Today) {
					return true;
				}
			}
			if(maxReminders>-1 && numberOfReminders>maxReminders) {
				return true;
			}
			return false;
		}

		///<summary>Replaces all recall fields in the given message with the given patient's recall information.  Returns the resulting string.
		///Replaces: [DueDate],[URL]</summary>
		public static string ReplaceRecall(string message,Patient pat,EmailType emailType=EmailType.Regular,bool isLast=true,MessageFacts messageFacts=null) {
			if(pat==null) {
				return message;
			}
			string retVal=message;
			//Max selected recall date for the patient. Nothing without a recall, or when none has a date: the tag itself, or a date of the year 1, went to the patient.
			DateTime dateDue=messageFacts!=null ? messageFacts.DateRecallDue : Recalls.GetList(pat.PatNum).Select(x => x.DateDue).DefaultIfEmpty(DateTime.MinValue).Max();
			retVal=ReplaceTags.ReplaceExactTag(retVal,"[DueDate]",dateDue.Year>1880 ? dateDue.ToShortDateString() : "",emailType);
			//The link where a patient can go to schedule a recall from the web.
			retVal=ReplaceTags.ReplaceExactTag(retVal,"[URL]",PrefC.GetString(PrefName.PatientPortalURL),emailType);
			return ReplaceTags.Finish(retVal,isLast);
		}

		///<summary>SP-RECALL: through the OpenPMS API (createRecall), which writes the security log entry. Directly only for a test on a database
		///(ApiRouting.FuncIsRoutedOverride): the program has no direct mode for recalls.</summary>
		public static long Insert(Recall recall) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				recall.RecallNum=Meth.GetLong(MethodBase.GetCurrentMethod(),recall);
				return recall.RecallNum;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.Recalls)) {
				return Api.ApiRecalls.Insert(recall);
			}
			return Crud.RecallCrud.Insert(recall);
		}

		///<summary>From a window. funcAsk: asked when the same recall was sent before, from another window, and got no answer (ApiRecalls.Insert).</summary>
		public static long Insert(Recall recall,Func<Api.ApiQuestion,string> funcAsk) {
			Meth.NoCheckMiddleTierRole();
			return Api.ApiRouting.IsRouted(Api.ApiArea.Recalls) ? Api.ApiRecalls.Insert(recall,funcAsk) : Insert(recall);
		}

		///<summary>SP-RECALL: through the OpenPMS API (updateRecall), which writes the security log entry.</summary>
		public static void Update(Recall recall) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),recall);
				return;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.Recalls)) {
				Api.ApiRecalls.Update(recall);
				return;
			}
			Crud.RecallCrud.Update(recall);
		}

		///<summary>Returns true if it was updated. SP-RECALL: through the OpenPMS API when anything changed, and only what changed; ApiFieldsChangedException when somebody else changed the same since recallOld was
		///read.</summary>
		public static bool Update(Recall recall,Recall recallOld) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod(),recall,recallOld);
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.Recalls)) {
				return Api.ApiRecalls.Update(recall,recallOld);
			}
			return Crud.RecallCrud.Update(recall,recallOld);
		}

		///<summary>SP-RECALL: through the OpenPMS API (deleteRecall), which writes the security log entry.</summary>
		public static void Delete(Recall recall) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),recall);
				return;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.Recalls)) {
				Api.ApiRecalls.Delete(recall.RecallNum);
				return;
			}
			string command= "DELETE from recall WHERE RecallNum = "+POut.Long(recall.RecallNum);
			Db.NonQ(command);
		}

		///<summary>Recalls for Patient's Set Perio and Set Prophy: the recall becomes the other special type with that type's default interval, and the
		///patient's recalls are synced. SP-RECALL: the OpenPMS API's switchRecallType (422 when the special types are not set up, 409 when the patient
		///already has a recall of the type), which writes the security log entry. Throws ApiException.</summary>
		public static void SwitchType(long recallNum,long recallTypeNumTarget) {
			Meth.NoCheckMiddleTierRole();
			if(!IsRuleRouted()) {
				return;
			}
			Api.ApiRecalls.SwitchType(recallNum,recallTypeNumTarget);
		}

		///<summary>SP-RECALL: whether the recall rule runs here, through the OpenPMS API: always in the program (or ApiAreaUnavailableException); false
		///only for a test on a database (ApiRouting.FuncIsRoutedOverride), which then gets no recall rule at all: the program keeps none of its own.</summary>
		private static bool IsRuleRouted() {
			return Api.ApiRouting.IsRouted(Api.ApiArea.Recalls);
		}

		///<summary>SP-RECALL: Recall Sync for all patients is the OpenPMS API's RecallSync job (synchAllRecalls). Throws ApiException (409
		///run_in_progress, job_disabled).</summary>
		public static Api.RecallSynchProgress SynchAllPatients() {
			Meth.NoCheckMiddleTierRole();
			if(!IsRuleRouted()) {
				throw new ApplicationException("Recall Sync for all patients runs only in the OpenPMS API.");
			}
			return Api.ApiRecalls.SynchAll();
		}

		///<summary>Synchronizes all recalls for one patient: SP-RECALL, the OpenPMS API's one recall rule (synchRecalls), which adds the recalls the
		///patient's completed procedures call for, recalculates their dates (a due date set by hand kept), switches Prophy and Perio when the practice
		///turned it on, and sets the scheduled dates. Called after the program's own writes the rule reads: a refusal is logged, not thrown
		///(ApiRecalls.TryAfterWrite), and the recalls follow at the patient's next change or the API's nightly Recall Sync. PERF-FIX
		///(docs/specs/performance-fixes.md, 2.4): queued and run in the background (Api.ApiConnection.RecallSyncs); returns at once. A caller that
		///reads the recalls next awaits SynchAsync.</summary>
		public static void Synch(long patNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),patNum);
				return;
			}
			Api.ApiConnection.RecallSyncs.Enqueue(patNum,Api.RecallSyncKind.Synch);//Api.ApiRecalls.RunQueuedSync on the queue's worker
		}

		///<summary>PERF-FIX: Synch, and a task that completes when the patient's queued sync (this request included) has run, done or refused and
		///logged; it never faults. For a window that lists the patient's recalls right after: it awaits, never blocks its UI thread.</summary>
		public static System.Threading.Tasks.Task SynchAsync(long patNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Synch(patNum);
				return System.Threading.Tasks.Task.CompletedTask;
			}
			return Api.ApiConnection.RecallSyncs.Enqueue(patNum,Api.RecallSyncKind.Synch);
		}

		/// <summary>Returns true if the patNum has a past due recall in the list that matches the types.</summary>
		public static bool IsPatientPastDue(long patNum,DateTime aptDateTime,bool isProphyOrPerio,List<Recall> listPastDueRecalls) {
			Meth.NoCheckMiddleTierRole();
			if(listPastDueRecalls==null) {
				return false;
			}
			return listPastDueRecalls.Where(x => x.PatNum==patNum)
				.Where(x => x.DateDue.Date<DateTime.Today.Date && x.DateDue.Date.Year>1880)
				.Where(x => x.DateScheduled.Year<1880 || x.DateScheduled.Date>aptDateTime.Date)
				.Where(x => isProphyOrPerio==x.RecallTypeNum.In(RecallTypes.ProphyType,RecallTypes.PerioType))
				.Any();
		}

		///<summary>Synchronizes the DateScheduled of the patient's recalls with their appointments: SP-RECALL, the OpenPMS API's
		///synchRecallsScheduled. Called after appointment changes (deleting one, sending it to the unscheduled list, setting it complete, etc.): a
		///refusal is logged, not thrown. PERF-FIX: queued and run in the background, as Synch.</summary>
		public static void SynchScheduledApptFull(long patNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),patNum);
				return;
			}
			Api.ApiConnection.RecallSyncs.Enqueue(patNum,Api.RecallSyncKind.SynchScheduled);
		}

		///<summary>Gives the recall type's new default interval to the enabled recalls of the type that had defaultIntervalOld (a due date set by hand is
		///kept): SP-RECALL, the OpenPMS API's applyRecallTypeInterval, after the type was saved with its new interval. Throws ApiException. Returns how
		///many recalls changed.</summary>
		public static int UpdateDefaultIntervalForPatients(long recallTypeNum,Interval defaultIntervalOld) {
			Meth.NoCheckMiddleTierRole();
			if(!IsRuleRouted()) {
				return 0;
			}
			return Api.ApiRecalls.ApplyInterval(recallTypeNum,defaultIntervalOld);
		}

		///<summary>Deletes every recall of a recall type that has no triggers: SP-RECALL, the OpenPMS API's deleteRecallTypeRecalls, which writes the
		///security log entry. Throws ApiException (409 recall_type_has_triggers). Returns how many were deleted.</summary>
		public static int DeleteAllOfType(long recallTypeNum,RecallType recallTypeShown=null) {
			Meth.NoCheckMiddleTierRole();
			if(!IsRuleRouted()) {
				return 0;
			}
			return Api.ApiRecalls.DeleteRecallsOfType(recallTypeNum,recallTypeShown);
		}

		///<summary>Shared table structure for Recalls and Reactivations, be careful when making changes.</summary>
		public static DataTable GetAddrTableStructure() {
			DataTable table=new DataTable();
			table.Columns.Add("address");//includes address2. Can be guar.
			table.Columns.Add("City");//Can be guar.
			table.Columns.Add("clinicNum");//will be the guar clinicNum if grouped.
			table.Columns.Add("dateDue");
			table.Columns.Add("email");//Will be guar if grouped by family
			table.Columns.Add("emailPatNum");//Will be guar if grouped by family
			table.Columns.Add("famList");
			table.Columns.Add("guarLName");
			table.Columns.Add("numberOfReminders");//for a family, this will be the max for the family
			table.Columns.Add("patientNameF");//Only used when single email
			table.Columns.Add("patientNameFL");
			table.Columns.Add("patNums");//Comma delimited.  Used in email.
			table.Columns.Add("recallNums");//Comma delimited.  Used during e-mail and eCards
			table.Columns.Add("State");//Can be guar.
			table.Columns.Add("Zip");//Can be guar.
			table.Columns.Add("Language");//Can be guar.
			return table;
		}

		///<summary>The rows for postcards, labels and e-mails. recallNums are the selected recalls in the order in which the list shows them; the rows are
		///in that order. Grouped by family, a family stands where its first selected patient stands, and names its patients in the list's order.</summary>
		public static DataTable GetAddrTable(List<long> recallNums,bool groupByFamily) {
			Meth.NoCheckMiddleTierRole();
			return MakeAddrTable(GetAddrTableRaw(recallNums),recallNums,groupByFamily);
		}

		///<summary>GetAddrTable's rows of what GetAddrTableRaw, or the OpenPMS API (RecallListReads.GetRecallAddresses), says of the recalls.</summary>
		public static DataTable MakeAddrTable(DataTable tableRaw,List<long> recallNums,bool groupByFamily) {
			Meth.NoCheckMiddleTierRole();
			List<DataRow> rawRows=GetRowsAsShown(tableRaw,"RecallNum",recallNums,groupByFamily);
			DataTable table=GetAddrTableStructure();
			string familyAptList="";
			string recallNumStr="";
			string patNumStr="";
			DataRow row;
			List<DataRow> rows=new List<DataRow>();
			int maxNumReminders=0;
			int maxRemindersThisPat;
			Patient pat;
			for(int i=0;i<rawRows.Count;i++) {
				if(!groupByFamily) {
					row=table.NewRow();
					row["address"]=rawRows[i]["Address"].ToString();
					if(rawRows[i]["Address2"].ToString()!="") {
						row["address"]+="\r\n"+rawRows[i]["Address2"].ToString();
					}
					row["City"]=rawRows[i]["City"].ToString();
					row["clinicNum"]=rawRows[i]["ClinicNum"].ToString();
					row["dateDue"]=PIn.Date(rawRows[i]["DateDue"].ToString()).ToShortDateString();
					//since not grouping by family, this is always just the patient email
					row["email"]=rawRows[i]["Email"].ToString();
					row["emailPatNum"]=rawRows[i]["PatNum"].ToString();
					row["famList"]="";
					row["guarLName"]=rawRows[i]["guarLName"].ToString();//even though we won't use it.
					row["numberOfReminders"]=PIn.Long(rawRows[i]["numberOfReminders"].ToString()).ToString();
					pat=new Patient();
					pat.LName=rawRows[i]["LName"].ToString();
					pat.FName=rawRows[i]["FName"].ToString();
					pat.Preferred=rawRows[i]["Preferred"].ToString();
					row["patientNameF"]=pat.GetNameFirstOrPreferred();
					row["patientNameFL"]=pat.GetNameFLnoPref();// GetNameFirstOrPrefL();
					row["patNums"]=rawRows[i]["PatNum"].ToString();
					row["recallNums"]=rawRows[i]["RecallNum"].ToString();
					row["State"]=rawRows[i]["State"].ToString();
					row["Zip"]=rawRows[i]["Zip"].ToString();
					row["Language"]=rawRows[i]["Language"].ToString();
					rows.Add(row);
					continue;
				}
				//groupByFamily----------------------------------------------------------------------
				if(familyAptList==""){//if this is the first patient in the family
					maxNumReminders=0;
					//loop through the whole family, and determine the maximum number of reminders
					for(int f=i;f<rawRows.Count;f++) {
						maxRemindersThisPat=PIn.Int(rawRows[f]["numberOfReminders"].ToString());
						if(maxRemindersThisPat>maxNumReminders) {
							maxNumReminders=maxRemindersThisPat;
						}
						if(f==rawRows.Count-1//if this is the last row
							|| rawRows[i]["Guarantor"].ToString()!=rawRows[f+1]["Guarantor"].ToString())//or if the guarantor on next line is different
						{
							break;
						}
					}
					//now we know the max number of reminders for the family
					if(i==rawRows.Count-1//if this is the last row
						|| rawRows[i]["Guarantor"].ToString()!=rawRows[i+1]["Guarantor"].ToString())//or if the guarantor on next line is different
					{
						//then this is a single patient, and there are no other family members in the list.
						row=table.NewRow();
						row["address"]=rawRows[i]["Address"].ToString();
						if(rawRows[i]["Address2"].ToString()!="") {
							row["address"]+="\r\n"+rawRows[i]["Address2"].ToString();
						}
						row["City"]=rawRows[i]["City"].ToString();
						row["State"]=rawRows[i]["State"].ToString();
						row["Zip"]=rawRows[i]["Zip"].ToString();
						row["clinicNum"]=rawRows[i]["ClinicNum"].ToString();
						row["dateDue"]=PIn.Date(rawRows[i]["DateDue"].ToString()).ToShortDateString();
						//this will always be the guarantor email
						row["email"]=rawRows[i]["guarEmail"].ToString();
						row["emailPatNum"]=rawRows[i]["Guarantor"].ToString();
						row["famList"]="";
						row["guarLName"]=rawRows[i]["guarLName"].ToString();//even though we won't use it.
						row["numberOfReminders"]=maxNumReminders.ToString();
						//if(rawRows[i]["Preferred"].ToString()=="") {
						row["patientNameF"]=rawRows[i]["FName"].ToString();
						//}
						//else {
						//	row["patientNameF"]=rawRows[i]["Preferred"].ToString();
						//}
						row["patientNameFL"]=rawRows[i]["FName"].ToString()+" "
							+rawRows[i]["MiddleI"].ToString()+" "
							+rawRows[i]["LName"].ToString();
						row["patNums"]=rawRows[i]["PatNum"].ToString();
						row["recallNums"]=rawRows[i]["RecallNum"].ToString();
						row["Language"]=rawRows[i]["guarLanguage"].ToString();
						rows.Add(row);
						continue;
					}
					else{//this is the first patient of a family with multiple family members
						familyAptList=rawRows[i]["FName"].ToString()+":  "
							+PIn.Date(rawRows[i]["DateDue"].ToString()).ToShortDateString();
						patNumStr=rawRows[i]["PatNum"].ToString();
						recallNumStr=rawRows[i]["RecallNum"].ToString();
						continue;
					}
				}
				else{//not the first patient
					familyAptList+="\r\n"+rawRows[i]["FName"].ToString()+":  "
						+PIn.Date(rawRows[i]["DateDue"].ToString()).ToShortDateString();
					patNumStr+=","+rawRows[i]["PatNum"].ToString();
					recallNumStr+=","+rawRows[i]["RecallNum"].ToString();
				}
				if(i==rawRows.Count-1//if this is the last row
					|| rawRows[i]["Guarantor"].ToString()!=rawRows[i+1]["Guarantor"].ToString())//or if the guarantor on next line is different
				{
					//This part only happens for the last family member of a grouped family
					row=table.NewRow();
					row["address"]=rawRows[i]["guarAddress"].ToString();
					if(rawRows[i]["guarAddress2"].ToString()!="") {
						row["address"]+="\r\n"+rawRows[i]["guarAddress2"].ToString();
					}
					row["City"]=rawRows[i]["guarCity"].ToString();
					row["State"]=rawRows[i]["guarState"].ToString();
					row["Zip"]=rawRows[i]["guarZip"].ToString();
					row["clinicNum"]=rawRows[i]["guarClinicNum"].ToString();
					row["dateDue"]=PIn.Date(rawRows[i]["DateDue"].ToString()).ToShortDateString();
					row["email"]=rawRows[i]["guarEmail"].ToString();
					row["emailPatNum"]=rawRows[i]["Guarantor"].ToString();
					row["famList"]=familyAptList;
					row["guarLName"]=rawRows[i]["guarLName"].ToString();
					row["numberOfReminders"]=maxNumReminders.ToString();
					row["patientNameF"]="";//not used here
					row["patientNameFL"]="";//we won't use this
					row["patNums"]=patNumStr;
					row["recallNums"]=recallNumStr;
					row["Language"]=rawRows[i]["guarLanguage"].ToString();
					rows.Add(row);
					familyAptList="";
				}	
			}
			for(int i=0;i<rows.Count;i++) {
				table.Rows.Add(rows[i]);
			}
			return table;
		}

		///<summary>The rows of table in the order of listKeysShown, the numbers in columnKey as a list on screen shows them. Grouped by family, the rows of
		///one Guarantor are together, where the first of them stands, and stay in the list's order.</summary>
		internal static List<DataRow> GetRowsAsShown(DataTable table,string columnKey,List<long> listKeysShown,bool groupByFamily) {
			Meth.NoCheckMiddleTierRole();
			Dictionary<long,int> dictionaryPlaces=new Dictionary<long,int>();
			for(int i=0;i<listKeysShown.Count;i++) {
				dictionaryPlaces.TryAdd(listKeysShown[i],i);
			}
			List<DataRow> listDataRows=table.Select()
				.OrderBy(x => dictionaryPlaces.TryGetValue(PIn.Long(x[columnKey].ToString()),out int place) ? place : int.MaxValue).ToList();
			if(!groupByFamily) {
				return listDataRows;
			}
			return listDataRows.GroupBy(x => x["Guarantor"].ToString()).SelectMany(x => x).ToList();//GroupBy keeps the order of the first of each family.
		}

		///<summary>Gets a base table used for creating recall reminders.</summary>
		public static DataTable GetAddrTableRaw(List<long> recallNums) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetTable(MethodBase.GetCurrentMethod(),recallNums);
			}
			//numberofReminders is count of distinct CommSource and Date.  This means that a manual WebSchedRecall email and an automated WebSchedRecall 
			//email sent on the same day will count as 2 distinct "reminders", but an automated WebSchedRecall email and WebSchedRecall sms will count as 1
			string command=@$"SELECT patient.Address,patguar.Address guarAddress,COALESCE(definition.ItemName,'') billingType,
				patient.Address2,patguar.Address2 guarAddress2,patient.City,patguar.City guarCity,patient.ClinicNum,patguar.ClinicNum guarClinicNum,
				recall.DateDue,patient.Email,patguar.Email guarEmail,patient.FName,patguar.FName guarFName,patient.Guarantor,
				patient.LName,patguar.LName guarLName,t.maxDateDue,patient.MiddleI,COUNT(DISTINCT CONCAT(commlog.CommSource,DATE(commlog.CommDateTime))) numberOfReminders,patient.PatNum,
				patient.Preferred,recall.RecallNum,patient.State,patguar.State guarState,patient.Zip,patguar.Zip guarZip,patguar.PreferRecallMethod,patient.Language,patguar.Language guarLanguage 
				FROM recall 
				INNER JOIN patient ON patient.PatNum=recall.PatNum 
				INNER JOIN patient patguar ON patient.Guarantor=patguar.PatNum
				LEFT JOIN definition ON definition.DefNum=patient.BillingType
					AND definition.Category={POut.Int((int)DefCat.BillingTypes)}
				LEFT JOIN commlog ON commlog.PatNum=recall.PatNum
					AND commlog.CommType={POut.Long(Commlogs.GetTypeAuto(CommItemTypeAuto.RECALL))}
					AND DATE(commlog.CommDateTime) > recall.DatePrevious
				LEFT JOIN (
					SELECT patient.Guarantor,MAX(recall.DateDue) maxDateDue
					FROM patient
					INNER JOIN recall ON patient.PatNum=recall.PatNum
					WHERE recall.RecallNum IN ({string.Join(",",recallNums.Select(x => POut.Long(x)))})
					GROUP BY patient.Guarantor
				) t ON t.Guarantor=patient.Guarantor
				WHERE recall.RecallNum IN ({string.Join(",",recallNums.Select(x => POut.Long(x)))})
				GROUP BY recall.RecallNum";
			return Db.GetTable(command);
		}

		///<summary>SP-RECALL: the OpenPMS API's setRecallStatuses, all in one call, which combines the e-mailed and texted statuses of each as the recall list always did (an
		///e-mailed recall texted becomes e-mailed and texted; a text that failed after the e-mail keeps e-mailed). Returns the recalls that were deleted meanwhile; the status of
		///the others is set. Throws ApiException.</summary>
		public static List<long> UpdateStatuses(List<long> listRecallNums,long newStatus) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<long>>(MethodBase.GetCurrentMethod(),listRecallNums,newStatus);
			}
			if(listRecallNums.Count==0 || !IsRuleRouted()) {
				return new List<long>();
			}
			return Api.ApiRecalls.SetStatuses(listRecallNums,newStatus);
		}

		public static int GetCountForType(long recallTypeNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetInt(MethodBase.GetCurrentMethod(),recallTypeNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Recalls)) {//READS-SETUP
				return RecordUseReads.Count("RecallType",recallTypeNum,"Recalls");
			}
			string command="SELECT COUNT(*) FROM recall "
				+"JOIN recalltype ON recall.RecallTypeNum=recalltype.RecallTypeNum "
				+"WHERE recalltype.recallTypeNum="+POut.Long(recallTypeNum);
			return PIn.Int(Db.GetCount(command));
		}

		///<summary>Return RecallNums that have changed since a paticular time. </summary>
		public static List<long> GetChangedSinceRecallNums(DateTime changedSince) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<long>>(MethodBase.GetCurrentMethod(),changedSince);
			}
			string command="SELECT RecallNum FROM recall WHERE DateTStamp > "+POut.DateT(changedSince);
			DataTable dt=Db.GetTable(command);
			List<long> recallnums = new List<long>(dt.Rows.Count);
			for(int i=0;i<dt.Rows.Count;i++) {
				recallnums.Add(PIn.Long(dt.Rows[i]["RecallNum"].ToString()));
			}
			return recallnums;
		}

		///<summary>Returns recalls with given list of RecallNums. Used along with GetChangedSinceRecallNums.</summary>
		public static List<Recall> GetMultRecalls(List<long> listRecallNums) {
			if(listRecallNums.IsNullOrEmpty()) {
				return new List<Recall>();
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Recall>>(MethodBase.GetCurrentMethod(),listRecallNums);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Recalls)) {//PLAIN-READS
				return Api.Rows.ApiRows.GetMany<Recall>(listRecallNums.Where(x => x>0).Distinct().ToList());
			}
			string command=$"SELECT * FROM recall WHERE RecallNum IN ({string.Join(",",listRecallNums)})";
			return Crud.RecallCrud.SelectMany(command);
		}

		///<summary>Gets the patients that have had a recall reminder sent to them in the date range. If a recall reminder was recorded as a commlog
		///without a row in the webschedrecall table, some fields will be blank.</summary>
		public static List<RecallRecent> GetRecentRecalls(DateTime dateTimeFrom,DateTime dateTimeTo,List<long> listClinicNums) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<RecallRecent>>(MethodBase.GetCurrentMethod(),dateTimeFrom,dateTimeTo,listClinicNums);
			}
			const string lanThis="FormRecallList";
			string command=@"
				SELECT "+DbHelper.NameLF("patient")+@" PatientName,patient.PatNum,recallreminder.DateSent,
				recallreminder.CommMode,patient.BirthDate,COALESCE(recalltype.Description,'') RecallType,COALESCE(definition.ItemName,'') RecallStatus,
				recall.DateDue,(CASE WHEN recallreminder.ClinicNum=-1 THEN patient.ClinicNum ELSE recallreminder.ClinicNum END) ClinicNum,recall.RecallNum,
				COALESCE(recallreminder.CommSource,'') CommSource
				FROM (
					SELECT webschedrecall.DateTimeSent DateSent,webschedrecall.PatNum,webschedrecall.RecallNum,
					(CASE WHEN webschedrecall.Source=1 THEN -1 ELSE -2 END) CommMode,webschedrecall.ClinicNum,"
						+@$"'{POut.Long((long)CommItemSource.WebSched)}'as CommSource 
					FROM webschedrecall
					WHERE "+DbHelper.BetweenDates("webschedrecall.DateTimeSent",dateTimeFrom,dateTimeTo)+@"
					UNION ALL
					SELECT commlog.CommDateTime DateSent,commlog.PatNum,0 RecallNum,commlog.Mode_ CommMode,-1 ClinicNum,commlog.CommSource
					FROM commlog
					WHERE "+DbHelper.BetweenDates("commlog.CommDateTime",dateTimeFrom,dateTimeTo)+@"
					AND commlog.CommType="+POut.Long(Commlogs.GetTypeAuto(CommItemTypeAuto.RECALL))+@"
				) recallreminder
				INNER JOIN patient ON patient.PatNum=recallreminder.PatNum
				LEFT JOIN recall ON recall.RecallNum=recallreminder.RecallNum
				LEFT JOIN recalltype ON recalltype.RecallTypeNum=recall.RecallTypeNum
				LEFT JOIN definition ON definition.DefNum=recall.RecallStatus
				";
			if(listClinicNums.Count > 0) {
				command+="HAVING ClinicNum IN("+string.Join(",",listClinicNums.Select(x => POut.Long(x)))+" )";
			}
			DataTable table=Db.GetTable(command);
			List<RecallRecent> listRecent=new List<RecallRecent>();
			foreach(DataRow row in table.Rows) {
				RecallRecent recent=new RecallRecent {
					DateSent=PIn.DateT(row["DateSent"].ToString()),
					PatientName=PIn.String(row["PatientName"].ToString()),
					PatNum=PIn.Long(row["PatNum"].ToString()),
					Age=Patients.DateToAge(PIn.Date(row["BirthDate"].ToString())),
					RecallType=PIn.String(row["RecallType"].ToString()),
					RecallStatus=PIn.String(row["RecallStatus"].ToString()),
					DueDate=PIn.DateT(row["DateDue"].ToString()),
					RecallNum=PIn.Long(row["RecallNum"].ToString()),
					CommSource=PIn.Enum<CommItemSource>(row["CommSource"].ToString())
				};
				switch(PIn.Int(row["CommMode"].ToString())) {
					case -2:
						recent.ReminderType=Lans.g(lanThis,"Online Scheduling, Automatic");
						break;
					case -1:
						recent.ReminderType=Lans.g(lanThis,"Online Scheduling, Manual");
						break;
					default:
						try {
							recent.ReminderType=Lans.g(lanThis,PIn.Enum<CommItemMode>(PIn.Int(row["CommMode"].ToString())).GetDescription());
						}
						catch(Exception ex) {
							ex.DoNothing();
							recent.ReminderType=Lans.g(lanThis,"UNKNOWN");
						}
						break;
				}
				listRecent.Add(recent);
			}
			listRecent=listRecent
				//Group by patient and date sent,then by commsource which combines commlogs that were a result of a web sched recall
				.GroupBy(x => new { x.PatNum,x.DateSent.Date,x.CommSource })
				//If there are multiple for the same patient and date sent, choose the one with the latest Due Date. Prefer ones that have the recall info.
				.Select(x => x.OrderBy(y => y.RecallNum > 0).ThenBy(y => y.DueDate).Last())				
				.OrderBy(x => x.DateSent).ThenBy(x => x.PatientName).ToList();
			return listRecent;
		}

		
		public class RecallRecent {
			public long PatNum;
			///<summary>May be 0 if this is from a commlog.</summary>
			public long RecallNum;
			public DateTime DateSent;
			public string ReminderType;
			public DateTime DueDate;
			public string RecallType;
			public string RecallStatus;
			public string PatientName;
			public int Age;
			public CommItemSource CommSource; 
			public string CarrierName;
		}
	}

	///<summary>The supplied DataRows must include the following columns: 
	///Guarantor, PatNum, RecallNum, guarLName, guarFName, LName, FName, DateDue, maxDateDue, billingType.  
	///maxDateDue is the most recent DateDue for all family members in the list and needs to be the same for all family members.  
	///This date will be used for better grouping.</summary>
	class RecallComparer:IComparer<DataRow> {
		public bool GroupByFamilies;
		///<summary>rather than by the ordinary DueDate.</summary>
		public RecallListSort SortBy;

		///<summary>LB4 (docs/port-notes/READS-RECALLS.md): never 0 for two recalls, so that rows alike in what is sorted by keep one order, and two families whose guarantors have the same name stand apart.
		///As the OpenPMS API orders its answer.</summary>
		public int Compare(DataRow x,DataRow y) {
			//NOTE: Even if grouping by families, each family is not necessarily going to have a guarantor.
			string columnLName=GroupByFamilies ? "guarLName" : "LName";
			int result=0;
			if(SortBy==RecallListSort.BillingType) {
				result=CompareText(x,y,"billingType");
			}
			if(result==0 && SortBy!=RecallListSort.Alphabetical) {
				result=CompareDate(x,y,GroupByFamilies ? "maxDateDue" : "DateDue");
			}
			if(result==0) {
				result=CompareText(x,y,columnLName);
			}
			if(result==0 && SortBy==RecallListSort.Alphabetical) {
				result=CompareText(x,y,GroupByFamilies ? "guarFName" : "FName");
			}
			if(result==0) {
				result=CompareKey(x,y,"Guarantor");
			}
			if(result==0) {
				result=CompareDate(x,y,"DateDue");
			}
			return result==0 ? CompareKey(x,y,"RecallNum") : result;
		}

		private static int CompareText(DataRow x,DataRow y,string column) {
			return x[column].ToString().CompareTo(y[column].ToString());
		}

		private static int CompareDate(DataRow x,DataRow y,string column) {
			return ((DateTime)x[column]).CompareTo((DateTime)y[column]);
		}

		private static int CompareKey(DataRow x,DataRow y,string column) {
			return PIn.Long(x[column].ToString()).CompareTo(PIn.Long(y[column].ToString()));
		}
	}

	public enum RecallListShowNumberReminders {
		All,
		Zero,
		One,
		Two,
		Three,
		Four,
		Five,
		SixPlus
	}

	public enum RecallListSort{
		DueDate,
		Alphabetical,
		BillingType
	}
	

}









