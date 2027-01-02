// READS-G10: the Chart (docs/port-notes/READS-CHART.md): what the module shows of a patient, and what Edit Procedure, Group Note and the Perio Chart open with.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Rows;
using DbAllergy=OpenPmsDentalBusiness.Allergy;
using DbClaim=OpenPmsDentalBusiness.Claim;
using DbClaimProc=OpenPmsDentalBusiness.ClaimProc;
using DbPerioExam=OpenPmsDentalBusiness.PerioExam;
using DbProcedure=OpenPmsDentalBusiness.Procedure;
using DbTreatPlan=OpenPmsDentalBusiness.TreatPlan;
using ProcedureEditData=OpenPmsDentalBusiness.Api.Procs.ProcedureEditData;

namespace ApiTrialTests.Reads {
	public static class ChartReads {
		private const string TABLE=ReadResult.NAME+".";

		public static IEnumerable<ReadTrial> Get() {
			yield return new ReadTrial("Chart, a patient as the module shows them") { Operations=new[] { ApiOperations.GetChartModule },Rights=new[] { EnumPermType.ChartModule },Writes=new[] { EnumPermType.ChartModule },
				IsLineEachTime=true,IsReread=true,Cases=x => GetPatNums(x).SelectMany((patNum,index) => index<3 ? new[] { (patNum,false),(patNum,true) } : new[] { (patNum,false) }).Select(y => MakeModule(y.Item1,y.Item2)) };
			yield return new ReadTrial("Edit Procedure") { Operations=new[] { ApiOperations.GetProcedureEditData },
				Rights=new[] { EnumPermType.ChartModule,EnumPermType.TPModule,EnumPermType.AccountModule,EnumPermType.AppointmentsModule },
				Cases=x => GetProcNums(x).Select(procNum => new ReadCase("ProcNum "+procNum,() => ShowProcedureDirect(procNum),() => ShowProcedureRouted(procNum)) { Rules=new ReadRules {
					Keys={ [TABLE+"Procedure"]="ProcNum",[TABLE+"PatPlans"]="PatPlanNum",[TABLE+"InsSubs"]="InsSubNum",[TABLE+"InsPlans"]="PlanNum",[TABLE+"Benefits"]="BenefitNum",[TABLE+"Claims"]="ClaimNum",
						[TABLE+"ClaimProcs"]="ClaimProcNum",[TABLE+"Referrals"]="RefAttachNum",[TABLE+"PaySplits"]="SplitNum",[TABLE+"Payments"]="PayNum",[TABLE+"Adjustments"]="AdjNum",
						[TABLE+"SubstitutionLinks"]="SubstitutionLinkNum",[TABLE+"Labs"]="ProcNum",[TABLE+"Facts"]="Fact" },
					//The window finds them by number, or sorts them itself
					TablesWithoutOrder=new[] { TABLE+"InsSubs",TABLE+"InsPlans",TABLE+"Claims",TABLE+"SubstitutionLinks",TABLE+"Labs",TABLE+"Payments" } } }) };
			yield return new ReadTrial("Group Note") { Operations=new[] { ApiOperations.GetProcedureGroupNote },Rights=new[] { EnumPermType.ChartModule },
				Cases=x => GetGroupNums(x).Select(groupNum => new ReadCase("ProcNum "+groupNum,() => ShowGroupNoteDirect(groupNum),() => ShowGroupNoteRouted(groupNum)) { Rules=new ReadRules {
					Keys={ [TABLE+"Note"]="ProcNum",[TABLE+"Procedures"]="ProcGroupItemNum" } } }) };//their order is that of the text of the signature
			yield return new ReadTrial("Perio readings of a patient, of an exam, and its skipped teeth") { Covers=new[] { "PerioMeasures.GetForPatient","PerioMeasures.GetAllForExam","PerioMeasures.GetSkipped" },
				Operations=new[] { ApiOperations.GetPerioChart,ApiRowTables.Get<DbPerioExam>().Get!,ApiRowTables.Get<DbPerioExam>().List! },Rights=new[] { EnumPermType.ChartModule },
				Cases=x => GetPatNumsPerio(x).Select(patNum => new ReadCase("PatNum "+patNum,() => ShowReadings(patNum)) { Rules=new ReadRules {
					Keys={ [TABLE+"Measures"]="PerioExamNum,SequenceType,IntTooth",[TABLE+"OfExams"]="PerioExamNum,SequenceType,IntTooth",[TABLE+"Skipped"]="PerioExamNum" } } }) };
			yield return new ReadTrial("Perio Chart") { Operations=new[] { ApiOperations.GetPerioChart },Rights=new[] { EnumPermType.ChartModule },
				Cases=x => GetPatNumsPerio(x).Select(patNum => new ReadCase("PatNum "+patNum,() => ShowPerioDirect(patNum),() => ShowPerioRouted(patNum)) { Rules=new ReadRules {
					Keys={ [TABLE+"Exams"]="PerioExamNum",[TABLE+"Measures"]="PerioExamNum,SequenceType,IntTooth",[TABLE+"Facts"]="Fact" } } }) };
			yield return new ReadTrial("Procedures by their numbers") { Covers=new[] { "Procedures.GetManyProc" },Operations=new[] { ApiRowTables.Get<DbProcedure>().List!,ApiRowTables.Get<ProcNote>().List! },
				Rights=new[] { EnumPermType.ChartModule },
				Cases=x => new[] { false,true }.Select(withNotes => new ReadCase(withNotes ? "with their notes" : "without notes",() => FamilyReads.MakeRows("Procedures",Procedures.GetManyProc(GetProcNumsThere(x),withNotes).OrderBy(y => y.ProcNum)))) };
			yield return new ReadTrial("The links of a group note") { Covers=new[] { "ProcGroupItems.GetForGroup" },Operations=new[] { ApiOperations.GetProcedureGroupNote },Rights=new[] { EnumPermType.ChartModule },
				Cases=x => GetGroupNums(x).Select(groupNum => new ReadCase("ProcNum "+groupNum,() => string.Join(",",ProcGroupItems.GetForGroup(groupNum).Select(y => y.ProcGroupItemNum+" "+y.ProcNum)))) };
			yield return new ReadTrial("The laboratory procedures of procedures") { Covers=new[] { "Procedures.GetCanadianLabFees" },Operations=new[] { ApiRowTables.Get<DbProcedure>().List! },
				Rights=new[] { EnumPermType.ChartModule,EnumPermType.TPModule,EnumPermType.AppointmentsModule,EnumPermType.AccountModule,EnumPermType.ClaimView },
				Cases=x => {
					List<long> listProcNums=x.GetNums("SELECT DISTINCT ProcNumLab FROM procedurelog WHERE ProcNumLab>0 ORDER BY ProcNumLab DESC LIMIT 5").Concat(GetProcNumsThere(x).Take(2)).ToList();
					return new[] { new ReadCase("of several",() => FamilyReads.MakeRows("Procedures",Procedures.GetCanadianLabFees(listProcNums).OrderBy(y => y.ProcNum))) }
						.Concat(listProcNums.Take(3).Select(procNum => new ReadCase("of ProcNum "+procNum,() => FamilyReads.MakeRows("Procedures",Procedures.GetCanadianLabFees(procNum).OrderBy(y => y.ProcNum)))));
				} };
			yield return new ReadTrial("A questionnaire") { Covers=new[] { "FormPats.GetOne" },Operations=new[] { ApiRowTables.Get<FormPat>().Get!,ApiRowTables.Get<Question>().List! },
				Rights=new[] { EnumPermType.ChartModule,EnumPermType.AccountModule },
				Cases=x => x.GetNums("SELECT FormPatNum FROM formpat WHERE PatNum>0 ORDER BY FormPatNum DESC LIMIT 2").Select(formPatNum => new ReadCase("FormPatNum "+formPatNum,() => {
					FormPat formPat=FormPats.GetOne(formPatNum);
					return formPat.PatNum+" "+formPat.FormDateTime.ToString("yyyy-MM-dd HH:mm:ss",System.Globalization.CultureInfo.InvariantCulture)+"\n"
						+string.Join("\n",formPat.QuestionList.Select(y => y.QuestionNum+" "+y.ItemOrder+" "+y.Description+" "+y.Answer));
				})) };
			//The rows are other ones (PatientDataReads): only that a procedure has such a thing, and what whoever asks for them reads of it
			yield return new ReadTrial("What a patient's procedures are tied to") { Covers=new[] { "PatientDataReads.IsOn" },Operations=new[] { ApiOperations.GetChartModule },Rights=new[] { EnumPermType.ChartModule },
				Writes=new[] { EnumPermType.ChartModule },IsLineEachTime=true,//the patient is opened first, with the line of the Audit Trail; what follows is no second opening
				Cases=x => GetPatNums(x).Select(patNum => {
					HashSet<long> hashSetProcNums=new HashSet<long>(x.GetNums("SELECT ProcNum FROM procedurelog WHERE PatNum="+patNum+" AND ProcStatus!="+(int)ProcStat.D));
					return new ReadCase("PatNum "+patNum,() => {
						SecurityLogs.MakeLogEntry(EnumPermType.ChartModule,patNum,"");
						return ShowTies(patNum,hashSetProcNums);
					},() => {
						Send(new ChartModuleQuestion(patNum,ChartModuleParts.ProgressNotes).MakeCall());
						return ShowTies(patNum,hashSetProcNums);
					}) { Rules=new ReadRules { Keys={ [ReadResult.NAME]="Kind,ProcNum,Group" },TablesWithoutOrder=new[] { ReadResult.NAME } } };
				}) };
			yield return new ReadTrial("What claims have of procedures that may need a preauthorization") { Covers=new[] { "CarrierPreAuths.GetClaimProcsForNeeds" },Operations=new[] { ApiRowTables.Get<DbClaimProc>().List! },
				Rights=new[] { EnumPermType.ClaimView,EnumPermType.AccountModule,EnumPermType.TPModule,EnumPermType.ChartModule,EnumPermType.AppointmentsModule },
				Cases=x => new[] { new ReadCase("the newest",() => string.Join("\n",CarrierPreAuths.GetClaimProcsForNeeds(GetProcNumsThere(x)).Select(y => y.ProcNum+" "+y.PlanNum+" "+y.InsSubNum+" "+y.Status+" "+y.NoBillIns).Order(StringComparer.Ordinal))) } };
			yield return new ReadTrial("The providers who are scheduled today") { Covers=new[] { "Providers.GetProvsScheduledToday" },Operations=new[] { ApiRowTables.Get<Schedule>().List! },
				Rights=new[] { EnumPermType.AppointmentsModule,EnumPermType.Schedules },
				Cases=x => new[] { new ReadCase("today",() => string.Join(",",Providers.GetProvsScheduledToday().Select(y => y.ProvNum))) } };
			yield return new ReadTrial("The alerts of a prescription template") { Covers=new[] { "RxAlerts.Refresh" },Operations=new[] { ApiOperations.GetRxDefWhole },
				Cases=x => x.GetNums("SELECT RxDefNum FROM rxdef ORDER BY RxDefNum LIMIT 4").Select(rxDefNum => new ReadCase("RxDefNum "+rxDefNum,
					() => FamilyReads.MakeRows("Alerts",RxAlerts.Refresh(rxDefNum).OrderBy(y => y.RxAlertNum)))) };
			yield return new ReadTrial("Which are a lingual Class V") { Covers=new[] { "ProcLingualClassVs.GetProcNumsForProcs" },Operations=new[] { ApiRowTables.Get<DbProcedure>().List! },
				Rights=new[] { EnumPermType.ChartModule,EnumPermType.TPModule,EnumPermType.AppointmentsModule,EnumPermType.AccountModule,EnumPermType.ClaimView },
				Cases=x => new[] { new ReadCase("the newest",() => string.Join(",",ProcLingualClassVs.GetProcNumsForProcs(GetProcNumsThere(x)).Order())) } };
			yield return new ReadTrial("Teeth that will be missing") { Covers=new[] { "Procedures.WillBeMissing" },Operations=new[] { ApiRowTables.Get<ToothInitial>().List!,ApiRowTables.Get<DbProcedure>().List! },
				Rights=new[] { EnumPermType.ChartModule },
				Cases=x => x.GetNums("SELECT DISTINCT PatNum FROM toothinitial ORDER BY PatNum DESC LIMIT 2").Select(patNum => new ReadCase("PatNum "+patNum,
					() => string.Join(",",new[] { "1","3","14","16","19","30","32" }.Where(y => Procedures.WillBeMissing(y,patNum))))) };
			yield return new ReadTrial("What claims have of procedures") { Covers=new[] { "ClaimProcs.RefreshForProcs","ClaimProcs.RefreshForProc" },Operations=new[] { ApiRowTables.Get<DbClaimProc>().List! },
				Rights=new[] { EnumPermType.ClaimView,EnumPermType.AccountModule,EnumPermType.TPModule,EnumPermType.ChartModule,EnumPermType.AppointmentsModule },
				Cases=x => new[] { new ReadCase("the newest",() => FamilyReads.MakeRows("ClaimProcs",ClaimProcs.RefreshForProcs(GetProcNumsThere(x)).OrderBy(y => y.ClaimProcNum))) }
					.Concat(GetProcNumsThere(x).Take(3).Select(procNum => new ReadCase("of ProcNum "+procNum,() => FamilyReads.MakeRows("ClaimProcs",ClaimProcs.RefreshForProc(procNum).OrderBy(y => y.ClaimProcNum))))) };
			yield return new ReadTrial("What payments have of procedures") { Covers=new[] { "PaySplits.GetPaySplitsFromProcs" },Operations=new[] { ApiRowTables.Get<PaySplit>().List! },Rights=new[] { EnumPermType.AccountModule },
				Cases=x => new[] { new ReadCase("the newest",() => FamilyReads.MakeRows("PaySplits",PaySplits.GetPaySplitsFromProcs(GetProcNumsThere(x)).OrderBy(y => y.SplitNum))) } };
			yield return new ReadTrial("What was charted on a visit's day") { Covers=new[] { "VisitChart.Read" },Operations=new[] { ApiOperations.ListProcedureGroupNotes,ApiRowTables.Get<DbProcedure>().List!,
				ApiRowTables.Get<ProcNote>().List! },Rights=new[] { EnumPermType.ChartModule },//and listAppointments by AptNums, which the generated client does not have with ChartModule yet
				Cases=x => GetGroupNums(x).Concat(GetProcNumsThere(x).Take(3)).Distinct().Select(procNum => new ReadCase("the day of ProcNum "+procNum,() => {
					long patNum=x.GetNums("SELECT PatNum FROM procedurelog WHERE ProcNum="+procNum).Single();
					VisitChart? visitChart=VisitChart.ReadOf(patNum,procNum);
					return visitChart==null ? "" : string.Join("\n",visitChart.ListProcedures.Select(y => y.ProcNum+" "+y.ProcStatus+" "+y.AptNum+" "+y.UserNum+" "+y.Note+" | "+string.Join(",",visitChart.GetGroupNums(y.ProcNum).OrderBy(z => z))
						+" | "+string.Join(",",visitChart.GetAttached(y.ProcNum).Select(z => z.ProcNum).OrderBy(z => z))));
				})) };
			//A service without MayChange and MayAppend answers what cannot be used.
			yield return new ReadTrial("Which group notes take text, for a dictation") { Operations=new[] { ApiOperations.ListProcedureGroupNotes },Rights=new[] { EnumPermType.ChartModule },
				Cases=x => GetGroupNums(x).SelectMany(groupNum => {
					long patNum=x.GetNums("SELECT PatNum FROM procedurelog WHERE ProcNum="+groupNum).Single();
					DateTime date=x.GetDates("SELECT ProcDate FROM procedurelog WHERE ProcNum="+groupNum).Single();
					return new[] { (DateTime?)null,date }.Select(day => new ReadCase("PatNum "+patNum+(day==null ? "" : ", "+day.Value.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)),
						() => ShowRights(x.GetNums("SELECT ProcNum FROM procedurelog INNER JOIN procedurecode ON procedurecode.CodeNum=procedurelog.CodeNum WHERE procedurecode.ProcCode='"+ProcedureCodes.GroupProcCode
							+"' AND PatNum="+patNum+" AND ProcStatus!="+(int)ProcStat.D+(day==null ? "" : " AND ProcDate="+POut.Date(day.Value))).Select(ProcNoteEditing.LoadProcedure).OfType<DbProcedure>().Select(y => {
								ProcNoteEditCheck procNoteEditCheck=ProcNoteEditing.CanEdit(y,isAuditMode:false);
								return new GroupNoteRight(y.ProcNum,procNoteEditCheck.CanEdit,procNoteEditCheck.CanAppend);
							})),
						() => ShowRights(GroupNoteRights.Read(patNum,day))));
				}).DistinctBy(y => y.Name) };
			yield return new ReadTrial("The procedures of a note, for an auto note") { Covers=new[] { "AutoNoteProcedures.GetProceduresForNote" },Operations=new[] { ApiOperations.GetProcedureGroupNote },Rights=new[] { EnumPermType.ChartModule },
				Cases=x => GetGroupNums(x).Concat(GetProcNumsThere(x).Take(3)).Distinct().Select(procNum => new ReadCase("ProcNum "+procNum,
					() => string.Join(",",AutoNoteProcedures.GetProceduresForNote(procNum).Select(y => y.ProcNum+" "+y.ProcStatus).OrderBy(y => y,StringComparer.Ordinal)))) };
		}

