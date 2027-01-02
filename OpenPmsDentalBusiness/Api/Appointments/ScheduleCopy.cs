// READS-APPT, the schedule copy (docs/specs/schedule-copy.md, sections 1 and 4): what the copy of the schedule on this computer has, made from an answer of getAppointmentPeriod, and its words. What the design
// does not list is not taken over from the answer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.AppointmentsArea {
	///<summary>The schedule of today and the next open days, for reading only.</summary>
	public sealed class ScheduleCopy {
		///<summary>The practice's time at which the answer was asked for: whatever was changed later is not in it.</summary>
		public DateTime CopiedAt { get; set; }
		///<summary>The user of Open PMS it was made for, and only for them.</summary>
		public long UserNum { get; set; }
		///<summary>When that user signed in: of two on one Windows account, the copy of the one who signed in last stays.</summary>
		public DateTime SignedInAt { get; set; }
		///<summary>The Windows account that the program ran under was the one linked to the user, by the rule of the sign-in at program start. Only then the log-on window offers the copy.</summary>
		public bool IsForWindowsUser { get; set; }
		///<summary>Today first.</summary>
		public List<ScheduleCopyDay> Days { get; set; }=new List<ScheduleCopyDay>();
		///<summary>The names of operatories that were asked for and that the user may not see.</summary>
		public List<string> OperatoriesNotShown { get; set; }=new List<string>();

		public DateTime GetDateLast() {
			return Days.Max(x => x.Date);
		}
	}

	public sealed class ScheduleCopyDay {
		public DateTime Date { get; set; }
		public List<ScheduleCopyEntry> Entries { get; set; }=new List<ScheduleCopyEntry>();
	}

	///<summary>One appointment. A field more is a decision about what lies on every computer: ScheduleCopyTests holds the list.</summary>
	public sealed class ScheduleCopyEntry {
		public DateTime Time { get; set; }
		public int Minutes { get; set; }
		public string Operatory { get; set; }="";
		public int OperatoryOrder { get; set; }
		public string Provider { get; set; }="";
		public string Status { get; set; }="";
		public string Confirmation { get; set; }="";
		public long PatNum { get; set; }
		public string PatientName { get; set; }="";
		///<summary>Null when there is none, or the user may not see it.</summary>
		public DateTime? Birthdate { get; set; }
		public string HmPhone { get; set; }="";
		public string WirelessPhone { get; set; }="";
		public string WkPhone { get; set; }="";
		public string Procedures { get; set; }="";
		public string Note { get; set; }="";
		public string MedUrgNote { get; set; }="";
		public bool IsPremed { get; set; }
		///<summary>The schedule's "+": a medical note, premedication, or any allergy or problem, also one that is resolved.</summary>
		public bool HasMedicalAlert { get; set; }
		///<summary>Null: the answer did not have them, which is not the same as none.</summary>
		public ScheduleCopyAlerts? Alerts { get; set; }
	}

	///<summary>A patient's active allergies and problems.</summary>
	public sealed class ScheduleCopyAlerts {
		///<summary>The user may not see them.</summary>
		public bool IsNotShown { get; set; }
		public ScheduleCopyAlertList Allergies { get; set; }=new ScheduleCopyAlertList();
		public ScheduleCopyAlertList Problems { get; set; }=new ScheduleCopyAlertList();
	}

	///<summary>What a chart says of a patient's allergies, or problems. The names are the specification's (AllergiesState, ProblemsState).</summary>
	public enum ScheduleCopyAlertWord {
		///<summary>Another word than those below.</summary>
		Unknown,
		///<summary>Nothing was ever entered.</summary>
		NotEntered,
		///<summary>There are entries, and none is active.</summary>
		NoneActive,
		///<summary>The chart says that there are none.</summary>
		None,
		Listed,
	}

	public sealed class ScheduleCopyAlertList {
		public ScheduleCopyAlertWord Word { get; set; }
		public List<ScheduleCopyAlert> Items { get; set; }=new List<ScheduleCopyAlert>();
	}

	public sealed class ScheduleCopyAlert {
		///<summary>"" when its definition is gone.</summary>
		public string Name { get; set; }="";
		public string Reaction { get; set; }="";
		///<summary>Of a problem under "Other": what the patient or the staff wrote there, without which it says nothing.</summary>
		public string Note { get; set; }="";
		///<summary>The note is the patient's, so it may stand on paper. Another one is only for the screen.</summary>
		public bool IsPatientsWords { get; set; }
	}

	///<summary>The days of one answer.</summary>
	public sealed class ScheduleCopyDays {
		///<summary>Every day of the answer that has an appointment, by date.</summary>
		private readonly Dictionary<DateTime,ScheduleCopyDay> _dictDays;
		private readonly HashSet<DateTime> _hashSetOpen;
		///<summary>Operatories asked for that the user may not see (AppointmentPeriodData.OperatoryNumsNotShown).</summary>
		public IReadOnlyList<long> OperatoryNumsNotShown { get; }

		///<summary>Throws ApiException for an answer that cannot be used. funcIsOpShown: whether the schedule shows this operatory to the user; an answer also has the appointments of the operatories' providers elsewhere.
		///isBirthdateShown: whether the user may see birth dates; the API sends them to everybody when a view of the schedule has them.</summary>
		public ScheduleCopyDays(JsonObject jsonObject,Func<long,bool> funcIsOpShown,bool isBirthdateShown) {
			string operationId=ApiOperations.GetAppointmentPeriod.OperationId;
			AppointmentPeriod appointmentPeriod=AppointmentPeriodData.ReadParts(jsonObject);
			if(appointmentPeriod.Appointments==null || appointmentPeriod.Patients==null || appointmentPeriod.Schedules==null) {
				throw ApiRowValues.MakeInvalidAnswer(operationId,"a part");//missing is not empty
			}
			List<Appointment> listAppointments=AppointmentPeriodTables.ReadRows<Appointment>(jsonObject[nameof(AppointmentPeriod.Appointments)],operationId)
				.Where(x => funcIsOpShown(x.Op)).ToList();
			List<Schedule> listSchedules=AppointmentPeriodTables.ReadRows<Schedule>(jsonObject[nameof(AppointmentPeriod.Schedules)],operationId);
			Dictionary<long,AppointmentPeriodPatient> dictPatients=appointmentPeriod.Patients.ToDictionary(x => x.PatNum);
			Func<long,ScheduleCopyAlerts?> funcGetAlerts=ReadAlerts(appointmentPeriod,operationId);
			OperatoryNumsNotShown=appointmentPeriod.OperatoriesNotShown??new List<long>();
			_dictDays=listAppointments.GroupBy(x => x.AptDateTime.Date).ToDictionary(x => x.Key,x => new ScheduleCopyDay { Date=x.Key,
				Entries=x.OrderBy(y => y.AptDateTime).ThenBy(y => y.AptNum).Select(y => MakeEntry(y,dictPatients.TryGetValue(y.PatNum,out AppointmentPeriodPatient? patient) ? patient : null,
					funcGetAlerts(y.PatNum),isBirthdateShown)).ToList() });
			HashSet<DateTime> hashSetHolidays=listSchedules.Where(x => x.SchedType==ScheduleType.Practice && x.Status==SchedStatus.Holiday).Select(x => x.SchedDate.Date).ToHashSet();
			_hashSetOpen=listAppointments.Where(x => x.AptStatus==ApptStatus.Scheduled || x.AptStatus==ApptStatus.Complete).Select(x => x.AptDateTime.Date)
				.Concat(listSchedules.Where(x => x.SchedType==ScheduleType.Provider && x.StopTime>x.StartTime && !hashSetHolidays.Contains(x.SchedDate.Date)).Select(x => x.SchedDate.Date)).ToHashSet();
		}

		///<summary>Whether the practice works on that day: there is an appointment, or a provider has hours and it is no holiday.</summary>
		public bool IsOpen(DateTime date) {
			return _hashSetOpen.Contains(date.Date);
		}

		///<summary>The day from the answers to the parts of one question, each with its own operatories.</summary>
		public static ScheduleCopyDay Get(IEnumerable<ScheduleCopyDays> enumerableDays,DateTime date) {
			return new ScheduleCopyDay { Date=date.Date,Entries=enumerableDays.SelectMany(x => x._dictDays.TryGetValue(date.Date,out ScheduleCopyDay? scheduleCopyDay) ? scheduleCopyDay.Entries : new List<ScheduleCopyEntry>())
				.OrderBy(x => x.Time).ToList() };
		}

		private static ScheduleCopyEntry MakeEntry(Appointment appointment,AppointmentPeriodPatient? patient,ScheduleCopyAlerts? scheduleCopyAlerts,bool isBirthdateShown) {
			patient??=new AppointmentPeriodPatient { PatNum=appointment.PatNum };//one that is gone
			Operatory? operatory=Operatories.GetOperatory(appointment.Op);
			return new ScheduleCopyEntry {
				Time=appointment.AptDateTime,Minutes=appointment.Pattern.Length*5,
				Operatory=operatory==null ? "" : string.IsNullOrEmpty(operatory.Abbrev) ? operatory.OpName : operatory.Abbrev,OperatoryOrder=operatory?.ItemOrder??int.MaxValue,
				Provider=appointment.IsHygiene ? AppointmentPeriodTables.GetProviderText(appointment.ProvHyg,appointment.ProvNum) : AppointmentPeriodTables.GetProviderText(appointment.ProvNum,appointment.ProvHyg),
				Status=ScheduleCopyTexts.GetStatus(appointment.AptStatus),Confirmation=Defs.GetName(DefCat.ApptConfirmed,appointment.Confirmed)??"",
				PatNum=appointment.PatNum,PatientName=PatientLogic.GetNameLF(patient.LName,patient.FName,patient.Preferred,patient.MiddleI),
				Birthdate=isBirthdateShown ? patient.Birthdate?.ToDateTime(TimeOnly.MinValue) : null,HmPhone=patient.HmPhone,WirelessPhone=patient.WirelessPhone,WkPhone=patient.WkPhone,
				Procedures=appointment.ProcDescript??"",Note=appointment.Note??"",MedUrgNote=patient.MedUrgNote,IsPremed=patient.Premed,HasMedicalAlert=patient.HasMedicalAlert,
				Alerts=scheduleCopyAlerts,
			};
		}

		///<summary>The part MedicalAlerts, by patient. Null for a patient of whom the answer says nothing, and for all when it has no such part: the copy then says of nobody that they have no allergies.</summary>
		private static Func<long,ScheduleCopyAlerts?> ReadAlerts(AppointmentPeriod appointmentPeriod,string operationId) {
			if(appointmentPeriod.MedicalAlertsShown==null) {
				return x => null;
			}
			if(appointmentPeriod.MedicalAlertsShown==false) {
				return x => new ScheduleCopyAlerts { IsNotShown=true };
			}
			Dictionary<long,ScheduleCopyAlerts> dictAlerts=new Dictionary<long,ScheduleCopyAlerts>();
			foreach(AppointmentPeriodMedicalAlerts appointmentPeriodMedicalAlerts in appointmentPeriod.MedicalAlerts??throw ApiRowValues.MakeInvalidAnswer(operationId,nameof(AppointmentPeriod.MedicalAlerts))) {
				ScheduleCopyAlerts scheduleCopyAlerts=new ScheduleCopyAlerts {
					Allergies=MakeAlertList(appointmentPeriodMedicalAlerts.AllergiesState,appointmentPeriodMedicalAlerts.Allergies.Select(x => (x.IsUnknown,x.Description,x.Reaction,"",false))),
					Problems=MakeAlertList(appointmentPeriodMedicalAlerts.ProblemsState,appointmentPeriodMedicalAlerts.Problems.Select(x => (x.IsUnknown,x.DiseaseName,"",x.PatNote??"",x.IsPatientsWords==true))) };
				if(!dictAlerts.TryAdd(appointmentPeriodMedicalAlerts.PatNum,scheduleCopyAlerts)) {//which of the two is right nobody can say
					throw ApiRowValues.MakeInvalidAnswer(operationId,nameof(AppointmentPeriod.MedicalAlerts));
				}
			}
			return x => dictAlerts.TryGetValue(x,out ScheduleCopyAlerts? scheduleCopyAlertsOfPatient) ? scheduleCopyAlertsOfPatient : null;
		}

		private static ScheduleCopyAlertList MakeAlertList(string state,IEnumerable<(bool isUnknown,string name,string reaction,string note,bool isPatientsWords)> enumerableItems) {
			return new ScheduleCopyAlertList { Word=Enum.TryParse(state,out ScheduleCopyAlertWord scheduleCopyAlertWord) ? scheduleCopyAlertWord : ScheduleCopyAlertWord.Unknown,
				Items=enumerableItems.Select(x => new ScheduleCopyAlert { Name=x.isUnknown ? "" : x.name,Reaction=x.reaction,Note=OtherEntryConverts.IsOtherName(x.name) ? x.note : "",IsPatientsWords=x.isPatientsWords }).ToList() };
		}
	}

	///<summary>The words of the copy.</summary>
	public static class ScheduleCopyTexts {
		private const string CLASS="FormScheduleCopy";

		public static string GetStatus(ApptStatus apptStatus) {
			switch(apptStatus) {
				case ApptStatus.Scheduled:
					return Lans.g(CLASS,"Scheduled");
				case ApptStatus.Complete:
					return Lans.g(CLASS,"Complete");
				case ApptStatus.Broken:
					return Lans.g(CLASS,"Broken");
				case ApptStatus.PtNote:
				case ApptStatus.PtNoteCompleted:
					return Lans.g(CLASS,"Patient note");
				default:
					return apptStatus.ToString();
			}
		}

		///<summary>What matters before a treatment, a line each; "" only where the copy knows nothing, which FormScheduleCopy says is not the same as nothing.</summary>
		///<param name="isForPaper">Without the notes of the staff.</param>
		public static string GetAlerts(ScheduleCopyEntry scheduleCopyEntry,bool isForPaper=false) {
			List<string> listLines=new List<string>();
			if(scheduleCopyEntry.IsPremed) {
				listLines.Add(Lans.g(CLASS,"Premedicate"));
			}
			if(scheduleCopyEntry.MedUrgNote.Trim()!="") {
				listLines.Add(scheduleCopyEntry.MedUrgNote.Trim());
			}
			ScheduleCopyAlerts? scheduleCopyAlerts=scheduleCopyEntry.Alerts;
			if(scheduleCopyAlerts==null) {
				if(scheduleCopyEntry.HasMedicalAlert && listLines.Count==0) {
					listLines.Add(Lans.g(CLASS,"Problem or allergy on file"));
				}
			}
			else if(scheduleCopyAlerts.IsNotShown) {
				listLines.Add(Lans.g(CLASS,"Allergies and problems: not shown to you"));
			}
			else {
				listLines.Add(Lans.g(CLASS,"Allergies")+": "+GetList(scheduleCopyAlerts.Allergies,isForPaper));
				listLines.Add(Lans.g(CLASS,"Problems")+": "+GetList(scheduleCopyAlerts.Problems,isForPaper));
			}
			return string.Join("\r\n",listLines);
		}

		///<summary>Whether something is known that matters before a treatment.</summary>
		public static bool IsAlert(ScheduleCopyEntry scheduleCopyEntry) {
			return scheduleCopyEntry.IsPremed || scheduleCopyEntry.MedUrgNote.Trim()!="" || (scheduleCopyEntry.Alerts==null ? scheduleCopyEntry.HasMedicalAlert
				: scheduleCopyEntry.Alerts.Allergies.Items.Count+scheduleCopyEntry.Alerts.Problems.Items.Count>0);
		}

		private static string GetList(ScheduleCopyAlertList scheduleCopyAlertList,bool isForPaper) {
			if(scheduleCopyAlertList.Items.Count>0) {//whatever the word says: an entry beside "None" is told
				return string.Join(", ",scheduleCopyAlertList.Items.Select(x => (x.Name.Trim()=="" ? Lans.g(CLASS,"unknown entry, see the chart") : x.Name.Trim())
					+(GetBeside(x,isForPaper)=="" ? "" : " ("+GetBeside(x,isForPaper)+")")));
			}
			switch(scheduleCopyAlertList.Word) {
				case ScheduleCopyAlertWord.None:
					return Lans.g(CLASS,"None");
				case ScheduleCopyAlertWord.NoneActive:
					return Lans.g(CLASS,"None active");
				case ScheduleCopyAlertWord.NotEntered:
					return Lans.g(CLASS,"Not entered");
				default:
					return Lans.g(CLASS,"see the chart");//Listed, and nothing came, or a word of a later API
			}
		}

		private static string GetBeside(ScheduleCopyAlert scheduleCopyAlert,bool isForPaper) {
			return scheduleCopyAlert.Reaction.Trim()!="" ? scheduleCopyAlert.Reaction.Trim() : isForPaper && !scheduleCopyAlert.IsPatientsWords ? "" : scheduleCopyAlert.Note.Trim();
		}

		///<summary>What the list does not have, a line each; "" for nothing.</summary>
		public static string GetFootnote(ScheduleCopy scheduleCopy,ScheduleCopyDay scheduleCopyDay) {
			return string.Join("\r\n",new[] { scheduleCopy.OperatoriesNotShown.Count==0 ? "" : Lans.g(CLASS,"Not shown to you")+": "+string.Join(", ",scheduleCopy.OperatoriesNotShown),
				GetAlertsMissing(scheduleCopyDay) }.Where(x => x!=""));
		}

		///<summary>Under the list while the copy does not know allergies and problems by name; "" when it does.</summary>
		public static string GetAlertsMissing(ScheduleCopyDay scheduleCopyDay) {
			return scheduleCopyDay.Entries.Exists(x => x.Alerts==null)
				? Lans.g(CLASS,"This copy does not name allergies and problems. An empty field under Medical does not mean that there are none: ask the patient.") : "";
		}

		public static string GetPhones(ScheduleCopyEntry scheduleCopyEntry) {
			return string.Join("\r\n",new[] { ("Cell",scheduleCopyEntry.WirelessPhone),("Hm",scheduleCopyEntry.HmPhone),("Wk",scheduleCopyEntry.WkPhone) }
				.Where(x => x.Item2.Trim()!="").Select(x => Lans.g(CLASS,x.Item1)+": "+x.Item2.Trim()));
		}

		///<summary>dateToday: the time alone is enough for a copy of today.</summary>
		public static string GetButton(DateTime dateTimeCopied,DateTime dateToday) {
			return Lans.g(CLASS,"Show the Copy of")+" "+(dateTimeCopied.Date==dateToday.Date ? "" : dateTimeCopied.ToString("ddd")+" ")+dateTimeCopied.ToShortTimeString();
		}

		public static string GetWarning(DateTime dateTimeCopied) {
			return Lans.g(CLASS,"Copy of")+" "+dateTimeCopied.ToString("D",CultureInfo.CurrentCulture)+", "+dateTimeCopied.ToShortTimeString()+". "
				+Lans.g(CLASS,"For reading only. What was changed since is not in it. Write down what you change, and enter it when the schedule is back.");
		}
	}
}
