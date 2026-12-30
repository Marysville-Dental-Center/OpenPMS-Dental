// READS-LINKS (docs/port-notes/READS-LINKS.md): the file of the program link DemandForce: every patient who is not deleted, with the date of the last visit and the appointments of the next 210 days. From the
// database, or from the OpenPMS API (listPatientsForDemandForce) in pages of one run. Nothing of it is kept beside the file. The file itself is as Open Dental's bridge wrote it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Xml;
using OpenPmsDentalBusiness.Api.SetupLists;
using DbAppointment=OpenPmsDentalBusiness.Appointment;
using DbPatient=OpenPmsDentalBusiness.Patient;

namespace OpenPmsDentalBusiness.Api.ProgramLinks {
	public sealed class DemandForcePatient {
		public DbPatient Patient { get; }
		///<summary>MinValue without one.</summary>
		public DateTime DateTimeLastVisit { get; }
		public IReadOnlyList<(DbAppointment appointment,IReadOnlyList<long> codeNums)> Appointments { get; }

		public DemandForcePatient(DbPatient patient,DateTime dateTimeLastVisit,IReadOnlyList<(DbAppointment,IReadOnlyList<long>)> appointments) {
			Patient=patient;
			DateTimeLastVisit=dateTimeLastVisit;
			Appointments=appointments;
		}
	}

	public static class DemandForceExport {
		public const int DAYS=210;
		private const string CODE_RUN_OVER="run_over";
		private const string FORMAT_TIME="yyyy-MM-ddTHH:mm:ss.fffK";

		///<summary>The whole file as text. actionProgress gets the number of patients done, and may throw to cancel. A run that the API ended (it is good for an hour) is begun once more, from the first patient.
		///Throws ApiException, also when that one ends too.</summary>
		public static string MakeFile(string licenseKey,string version,DateTime dateTimeNow,Action<int> actionProgress) {
			try {
				return Write(Read(dateTimeNow),licenseKey,version,dateTimeNow,actionProgress);
			}
			catch(ApiException ex) when(ex.Status==409 && ex.Code==CODE_RUN_OVER) {
				ApiLog.Write("READS-LINKS: the run of the DemandForce file is over; it is made again from the beginning.");
				return Write(Read(dateTimeNow),licenseKey,version,dateTimeNow,actionProgress);
			}
		}

		private static IEnumerable<DemandForcePatient> Read(DateTime dateTimeNow) {
			return BridgeReads.IsOn() ? ReadPages() : ReadDatabase(dateTimeNow.Date);
		}

		///<summary>dateToday: the day here. By the day of Greenwich, as it was, the file had no appointment of today from the afternoon on.</summary>
		private static IEnumerable<DemandForcePatient> ReadDatabase(DateTime dateToday) {
			Dictionary<long,DateTime> dictLastVisits=Appointments.GetDateLastVisit();
			Dictionary<long,List<DbAppointment>> dictAppointments=Appointments.GetAptsForPats(dateToday,dateToday.AddDays(DAYS));
			Dictionary<long,List<long>> dictCodeNums=Appointments.GetCodeNumsAllApts();
			foreach(long patNum in Patients.GetAllPatNums(false).OrderBy(x => x)) {
				DbPatient? patient=Patients.GetPat(patNum);
				if(patient==null) {
					continue;
				}
				List<DbAppointment> listAppointments=dictAppointments.TryGetValue(patNum,out List<DbAppointment>? list) ? list : new List<DbAppointment>();
				yield return new DemandForcePatient(patient,dictLastVisits.TryGetValue(patNum,out DateTime dateTimeLastVisit) ? dateTimeLastVisit : DateTime.MinValue,
					listAppointments.Select(x => (x,dictCodeNums.TryGetValue(x.AptNum,out List<long>? listCodeNums) ? (IReadOnlyList<long>)listCodeNums.FindAll(y => y!=0) : Array.Empty<long>())).ToList());
			}
		}

		private static IEnumerable<DemandForcePatient> ReadPages() {
			string? cursor=null;
			do {
				ApiCall apiCall=new ApiCall(ApiOperations.ListPatientsForDemandForce) { IsAnswerSecret=true,Query=cursor==null ? Array.Empty<KeyValuePair<string,string>>() : new[] { KeyValuePair.Create("Cursor",cursor) } };
				PatientsForDemandForce patientsForDemandForce=SetupListCalls.Send<PatientsForDemandForce>(apiCall).Value!;
				foreach(PatientForDemandForce item in patientsForDemandForce.Items) {
					yield return new DemandForcePatient(new DbPatient { PatNum=item.PatNum,ChartNumber=item.ChartNumber,LName=item.LName,FName=item.FName,
						Gender=Enum.TryParse(item.Gender,out PatientGender patientGender) ? patientGender : PatientGender.Unknown,Birthdate=item.Birthdate?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue,
						Address=item.Address,City=item.City,State=item.State,Zip=item.Zip,Email=item.Email },PracticeClock.FromApi(item.LastVisit),item.Appointments.Select(x => (new DbAppointment { AptNum=x.AptNum,
							AptStatus=x.AptStatus==nameof(ApptStatus.Complete) ? ApptStatus.Complete : ApptStatus.Scheduled,AptDateTime=PracticeClock.FromApi(x.AptDateTime),Confirmed=x.Confirmed??0,Pattern=x.Pattern },
							(IReadOnlyList<long>)x.CodeNums)).ToList());
				}
				if(patientsForDemandForce.NextCursor!=null && patientsForDemandForce.NextCursor==cursor) {//it would never end
					throw Rows.ApiRowValues.MakeInvalidAnswer(ApiOperations.ListPatientsForDemandForce.OperationId,nameof(PatientsForDemandForce.NextCursor));
				}
				cursor=patientsForDemandForce.NextCursor;
			}
			while(cursor!=null);
		}