		private static string ShowRights(IEnumerable<GroupNoteRight> enumerableRights) {
			return string.Join("\n",enumerableRights.OrderBy(x => x.ProcNum).Select(x => x.ProcNum+(x.MayChange ? " is typed in" : "")+(x.MayAppend ? " is added to" : "")));
		}

		///<summary>The newest that are not deleted: the list of the API leaves deleted ones out.</summary>
		private static List<long> GetProcNumsThere(ReadData readData) {
			return readData.GetNums("SELECT ProcNum FROM procedurelog WHERE ProcStatus!="+(int)ProcStat.D+" AND PatNum>0 ORDER BY ProcNum DESC LIMIT 40");
		}

		///<summary>As the screens ask it. It waits.</summary>
		private static JsonObject Send(ApiCall apiCall) {
			return ClinicalCalls.GetSession().Send<JsonObject>(apiCall).Value!;
		}

		private static DataTable MakeTable(string name,params string[] arrayColumns) {
			DataTable table=new DataTable(name);
			arrayColumns.ToList().ForEach(x => table.Columns.Add(x,typeof(object)));
			return table;
		}

		///<summary>Of the patient's procedures that are not deleted. Group: the number of the group note, of the treatment of several visits or of the preauthorization.</summary>
		private static DataTable ShowTies(long patNum,HashSet<long> hashSetProcNums) {
			OpenPmsDentalBusiness.PatientData patientData=new OpenPmsDentalBusiness.PatientData { PatNum=patNum };
			patientData.FillIfNeeded(EnumPdTable.Adjustment,EnumPdTable.ClaimProc,EnumPdTable.OrthoCase,EnumPdTable.PaySplit,EnumPdTable.ProcGroupItem,EnumPdTable.ProcMultiVisit);
			List<(string kind,long procNum,long group)> listTies=new List<(string kind,long procNum,long group)>();
			patientData.ListAdjustments.ForEach(x => listTies.Add(("adjustment",x.ProcNum,0)));
			patientData.ListPaySplits.ForEach(x => listTies.Add(("payment",x.ProcNum,0)));
			foreach(DbClaimProc claimProc in patientData.ListClaimProcs.Where(x => x.ClaimNum>0)) {
				bool isPreauth=claimProc.Status==ClaimProcStatus.Preauth;
				listTies.Add((isPreauth ? "preauthorization" : "claim",claimProc.ProcNum,isPreauth ? claimProc.ClaimNum : 0));
			}
			patientData.ListOrthoProcLinks.ForEach(x => listTies.Add(("ortho case",x.ProcNum,0)));
			patientData.ListProcGroupItems.Where(x => hashSetProcNums.Contains(x.GroupNum)).ToList().ForEach(x => listTies.Add(("group note",x.ProcNum,x.GroupNum)));
			patientData.ListProcMultiVisits.ForEach(x => listTies.Add(("several visits"+(x.IsInProcess && x.ProcStatus==ProcStat.C ? ", in process" : ""),x.ProcNum,x.GroupProcMultiVisitNum)));
			DataTable table=MakeTable("Ties","Kind","ProcNum","Group");
			foreach((string kind,long procNum,long group) in listTies.Where(x => hashSetProcNums.Contains(x.procNum)).Distinct()) {
				table.Rows.Add(kind,procNum,group);
			}
			return table;
		}

