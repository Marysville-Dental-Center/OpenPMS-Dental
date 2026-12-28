// READS-S2 (docs/port-notes/READS-S2.md, part C): the tables of the schedule from the facts of getAppointmentPeriod. Each column has the text that Appointments.GetPeriodApptsTable, Schedules and
// GetPeriodWaitingRoomTable give it from the database; where the two differ on purpose, the port note says so. AppointmentPeriodReadsTests compares the two column by column.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.AppointmentsArea {
	internal static class AppointmentPeriodTables {
		#region Appointments
		///<summary>listAppointmentRows: the same appointments as rows of the program, in the same order.</summary>
		internal static DataTable MakeAppointments(List<AppointmentInPeriod> listAppointments,List<Appointment> listAppointmentRows,Dictionary<long,AppointmentPeriodPatient> dictPatients,bool isVerifyIns) {
			DataTable table=Appointments.MakePeriodApptsTable();
			foreach((Appointment appointment,AppointmentInPeriod appointmentInPeriod) in listAppointmentRows.Zip(listAppointments).OrderBy(x => x.First.AptNum)) {
				DataRow dataRow=table.NewRow();
				//A patient that is gone leaves an appointment with empty facts, as the program's own outer join does.
				AppointmentPeriodPatient patient=dictPatients.GetValueOrDefault(appointment.PatNum)??new AppointmentPeriodPatient { PatNum=appointment.PatNum };
				FillAppointment(dataRow,appointment,appointmentInPeriod);
				FillPatient(dataRow,appointment,patient);
				FillInsurance(dataRow,appointmentInPeriod,patient);
				if(isVerifyIns && appointmentInPeriod.IsInsuranceToVerify==true) {
					dataRow["verifyIns[V]"]="V";
				}
				table.Rows.Add(dataRow);
			}
			List<PreAuthNeed> listPreAuthNeeds=listAppointmentRows.Zip(listAppointments).SelectMany(x => x.Second.PreAuths.Select(y => new PreAuthNeed { AptNum=x.First.AptNum,ProcNum=y.ProcNum,
				ProcCode=y.ProcCode,PlanNum=y.PlanNum,CarrierNum=y.CarrierNum,Ordinal=(byte)Math.Clamp(y.Ordinal,0,255),IsPracticeListOnly=y.IsPracticeListOnly })).ToList();
			Appointments.SetPreAuthFlags(table,isPlanned:false,() => listPreAuthNeeds);
			return table;
		}

		private static void FillAppointment(DataRow dataRow,Appointment appointment,AppointmentInPeriod appointmentInPeriod) {
			dataRow["AptNum"]=appointment.AptNum.ToString();
			dataRow["AptStatus"]=((int)appointment.AptStatus).ToString();
			dataRow["AptDateTime"]=appointment.AptDateTime;
			dataRow["AptDateTimeArrived"]=appointment.DateTimeArrived;
			dataRow["aptDate"]=appointment.AptDateTime.ToShortDateString();
			dataRow["aptDay"]=appointment.AptDateTime.ToString("dddd");
			dataRow["aptTime"]=appointment.AptDateTime.ToShortTimeString();
			dataRow["aptLength"]=GetLengthText(appointment.Pattern.Length*5);
			dataRow["AppointmentTypeNum"]=appointment.AppointmentTypeNum.ToString();
			dataRow["Priority"]=((int)appointment.Priority).ToString();
			dataRow["Assistant"]=appointment.Assistant.ToString();
			dataRow["assistantAbbr"]=appointment.Assistant==0 ? "" : Employees.GetAbbr(appointment.Assistant);
			dataRow["ClinicNum"]=appointment.ClinicNum.ToString();
			dataRow["ColorOverride"]=appointment.ColorOverride.ToArgb().ToString();
			dataRow["confirmed"]=Defs.GetName(DefCat.ApptConfirmed,appointment.Confirmed);
			dataRow["Confirmed"]=appointment.Confirmed.ToString();
			dataRow["IsHygiene"]=appointment.IsHygiene ? "1" : "0";
			dataRow["IsMirrored"]=appointment.IsMirrored ? "1" : "0";
			dataRow["lab"]=GetLabText(appointmentInPeriod.LabCases);
			dataRow["Note"]=appointment.Note;
			dataRow["Op"]=appointment.Op.ToString();
			dataRow["PatNum"]=appointment.PatNum.ToString();
			dataRow["Pattern"]=appointment.Pattern;
			dataRow["PatternSecondary"]=appointment.PatternSecondary;
			dataRow["procs"]=appointment.ProcDescript;
			dataRow["procsColored"]=appointment.ProcsColored;
			dataRow["prophy/PerioPastDue[P]"]=appointmentInPeriod.IsProphyOrPerioPastDue ? "P" : "";
			dataRow["recallPastDue[R]"]=appointmentInPeriod.IsRecallPastDue ? "R" : "";
			dataRow["production"]=appointmentInPeriod.Production.ToString("c");
			dataRow["productionVal"]=appointmentInPeriod.Production.ToString();
			dataRow["netProduction"]=appointmentInPeriod.NetProduction.ToString("c");
			dataRow["netProductionVal"]=appointmentInPeriod.NetProduction.ToString();
			dataRow["estPatientPortion"]=appointmentInPeriod.PatientPortion.ToString("c");
			dataRow["estPatientPortionRaw"]=appointmentInPeriod.PatientPortion;
			dataRow["adjustmentTotal"]="";//nothing shows it (part C); a plug-in that looks finds the column
			dataRow["ProvBarText"]=appointment.ProvBarText;
			dataRow["provider"]=appointment.IsHygiene ? GetProviderText(appointment.ProvHyg,appointment.ProvNum) : GetProviderText(appointment.ProvNum,appointment.ProvHyg);
			dataRow["ProvNum"]=appointment.ProvNum.ToString();
			dataRow["ProvHyg"]=appointment.ProvHyg.ToString();
			dataRow["timeAskedToArrive"]=appointment.DateTimeAskedToArrive.Year>1880 ? appointment.DateTimeAskedToArrive.ToString("H:mm") : "";
		}

		private static void FillPatient(DataRow dataRow,Appointment appointment,AppointmentPeriodPatient patient) {
			string nameLF=PatientLogic.GetNameLF(patient.LName,patient.FName,patient.Preferred,patient.MiddleI);
			string prefixNew=appointment.IsNewPatient ? "NP-" : "";
			dataRow["patientName"]=prefixNew+nameLF;
			dataRow["patientNameF"]=prefixNew+patient.FName;
			dataRow["patientNamePref"]=patient.Preferred;
			dataRow["patientWard"]=patient.Ward;
			dataRow["patNum"]="PatNum: "+appointment.PatNum;
			dataRow["GuarNum"]=(patient.Guarantor??0).ToString();
			dataRow["patNumAndName"]=prefixNew+appointment.PatNum+" "+nameLF;
			dataRow["chartNumber"]=appointment.PatNum.ToString();//CHART-PATNUM: the patient number is shown in its place
			dataRow["chartNumAndName"]=prefixNew+appointment.PatNum+" "+nameLF;
			dataRow["address"]=Patients.GetAddressFull(patient.Address,patient.Address2,patient.City,patient.State,patient.Zip);
			dataRow["addrNote"]=Label("AddrNote: ",patient.AddrNote);
			dataRow["age"]=GetAgeText(patient);
			dataRow["Birthdate"]=(patient.Birthdate?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue).ToShortDateString();
			dataRow["apptModNote"]=Label("ApptModNote: ",patient.ApptModNote);
			dataRow["billingType"]=Defs.GetName(DefCat.BillingTypes,patient.BillingType??0);
			dataRow["contactMethods"]=string.Join("\r\n",new[] { GetContactText("Confirm Method: ",patient.PreferConfirmMethod),GetContactText("Contact Method: ",patient.PreferContactMethod),
				GetContactText("Recall Method: ",patient.PreferRecallMethod) }.Where(x => x!=""));
			dataRow["CreditType"]=patient.CreditType;
			dataRow["Email"]=patient.Email;
			dataRow["famFinUrgNote"]=Label("FamFinUrgNote: ",patient.FamFinUrgNote);
			dataRow["guardians"]=string.Join(",",patient.Guardians.Select(x => Patients.GetNameFirstOrPreferred(x.FName,x.Preferred)
				+Guardians.GetGuardianRelationshipStr(Enum.TryParse(x.Relationship,out GuardianRelationship guardianRelationship) ? guardianRelationship : GuardianRelationship.None)));
			dataRow["hasFamilyBalance"]=patient.HasFamilyBalance ? "$" : "";
			dataRow["hmPhone"]=Lans.g("Appointments","Hm: ")+patient.HmPhone;
			dataRow["wkPhone"]=Lans.g("Appointments","Wk: ")+patient.WkPhone;
			dataRow["wirelessPhone"]=Lans.g("Appointments","Cell: ")+patient.WirelessPhone;
			dataRow["ImageFolder"]=patient.ImageFolder;
			dataRow["language"]=MiscUtils.GetCultureFromThreeLetter(patient.Language)?.DisplayName??patient.Language;//a language of the practice's own has no culture
			dataRow["medOrPremed[+]"]=patient.HasMedicalAlert ? "+" : "";
			dataRow["MedUrgNote"]=patient.MedUrgNote;
			dataRow["preMedFlag"]=patient.Premed ? Lans.g("Appointments","Premedicate") : "";
			FillReferrals(dataRow,patient,"RefFrom","referralFrom","referralFromWithPhone","Referred From:","Referred From With Phone:");
			FillReferrals(dataRow,patient,"RefTo","referralTo","referralToWithPhone","Referred To:","Referred To With Phone:");
		}

		private static void FillInsurance(DataRow dataRow,AppointmentInPeriod appointmentInPeriod,AppointmentPeriodPatient patient) {
			dataRow["discountPlan"]=patient.DiscountPlanNum==null ? "" : Lans.g("Appointments","DiscountPlan")+": "+patient.DiscountPlan;
			dataRow["hasDiscount[D]"]=patient.DiscountPlanNum==null ? "" : "D";
			dataRow["hasIns[I]"]=patient.HasInsurance ? "I" : "";
			dataRow["insToSend[!]"]=patient.HasUnsentInsurance==true ? "!" : "";
			List<string> listLines=new List<string>();
			void Add(long? carrierNum,string label,string columnColor) {
				if(carrierNum==null) {
					return;
				}
				Carrier carrier=Carriers.GetCarrier(carrierNum.Value);
				listLines.Add(Lans.g("Appointments",label)+": "+carrier.CarrierName);
				dataRow[columnColor]=carrier.ApptTextBackColor.ToArgb();
			}
			Add(appointmentInPeriod.CarrierNum1,"Ins1","insColor1");
			Add(appointmentInPeriod.CarrierNum2,"Ins2","insColor2");
			dataRow["insurance"]=listLines.Count==0 && patient.HasInsurance ? Lans.g("Appointments","Insured") : string.Join("\r\n",listLines);
		}

		private static string Label(string label,string text) {
			return text=="" ? "" : Lans.g("Appointments",label)+text;
		}

		private static string GetLengthText(int minutesAll) {
			int hours=minutesAll/60%24;
			string text=minutesAll%60+Lans.g("Appointments"," Min");
			return hours==0 ? text : hours+Lans.g("Appointments",hours==1 ? " Hr, " : " Hrs, ")+text;
		}

		///<summary>By the API's clock: "Age: 42", "7y 3m" below 18, "Age: ?" without a birth date.</summary>
		private static string GetAgeText(AppointmentPeriodPatient patient) {
			if(patient.AgeYears==null) {
				return Lans.g("Appointments","Age: ")+"?";
			}
			return patient.AgeYears<18 ? patient.AgeYears+"y "+(patient.AgeMonths??0)+"m" : Lans.g("Appointments","Age: ")+patient.AgeYears;
		}

		private static string GetContactText(string label,string contactMethod) {
			return contactMethod=="" || contactMethod==nameof(ContactMethod.None) ? "" : Lans.g("Appointments",label)+contactMethod;
		}

		internal static string GetProviderText(long provNumFirst,long provNumSecond) {
			return Providers.GetAbbr(provNumFirst)+(provNumSecond==0 ? "" : " ("+Providers.GetAbbr(provNumSecond)+")");
		}

		private static string GetLabText(List<AppointmentInPeriodLabCasesItem> listLabCases) {
			return string.Join(Environment.NewLine,listLabCases.Select(x => {
				//the laboratory only with several cases
				string text=listLabCases.Count>1 && x.LaboratoryNum!=null ? x.Laboratory+": " : "";
				if(x.DateTimeChecked!=null) {
					return text+Lans.g("Appointments","Lab Quality Checked");
				}
				if(x.DateTimeRecd!=null) {
					return text+Lans.g("Appointments","Lab Received");
				}
				text+=Lans.g("Appointments",x.DateTimeSent!=null ? "Lab Sent" : "Lab Not Sent");
				return x.DateTimeDue==null ? text : text+", "+Lans.g("Appointments","Due: ")+PracticeClock.FromApi(x.DateTimeDue).ToShortDateString();
			}));
		}

		///<summary>In the order of the program's list of referrals, each once.</summary>
		private static void FillReferrals(DataRow dataRow,AppointmentPeriodPatient patient,string refType,string columnName,string columnPhone,string title,string titlePhone) {
			List<long> listReferralNums=patient.Referrals.Where(x => x.RefType==refType).Select(x => x.ReferralNum).Distinct().ToList();
			if(listReferralNums.Count==0) {
				dataRow[columnName]="";
				dataRow[columnPhone]="";
				return;
			}
			List<Referral> listReferrals=Referrals.GetReferrals(listReferralNums);
			dataRow[columnName]=Lans.g("Appointment",title)+"\r\n"+string.Join("\r\n",listReferrals.Select(x => x.LName+", "+x.FName));
			dataRow[columnPhone]=Lans.g("Appointment",titlePhone)+"\r\n"+string.Join("\r\n",listReferrals.Select(x => {
				string phone=TelephoneNumbers.AutoFormat(x.Telephone);
				return x.LName+", "+x.FName+" "+(phone=="" ? Lans.g("Appointments","(No Phone Number)") : phone);
			}));
		}
		#endregion Appointments

		#region The other tables
		///<summary>The rows of an array as the program's own, in its order; none when the part was not asked for.</summary>
		internal static List<T> ReadRows<T>(JsonNode? jsonNode,string operationId) where T:TableBase {
			if(jsonNode==null) {
				return new List<T>();
			}
			return ((jsonNode as JsonArray)??throw ApiRowValues.MakeInvalidAnswer(operationId,"a list"))
				.Select(x => (T)ApiRowValues.FromRead(ApiRowTables.Get<T>(),(x as JsonObject)??throw ApiRowValues.MakeInvalidAnswer(operationId,"a row"),operationId)).ToList();
		}

		internal static DataTable MakeFields(string tableName,string columnKey,IEnumerable<(long key,List<AppointmentPeriodField> listFields)> fields) {
			DataTable table=new DataTable(tableName);
			table.Columns.Add(columnKey,typeof(long));
			table.Columns.Add("FieldName");
			table.Columns.Add("FieldValue");
			foreach((long key,List<AppointmentPeriodField> listFields) in fields) {
				foreach(AppointmentPeriodField field in listFields) {
					table.Rows.Add(key,field.FieldName,field.FieldValue);
				}
			}
			return table;
		}

		///<summary>As Schedules.GetPeriodEmployeeSchedTable, for one day; null: no rows. An employee's name stands in the first of their rows.</summary>
		internal static DataTable MakeEmpSched(List<AppointmentPeriodHours>? listHours,long clinicNum) {
			DataTable table=new DataTable("EmpSched");
			table.Columns.Add("empName");
			table.Columns.Add("schedule");
			table.Columns.Add("Note");
			if(listHours==null || listHours.Count==0) {
				return table;
			}
			Dictionary<long,Employee> dictEmployees=(PrefC.HasClinicsEnabled ? Employees.GetEmpsForClinic(clinicNum) : Employees.GetDeepCopy(true)).DistinctBy(x => x.EmployeeNum).ToDictionary(x => x.EmployeeNum);
			long employeeNumLast=0;
			foreach((AppointmentPeriodHours hours,Employee employee) in listHours.Where(x => x.EmployeeNum!=null && dictEmployees.ContainsKey(x.EmployeeNum.Value))
				.Select(x => (x,dictEmployees[x.EmployeeNum!.Value])).OrderBy(x => x.Item2.FName,StringComparer.CurrentCultureIgnoreCase)
				.ThenBy(x => x.Item2.LName,StringComparer.CurrentCultureIgnoreCase).ThenBy(x => x.Item2.EmployeeNum).ThenBy(x => ParseTime(x.x.StartTime)))
			{
				table.Rows.Add(employee.EmployeeNum==employeeNumLast ? null : employee.FName,GetHoursText(hours),hours.Note);
				employeeNumLast=employee.EmployeeNum;
			}
			return table;
		}

		///<summary>As Schedules.GetPeriodProviderSchedTable, for one day; null: no rows.</summary>
		internal static DataTable MakeProvSched(List<AppointmentPeriodHours>? listHours,long clinicNum) {
			DataTable table=new DataTable("ProvSched");
			table.Columns.Add("ProvAbbr");
			table.Columns.Add("schedule");
			table.Columns.Add("Note");
			if(listHours==null || listHours.Count==0) {
				return table;
			}
			List<long> listProvNums=(PrefC.HasClinicsEnabled ? Providers.GetProvsForClinic(clinicNum) : Providers.GetDeepCopy(true).OrderBy(x => x.ItemOrder).ToList()).Select(x => x.ProvNum).ToList();
			foreach(AppointmentPeriodHours hours in listHours.Where(x => x.ProvNum!=null && listProvNums.Contains(x.ProvNum.Value)).OrderBy(x => listProvNums.IndexOf(x.ProvNum!.Value))) {
				table.Rows.Add(Providers.GetAbbr(hours.ProvNum!.Value),GetHoursText(hours),hours.Note);
			}
			return table;
		}

		private static TimeSpan ParseTime(string time) {
			return TimeSpan.TryParse(time,CultureInfo.InvariantCulture,out TimeSpan timeSpan) ? timeSpan : TimeSpan.Zero;
		}

		private static string GetHoursText(AppointmentPeriodHours hours) {
			string ToText(string time) => DateTime.MinValue.Add(ParseTime(time)).ToString("h:mm");
			return ToText(hours.StartTime)+"-"+ToText(hours.StopTime);
		}

		///<summary>As Schedules.GetPeriodSchedule. "ops" has all operatories of a block, also of a provider's hours, where the program's own read has only those asked for: the panel draws those it shows.</summary>
		internal static DataTable MakeSchedule(List<Schedule> listSchedules,List<AppointmentPeriodSchedulesItem>? listItems) {
			DataTable table=Schedules.MakePeriodScheduleTable();
			for(int i=0;i<listSchedules.Count;i++) {
				Schedule schedule=listSchedules[i];
				table.Rows.Add(schedule.ScheduleNum.ToString(),schedule.SchedDate.ToString(),schedule.StartTime.ToString(),schedule.StopTime.ToString(),((int)schedule.SchedType).ToString(),
					schedule.ProvNum.ToString(),schedule.BlockoutType.ToString(),schedule.Note,((int)schedule.Status).ToString(),string.Join(",",listItems![i].OperatoryNums),schedule.EmployeeNum.ToString(),
					schedule.DateTStamp.ToString(),schedule.ClinicNum.ToString());
			}
			return table;
		}

		internal static DataTable MakeWaitingRoom(IEnumerable<WaitingPatient> enumerableWaiting,DateTime dateTimeNow) {
			DataTable table=Appointments.MakeWaitingRoomTable();
			foreach(WaitingPatient waitingPatient in enumerableWaiting) {
				DateTime dateTimeArrived=PracticeClock.FromApi(waitingPatient.DateTimeArrived);
				if(dateTimeArrived>=dateTimeNow || dateTimeArrived.Date!=dateTimeNow.Date) {
					continue;//not yet, or yesterday's while the answer for the new day is on its way
				}
				Patient patient=new Patient { LName=waitingPatient.LName,FName=waitingPatient.FName,Preferred=waitingPatient.Preferred };
				DataRow dataRow=table.NewRow();
				dataRow["patName"]=patient.GetNameLF();
				dataRow["FName"]=waitingPatient.FName;
				dataRow["LName"]=waitingPatient.LName;
				dataRow["waitTime"]=DateTime.MinValue.Add(dateTimeNow-dateTimeArrived).ToString("H:mm:ss");
				dataRow["OpNum"]=(waitingPatient.Op??0).ToString();
				dataRow["AptNum"]=waitingPatient.AptNum.ToString();
				dataRow["PatNum"]=waitingPatient.PatNum.ToString();
				table.Rows.Add(dataRow);
			}
			return table;
		}
		#endregion The other tables
	}
}
