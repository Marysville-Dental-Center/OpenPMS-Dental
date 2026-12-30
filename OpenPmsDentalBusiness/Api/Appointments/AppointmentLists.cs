// READS-APPT (docs/port-notes/READS-APPT.md, parts 2 and 4): the lists beside the schedule through the OpenPMS API: the confirmation list, the unscheduled list, the planned tracker and the ASAP list with its
// recalls. The answers have facts; here they are made into what the windows' own code works with, by the words and tables that the program makes from the database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using DbRecall=OpenPmsDentalBusiness.Recall;

namespace OpenPmsDentalBusiness.Api.AppointmentsArea {
	///<summary>The lists of listAppointmentWorklist, by the names of the specification.</summary>
	public enum AppointmentWorklistKind {
		Unscheduled,
		Planned,
		Asap,
	}

	///<summary>The filters that the windows share. 0 and "" are none.</summary>
	public sealed class AppointmentListFilter {
		public long ProvNum { get; set; }
		public long SiteNum { get; set; }
		///<summary>As the clinic box has it: 0 for the appointments without a clinic, null (or -1, "All") for every clinic of the user.</summary>
		public long? ClinicNum { get; set; }
		public string CodeFrom { get; set; }="";
		public string CodeTo { get; set; }="";
		///<summary>DateTime.MinValue: from the first one on, also those without a day.</summary>
		public DateTime DateFrom { get; set; }
		///<summary>DateTime.MinValue: without an end.</summary>
		public DateTime DateTo { get; set; }

		internal IEnumerable<(string,string?)> ToParameters() {
			yield return (nameof(ProvNum),AppointmentLists.ToNum(ProvNum));
			yield return (nameof(SiteNum),AppointmentLists.ToNum(SiteNum));
			yield return (nameof(ClinicNum),AppointmentLists.ToClinic(ClinicNum));
			yield return (nameof(CodeFrom),CodeFrom);
			yield return (nameof(CodeTo),CodeFrom=="" ? "" : CodeTo);
		}
	}

	///<summary>An appointment of the unscheduled, planned or ASAP list.</summary>
	public sealed class AppointmentWorklistItem {
		///<summary>With the columns that the lists show, and the version (ETagShown). Not a whole row: never saved as one.</summary>
		public Appointment Appointment { get; set; }=new Appointment();
		///<summary>Last name first; null for a patient who is gone.</summary>
		public string? PatientName { get; set; }
		///<summary>Of a planned one, when only released ones were asked for.</summary>
		public SchedulingRelease? Release { get; set; }
	}

	///<summary>The questions of the lists, and what their answers are made into. Everything that reads an answer throws ApiException for one that cannot be used.</summary>
	public static class AppointmentLists {
		internal static string ToNum(long num) {
			return num>0 ? AppointmentCalls.ToText(num) : "";
		}

		internal static string ToClinic(long? clinicNum) {
			return PrefC.HasClinicsEnabled && clinicNum>=0 ? AppointmentCalls.ToText(clinicNum.Value) : "";
		}

		private static string ToDate(DateTime date) {
			return date.Year<1880 ? "" : AppointmentCalls.ToDate(date);
		}

		private static T Read<T>(JsonObject jsonObject,ApiOperation apiOperation) where T:class {
			try {
				return jsonObject.Deserialize<T>(ApiJson.Options)!;
			}
			catch(JsonException) {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"a row");//the reason could quote a value
			}
		}