		#region The Chart module: the patients
		///<summary>A few of each kind of row that the progress notes have, and of what the other parts show; one without a birth date and one of each status.</summary>
		private static List<long> GetPatNums(ReadData readData) {
			List<long> listPatNums=new List<long>();
			void Add(string command) => listPatNums.AddRange(readData.GetNums(command));
			void AddMost(string table,string where="",int count=2) => Add("SELECT PatNum FROM "+table+" WHERE PatNum>0"+(where=="" ? "" : " AND "+where)+" GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT "+count);
			AddMost("procedurelog","ProcStatus="+(int)ProcStat.C,3);
			AddMost("procedurelog","ProcStatus="+(int)ProcStat.D);
			AddMost("procedurelog","ProcStatus="+(int)ProcStat.TP);
			AddMost("procedurelog","IsLocked=1",1);
			AddMost("procedurelog","ProcNumLab>0",1);
			AddMost("procedurelog","ProcNum IN (SELECT GroupNum FROM procgroupitem)");
			AddMost("procedurelog","ProcNum IN (SELECT ProcNum FROM procmultivisit)",1);
			foreach(string table in new[] { "commlog","rxpat","labcase","emailmessage","sheet","eform","formpat","orthohardware","orthochart","toothinitial","allergy","disease","medicationpat","patfield","patrestriction",
				"refattach","payortype","popup","patplan","mount","document" })
			{
				AddMost(table);
			}
			AddMost("appointment","AptStatus="+(int)ApptStatus.Planned);
			Add("SELECT KeyNum FROM task WHERE ObjectType="+(int)TaskObjectType.Patient+" AND KeyNum>0 GROUP BY KeyNum ORDER BY COUNT(*) DESC,KeyNum LIMIT 2");
			Add("SELECT PatNum FROM patient WHERE SuperFamily>0 AND SuperFamily!=PatNum ORDER BY PatNum LIMIT 2");
			Add("SELECT PatNum FROM patient WHERE Birthdate<'1880-01-01' ORDER BY PatNum LIMIT 1");
			foreach(PatientStatus patientStatus in Enum.GetValues<PatientStatus>().Where(x => x!=PatientStatus.Deleted)) {//the module says that a deleted one was deleted, and shows nothing
				Add("SELECT PatNum FROM patient WHERE PatStatus="+(int)patientStatus+" ORDER BY PatNum LIMIT 1");
			}
			HashSet<long> hashSetThere=new HashSet<long>(readData.GetNums("SELECT PatNum FROM patient WHERE PatStatus!="+(int)PatientStatus.Deleted
				+(Security.IsAuthorized(EnumPermType.ArchivedPatientSelect,true) ? "" : " AND PatStatus!="+(int)PatientStatus.Archived)));
			//A subscription without its plan is repaired by the program while it reads, with a line each time. The API only names it.
			hashSetThere.ExceptWith(readData.GetNums("SELECT DISTINCT patplan.PatNum FROM patplan LEFT JOIN inssub ON inssub.InsSubNum=patplan.InsSubNum "
				+"LEFT JOIN insplan ON insplan.PlanNum=inssub.PlanNum WHERE insplan.PlanNum IS NULL"));
			listPatNums=listPatNums.Distinct().Where(hashSetThere.Contains).ToList();
			//The program numbers the planned appointments, makes the rows for the notes and the discharge and brings the plans in step while it reads. The API has a save for the plans, and reading writes nothing
			//(READS-CHART, E4). That is none of the reading that is compared, so it is done before.
			foreach(long patNum in listPatNums) {
				TreatPlans.AuditPlans(patNum,DiscountPlanSubs.HasDiscountPlan(patNum) ? TreatPlanType.Discount : TreatPlanType.Insurance);
				ShowModuleDirect(patNum,isAudit:false,isLogged:false);
			}
			return listPatNums;
		}
		#endregion The Chart module: the patients

