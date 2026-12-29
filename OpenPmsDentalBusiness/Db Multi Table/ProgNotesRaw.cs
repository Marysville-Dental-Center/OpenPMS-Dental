// READS-CHART (docs/port-notes/READS-CHART.md, 1.2): what the progress notes of the Chart module are made of, read from the database. ChartModules.MakeProgNotes makes the grid's rows of it, and the
// same rows of an answer of the OpenPMS API (Api/Clinical/ChartModuleRows.cs). The queries are Open Dental's code, moved here from ChartModules.GetProgNotes, and keep its license, the GNU General
// Public License, version 2 or later (NOTICE); the rest is licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using CodeBase;
using DataConnectionBase;

namespace OpenPmsDentalBusiness {
	///<summary>One table for each kind of row, with the columns of the database. A kind that the filters leave out is null.</summary>
	public sealed class ProgNotesRaw {
		public long PatNum;
		public bool IsAuditMode;
		public DataTable TableProcs;
		///<summary>Every version of each procedure's note.</summary>
		public DataTable TableNotes;
		///<summary>LINGUAL-V: shown as L5 and painted as the lingual band.</summary>
		public HashSet<long> HashSetLingualClassV=new HashSet<long>();
		public DataTable TableComm;
		public DataTable TableForm;
		public DataTable TableRx;
		public DataTable TableLab;
		public DataTable TableTask;
		public DataTable TableApt;
		public DataTable TableEmail;
		public DataTable TableSheet;
		public DataTable TableEForm;
		public DataTable TableChartLetters;
		///<summary>By time.</summary>
		public Dictionary<long,List<TaskNote>> DictTaskNotes=new Dictionary<long,List<TaskNote>>();
		///<summary>The first names of the patient's clones, whose sheets and eForms show here too.</summary>
		public Dictionary<long,string> DictCloneFNames=new Dictionary<long,string>();
		public Func<long,ProcedureCode> FuncGetProcCode;
		public Func<long,string> FuncGetTaskListPath;
		///<summary>Asked for only when there is a group note.</summary>
		public Func<List<ProcGroupItem>> FuncGetProcGroupItems;

		public ProcedureCode GetProcCode(long codeNum) {
			return FuncGetProcCode(codeNum);
		}

		public string GetTaskListPath(long taskListNum) {
			return FuncGetTaskListPath(taskListNum);
		}

		public List<TaskNote> GetTaskNotes(long taskNum) {
			return DictTaskNotes.TryGetValue(taskNum,out List<TaskNote> listTaskNotes) ? listTaskNotes : new List<TaskNote>();
		}

		///<summary>Blank for somebody who is no clone of the patient.</summary>
		public string GetCloneFName(long patNum) {
			return DictCloneFNames.TryGetValue(patNum,out string fName) ? fName : "";
		}

		public List<ProcGroupItem> GetProcGroupItems() {
			return FuncGetProcGroupItems();
		}