		internal static TEnum ReadEnum<TEnum>(string? text,ApiOperation apiOperation,string name) where TEnum:struct,Enum {
			if(string.IsNullOrEmpty(text)) {
				return default;
			}
			return Enum.TryParse(text,out TEnum value) && Enum.IsDefined(value) ? value : throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,name);
		}

		#region Unscheduled, planned, ASAP
		///<param name="order">Status, Name or Date.</param>
		///<param name="listAptStatuses">ASAP only; none: all four.</param>
		public static ApiListQuestion AskWorklist(AppointmentWorklistKind appointmentWorklistKind,AppointmentListFilter appointmentListFilter,string order="",bool isWithBroken=false,
			IEnumerable<ApptStatus>? listAptStatuses=null,bool isOnlyReleased=false)
		{
			List<(string,string?)> listParameters=new List<(string,string?)> { ("List",appointmentWorklistKind.ToString()),("Order",order) };
			listParameters.AddRange(appointmentListFilter.ToParameters());
			listParameters.Add(("DateFrom",ToDate(appointmentListFilter.DateFrom)));
			listParameters.Add(("DateTo",ToDate(appointmentListFilter.DateTo)));
			listParameters.Add(("IncludeBroken",isWithBroken ? "true" : ""));
			listParameters.Add(("AptStatuses",string.Join(",",listAptStatuses??Array.Empty<ApptStatus>())));
			listParameters.Add(("HasOpenRelease",isOnlyReleased ? "true" : ""));
			return new ApiListQuestion(ApiOperations.ListAppointmentWorklist,listParameters);
		}

		public static List<AppointmentWorklistItem> ReadWorklist(ApiListQuestion apiListQuestion,JsonObject jsonObject) {
			ApiOperation apiOperation=ApiOperations.ListAppointmentWorklist;
			AppointmentWorklist appointmentWorklist=Read<AppointmentWorklist>(jsonObject,apiOperation);
			Dictionary<long,AppointmentWorklistPatient> dictPatients=appointmentWorklist.Patients.DistinctBy(x => x.PatNum).ToDictionary(x => x.PatNum);
			return appointmentWorklist.Items.DistinctBy(x => x.AptNum).Select(x => {
				AppointmentWorklistPatient? patient=dictPatients.GetValueOrDefault(x.PatNum);
				return new AppointmentWorklistItem {
					Appointment=new Appointment { AptNum=x.AptNum,PatNum=x.PatNum,AptDateTime=PracticeClock.FromApi(x.AptDateTime),AptStatus=ReadEnum<ApptStatus>(x.AptStatus,apiOperation,nameof(x.AptStatus)),
						UnschedStatus=x.UnschedStatus??0,ProvNum=x.ProvNum??0,ProvHyg=x.ProvHyg??0,IsHygiene=x.IsHygiene,ClinicNum=x.ClinicNum??0,ProcDescript=x.ProcDescript,Note=x.Note,Pattern=x.Pattern,
						Priority=ReadEnum<ApptPriority>(x.Priority,apiOperation,nameof(x.Priority)),ETagShown=x.ETag },
					PatientName=patient==null ? null : Patients.GetNameLF(patient.LName,patient.FName,patient.Preferred,patient.MiddleI),
					Release=x.Release==null ? null : MakeRelease(x,x.Release),
				};
			}).ToList();
		}

		///<summary>What the tracker writes of a release (SchedulingReleaseLogic.GetTrackerText).</summary>
		private static SchedulingRelease MakeRelease(AppointmentWorklistRow appointmentWorklistRow,AppointmentWorklistRowRelease release) {
			return new SchedulingRelease { ReleaseNum=release.ReleaseNum,PatNum=appointmentWorklistRow.PatNum,PlannedAptNum=appointmentWorklistRow.AptNum,State=release.State,Mode=release.Mode,
				DateLatest=release.DateLatest,NoteStaff=release.NoteStaff,RuleName=release.RuleName,WaitingFor=release.WaitingFor,
				Preferences=release.Preferences==null ? null : new SchedulingReleasePreferences { NeedsAssistant=release.Preferences.NeedsAssistant,PartsOfDay=release.Preferences.PartsOfDay,
					Urgency=release.Preferences.Urgency,WithNextRecall=release.Preferences.WithNextRecall } };
		}
		#endregion Unscheduled, planned, ASAP

		#region Confirmation list
		///<param name="kind">All, Recall, NotRecall or HygienePrescheduled.</param>
		public static ApiListQuestion AskConfirmations(DateTime dateFrom,DateTime dateTo,long provNum,long? clinicNum,long defNumConfirmed,string kind,bool isGrouped) {
			return new ApiListQuestion(ApiOperations.ListConfirmations,new (string,string?)[] { ("DateFrom",AppointmentCalls.ToDate(dateFrom)),("DateTo",AppointmentCalls.ToDate(dateTo)),
				("ProvNum",ToNum(provNum)),("ClinicNum",ToClinic(clinicNum)),("Confirmed",ToNum(defNumConfirmed)),("Kind",kind=="All" ? "" : kind),("IsGroupedByFamily",isGrouped ? "true" : "") },
				dateFrom,dateTo);
		}

		///<summary>As Appointments.GetConfirmList.</summary>
		public static DataTable ReadConfirmations(JsonObject jsonObject,bool isGrouped) {
			ApiOperation apiOperation=ApiOperations.ListConfirmations;
			ConfirmationList confirmationList=Read<ConfirmationList>(jsonObject,apiOperation);
			Dictionary<long,ConfirmationListPatient> dictPatients=GetPatients(confirmationList);
			DataTable table=Appointments.MakeConfirmListTable();
			foreach(ConfirmationListRow confirmationListRow in confirmationList.Items.DistinctBy(x => x.AptNum)) {
				ConfirmationListPatient patient=dictPatients.GetValueOrDefault(confirmationListRow.PatNum)??throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,nameof(ConfirmationList.Patients));
				ConfirmationListPatient guarantor=dictPatients.GetValueOrDefault(patient.Guarantor)??new ConfirmationListPatient { PatNum=patient.Guarantor };//one that is gone
				ContactMethod contactMethod=ReadEnum<ContactMethod>(patient.PreferConfirmMethod,apiOperation,nameof(patient.PreferConfirmMethod));
				ContactMethod contactMethodGuar=ReadEnum<ContactMethod>(guarantor.PreferConfirmMethod,apiOperation,nameof(patient.PreferConfirmMethod));
				DataRow dataRow=table.NewRow();
				dataRow["AddrNote"]=patient.AddrNote??"";
				dataRow["AptNum"]=ToText(confirmationListRow.AptNum);
				dataRow["age"]=(patient.AgeYears??0).ToString();
				dataRow["AptDateTime"]=PracticeClock.FromApi(confirmationListRow.AptDateTime);
				dataRow["ClinicNum"]=ToText(patient.ClinicNum);
				dataRow["confirmed"]=Defs.GetName(DefCat.ApptConfirmed,confirmationListRow.Confirmed??0);
				dataRow["contactMethod"]=Appointments.GetConfirmContact(contactMethod,patient.HmPhone,patient.WkPhone,patient.WirelessPhone,patient.Email,isGrouped,contactMethodGuar,guarantor.WirelessPhone,guarantor.Email);
				dataRow["dateSched"]=confirmationListRow.DateTimeScheduled==null ? "Unknown" : PracticeClock.FromApi(confirmationListRow.DateTimeScheduled).ToString(CultureInfo.CurrentCulture);
				dataRow["email"]=patient.Email=="" ? guarantor.Email : patient.Email;
				dataRow["Guarantor"]=ToText(patient.Guarantor);
				dataRow["guarClinicNum"]=ToText(guarantor.ClinicNum);
				dataRow["guarEmail"]=guarantor.Email;
				dataRow["guarNameF"]=guarantor.FName;
				dataRow["guarPreferConfirmMethod"]=ToText((int)contactMethodGuar);
				dataRow["guarTxtMsgOK"]=ToText((int)ReadEnum<YN>(guarantor.TxtMsgOk,apiOperation,nameof(patient.TxtMsgOk)));
				dataRow["guarWirelessPhone"]=guarantor.WirelessPhone;
				dataRow["medNotes"]=Appointments.GetConfirmMedNotes(patient.Premed==true,patient.MedUrgNote??"");
				dataRow["FName"]=patient.FName;
				dataRow["LName"]=patient.LName;
				dataRow["Note"]=confirmationListRow.Note;
				dataRow["PatNum"]=ToText(confirmationListRow.PatNum);
				dataRow["PreferConfirmMethod"]=ToText((int)contactMethod);
				dataRow["Preferred"]=patient.Preferred;
				dataRow["PriProv"]=ToText(patient.PriProv);
				dataRow["ProcDescript"]=confirmationListRow.ProcDescript;
				dataRow["TxtMsgOk"]=ToText((int)ReadEnum<YN>(patient.TxtMsgOk,apiOperation,nameof(patient.TxtMsgOk)));
				dataRow["WirelessPhone"]=patient.WirelessPhone;
				table.Rows.Add(dataRow);
			}
			return table;
		}

		private static List<Appointment> MakeAppointments(ConfirmationList confirmationList) {
			return confirmationList.Items.DistinctBy(x => x.AptNum).Select(x => new Appointment { AptNum=x.AptNum,PatNum=x.PatNum,AptDateTime=PracticeClock.FromApi(x.AptDateTime),
				DateTimeAskedToArrive=PracticeClock.FromApi(x.DateTimeAskedToArrive),ClinicNum=x.ClinicNum??0,ProvNum=x.ProvNum??0,ProvHyg=x.ProvHyg??0,IsHygiene=x.IsHygiene,Confirmed=x.Confirmed??0,
				ProcDescript=x.ProcDescript,Note=x.Note,ETagShown=x.ETag }).ToList();
		}

		private static Dictionary<long,ConfirmationListPatient> GetPatients(ConfirmationList confirmationList) {
			return confirmationList.Patients.DistinctBy(x => x.PatNum).ToDictionary(x => x.PatNum);
		}

		private static string ToText(long? value) {
			return AppointmentCalls.ToText(value??0);
		}

		///<summary>The appointments as they are now, for the messages about them (PatComm.BuildAppointmentMessage): the open list can be older than a change of time. Not whole rows: never saved. It waits for
		///the answer. Throws ApiException.</summary>
		public static List<Appointment> GetForMessages(List<long> listAptNums) {
			return MakeAppointments(GetChosen(listAptNums,isWithAddresses:false));
		}

		private static ConfirmationList GetChosen(List<long> listAptNums,bool isWithAddresses) {
			ConfirmationList confirmationListAll=new ConfirmationList();
			foreach(long[] arrayAptNums in listAptNums.Distinct().Chunk(1000)) {//the most that one call takes, and a page
				ApiCall apiCall=new ApiCall(ApiOperations.ListConfirmations) { Query=new[] { KeyValuePair.Create("AptNums",string.Join(",",arrayAptNums.Select(AppointmentCalls.ToText))),
					KeyValuePair.Create("Limit",AppointmentCalls.ToText(arrayAptNums.Length)) } };
				if(isWithAddresses) {
					apiCall.Query=apiCall.Query.Append(KeyValuePair.Create("Parts","Addresses")).ToArray();
				}
				ConfirmationList confirmationList=Read<ConfirmationList>(AppointmentCalls.Send<JsonObject>(apiCall).Value!,ApiOperations.ListConfirmations);
				confirmationListAll.Items.AddRange(confirmationList.Items);
				confirmationListAll.Patients.AddRange(confirmationList.Patients);
			}
			return confirmationListAll;
		}

		///<summary>As Appointments.GetAddrTable: the addresses for the labels and postcards of the appointments chosen, in the order in which the list shows them, and the appointments for the text on
		///them. It waits for the answer. Throws ApiException.</summary>
		public static (DataTable table,List<Appointment> listAppointments) GetAddresses(List<long> listAptNums,bool isGrouped) {
			ConfirmationList confirmationListAll=GetChosen(listAptNums,isWithAddresses:true);
			Dictionary<long,ConfirmationListPatient> dictPatients=GetPatients(confirmationListAll);
			DataTable tableRaw=new DataTable();
			foreach(string name in new[] { "LName","FName","MiddleI","Preferred","Address","Address2","City","State","Zip","Guarantor","Email","AptNum","PatNum","ClinicNum" }) {
				tableRaw.Columns.Add(name);
			}
			foreach(string name in new[] { "guarAddress","guarAddress2","guarClinicNum","guarFName","guarLName","guarState","guarZip","guarCity","guarEmail" }) {
				tableRaw.Columns.Add(name);
			}
			foreach(ConfirmationListRow confirmationListRow in confirmationListAll.Items) {
				if(!dictPatients.TryGetValue(confirmationListRow.PatNum,out ConfirmationListPatient? patient)) {
					throw ApiRowValues.MakeInvalidAnswer(ApiOperations.ListConfirmations.OperationId,nameof(ConfirmationList.Patients));
				}
				ConfirmationListPatient guarantor=dictPatients.GetValueOrDefault(patient.Guarantor)??new ConfirmationListPatient { PatNum=patient.Guarantor };
				tableRaw.Rows.Add(patient.LName,patient.FName,patient.MiddleI,patient.Preferred,patient.Address??"",patient.Address2??"",patient.City??"",patient.State??"",patient.Zip??"",
					ToText(patient.Guarantor),patient.Email,ToText(confirmationListRow.AptNum),ToText(patient.PatNum),ToText(patient.ClinicNum),
					guarantor.Address??"",guarantor.Address2??"",ToText(guarantor.ClinicNum),guarantor.FName,guarantor.LName,guarantor.State??"",guarantor.Zip??"",guarantor.City??"",guarantor.Email);
			}
			List<Appointment> listAppointments=MakeAppointments(confirmationListAll);
			return (Appointments.MakeAddrTable(tableRaw,listAppointments,listAptNums,isGrouped),listAppointments);
		}
		#endregion Confirmation list

		#region ASAP recalls
		///<param name="numReminders">-1: whatever the number; 6: six and more.</param>
		public static ApiListQuestion AskAsapRecalls(AppointmentListFilter appointmentListFilter,int numReminders,bool isGrouped) {
			//Without the two days the preferences of the Recall List would decide.
			string dateStart=AppointmentCalls.ToDate(appointmentListFilter.DateFrom.Year<1880 ? DateTime.MinValue : appointmentListFilter.DateFrom);
			string dateEnd=AppointmentCalls.ToDate(appointmentListFilter.DateTo.Year<1880 ? DateTime.MaxValue : appointmentListFilter.DateTo);
			return new ApiListQuestion(ApiOperations.ListRecallList,appointmentListFilter.ToParameters().Concat(new (string,string?)[] { ("DateStart",dateStart),("DateEnd",dateEnd),
				("Priority",nameof(RecallPriority.ASAP)),("NumReminders",numReminders<0 ? "" : AppointmentCalls.ToText(numReminders)),("GroupByFamily",isGrouped ? "true" : "") }));
		}

		///<summary>As Recalls.GetRecallList.</summary>
		public static DataTable ReadRecalls(JsonObject jsonObject,bool isGrouped) {
			ApiOperation apiOperation=ApiOperations.ListRecallList;
			DataTable table=Recalls.MakeRecallListTable();
			foreach(RecallListRow recallListRow in Read<RecallListRowList>(jsonObject,apiOperation).Items.DistinctBy(x => x.RecallNum)) {
				DateTime dateDue=recallListRow.DateDue?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue;
				ContactMethod contactMethod=ReadEnum<ContactMethod>(recallListRow.PreferRecallMethod,apiOperation,nameof(recallListRow.PreferRecallMethod));
				DataRow dataRow=table.NewRow();
				dataRow["age"]=(recallListRow.AgeYears??0).ToString();
				dataRow["billingType"]=Defs.GetName(DefCat.BillingTypes,recallListRow.BillingType??0);
				dataRow["carrierName"]=string.Join(",\r\n",recallListRow.CarrierNames??new List<string>());
				dataRow["ClinicNum"]=ToText(recallListRow.ClinicNum);
				dataRow["contactMethod"]=Recalls.GetContactFromMethod(contactMethod,isGrouped,recallListRow.HmPhone??"",recallListRow.WkPhone??"",recallListRow.WirelessPhone??"",recallListRow.GuarantorEmail??"",
					recallListRow.Email??"");
				dataRow["dateLastReminder"]=recallListRow.DateLastReminder?.ToDateTime(TimeOnly.MinValue).ToShortDateString()??"";
				dataRow["DateDue"]=dateDue;
				dataRow["dueDate"]=dateDue.Year>1880 ? dateDue.ToShortDateString() : "";
				dataRow["Email"]=(isGrouped ? recallListRow.GuarantorEmail : recallListRow.Email)??"";
				dataRow["PatNum"]=ToText(recallListRow.PatNum);
				dataRow["FName"]=recallListRow.FName??"";
				dataRow["LName"]=recallListRow.LName??"";
				dataRow["patientName"]=Patients.GetNameLF(recallListRow.LName??"",recallListRow.FName??"",recallListRow.Preferred??"","");
				dataRow["Guarantor"]=ToText(recallListRow.Guarantor);
				dataRow["guarFName"]=recallListRow.GuarantorFName??"";
				dataRow["guarLName"]=recallListRow.GuarantorLName??"";
				dataRow["Priority"]=ToText((int)ReadEnum<RecallPriority>(recallListRow.Priority,apiOperation,nameof(recallListRow.Priority)));
				dataRow["maxDateDue"]=recallListRow.FamilyDateDue?.ToDateTime(TimeOnly.MinValue)??dateDue;
				dataRow["Note"]=recallListRow.Note??"";
				dataRow["numberOfReminders"]=recallListRow.NumReminders>0 ? recallListRow.NumReminders.Value.ToString() : "";
				dataRow["PreferRecallMethod"]=ToText((int)contactMethod);
				Interval? interval=recallListRow.RecallInterval;
				dataRow["recallInterval"]=ApiRecalls.FromApi(interval?.Years,interval?.Months,interval?.Weeks,interval?.Days).ToString();
				dataRow["RecallNum"]=ToText(recallListRow.RecallNum);
				dataRow["recallType"]=RecallTypes.GetFirstOrDefault(x => x.RecallTypeNum==recallListRow.RecallTypeNum)?.Description??"";
				dataRow["RecallTypeNum"]=ToText(recallListRow.RecallTypeNum);
				dataRow["RecallStatus"]=ToText(recallListRow.RecallStatus);
				dataRow["status"]=Defs.GetName(DefCat.RecallUnschedStatus,recallListRow.RecallStatus??0);
				dataRow["WirelessPhone"]=recallListRow.WirelessPhone??"";
				table.Rows.Add(dataRow);
			}
			return table;
		}

		///<summary>The recall of a row, with its numbers alone: who changes one reads it whole first (GetRecall).</summary>
		public static DbRecall MakeRecallShown(DataRow dataRow) {
			return new DbRecall { RecallNum=PIn.Long(dataRow["RecallNum"].ToString()),PatNum=PIn.Long(dataRow["PatNum"].ToString()),RecallTypeNum=PIn.Long(dataRow["RecallTypeNum"].ToString()),
				Priority=RecallPriority.ASAP };
		}
		#endregion ASAP recalls

		#region Lab Cases
		///<param name="listClinicNums">Null: every clinic of the user.</param>
		public static ApiListQuestion AskLabCases(DateTime dateFrom,DateTime dateTo,bool isWithCompleted,bool isWithUnattached,IEnumerable<long>? listClinicNums) {
			return new ApiListQuestion(ApiOperations.ListLabCasesShown,new (string,string?)[] { ("DateFrom",ToDate(dateFrom)),("DateTo",ToDate(dateTo)),("WithCompleted",isWithCompleted ? "true" : ""),
				("WithUnattached",isWithUnattached ? "true" : ""),("ClinicNums",listClinicNums==null ? "" : string.Join(",",listClinicNums.Distinct().OrderBy(x => x).Select(AppointmentCalls.ToText))) });
		}

		///<summary>As LabCases.Refresh, of the clinics asked for.</summary>
		public static DataTable ReadLabCases(JsonObject jsonObject) {
			ApiOperation apiOperation=ApiOperations.ListLabCasesShown;
			DataTable table=LabCases.MakeListTable();
			foreach(LabCaseShown labCaseShown in Read<LabCasesShown>(jsonObject,apiOperation).Items.DistinctBy(x => x.LabCaseNum)) {
				DateTime dateTimeAppt=PracticeClock.FromApi(labCaseShown.AptDateTime);
				DataRow dataRow=table.NewRow();
				if((labCaseShown.AptNum??0)==0) {
					dataRow["AptDateTime"]=DateTime.MinValue;
					dataRow["aptDateTime"]="";
					dataRow["AptNum"]="0";
				}
				else {
					ApptStatus apptStatus=ReadEnum<ApptStatus>(labCaseShown.AptStatus,apiOperation,nameof(labCaseShown.AptStatus));
					dataRow["aptStatus"]=apptStatus.ToString();
					dataRow["AptDateTime"]=dateTimeAppt;
					dataRow["aptDateTime"]=dateTimeAppt.ToShortDateString()+(apptStatus!=ApptStatus.Planned ? " "+dateTimeAppt.ToShortTimeString() : "");
					dataRow["AptNum"]=ToText(labCaseShown.AptNum);
					dataRow["ClinicNum"]=ToText(labCaseShown.AptClinicNum);
					dataRow["OpNum"]=ToText(labCaseShown.Op);
				}
				dataRow["lab"]=labCaseShown.LaboratoryName;
				dataRow["LabCaseNum"]=ToText(labCaseShown.LabCaseNum);
				dataRow["patient"]=PatientLogic.GetNameLF(labCaseShown.LName,labCaseShown.FName,labCaseShown.Preferred,labCaseShown.MiddleI);
				dataRow["phone"]=labCaseShown.LaboratoryPhone;
				dataRow["ProcDescript"]=labCaseShown.ProcDescript;
				dataRow["Instructions"]=labCaseShown.Instructions;
				dataRow["PatNum"]=ToText(labCaseShown.PatNum);
				dataRow["status"]=LabCases.GetStatusShown(PracticeClock.FromApi(labCaseShown.DateTimeChecked),PracticeClock.FromApi(labCaseShown.DateTimeRecd),PracticeClock.FromApi(labCaseShown.DateTimeSent));
				table.Rows.Add(dataRow);
			}
			return table;
		}
		#endregion Lab Cases
	}
}