		#region The Chart module
		private static readonly ChartModuleParts _parts=Enum.GetValues<ChartModuleParts>().Aggregate((x,y) => x|y);

		private static ReadCase MakeModule(long patNum,bool isAudit) {
			return new ReadCase("PatNum "+patNum+(isAudit ? ", audit" : ""),() => ShowModuleDirect(patNum,isAudit,isLogged:true),() => ShowModuleRouted(patNum,isAudit)) { Rules=new ReadRules {
				Keys={ [TABLE+"ProgNotes"]="ProcNum,AptNum,CommlogNum,EmailMessageNum,FormPatNum,LabCaseNum,RxNum,SheetNum,EFormNum,TaskNum,DocNum,WebChatSessionNum",[TABLE+"Planned"]="AptNum",[TABLE+"Members"]="PatNum",
					[TABLE+"Menus"]="ProcNum",[TABLE+"PatPlans"]="PatPlanNum",[TABLE+"InsSubs"]="InsSubNum",[TABLE+"InsPlans"]="PlanNum",[TABLE+"Benefits"]="BenefitNum",[TABLE+"Appointments"]="AptNum",
					[TABLE+"ToothInitials"]="ToothInitialNum",[TABLE+"OrthoHardwares"]="OrthoHardwareNum",[TABLE+"OrthoCharts"]="OrthoChartNum",[TABLE+"OrthoChartRows"]="OrthoChartRowNum",[TABLE+"PatFields"]="PatFieldNum",
					[TABLE+"Referrals"]="RefAttachNum",[TABLE+"Allergies"]="AllergyNum",[TABLE+"Problems"]="DiseaseNum",[TABLE+"Medications"]="MedicationPatNum",[TABLE+"PopUps"]="PopupNum",
					[TABLE+"Buttons"]="ProcButtonQuickNum",[TABLE+"PlanProcedures"]="TreatPlanNum,ProcNum",[TABLE+"Pictures"]="DocNum,MountNum",[TABLE+"Facts"]="Fact" },
				//The module finds them by number or by name, or sorts them itself
				TablesWithoutOrder=new[] { TABLE+"Menus",TABLE+"PlanProcedures",TABLE+"Pictures",TABLE+"OrthoCharts",TABLE+"OrthoChartRows",TABLE+"PopUps",TABLE+"Buttons" } } };
		}

		///<summary>As RefreshModuleData and the grids of ControlChart make it from the database, with every part and every kind of row.</summary>
		private static DataSet ShowModuleDirect(long patNum,bool isAudit,bool isLogged) {
			PatientData patientData=new PatientData { PatNum=patNum };
			patientData.FillIfNeededChart(isAudit,new ChartModuleFilters(true),ChartModules.FillPatientDataList(true,true).Concat(new[] { EnumPdTable.Allergy,EnumPdTable.MedicationPat,EnumPdTable.PatField,EnumPdTable.PatRestriction,
				EnumPdTable.PayorType,EnumPdTable.Disease,EnumPdTable.RefAttach,EnumPdTable.EhrMeasureEvent }).Distinct().ToArray());
			if(isLogged) {
				SecurityLogs.MakeLogEntry(EnumPermType.ChartModule,patNum,"");
			}
			DataTable tableFacts=MakeTable("Facts","Fact","Value");
			void AddFact(string fact,object? value) => tableFacts.Rows.Add(fact,ReadResult.ToText(value));
			patientData.ListPatients.ForEach(x => AddFact("age of "+x.PatNum,x.PatNum==patNum ? PatientLogic.DateToAgeString(x.Birthdate,x.DateTimeDeceased) : ""));
			AddFact("broken appointments",ProcedureCodes.IsValidCode("D9986") ? patientData.ListProcedures.Count(x => ProcedureCodes.GetStringProcCode(x.CodeNum,doThrowIfMissing:false)=="D9986")
				: Adjustments.GetAdjustForPatByType(patNum,PrefC.GetLong(PrefName.BrokenAppointmentAdjustmentType)).Count);
			AddFact("discharged",(EhrPatients.GetOne(patNum)??EhrPatients.Refresh(patNum)).DischargeDate);
			AddFact("specialty",Patients.GetPatientSpecialtyDef(patNum)?.ItemName??"");
			AddTobacco(patientData,AddFact,x => Snomeds.GetByCode(x.CodeValueResult)?.Description??"");
			List<DbTreatPlan> listTreatPlans=TreatPlans.GetAllCurrentForPat(patNum);
			HashSet<long> hashSetLingual=ProcLingualClassVs.GetForProcs(patientData.ListProcedures.Select(x => x.ProcNum).ToList()).ToHashSet();
			return ShowModule(patientData,patientData,patientData.TableProgNotes,listTreatPlans,TreatPlanAttaches.GetAllForPatNum(patNum),Popups.GetForPatient(patientData.Patient),ProcButtonQuicks.GetAll(),tableFacts,
				x => AllergyDefs.GetOne(x.AllergyDefNum)?.Description,x => InsPlans.GetCarrierName(x,patientData.ListInsPlans),x => ProcMultiVisits.IsProcInProcess(x),hashSetLingual.Contains,isRouted:false);
		}