		public static ProgNotesRaw FromDatabase(long patNum,bool isAuditMode,ChartModuleFilters componentsToLoad) {
			Meth.NoCheckMiddleTierRole();
			//PERF-FIX (docs/specs/performance-fixes.md, 4): each code from the cache, and from the database only for a code the cache does not
			//have, once per code per refresh, instead of the whole procedurecode table read on every refresh.
			Dictionary<long,ProcedureCode> dictProcCodesFromDb=new Dictionary<long,ProcedureCode>();
			ProgNotesRaw progNotesRaw=new ProgNotesRaw { PatNum=patNum,IsAuditMode=isAuditMode,FuncGetProcCode=x => ProcedureCodes.GetProcCodeCacheFirst(x,dictProcCodesFromDb),
				FuncGetProcGroupItems=() => ProcGroupItems.GetPatientData(patNum) };
			DataConnection dcon=new DataConnection();
			string command;
			if(componentsToLoad.ShowTreatPlan
				|| componentsToLoad.ShowCompleted
				|| componentsToLoad.ShowExisting
				|| componentsToLoad.ShowReferred
				|| componentsToLoad.ShowConditions)
			{
				command="SELECT provider.Abbr,procedurecode.AbbrDesc,appointment.AptDateTime,procedurelog.BaseUnits,procedurelog.ClinicNum,"
				+"procedurelog.CodeNum,procedurelog.DateEntryC,procedurelog.DateTP,"
				+"procedurecode.Descript,Dx,HideGraphics,"
				+"(SELECT MAX(HL7ProcAttachNum)	FROM hl7procattach WHERE hl7procattach.ProcNum=procedurelog.ProcNum) HL7ProcAttachNum,"
				+"IsLocked,"
				+"LaymanTerm,procedurelog.Priority,procedurecode.ProcCode,ProcDate,ProcFee,procedurelog.ProcNum,ProcNumLab,procedurelog.ProcTime,"
				+"procedurelog.ProcTimeEnd,procedurelog.Prognosis,provider.ProvNum,ProcStatus,Surf,ToothNum,ToothRange,UnitQty "
				+"FROM procedurelog "
				+"LEFT JOIN procedurecode ON procedurecode.CodeNum=procedurelog.CodeNum "
				+"LEFT JOIN provider ON provider.ProvNum=procedurelog.ProvNum "
				+"LEFT JOIN appointment ON appointment.AptNum=procedurelog.AptNum "
				+"AND (appointment.AptStatus="+POut.Long((int)ApptStatus.Scheduled)
				+" OR appointment.AptStatus="+POut.Long((int)ApptStatus.Broken)
				+" OR appointment.AptStatus="+POut.Long((int)ApptStatus.Complete)
				+") WHERE procedurelog.PatNum="+POut.Long(patNum);
				if(!isAuditMode) {//regular mode
					command+=" AND (ProcStatus !=6"//not deleted
						+" OR IsLocked=1)";//Any locked proc should show.  This forces invalidated (deleted locked) procs to show.
				}
				command+=" ORDER BY ProcDate";//we'll just have to reorder it anyway
				progNotesRaw.TableProcs=dcon.GetTable(command);
				command="SELECT ProcNum,ProcNoteNum,EntryDateTime,UserNum,Note,"
				+"CASE WHEN Signature!='' THEN 1 ELSE 0 END AS SigPresent "
				+",UserNum2,CASE WHEN Signature2!='' THEN 1 ELSE 0 END AS Sig2Present "//26.1 group note second signature (M2-NOTES)
				+"FROM procnote WHERE PatNum="+POut.Long(patNum)
				+" ORDER BY EntryDateTime";// but this helps when looping for notes
				progNotesRaw.TableNotes=dcon.GetTable(command);
				progNotesRaw.HashSetLingualClassV=ProcLingualClassVs.GetForPat(patNum);
			}
			if(componentsToLoad.ShowCommLog) {
				long podiumProgramNum=Programs.GetCur(ProgramName.Podium).ProgramNum;
				bool showPodiumCommlogs=PIn.Bool(ProgramProperties.GetPropVal(podiumProgramNum,Podium.PropertyDescs.ShowCommlogsInChartAndAccount));
				string wherePodiumCommlog="";
				if(!showPodiumCommlogs) {
					wherePodiumCommlog="AND (commlog.CommSource!="+POut.Int((int)CommItemSource.ProgramLink)
						+" OR (commlog.CommSource="+POut.Int((int)CommItemSource.ProgramLink)+" AND commlog.ProgramNum!="+POut.Long(podiumProgramNum)+")) ";
				}
				string whereFamilyCommLog="AND p1.PatNum=p2.PatNum ";
				if(componentsToLoad.ShowSuperFamilyCommLog) {
					whereFamilyCommLog="AND (p1.Guarantor=p2.Guarantor OR (p1.SuperFamily>0 AND p1.SuperFamily=p2.SuperFamily)) ";
				}
				else if(componentsToLoad.ShowFamilyCommLog) {
					whereFamilyCommLog="AND p1.Guarantor=p2.Guarantor ";
				}
				command="SELECT CommlogNum,CommDateTime,commlog.DateTimeEnd,CommType,Note,commlog.PatNum,UserNum,p1.FName,p1.LName,CommSource,"
				+"CASE WHEN Signature!='' THEN 1 ELSE 0 END SigPresent "
				+"FROM patient p1,patient p2,commlog "
				+"WHERE commlog.PatNum=p1.PatNum "
				+whereFamilyCommLog
				+"AND p2.PatNum="+POut.Long(patNum)+" "
				+wherePodiumCommlog
				+"ORDER BY CommDateTime";
				progNotesRaw.TableComm=dcon.GetTable(command);
			}
			if(componentsToLoad.ShowFormPat) {
				command="SELECT FormDateTime,FormPatNum "
					+ "FROM formpat WHERE PatNum =" + POut.Long(patNum) + " ORDER BY FormDateTime";
				progNotesRaw.TableForm=dcon.GetTable(command);
			}
			if(componentsToLoad.ShowRX) {
				command="SELECT RxNum,RxDate,Drug,Disp,ProvNum,Notes,PharmacyNum,UserNum,RxType,DateTStamp FROM rxpat WHERE PatNum="+POut.Long(patNum)
				+" ORDER BY RxDate";
				progNotesRaw.TableRx=dcon.GetTable(command);
			}
			if(componentsToLoad.ShowLabCases) {
				command="SELECT labcase.*,laboratory.LaboratoryNum LaboratoryNumFound,Description,Phone FROM labcase "
				+"LEFT JOIN laboratory ON labcase.LaboratoryNum=laboratory.LaboratoryNum "
				+"WHERE PatNum="+POut.Long(patNum)
				+" ORDER BY DateTimeCreated";
				progNotesRaw.TableLab=dcon.GetTable(command);
			}
			if(componentsToLoad.ShowTasks) {
				Family family=Patients.GetFamily(patNum);
				command="SELECT task.*,COALESCE(tasklist.Descript,'') ListDisc,fampat.FName,fampat.PatNum, COUNT(taskattachment.TaskNum) attachmentCount "
				+"FROM patient pat "
				+"INNER JOIN patient fampat ON fampat.Guarantor=pat.Guarantor "
				+"INNER JOIN task ON task.KeyNum=fampat.PatNum AND task.ObjectType="+POut.Int((int)TaskObjectType.Patient)+" "
				+"LEFT JOIN tasklist ON task.TaskListNum=tasklist.TaskListNum "
				+"LEFT JOIN taskattachment ON task.TaskNum=taskattachment.TaskNum "
				+"WHERE pat.PatNum="+POut.Long(patNum)+" "
				+"GROUP BY task.TaskNum "
				+"UNION ALL "
				+"SELECT task.*,COALESCE(tasklist.Descript,'') ListDisc,patient.FName,patient.PatNum, COUNT(taskattachment.TaskNum) attachmentCount "
				+"FROM task "
				+"INNER JOIN appointment ON appointment.AptNum=task.KeyNum AND task.ObjectType="+POut.Int((int)TaskObjectType.Appointment)+" "
				+"LEFT JOIN tasklist ON task.TaskListNum=tasklist.TaskListNum "
				+"LEFT JOIN patient ON patient.PatNum=appointment.PatNum "
				+"LEFT JOIN taskattachment ON task.TaskNum=taskattachment.TaskNum "
				+"WHERE appointment.PatNum IN ("+string.Join(",",family.ListPats.Select(x => x.PatNum))+") "
				+"GROUP BY task.TaskNum "
				+"ORDER BY DateTimeEntry";
				progNotesRaw.TableTask=dcon.GetTable(command);
				List<long> taskNums=progNotesRaw.TableTask.Select().Select(x => PIn.Long(x["TaskNum"].ToString())).ToList();
				List<TaskList> listTaskLists=TaskLists.GetAll();
				progNotesRaw.FuncGetTaskListPath=x => TaskLists.GetFullPath(x,listTaskLists);
				progNotesRaw.DictTaskNotes=TaskNotes.RefreshForTasks(taskNums).GroupBy(x => x.TaskNum).ToDictionary(x => x.Key,x => x.ToList());
			}
			command="SELECT * FROM appointment WHERE PatNum="+POut.Long(patNum);
			if(!componentsToLoad.ShowAppointments) {
				//only the planned ones; whether they show in the grid is up to the program's box
				command+=" AND AptStatus = "+POut.Int((int)ApptStatus.Planned);
			}
			command+=" ORDER BY AptDateTime";
			progNotesRaw.TableApt=dcon.GetTable(command);
			if(componentsToLoad.ShowEmail) {
				List<EmailSentOrReceived> listAckTypes=EmailMessages.GetUnsentTypes(EmailPlatform.Ack).Concat(EmailMessages.GetSentTypes(EmailPlatform.Ack)).ToList();
				string ackTypesStr=string.Join(",",listAckTypes.Select(x => POut.Int((int)x)));
				//Get emails for patient
				//If a user creates an email that is attached to a patient, it will show up here for everyone.
				command="SELECT EmailMessageNum,MsgDateTime,Subject,BodyText,PatNum,SentOrReceived,UserNum,emailmessage.HideIn,emailmessage.HtmlType "
				+"FROM emailmessage "
				+"WHERE PatNum="+POut.Long(patNum)+" AND SentOrReceived NOT IN ("+ackTypesStr+") "//Do not show Direct message acknowledgements in Chart progress notes
				+"ORDER BY MsgDateTime";
				progNotesRaw.TableEmail=dcon.GetTable(command);
			}
			if(componentsToLoad.ShowSheetsEForms) {
				List<long> listPatientClonePatNums=new List<long>();
				if(PrefC.GetBool(PrefName.ShowFeaturePatientClone)) {
					listPatientClonePatNums=Patients.GetClonePatNumsAll(patNum);
					//The patient object for each clone which might be used below.
					progNotesRaw.DictCloneFNames=Patients.GetLimForPats(listPatientClonePatNums).GroupBy(x => x.PatNum).ToDictionary(x => x.Key,x => x.First().FName);
				}
				command="SELECT PatNum,Description,sheet.SheetNum,sheet.DocNum,sheet.IsDeleted,DateTimeSheet,SheetType,"
					+"AVG(CASE WHEN FieldValue!='' THEN 1 ELSE 0 END) AS SigPresent "
					+"FROM sheet "
					+"LEFT JOIN sheetfield ON sheet.SheetNum=sheetfield.SheetNum "
					+"AND sheetfield.FieldType="+POut.Long((int)SheetFieldType.SigBox)+" "
					+"WHERE (sheet.PatNum="+POut.Long(patNum);
				if(listPatientClonePatNums.Count>0) {
					//Always include every single sheet for ANY clone or master of said clones.
					command+=" OR PatNum IN("+string.Join(",",listPatientClonePatNums)+")";
				}
				command+=") AND SheetType!="+POut.Long((int)SheetTypeEnum.Rx)+" "//rx are only accesssible from within Rx edit window.
					+"AND SheetType!="+POut.Long((int)SheetTypeEnum.LabSlip)+" ";//labslips are only accesssible from within the labslip edit window.
				if(!isAuditMode) {
					command+="AND IsDeleted=0 ";//Don't show deleted sheets unless it's audit mode.
				}
				command+="GROUP BY sheet.SheetNum,PatNum,Description,DateTimeSheet,SheetType "//Oracle compatible
				+"ORDER BY DateTimeSheet";
				progNotesRaw.TableSheet=dcon.GetTable(command);
				command="SELECT eform.PatNum,Description,eform.EFormNum,DateTimeShown,"
					+"AVG(CASE WHEN ValueString!='' THEN 1 ELSE 0 END) AS SigPresent "
					+"FROM eform "
					+"LEFT JOIN eformfield ON eform.EFormNum=eformfield.EFormNum "
					+"AND eformfield.FieldType="+POut.Long((int)EnumEFormFieldType.SigBox)+" "
					+"WHERE (eform.PatNum="+POut.Long(patNum);
				if(listPatientClonePatNums.Count>0) {
					command+=" OR eform.PatNum IN("+string.Join(",",listPatientClonePatNums)+")";
				}
				command+=") ";
				command+="GROUP BY eform.EFormNum,eform.PatNum,Description,DateTimeShown "//why would we group?
					+"ORDER BY DateTimeShown";
				progNotesRaw.TableEForm=dcon.GetTable(command);
				progNotesRaw.TableChartLetters=ChartLetters.GetTableForProgNotes(patNum,isAuditMode);
			}
			return progNotesRaw;
		}
	}
}
