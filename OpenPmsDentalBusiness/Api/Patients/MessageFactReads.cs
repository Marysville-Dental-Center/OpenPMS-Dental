// READS-APPT-LISTS (docs/port-notes/READS-APPT-LISTS.md): the facts for an e-mail template, asked for with the patient (getPatient, Parts=MessageFacts).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using DbAppointment=OpenPmsDentalBusiness.Appointment;
using DbPatient=OpenPmsDentalBusiness.Patient;
using DbReferral=OpenPmsDentalBusiness.Referral;

namespace OpenPmsDentalBusiness.Api.PatientsArea {
	public static class MessageFactReads {
		private const string PART="MessageFacts";

		public static bool IsOn() => ApiRouting.IsReadInThisBuild(ApiArea.Patients);

		///<summary>Waits, so not on a window's thread. Throws ApiException, also when the service is from before this part: a template is never filled in as if there were nothing.</summary>
		public static MessageFacts Read(long patNum) {
			JsonObject jsonObject=SetupListCalls.Send<JsonObject>(new ApiCall(ApiOperations.GetPatient) { PathValues=SetupListCalls.Path("PatNum",patNum),
				Query=new[] { KeyValuePair.Create("Parts",PART) } }).Value!;
			ApiPatientMessageFacts apiPatientMessageFacts;
			try {
				apiPatientMessageFacts=jsonObject[PART].Deserialize<ApiPatientMessageFacts>(ApiJson.Options)??throw new JsonException();
			}
			catch(Exception ex) when(ex is JsonException || ex is InvalidOperationException) {
				throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetPatient.OperationId,PART);//the reason could quote a value
			}
			return ToFacts(apiPatientMessageFacts);
		}

		private static MessageFacts ToFacts(ApiPatientMessageFacts apiPatientMessageFacts) {
			MessageAppointment? messageAppointment=apiPatientMessageFacts.NextAppointment;
			MessageGuarantor? messageGuarantor=apiPatientMessageFacts.Guarantor;
			return new MessageFacts {
				AppointmentNext=messageAppointment==null ? null : new DbAppointment { AptNum=messageAppointment.AptNum,AptDateTime=PracticeClock.FromApi(messageAppointment.AptDateTime),
					DateTimeAskedToArrive=PracticeClock.FromApi(messageAppointment.DateTimeAskedToArrive),ProvNum=messageAppointment.ProvNum??0,AptStatus=ApptStatus.Scheduled },
				ListProcedureLines=(messageAppointment?.Procedures??new List<MessageProcedure>()).ConvertAll(x => ToDate(x.ProcDate).ToShortDateString()+" "+x.ProcCode+" "+x.Descript),
				DateRecallDue=ToDate(apiPatientMessageFacts.RecallDateDue),
				MonthlyCardsOnFile=apiPatientMessageFacts.MonthlyCardsOnFile,
				Guarantor=messageGuarantor==null ? null : new DbPatient { PatNum=messageGuarantor.PatNum,Title=messageGuarantor.Title,FName=messageGuarantor.FName,LName=messageGuarantor.LName,
					MiddleI=messageGuarantor.MiddleI,HmPhone=messageGuarantor.HmPhone,WkPhone=messageGuarantor.WkPhone,Address=messageGuarantor.Address,Address2=messageGuarantor.Address2,
					City=messageGuarantor.City,State=messageGuarantor.State,Zip=messageGuarantor.Zip },
				ListFamily=apiPatientMessageFacts.Family.ConvertAll(x => new DbPatient { PatNum=x.PatNum,LName=x.LName,FName=x.FName,MiddleI=x.MiddleI,Preferred=x.Preferred }),
				ListReferralsFrom=apiPatientMessageFacts.ReferredFrom.ConvertAll(x => new DbReferral { ReferralNum=x.ReferralNum,IsDoctor=x.IsDoctor,FName=x.FName,LName=x.LName,Telephone=x.Telephone,
					Address=x.Address,Address2=x.Address2,City=x.City,ST=x.ST,Zip=x.Zip }) };
		}

		private static DateTime ToDate(DateOnly? date) {
			return date?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue;
		}
	}
}