		private static DataSet ShowModuleRouted(long patNum,bool isAudit) {
			ChartModuleQuestion chartModuleQuestion=new ChartModuleQuestion(patNum,_parts,isAudit,isSuperFamilyCommlogs:true);
			ChartModuleData chartModuleData=new ChartOlderReads().ReadAllAsync(new ChartModuleData(chartModuleQuestion,Send(chartModuleQuestion.MakeCall())),CancellationToken.None).GetAwaiter().GetResult();
			PatientData patientData=new PatientData();
			chartModuleData.FillInto(patientData);
			DataTable tableFacts=MakeTable("Facts","Fact","Value");
			void AddFact(string fact,object? value) => tableFacts.Rows.Add(fact,ReadResult.ToText(value));
			patientData.ListPatients.ForEach(x => AddFact("age of "+x.PatNum,x.PatNum==patNum ? chartModuleData.GetAgeText() : ""));
			AddFact("broken appointments",chartModuleData.CountBroken);
			AddFact("discharged",chartModuleData.DateDischarge);
			AddFact("specialty",chartModuleData.Specialty);
			AddTobacco(patientData,AddFact,chartModuleData.GetTobaccoName);
			return ShowModule(patientData,chartModuleData.Facts,chartModuleData.MakeProgNotes(new ChartModuleFilters(true)),chartModuleData.ListTreatPlans.Select(x => x.TreatPlan).ToList(),
				chartModuleData.ListTreatPlans.SelectMany(x => x.ListTreatPlanAttaches).ToList(),chartModuleData.ListPopups.ToList(),chartModuleData.ListProcButtonQuicks.ToList(),tableFacts,chartModuleData.GetAllergyName,
				x => chartModuleData.CarrierNames.GetValueOrDefault(x,""),chartModuleData.SetProcNumsInProcess.Contains,chartModuleData.SetProcNumsLingualClassV.Contains,isRouted:true);
		}

		///<summary>The last three, as the module shows them.</summary>
		private static void AddTobacco(PatientData patientData,Action<string,object?> actionAddFact,Func<EhrMeasureEvent,string> funcGetName) {
			List<EhrMeasureEvent> listEhrMeasureEvents=patientData.ListEhrMeasureEvents.OrderByDescending(x => x.DateTEvent).Take(3).ToList();
			for(int i=0;i<listEhrMeasureEvents.Count;i++) {
				actionAddFact("tobacco use "+(i+1),listEhrMeasureEvents[i].DateTEvent.ToShortDateString()+" "+funcGetName(listEhrMeasureEvents[i])+" "+listEhrMeasureEvents[i].MoreInfo);
			}
		}

		///<summary>patientDataMenus: what the menus ask before they offer something. The columns are those that the module shows or works with; a row that the API gives whole has them all.</summary>
		private static DataSet ShowModule(PatientData patientData,PatientData patientDataMenus,DataTable tableProgNotes,List<DbTreatPlan> listTreatPlans,List<TreatPlanAttach> listTreatPlanAttaches,List<Popup> listPopups,
			List<ProcButtonQuick> listProcButtonQuicks,DataTable tableFacts,Func<DbAllergy,string?> funcGetAllergyName,Func<long,string> funcGetCarrierName,Func<long,bool> funcIsInProcess,Func<long,bool> funcIsLingualClassV,bool isRouted)
		{
			long patNum=patientData.PatNum;
			DataSet dataSet=new DataSet();
			void Add(DataTable table,string name="") {
				table=table.DataSet==null ? table : table.Copy();
				table.TableName=name=="" ? table.TableName : name;
				dataSet.Tables.Add(table);
			}
			Add(tableProgNotes.Copy(),"ProgNotes");
			Add(patientData.TablePlannedAppts.Copy(),"Planned");
			Add(FamilyReads.MakeMembers("Members",patientData.ListPatients,isRouted));
			tableFacts.Rows.Add("patient",patientData.Patient.PatNum);
			tableFacts.Rows.Add("head of the super family",patientData.Patient.SuperFamily==0 ? "" : (patientData.PatientSuperFamHead??Patients.GetPat(patientData.Patient.SuperFamily))?.GetNameLF()??"");
			tableFacts.Rows.Add("payor type",patientData.ListPayorTypes.LastOrDefault()?.SopCode??"");
			Add(FamilyReads.MakeRows("PatientNote",new[] { patientData.PatientNote }));
			//Of the patient's own coverage; the database's reading has the whole family's
			List<InsSub> listInsSubs=patientData.ListPatPlans.Select(x => patientData.ListInsSubs.Find(y => y.InsSubNum==x.InsSubNum)!).Where(x => x!=null).Distinct().ToList();
			List<InsPlan> listInsPlans=listInsSubs.Select(x => patientData.ListInsPlans.Find(y => y.PlanNum==x.PlanNum)!).Where(x => x!=null).Distinct().ToList();
			Add(FamilyReads.MakeRows("PatPlans",patientData.ListPatPlans));
			Add(FamilyReads.MakeRows("InsSubs",listInsSubs));
			Add(FamilyReads.MakeRows("InsPlans",listInsPlans));
			listInsPlans.ForEach(x => tableFacts.Rows.Add("carrier of plan "+x.PlanNum,funcGetCarrierName(x.PlanNum)));
			Add(FamilyReads.MakeRows("Benefits",patientData.ListBenefits));
			Add(FamilyReads.MakeRows("Appointments",patientData.ListAppointments));
			Add(FamilyReads.MakeRows("ToothInitials",patientData.ListToothInitials));
			Add(FamilyReads.MakeRows("OrthoHardwares",patientData.ListOrthoHardwares));
			Add(FamilyReads.MakeRows("OrthoCharts",patientData.ListOrthoCharts,"OrthoChartNum","PatNum","DateService","FieldName","FieldValue","UserNum","ProvNum","OrthoChartRowNum"));
			Add(FamilyReads.MakeRows("OrthoChartRows",patientData.ListOrthoChartRows,"OrthoChartRowNum","PatNum","DateTimeService","UserNum","ProvNum","Signature"));
			Add(FamilyReads.MakeRows("PatFields",patientData.ListPatFields));
			Add(FamilyReads.MakeRows("PatRestrictions",patientData.ListPatRestrictions));
			Add(FamilyReads.MakeRows("Referrals",patientData.ListRefAttaches));
			Add(FamilyReads.MakeRows("PopUps",listPopups));
			Add(FamilyReads.MakeRows("Buttons",listProcButtonQuicks));
			Add(FamilyReads.MakeRows("Allergies",patientData.ListAllergies.FindAll(x => x.StatusIsActive),"AllergyNum","AllergyDefNum","Reaction"));
			patientData.ListAllergies.FindAll(x => x.StatusIsActive).ForEach(x => tableFacts.Rows.Add("allergy "+x.AllergyNum,funcGetAllergyName(x)??"(gone)"));
			Add(FamilyReads.MakeRows("Problems",patientData.ListDiseases.FindAll(x => x.ProbStatus==ProblemStatus.Active),"DiseaseNum","DiseaseDefNum","PatNote"));
			Add(FamilyReads.MakeRows("Medications",patientData.ListMedicationPats.FindAll(x => x.DateStop.Year<1880 || x.DateStop.Date>=DateTime.Today),"MedicationPatNum","MedicationNum","PatNote","MedDescript","DateStop"));
			DataTable tablePlans=MakeTable("Plans","TreatPlanNum","TPStatus","Heading");
			listTreatPlans.ForEach(x => tablePlans.Rows.Add(x.TreatPlanNum,x.TPStatus,x.Heading));
			Add(tablePlans);
			HashSet<long> hashSetPlans=listTreatPlans.Select(x => x.TreatPlanNum).ToHashSet();
			Add(FamilyReads.MakeRows("PlanProcedures",listTreatPlanAttaches.Where(x => hashSetPlans.Contains(x.TreatPlanNum)),"TreatPlanNum","ProcNum","Priority"));
			AddPictures(patientData,Add);
			DataTable tableMenus=MakeTable("Menus","ProcNum","ProcStatus","AptNum","PlannedAptNum","ProcNumLab","HasAdjustments","HasPaySplits","IsOnClaim","Preauthorizations","IsOnOrthoCase","IsInProcess","IsLingualClassV","Group");
			foreach(DbProcedure procedure in patientDataMenus.ListProcedures.Where(x => x.ProcStatus!=ProcStat.D)) {
				List<DbClaimProc> listClaimProcs=patientDataMenus.ListClaimProcs.FindAll(x => x.ProcNum==procedure.ProcNum && x.ClaimNum!=0);
				tableMenus.Rows.Add(procedure.ProcNum,procedure.ProcStatus,procedure.AptNum,procedure.PlannedAptNum,procedure.ProcNumLab,patientDataMenus.ListAdjustments.Any(x => x.ProcNum==procedure.ProcNum),
					patientDataMenus.ListPaySplits.Any(x => x.ProcNum==procedure.ProcNum),listClaimProcs.Any(x => x.Status!=ClaimProcStatus.Preauth),
					string.Join(",",listClaimProcs.Where(x => x.Status==ClaimProcStatus.Preauth).Select(x => x.ClaimNum).Distinct().OrderBy(x => x)),patientDataMenus.ListOrthoProcLinks.Any(x => x.ProcNum==procedure.ProcNum),
					funcIsInProcess(procedure.ProcNum),funcIsLingualClassV(procedure.ProcNum),
					string.Join(",",patientDataMenus.ListProcGroupItems.Where(x => x.GroupNum==procedure.ProcNum).Select(x => x.ProcNum).OrderBy(x => x)));
			}
			Add(tableMenus);
			Add(tableFacts);
			return dataSet;
		}

