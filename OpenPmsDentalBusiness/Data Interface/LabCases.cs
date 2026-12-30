using System;
using System.Collections;
using System.Collections.Generic;
using CodeBase;
using System.Data;
using System.Linq;
using System.Reflection;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class LabCases {
		///<summary>Gets a filtered list of all labcases.</summary>
		public static DataTable Refresh(DateTime dateApptStart,DateTime dateApptEnd,bool showCompleted,bool showUnattached) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetTable(MethodBase.GetCurrentMethod(),dateApptStart,dateApptEnd,showCompleted,showUnattached);
			}
			DataTable table=MakeListTable();
			DataRow dataRow;
			List<DataRow> listDataRows=new List<DataRow>();
			//the first query only gets labcases that are attached to scheduled or planned appointments
			string command="SELECT COALESCE(appointment.AptStatus,ap1.AptStatus) AptStatus, COALESCE(appointment.AptDateTime, ap1.AptDateTime) AS AptDateTime,"
				+"COALESCE(appointment.AptNum, ap1.AptNum) AS AptNum, COALESCE(appointment.ClinicNum, ap1.ClinicNum) as ClinicNum, COALESCE(appointment.Op, ap1.Op) AS Op, DateTimeChecked,"
				+"DateTimeRecd,DateTimeSent, LabCaseNum, laboratory.Description, LName, FName, Preferred, MiddleI, Phone, labcase.PatNum,"
				+"COALESCE(appointment.ProcDescript,ap1.ProcDescript) AS ProcDescript, Instructions "
				+"FROM labcase "
				+"LEFT JOIN appointment ap1 ON labcase.AptNum=0 AND labcase.PlannedAptNum=ap1.AptNum "
				+"LEFT JOIN appointment ON labcase.AptNum > 0 AND labcase.AptNum=appointment.AptNum "
				+"LEFT JOIN patient ON labcase.PatNum=patient.PatNum "
				+"LEFT JOIN laboratory ON labcase.LaboratoryNum=laboratory.LaboratoryNum "
				+"WHERE COALESCE(appointment.AptDateTime,ap1.AptDateTime)"
				+" >= "+POut.Date(dateApptStart)+" AND COALESCE(appointment.AptDateTime,ap1.AptDateTime) < "+POut.Date(dateApptEnd.AddDays(1))+" ";//a planned one of the day after stands at its midnight
			if(!showCompleted){
				command+=" AND COALESCE(appointment.AptStatus,ap1.AptStatus) IN " +
					"("+POut.Long((int)ApptStatus.Broken)
					+","+POut.Long((int)ApptStatus.Planned)
					+","+POut.Long((int)ApptStatus.None)
					+","+POut.Long((int)ApptStatus.Scheduled)
					+","+POut.Long((int)ApptStatus.UnschedList)+") ";
			}
			DataTable tableRaw=Db.GetTable(command);
			DateTime dateTimeAppt;
			for(int i=0;i<tableRaw.Rows.Count;i++) {
				dataRow=table.NewRow();
				ApptStatus apptStatus=(ApptStatus)int.Parse(tableRaw.Rows[i]["AptStatus"].ToString());//get the obj from the datatable, then convert to enum by casting to string->int->enum
				dataRow["aptStatus"]=Enum.GetName(typeof(ApptStatus),apptStatus);
				dateTimeAppt=PIn.DateT(tableRaw.Rows[i]["AptDateTime"].ToString());
				dataRow["AptDateTime"]=dateTimeAppt;
				dataRow["aptDateTime"]=dateTimeAppt.ToShortDateString()+(apptStatus!=ApptStatus.Planned?" "+dateTimeAppt.ToShortTimeString():"");
				dataRow["AptNum"]=tableRaw.Rows[i]["AptNum"].ToString();
				dataRow["ClinicNum"]=tableRaw.Rows[i]["ClinicNum"].ToString();
				dataRow["OpNum"]=tableRaw.Rows[i]["Op"].ToString();
				dataRow["lab"]=tableRaw.Rows[i]["Description"].ToString();
				dataRow["LabCaseNum"]=tableRaw.Rows[i]["LabCaseNum"].ToString();
				dataRow["patient"]=PatientLogic.GetNameLF(tableRaw.Rows[i]["LName"].ToString(),tableRaw.Rows[i]["FName"].ToString(),
					tableRaw.Rows[i]["Preferred"].ToString(),tableRaw.Rows[i]["MiddleI"].ToString());
				dataRow["phone"]=tableRaw.Rows[i]["Phone"].ToString();
				dataRow["PatNum"]=tableRaw.Rows[i]["PatNum"].ToString();
				dataRow["ProcDescript"]=tableRaw.Rows[i]["ProcDescript"].ToString();
				dataRow["Instructions"]=tableRaw.Rows[i]["Instructions"].ToString();
				dataRow["status"]=GetStatusShown(PIn.DateT(tableRaw.Rows[i]["DateTimeChecked"].ToString()),PIn.DateT(tableRaw.Rows[i]["DateTimeRecd"].ToString()),PIn.DateT(tableRaw.Rows[i]["DateTimeSent"].ToString()));
				listDataRows.Add(dataRow);
			}
			if(showUnattached) {
				//Then, this second query gets labcases not attached to appointments.  No date filter.  No date displayed.
				command="SELECT DateTimeChecked,DateTimeRecd,DateTimeSent,"
					+"LabCaseNum,laboratory.Description,LName,FName,Preferred,MiddleI,Phone,Instructions,labcase.PatNum "
					+"FROM labcase "
					+"LEFT JOIN patient ON labcase.PatNum=patient.PatNum "
					+"LEFT JOIN laboratory ON labcase.LaboratoryNum=laboratory.LaboratoryNum "
					+"WHERE AptNum=0 "
					+"AND PlannedAptNum=0 ";
				tableRaw=Db.GetTable(command);
				for(int i=0;i<tableRaw.Rows.Count;i++) {
					dataRow=table.NewRow();
					dataRow["AptDateTime"]=DateTime.MinValue;
					dataRow["aptDateTime"]="";
					dataRow["AptNum"]=0;
					dataRow["lab"]=tableRaw.Rows[i]["Description"].ToString();
					dataRow["LabCaseNum"]=tableRaw.Rows[i]["LabCaseNum"].ToString();
					dataRow["patient"]=PatientLogic.GetNameLF(tableRaw.Rows[i]["LName"].ToString(),tableRaw.Rows[i]["FName"].ToString(),
						tableRaw.Rows[i]["Preferred"].ToString(),tableRaw.Rows[i]["MiddleI"].ToString());
					dataRow["phone"]=tableRaw.Rows[i]["Phone"].ToString();
					dataRow["PatNum"]=tableRaw.Rows[i]["PatNum"].ToString();
					dataRow["ProcDescript"]="";
					dataRow["status"]="";
					dataRow["Instructions"]=tableRaw.Rows[i]["Instructions"].ToString();
					dataRow["status"]=GetStatusShown(PIn.DateT(tableRaw.Rows[i]["DateTimeChecked"].ToString()),PIn.DateT(tableRaw.Rows[i]["DateTimeRecd"].ToString()),PIn.DateT(tableRaw.Rows[i]["DateTimeSent"].ToString()));
					listDataRows.Add(dataRow);
				}
			}
			listDataRows=listDataRows.OrderBy(x=>x["AptDateTime"]).ToList();
			for(int i=0;i<listDataRows.Count;i++) {
				table.Rows.Add(listDataRows[i]);
			}
			return table;
		}

		///<summary>The columns of Refresh.</summary>
		public static DataTable MakeListTable() {
			Meth.NoCheckMiddleTierRole();
			DataTable table=new DataTable();
			//columns that start with lowercase are altered for display rather than being raw data.
			table.Columns.Add("AptStatus");
			table.Columns.Add("aptStatus");
			table.Columns.Add("AptDateTime",typeof(DateTime));
			table.Columns.Add("aptDateTime");
			table.Columns.Add("AptNum");
			table.Columns.Add("ClinicNum");
			table.Columns.Add("OpNum");
			table.Columns.Add("lab");
			table.Columns.Add("LabCaseNum");
			table.Columns.Add("patient");
			table.Columns.Add("phone");
			table.Columns.Add("ProcDescript");
			table.Columns.Add("status");
			table.Columns.Add("Instructions");
			table.Columns.Add("PatNum");
			return table;
		}

		///<summary>The last of the steps that has a time, in the words of the list.</summary>
		internal static string GetStatusShown(DateTime dateTimeChecked,DateTime dateTimeRecd,DateTime dateTimeSent) {
			Meth.NoCheckMiddleTierRole();
			return Lans.g("FormLabCases",dateTimeChecked.Year>1880 ? "Quality Checked" : dateTimeRecd.Year>1880 ? "Received" : dateTimeSent.Year>1880 ? "Sent" : "Not Sent");
		}

		///<summary>Used when drawing the appointments for a day. Send in operatory nums to limit selection, null for all, useful for clinic filtering.</summary>
		public static List<LabCase> GetForPeriod(DateTime dateStart,DateTime dateEnd,List<long> listOperatoryNums) {
			if(listOperatoryNums != null && listOperatoryNums.Count == 0) {
				return new List<LabCase>();
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<LabCase>>(MethodBase.GetCurrentMethod(),dateStart,dateEnd,listOperatoryNums);
			} 
			string command="SELECT labcase.* FROM labcase,appointment "
				+"WHERE labcase.AptNum=appointment.AptNum "
				+"AND (appointment.AptStatus=1 OR appointment.AptStatus=2 OR appointment.AptStatus=4) "//scheduled,complete,or ASAP
				+"AND AptDateTime >= "+POut.Date(dateStart)
				+" AND AptDateTime < "+POut.Date(dateEnd.AddDays(1));//midnight of the next morning.
			if(listOperatoryNums!=null) {
				command+=" AND Op IN ("+string.Join(",",listOperatoryNums)+")";//count is at least 1 at this point
			}
			return Crud.LabCaseCrud.SelectMany(command);
		}

		///<summary>Used when drawing the planned appointment.</summary>
		public static List<LabCase> GetForPlanned(long aptNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<LabCase>>(MethodBase.GetCurrentMethod(),aptNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Appointments)) {//READS-APPT
				return Api.AppointmentsArea.LabCaseReads.GetForPlanned(aptNum);
			}
			string command="SELECT * FROM labcase "
				+"WHERE labcase.PlannedAptNum="+POut.Long(aptNum);
			return Crud.LabCaseCrud.SelectMany(command);
		}

		///<summary>Gets one labcase from database.</summary>
		public static LabCase GetOne(long labCaseNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<LabCase>(MethodBase.GetCurrentMethod(),labCaseNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Appointments)) {//READS-APPT
				return ApiRows.Get<LabCase>(labCaseNum);
			}
			string command="SELECT * FROM labcase WHERE LabCaseNum="+POut.Long(labCaseNum);
			return Crud.LabCaseCrud.SelectOne(command);
		}

		///<summary>Gets all labcases for a patient which have not been attached to an appointment.  Usually one or none.  Only used when attaching a labcase from within an appointment.</summary>
		public static List<LabCase> GetForPat(long patNum,bool isPlanned) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<LabCase>>(MethodBase.GetCurrentMethod(),patNum,isPlanned);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Appointments)) {//READS-APPT
				return Api.AppointmentsArea.LabCaseReads.GetForPat(patNum,isPlanned);
			}
			string command="SELECT * FROM labcase WHERE PatNum="+POut.Long(patNum)+" AND ";
			if(isPlanned){
				command+="PlannedAptNum=0 AND AptNum=0";//We only show lab cases that have not been attached to any kind of appt.
			}
			else{
				command+="AptNum=0";
			}
			return Crud.LabCaseCrud.SelectMany(command);
		}

		///<summary>Gets a list of labCases optionally filtered for the API. Returns an empty list if not found.</summary>
		public static List<LabCase> GetLabCasesForApi(int limit,int offset,long patNum,long laboratoryNum,long aptNum,long plannedAptNum,long provNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<LabCase>>(MethodBase.GetCurrentMethod(),limit,offset,patNum,laboratoryNum,aptNum,plannedAptNum,provNum);
			}
			string command="SELECT * FROM labcase WHERE TRUE ";//so the rest can be AND. No date: a row of an earlier version can hold a zero date, which is before 0001-01-01
			if(patNum>0) {
			command+="AND PatNum="+POut.Long(patNum)+" ";
			}
			if(laboratoryNum>0) {
				command+="AND LaboratoryNum="+POut.Long(laboratoryNum)+" ";
			}
			if(aptNum>-1) {
				command+="AND AptNum="+POut.Long(aptNum)+" ";
			}
			if(plannedAptNum>-1) {
				command+="AND PlannedAptNum="+POut.Long(plannedAptNum)+" ";
			}
			if(provNum>0) {
				command+="AND ProvNum="+POut.Long(provNum)+" ";
			}
			command+="ORDER BY LabCaseNum "//Ensure order for limit and offset.
				+"LIMIT "+POut.Int(offset)+", "+POut.Int(limit);
			return Crud.LabCaseCrud.SelectMany(command);
		}

		///<summary></summary>
		public static long Insert(LabCase labCase) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				labCase.LabCaseNum=Meth.GetLong(MethodBase.GetCurrentMethod(),labCase);
				return labCase.LabCaseNum;
			}
			Api.AppointmentsArea.AppointmentCalls.CheckDirect("LabCases.Insert");
			return Crud.LabCaseCrud.Insert(labCase);
		}

		///<summary></summary>
		public static void Update(LabCase labCase) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),labCase);
				return;
			}
			Api.AppointmentsArea.AppointmentCalls.CheckDirect("LabCases.Update");
			Crud.LabCaseCrud.Update(labCase);
		}

		///<summary>As Delete(labCaseNum). labCaseStored: its version as the window has it, for the OpenPMS API.</summary>
		public static void Delete(long labCaseNum,Api.AppointmentsArea.LabCaseStored labCaseStored) {
			Meth.NoCheckMiddleTierRole();
			if(Api.AppointmentsArea.AppointmentCalls.IsRouted()) {
				Api.AppointmentsArea.LabSaves.DeleteCase(labCaseNum,labCaseStored);
				return;
			}
			Delete(labCaseNum);
		}

		///<summary>Surround with try/catch.  Checks dependencies first.  Throws exception if can't delete.</summary>
		public static void Delete(long labCaseNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),labCaseNum);
				return;
			}
			if(Api.AppointmentsArea.AppointmentCalls.IsRouted()) {//with its products; the two refusals below are the API's too, in the same words
				Api.AppointmentsArea.LabSaves.DeleteCase(labCaseNum);
				return;
			}
			//check for dependencies
			string command="SELECT count(*) FROM sheet,sheetfield "
				+"WHERE sheet.SheetNum=sheetfield.SheetNum"
				+" AND sheet.PatNum= (SELECT PatNum FROM labcase WHERE labcase.LabCaseNum="+POut.Long(labCaseNum)+")"
				+" AND sheet.SheetType="+POut.Long((int)SheetTypeEnum.LabSlip)
				+" AND sheet.IsDeleted=0 "
				+" AND sheetfield.FieldType="+POut.Long((int)SheetFieldType.Parameter)
				+" AND sheetfield.FieldName='LabCaseNum' "
				+"AND sheetfield.FieldValue='"+POut.Long(labCaseNum)+"'";
			if(PIn.Int(Db.GetCount(command))!=0) {
				throw new Exception(Lans.g("LabCases","Cannot delete LabCase because lab slip is still attached."));
			}
			//Open Dental 26.2 (P262-GLIDEWELL): a lab case sent to Glidewell keeps its row there, so it stays (INFERRED; the documents do not say).
			command="SELECT COUNT(*) FROM glidewellmsg WHERE LabCaseNum="+POut.Long(labCaseNum);
			if(PIn.Int(Db.GetCount(command))!=0) {
				throw new Exception(Lans.g("LabCases","Cannot delete LabCase because it was sent to Glidewell."));
			}
			//delete
			LabCaseProducts.DeleteForLabCase(labCaseNum);
			command= "DELETE FROM labcase WHERE LabCaseNum = "+POut.Long(labCaseNum);
 			Db.NonQ(command);
		}

		///<summary>Attaches labcases to an appointment.</summary>
		public static void AttachToAppt(List<long> listLabCaseNums,long aptNum) {
			if(listLabCaseNums.IsNullOrEmpty()) {
				return;
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),listLabCaseNums,aptNum);
				return;
			}
			if(Api.AppointmentsArea.AppointmentCalls.IsRouted()) {
				Api.AppointmentsArea.LabSaves.Attach(listLabCaseNums,aptNum,false);
				return;
			}
			string command="UPDATE labcase SET AptNum="+POut.Long(aptNum)+" "
				+"WHERE LabCaseNum IN ("+string.Join(",",listLabCaseNums.Select(x => POut.Long(x)).ToArray())+")";
			Db.NonQ(command);
		}

		///<summary>Attaches labcases to a planned appointment.</summary>
		public static void AttachToPlannedAppt(List<long> listLabCaseNums,long plannedAptNum) {
			if(listLabCaseNums.IsNullOrEmpty()) {
				return;
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),listLabCaseNums,plannedAptNum);
				return;
			}
			if(Api.AppointmentsArea.AppointmentCalls.IsRouted()) {
				Api.AppointmentsArea.LabSaves.Attach(listLabCaseNums,plannedAptNum,true);
				return;
			}
			string command="UPDATE labcase SET PlannedAptNum="+POut.Long(plannedAptNum)+" "
				+"WHERE LabCaseNum IN ("+string.Join(",",listLabCaseNums.Select(x => POut.Long(x)).ToArray())+")";
			Db.NonQ(command);
		}

		///<summary>Frequently returns null.</summary>
		public static LabCase GetOneFromList(List<LabCase> listLabCases,long aptNum) {
			Meth.NoCheckMiddleTierRole();
			for(int i=0;i<listLabCases.Count;i++){
				if(listLabCases[i].AptNum==aptNum){
					return listLabCases[i];
				}
			}
			return null;
		}

		///<summary>Gets labcases for an appointment. Used when creating routing slips.</summary>
		public static List<LabCase> GetForApt(long aptNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<LabCase>>(MethodBase.GetCurrentMethod(),aptNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Appointments)) {//READS-APPT
				return Api.AppointmentsArea.LabCaseReads.GetForApt(aptNum);
			}
			string command="SELECT * FROM labcase "
				+"WHERE AptNum="+POut.Long(aptNum);
			return Crud.LabCaseCrud.SelectMany(command);
		}

		///<summary>Gets the labcase for an appointment.  Used in the Appointment Edit window.</summary>
		public static List<LabCase> GetForApt(Appointment appointment) {
			if(appointment.AptNum == 0) {
				//A newly created appointment would have no LabCases, so return an empty list
				return new List<LabCase>();
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<LabCase>>(MethodBase.GetCurrentMethod(),appointment);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Appointments)) {//READS-APPT
				return Api.AppointmentsArea.LabCaseReads.GetForAppointment(appointment);
			}
			string command="SELECT * FROM labcase ";
			if(appointment.AptStatus==ApptStatus.Planned) {
				command+="WHERE PlannedAptNum="+POut.Long(appointment.AptNum);
			}
			else {
				command+="WHERE AptNum="+POut.Long(appointment.AptNum);
			}
			return Crud.LabCaseCrud.SelectMany(command);
		}
	}
}