		private static string Write(IEnumerable<DemandForcePatient> enumerablePatients,string licenseKey,string version,DateTime dateTimeNow,Action<int> actionProgress) {
			StringBuilder stringBuilder=new StringBuilder();
			XmlWriterSettings xmlWriterSettings=new XmlWriterSettings { Encoding=Encoding.UTF8,Indent=true,IndentChars="   ",NewLineChars="\r\n",OmitXmlDeclaration=true };
			using(XmlWriter xmlWriter=XmlWriter.Create(stringBuilder,xmlWriterSettings)) {
				xmlWriter.WriteRaw("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\r\n");
				xmlWriter.WriteStartElement("DemandForce");
				xmlWriter.WriteAttributeString("licenseKey",licenseKey);
				xmlWriter.WriteAttributeString("scope","full");
				xmlWriter.WriteStartElement("Business");
				xmlWriter.WriteStartElement("Extract");
				xmlWriter.WriteAttributeString("extractDateTime",dateTimeNow.ToUniversalTime().ToString(FORMAT_TIME,CultureInfo.InvariantCulture));//this computer's now
				xmlWriter.WriteAttributeString("managementSystemName","Open Dental");
				xmlWriter.WriteAttributeString("managementSystemVersion",version);
				xmlWriter.WriteEndElement();//Extract
				int count=0;
				foreach(DemandForcePatient demandForcePatient in enumerablePatients) {
					WritePatient(xmlWriter,demandForcePatient);
					actionProgress(++count);
				}
				xmlWriter.WriteEndElement();//Business
				xmlWriter.WriteEndElement();//DemandForce
			}
			return stringBuilder.ToString();
		}

		private static void WritePatient(XmlWriter xmlWriter,DemandForcePatient demandForcePatient) {
			DbPatient patient=demandForcePatient.Patient;
			void WriteIfAny(string name,string value) {
				if(value!="") {
					xmlWriter.WriteAttributeString(name,value);
				}
			}
			xmlWriter.WriteStartElement("Customer");
			xmlWriter.WriteAttributeString("id",patient.PatNum.ToString(CultureInfo.InvariantCulture));
			WriteIfAny("chartId",patient.ChartNumber);
			xmlWriter.WriteAttributeString("lastVisit",ToText(demandForcePatient.DateTimeLastVisit));
			xmlWriter.WriteStartElement("Demographics");
			xmlWriter.WriteAttributeString("firstName",patient.FName=="" ? "X" : patient.FName);
			xmlWriter.WriteAttributeString("lastName",patient.LName);
			xmlWriter.WriteAttributeString("gender",patient.Gender==PatientGender.Female ? "Female" : "Male");
			if(patient.Birthdate.Year>1880) {
				xmlWriter.WriteAttributeString("birthday",ToText(patient.Birthdate));
			}
			WriteIfAny("address1",patient.Address);
			WriteIfAny("city",patient.City);
			WriteIfAny("State",patient.State);
			WriteIfAny("Zip",patient.Zip);
			WriteIfAny("Email",patient.Email);
			xmlWriter.WriteEndElement();//Demographics
			foreach((DbAppointment appointment,IReadOnlyList<long> codeNums) in demandForcePatient.Appointments) {
				xmlWriter.WriteStartElement("Appointment");
				xmlWriter.WriteAttributeString("id",appointment.AptNum.ToString(CultureInfo.InvariantCulture));
				xmlWriter.WriteAttributeString("status",appointment.AptStatus==ApptStatus.Complete ? "1" : "3");
				xmlWriter.WriteAttributeString("confirmed",Defs.GetName(DefCat.ApptConfirmed,appointment.Confirmed).Equals("unconfirmed",StringComparison.OrdinalIgnoreCase) ? "0" : "1");
				xmlWriter.WriteAttributeString("date",ToText(appointment.AptDateTime));
				xmlWriter.WriteAttributeString("duration",(appointment.Pattern.Length*5).ToString(CultureInfo.InvariantCulture));
				WriteIfAny("code",string.Join(", ",codeNums.Select(x => ProcedureCodes.GetStringProcCode(x,doThrowIfMissing:false)).Where(x => x!="")));//one without its code stopped the whole file
				xmlWriter.WriteEndElement();//Appointment
			}
			xmlWriter.WriteEndElement();//Customer
		}

		///<summary>In UTC. A time of the practice's records is on the practice's clock, whatever zone this computer stands in; no date stays as it was written.</summary>
		private static string ToText(DateTime dateTime) {
			DateTime dateTimeUtc=dateTime.Year<1880 ? dateTime.ToUniversalTime() : PracticeClock.ToMoment(dateTime,PracticeClock.GetTimeZone()).UtcDateTime;
			return dateTimeUtc.ToString(FORMAT_TIME,CultureInfo.InvariantCulture);
		}
	}
}