		///<summary>The images and mounts of the categories that the Chart shows.</summary>
		private static void AddPictures(PatientData patientData,Action<DataTable,string> actionAdd) {
			List<long> listDefNums=Defs.GetDefsForCategory(DefCat.ImageCats,true).FindAll(x => x.ItemValue.Contains("X")).Select(x => x.DefNum).ToList();
			DataTable table=MakeTable("Pictures","DocNum","MountNum","DocCategory","DateCreated","Description","FileName","ImgType");
			foreach(Document document in patientData.ListDocuments.FindAll(x => x.MountItemNum==0 && listDefNums.Contains(x.DocCategory))) {
				table.Rows.Add(document.DocNum,0,document.DocCategory,document.DateCreated,document.Description,document.FileName,document.ImgType);
			}
			foreach(Mount mount in patientData.ListMounts.FindAll(x => listDefNums.Contains(x.DocCategory))) {
				table.Rows.Add(0,mount.MountNum,mount.DocCategory,mount.DateCreated,mount.Description,"","");
			}
			actionAdd(table,"");
		}
		#endregion The Chart module

		#region Edit Procedure
		///<summary>A few of each status, and with the most of everything that the window has.</summary>
		private static List<long> GetProcNums(ReadData readData) {
			List<long> listProcNums=new List<long>();
			const string FROM="SELECT procedurelog.ProcNum FROM procedurelog INNER JOIN patient ON patient.PatNum=procedurelog.PatNum ";
			void Add(string command) => listProcNums.AddRange(readData.GetNums(FROM+command));
			foreach(ProcStat procStat in Enum.GetValues<ProcStat>().Where(x => x!=ProcStat.D)) {
				Add("WHERE procedurelog.ProcStatus="+(int)procStat+" ORDER BY procedurelog.ProcNum DESC LIMIT 2");
			}
			foreach(string table in new[] { "claimproc","paysplit","adjustment","refattach","procnote","orthoproclink","procmultivisit","supplyledger","proclingualclassv" }) {
				Add("INNER JOIN "+table+" t ON t.ProcNum=procedurelog.ProcNum WHERE procedurelog.ProcStatus!="+(int)ProcStat.D+" GROUP BY procedurelog.ProcNum ORDER BY COUNT(*) DESC,procedurelog.ProcNum LIMIT 2");
			}
			Add("INNER JOIN procedurelog lab ON lab.ProcNumLab=procedurelog.ProcNum WHERE lab.ProcStatus!="+(int)ProcStat.D+" ORDER BY procedurelog.ProcNum DESC LIMIT 1");
			Add("WHERE procedurelog.IsLocked=1 ORDER BY procedurelog.ProcNum LIMIT 1");
			Add("WHERE procedurelog.SnomedBodySite!='' ORDER BY procedurelog.ProcNum LIMIT 1");
			Add("INNER JOIN toothinitial t ON t.PatNum=procedurelog.PatNum WHERE t.InitialType="+(int)ToothInitialType.Primary+" AND procedurelog.ProcStatus!="+(int)ProcStat.D+" ORDER BY procedurelog.ProcNum LIMIT 1");
			Add("ORDER BY procedurelog.ProcNum LIMIT 1");
			//as in the Chart: a coverage whose plan is gone is repaired by the program while it reads
			HashSet<long> hashSetWithoutPlan=new HashSet<long>(readData.GetNums("SELECT DISTINCT procedurelog.ProcNum FROM procedurelog INNER JOIN patplan ON patplan.PatNum=procedurelog.PatNum "
				+"LEFT JOIN inssub ON inssub.InsSubNum=patplan.InsSubNum LEFT JOIN insplan ON insplan.PlanNum=inssub.PlanNum WHERE insplan.PlanNum IS NULL"));
			return listProcNums.Distinct().Where(x => !hashSetWithoutPlan.Contains(x)).ToList();
		}

		private static DataSet ShowProcedureDirect(long procNum) {
			DbProcedure procedure=Procedures.GetOneProc(procNum,true);
			ProcEdit.LoadData loadData=ProcEdit.GetLoadData(procedure,Patients.GetPat(procedure.PatNum),Patients.GetFamily(procedure.PatNum));
			//The database gives the claims and adjustments of the whole patient; the window looks for the procedure's own
			loadData.ListClaims.RemoveAll(x => !loadData.ListClaimProcsForProc.Exists(y => y.ClaimNum==x.ClaimNum));
			loadData.ArrAdjustments=loadData.ArrAdjustments.Where(x => x.ProcNum==procNum).ToArray();
			ProcNote? procNote=ProcNotes.GetNewestForProc(procNum);
			return ShowProcedure(procedure,loadData,procNote,!string.IsNullOrEmpty(procedure.Signature),listPlans => SubstitutionLinks.GetAllForPlans(listPlans),Procedures.GetCanadianLabFees(procNum),
				ToothInitials.GetPriTeeth(ToothInitials.GetPatientData(procedure.PatNum)),string.IsNullOrEmpty(procedure.SnomedBodySite) ? null : Snomeds.GetByCode(procedure.SnomedBodySite),
				InventoryTracking.GetProcMaterials(new List<long> { procNum }).Count>0,MaterialsUsedL.GetImplantLotText(procNum),ProcLingualClassVs.GetForProcs(new List<long> { procNum }).Contains(procNum));
		}

		private static DataSet ShowProcedureRouted(long procNum) {
			ProcedureEditQuestion procedureEditQuestion=new ProcedureEditQuestion(procNum,0);
			ProcedureEditData procedureEditData=new ProcedureEditData(procedureEditQuestion,Send(procedureEditQuestion.MakeCall()));
			return ShowProcedure(procedureEditData.Procedure,procedureEditData.MakeLoadData(),procedureEditData.NoteNewest,procedureEditData.IsNoteSigned,
				listPlans => procedureEditData.ListSubstitutionLinks.FindAll(x => listPlans.Exists(y => y.PlanNum==x.PlanNum)),procedureEditData.ListProceduresLab,procedureEditData.ListPrimaryTeeth,procedureEditData.SnomedBodySite,
				procedureEditData.CountMaterials>0,MaterialsUsedL.GetImplantLotText(procedureEditData.ListImplantLots),procedureEditData.IsLingualClassV);
		}

		private static DataSet ShowProcedure(DbProcedure procedure,ProcEdit.LoadData loadData,ProcNote? procNote,bool isNoteSigned,Func<List<InsPlan>,List<SubstitutionLink>> funcGetSubstitutionLinks,List<DbProcedure> listProceduresLab,
			List<string> listPrimaryTeeth,Snomed? snomedBodySite,bool hasMaterials,string implantLots,bool isLingualClassV)
		{
			DataSet dataSet=new DataSet();
			dataSet.Tables.Add(FamilyReads.MakeRows("Procedure",new[] { procedure }));
			//Of the patient's coverage and of the estimates; the database's reading has the whole family's
			HashSet<long> hashSetInsSubNums=loadData.ListPatPlans.Select(x => x.InsSubNum).Concat(loadData.ListClaimProcsForProc.Select(x => x.InsSubNum)).ToHashSet();
			List<InsSub> listInsSubs=loadData.ListInsSubs.FindAll(x => hashSetInsSubNums.Contains(x.InsSubNum));
			List<InsPlan> listInsPlans=loadData.ListInsPlans.FindAll(x => listInsSubs.Exists(y => y.PlanNum==x.PlanNum));
			dataSet.Tables.Add(FamilyReads.MakeRows("PatPlans",loadData.ListPatPlans));
			dataSet.Tables.Add(FamilyReads.MakeRows("InsSubs",listInsSubs));
			dataSet.Tables.Add(FamilyReads.MakeRows("InsPlans",listInsPlans));
			dataSet.Tables.Add(FamilyReads.MakeRows("Benefits",loadData.ListBenefits));
			dataSet.Tables.Add(FamilyReads.MakeRows<DbClaim>("Claims",loadData.ListClaims));
			dataSet.Tables.Add(FamilyReads.MakeRows<DbClaimProc>("ClaimProcs",loadData.ListClaimProcsForProc));
			dataSet.Tables.Add(FamilyReads.MakeRows("Referrals",loadData.ListRefAttaches));
			dataSet.Tables.Add(FamilyReads.MakeRows("PaySplits",loadData.ListPaySplitsForProc));
			dataSet.Tables.Add(FamilyReads.MakeRows("Payments",loadData.ListPaymentsForProc));
			dataSet.Tables.Add(FamilyReads.MakeRows("Adjustments",loadData.ArrAdjustments));
			dataSet.Tables.Add(FamilyReads.MakeRows("SubstitutionLinks",funcGetSubstitutionLinks(listInsPlans)));
			dataSet.Tables.Add(FamilyReads.MakeRows("Labs",listProceduresLab,"ProcNum","CodeNum","ProcFee","ProcStatus"));
			DataTable tableFacts=MakeTable("Facts","Fact","Value");
			tableFacts.Rows.Add("newest note",procNote==null ? "(none)" : procNote.ProcNoteNum+", "+ReadResult.ToText(procNote.EntryDateTime)+", user "+procNote.UserNum+": "+procNote.Note);
			tableFacts.Rows.Add("text and user of the note",procedure.UserNum+": "+procedure.Note);
			tableFacts.Rows.Add("the note is signed",isNoteSigned);
			tableFacts.Rows.Add("ortho case",loadData.OrthoProcedureLink?.OrthoCaseNum??0);
			tableFacts.Rows.Add("primary teeth",string.Join(",",listPrimaryTeeth.OrderBy(x => x,StringComparer.Ordinal)));
			tableFacts.Rows.Add("body site",snomedBodySite?.Description??"");
			tableFacts.Rows.Add("materials",hasMaterials);
			tableFacts.Rows.Add("implant lots",implantLots);
			tableFacts.Rows.Add("lingual class V",isLingualClassV);
			dataSet.Tables.Add(tableFacts);
			return dataSet;
		}
		#endregion Edit Procedure

		#region Group Note
		///<summary>With the most procedures, signed, signed twice, locked, and the newest.</summary>
		internal static List<long> GetGroupNums(ReadData readData) {
			const string FROM="SELECT procgroupitem.GroupNum FROM procgroupitem INNER JOIN procedurelog ON procedurelog.ProcNum=procgroupitem.GroupNum INNER JOIN patient ON patient.PatNum=procedurelog.PatNum ";
			const string THERE=" AND NOT EXISTS(SELECT 1 FROM procgroupitem item LEFT JOIN procedurelog linked ON linked.ProcNum=item.ProcNum WHERE item.GroupNum=procgroupitem.GroupNum AND linked.ProcNum IS NULL)";
			List<long> listGroupNums=new List<long>();
			void Add(string command) => listGroupNums.AddRange(readData.GetNums(FROM+command));
			Add("WHERE procedurelog.ProcStatus!="+(int)ProcStat.D+THERE+" GROUP BY procgroupitem.GroupNum ORDER BY COUNT(*) DESC,procgroupitem.GroupNum LIMIT 5");
			foreach(string column in new[] { "Signature","Signature2" }) {
				Add("INNER JOIN procnote ON procnote.ProcNum=procgroupitem.GroupNum WHERE procedurelog.ProcStatus!="+(int)ProcStat.D+" AND procnote."+column+"!=''"+THERE+" GROUP BY procgroupitem.GroupNum ORDER BY procgroupitem.GroupNum DESC LIMIT 2");
			}
			Add("WHERE procedurelog.IsLocked=1 AND procedurelog.ProcStatus!="+(int)ProcStat.D+THERE+" ORDER BY procgroupitem.GroupNum LIMIT 1");
			Add("WHERE procedurelog.ProcStatus!="+(int)ProcStat.D+THERE+" ORDER BY procgroupitem.GroupNum DESC LIMIT 2");
			return listGroupNums.Distinct().ToList();
		}

		private static DataSet ShowGroupNoteDirect(long groupNum) {
			List<ProcGroupItem> listProcGroupItems=ProcGroupItems.GetForGroup(groupNum);
			return ShowGroupNote(Procedures.GetOneProc(groupNum,true),ProcNotes.GetNewestForProc(groupNum),listProcGroupItems,listProcGroupItems.Select(x => Procedures.GetOneProc(x.ProcNum,false)).ToList(),x => ProcMultiVisits.IsProcInProcess(x),
				ProcLingualClassVs.GetForProcs(listProcGroupItems.Select(x => x.ProcNum).ToList()).Contains);
		}

		private static DataSet ShowGroupNoteRouted(long groupNum) {
			GroupNoteQuestion groupNoteQuestion=new GroupNoteQuestion(groupNum,0);
			GroupNoteData groupNoteData=new GroupNoteData(groupNoteQuestion,Send(groupNoteQuestion.MakeCall()));
			return ShowGroupNote(groupNoteData.ProcedureGroup,groupNoteData.NoteNewest,groupNoteData.ListProcGroupItems,groupNoteData.ListProcedures,groupNoteData.ProcNumsInProcess.Contains,groupNoteData.ProcNumsLingualClassV.Contains);
		}

		private static DataSet ShowGroupNote(DbProcedure procedureGroup,ProcNote? procNote,List<ProcGroupItem> listProcGroupItems,List<DbProcedure> listProcedures,Func<long,bool> funcIsInProcess,Func<long,bool> funcIsLingualClassV) {
			DataSet dataSet=new DataSet();
			dataSet.Tables.Add(FamilyReads.MakeRows("Note",new[] { procedureGroup },"ProcNum","PatNum","AptNum","CodeNum","ProcDate","DateEntryC","ProcStatus","ProvNum","ClinicNum","IsLocked"));
			//A note without a signature has nothing to say of its pad
			DataTable tableNewest=MakeTable("Newest","ProcNoteNum","EntryDateTime","UserNum","Note","Signature","SigIsTopaz","UserNum2","Signature2","SigIsTopaz2");
			if(procNote!=null) {
				tableNewest.Rows.Add(procNote.ProcNoteNum,procNote.EntryDateTime,procNote.UserNum,procNote.Note,procNote.Signature??"",!string.IsNullOrEmpty(procNote.Signature) && procNote.SigIsTopaz,procNote.UserNum2,
					procNote.Signature2??"",!string.IsNullOrEmpty(procNote.Signature2) && procNote.SigIsTopaz2);
			}
			dataSet.Tables.Add(tableNewest);
			DataTable tableProcedures=MakeTable("Procedures","ProcGroupItemNum","ProcNum","ProcDate","CodeNum","ToothNum","ToothRange","Surf","ProvNum","ProcStatus","ProcFee","UnitQty","BaseUnits","IsLocked","IsInProcess","IsLingualClassV");
			for(int i=0;i<listProcedures.Count;i++) {
				DbProcedure procedure=listProcedures[i];
				tableProcedures.Rows.Add(listProcGroupItems[i].ProcGroupItemNum,procedure.ProcNum,procedure.ProcDate,procedure.CodeNum,procedure.ToothNum,procedure.ToothRange,procedure.Surf,procedure.ProvNum,procedure.ProcStatus,
					procedure.ProcFee,procedure.UnitQty,procedure.BaseUnits,procedure.IsLocked,funcIsInProcess(procedure.ProcNum),funcIsLingualClassV(procedure.ProcNum));
			}
			dataSet.Tables.Add(tableProcedures);
			return dataSet;
		}
		#endregion Group Note

		#region The Perio Chart
		///<summary>With the most exams and readings, with several of one day, with an implant, and one without any.</summary>
		private static List<long> GetPatNumsPerio(ReadData readData) {
			List<long> listPatNums=new List<long>();
			void Add(string command) => listPatNums.AddRange(readData.GetNums(command));
			const string FROM="FROM perioexam INNER JOIN patient ON patient.PatNum=perioexam.PatNum ";
			Add("SELECT perioexam.PatNum "+FROM+"GROUP BY perioexam.PatNum ORDER BY COUNT(*) DESC,perioexam.PatNum LIMIT 5");
			Add("SELECT perioexam.PatNum "+FROM+"INNER JOIN periomeasure ON periomeasure.PerioExamNum=perioexam.PerioExamNum GROUP BY perioexam.PatNum ORDER BY COUNT(*) DESC,perioexam.PatNum LIMIT 5");
			Add("SELECT perioexam.PatNum "+FROM+"GROUP BY perioexam.PatNum,ExamDate HAVING COUNT(*)>1 ORDER BY perioexam.PatNum LIMIT 2");
			Add("SELECT perioexam.PatNum "+FROM+"INNER JOIN procedurelog ON procedurelog.PatNum=perioexam.PatNum INNER JOIN procedurecode ON procedurecode.CodeNum=procedurelog.CodeNum AND PaintType="+(int)ToothPaintingType.Implant
				+" GROUP BY perioexam.PatNum ORDER BY perioexam.PatNum LIMIT 2");
			Add("SELECT perioexam.PatNum "+FROM+"INNER JOIN toothinitial ON toothinitial.PatNum=perioexam.PatNum AND InitialType="+(int)ToothInitialType.Missing+" GROUP BY perioexam.PatNum ORDER BY perioexam.PatNum LIMIT 2");
			Add("SELECT PatNum FROM patient WHERE PatStatus=0 AND NOT EXISTS(SELECT 1 FROM perioexam WHERE perioexam.PatNum=patient.PatNum) ORDER BY PatNum LIMIT 1");
			return listPatNums.Distinct().ToList();
		}

		private static DataSet ShowPerioDirect(long patNum) {
			return ShowPerio(PerioExams.Refresh(patNum),PerioMeasures.GetForPatient(patNum),ToothInitials.GetMissingOrHiddenTeeth(ToothInitials.GetPatientData(patNum)),
				PerioTeeth.FromProcedures(Procedures.Refresh(patNum),x => ProcedureCodes.GetProcCode(x)));
		}

		private static DataSet ShowPerioRouted(long patNum) {
			PerioChartQuestion perioChartQuestion=new PerioChartQuestion(patNum);
			PerioChartData perioChartData=new PerioChartData(perioChartQuestion,Send(perioChartQuestion.MakeCall()));
			return ShowPerio(perioChartData.MakePerioExams(),perioChartData.MakePerioMeasures(),perioChartData.ListMissingTeeth,perioChartData.TeethDrawn);
		}

		private static DataSet ShowPerio(List<DbPerioExam> listPerioExams,List<PerioMeasure> listPerioMeasures,List<string> listMissingTeeth,PerioTeeth perioTeeth) {
			DataSet dataSet=new DataSet();
			dataSet.Tables.Add(FamilyReads.MakeRows<DbPerioExam>("Exams",PerioChartData.Sort(listPerioExams)));
			dataSet.Tables.Add(ShowMeasures("Measures",listPerioMeasures));
			DataTable tableFacts=MakeTable("Facts","Fact","Value");
			tableFacts.Rows.Add("missing teeth",string.Join(",",listMissingTeeth.OrderBy(x => x,StringComparer.Ordinal)));
			tableFacts.Rows.Add("teeth with an implant",string.Join(",",perioTeeth.TeethWithImplant.OrderBy(x => x)));
			tableFacts.Rows.Add("teeth with a crown",string.Join(",",perioTeeth.TeethWithCrown.OrderBy(x => x)));
			dataSet.Tables.Add(tableFacts);
			return dataSet;
		}

		private static DataSet ShowReadings(long patNum) {
			DataSet dataSet=new DataSet();
			dataSet.Tables.Add(ShowMeasures("Measures",PerioMeasures.GetForPatient(patNum)));
			List<DbPerioExam> listPerioExams=PerioExams.Refresh(patNum);
			dataSet.Tables.Add(ShowMeasures("OfExams",listPerioExams.SelectMany(x => PerioMeasures.GetAllForExam(x.PerioExamNum)).ToList()));
			DataTable tableSkipped=MakeTable("Skipped","PerioExamNum","Teeth");
			listPerioExams.ForEach(x => tableSkipped.Rows.Add(x.PerioExamNum,string.Join(",",PerioMeasures.GetSkipped(x.PerioExamNum).OrderBy(y => y))));
			dataSet.Tables.Add(tableSkipped);
			return dataSet;
		}

		private static DataTable ShowMeasures(string name,List<PerioMeasure> listPerioMeasures) {
			DataTable tableMeasures=MakeTable(name,"PerioExamNum","SequenceType","IntTooth","ToothValue","MBvalue","Bvalue","DBvalue","MLvalue","Lvalue","DLvalue");
			//A row that has nothing says as much as none (READS-CHART, section 4)
			foreach(PerioMeasure perioMeasure in listPerioMeasures.Where(x => x.ToothValue!=-1 || new[] { x.MBvalue,x.Bvalue,x.DBvalue,x.MLvalue,x.Lvalue,x.DLvalue }.Any(y => y!=-1 && (y!=0 || x.SequenceType!=PerioSequenceType.BleedSupPlaqCalc)))
				.OrderBy(x => x.PerioExamNum).ThenBy(x => x.SequenceType).ThenBy(x => x.IntTooth))
			{
				tableMeasures.Rows.Add(perioMeasure.PerioExamNum,perioMeasure.SequenceType,perioMeasure.IntTooth,perioMeasure.ToothValue,perioMeasure.MBvalue,perioMeasure.Bvalue,perioMeasure.DBvalue,perioMeasure.MLvalue,
					perioMeasure.Lvalue,perioMeasure.DLvalue);
			}
			return tableMeasures;
		}
		#endregion The Perio Chart
	}
}
