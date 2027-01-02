// READS-APPT-LISTS (docs/port-notes/READS-APPT-LISTS.md): what the ASAP List, the texts of e-mails and the messages for appointments ask beside the lists themselves.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using Appointment=OpenPmsDentalBusiness.Appointment;
using Recall=OpenPmsDentalBusiness.Recall;

namespace ApiTrialTests.Reads {
	public static class AppointmentListsRestReads {
		private const int COUNT=8;

		public static IEnumerable<ReadTrial> Get() {
			yield return new ReadTrial("Appointments to come") { Covers=new[] { "Appointments.GetFutureSchedApts" },Operations=new[] { ApiRowTables.Get<Appointment>().List! },Rights=new[] { EnumPermType.AppointmentsModule,EnumPermType.ChartModule },Cases=x => {
				List<long> listPatNums=x.GetNums("SELECT DISTINCT PatNum FROM appointment WHERE AptStatus="+(int)ApptStatus.Scheduled+" ORDER BY PatNum DESC LIMIT "+COUNT);
				return listPatNums.Select(y => new ReadCase("PatNum "+y,() => Appointments.GetFutureSchedApts(y)) { Rules=GetRules<Appointment>(nameof(Appointment.AptDateTime)) })
					.Append(new ReadCase("several patients",() => Appointments.GetFutureSchedApts(listPatNums)) { Rules=GetRules<Appointment>(nameof(Appointment.AptDateTime)) });
			} };
			yield return new ReadTrial("The appointment of a planned one") { Covers=new[] { "Appointments.GetScheduledPlannedApt" },Operations=new[] { ApiRowTables.Get<Appointment>().List! },Rights=new[] { EnumPermType.AppointmentsModule,EnumPermType.ChartModule },
				//A user limited to clinics is not told of one in another clinic (the port note).
				Cases=x => x.GetNums("SELECT AptNum FROM appointment WHERE AptStatus="+(int)ApptStatus.Planned+(!x.User.ClinicIsRestricted ? "" : " AND NOT EXISTS(SELECT * FROM appointment a WHERE a.NextAptNum=appointment.AptNum AND a.ClinicNum NOT IN ("
					+string.Join(",",x.GetClinicNums().Append(0))+"))")+" ORDER BY EXISTS(SELECT * FROM appointment a WHERE a.NextAptNum=appointment.AptNum) DESC,AptNum DESC LIMIT "+COUNT)
					.Select(y => new ReadCase("AptNum "+y,() => Appointments.GetScheduledPlannedApt(y)) { Rules=GetRules<Appointment>("") }) };
			yield return new ReadTrial("Recalls of patients") { Covers=new[] { "Recalls.GetList","Recalls.GetMultRecalls" },Operations=new[] { ApiRowTables.Get<Recall>().List! },Rights=new[] { EnumPermType.AppointmentsModule,EnumPermType.FamilyModule },Cases=x => {
				List<long> listPatNums=x.GetNums("SELECT DISTINCT PatNum FROM recall ORDER BY PatNum DESC LIMIT "+COUNT);
				List<long> listRecallNums=x.GetNums("SELECT RecallNum FROM recall ORDER BY RecallNum DESC LIMIT "+COUNT);
				return listPatNums.Select(y => new ReadCase("PatNum "+y,() => Recalls.GetList(y)) { Rules=GetRules<Recall>("") })
					.Append(new ReadCase("several patients",() => Recalls.GetList(listPatNums)) { Rules=GetRules<Recall>("") })
					.Append(new ReadCase("several recalls",() => Recalls.GetMultRecalls(listRecallNums)) { Rules=GetRules<Recall>("") });
			} };
			//Needs a service from 01ddcee on (Parts=MessageFacts). Every field of a template that is not of the patient's own record, filled in either way.
			yield return new ReadTrial("E-mail template, what it says of a patient") { Operations=new[] { ApiOperations.GetPatient },
				Rights=new[] { EnumPermType.FamilyModule,EnumPermType.AppointmentsModule,EnumPermType.ChartModule,EnumPermType.AccountModule,EnumPermType.TPModule,EnumPermType.ImagingModule,EnumPermType.ManageModule,EnumPermType.ClaimView },
				Cases=x => x.GetNums("SELECT PatNum FROM patient WHERE PatNum IN (SELECT PatNum FROM ((SELECT PatNum FROM appointment WHERE AptStatus="+(int)ApptStatus.Scheduled+" AND AptDateTime>NOW() ORDER BY AptNum DESC LIMIT "+COUNT+") UNION (SELECT PatNum FROM recall ORDER BY RecallNum DESC LIMIT "+COUNT
					+") UNION (SELECT PatNum FROM creditcard ORDER BY CreditCardNum DESC LIMIT "+COUNT+") UNION (SELECT PatNum FROM refattach WHERE RefType="+(int)ReferralType.RefFrom+" ORDER BY RefAttachNum DESC LIMIT "+COUNT+")) somebody)")//who is there: nobody writes to a patient who is gone
					.Select(y => new ReadCase("PatNum "+y,() => FillTemplate(y,null),() => FillTemplate(y,OpenPmsDentalBusiness.Api.PatientsArea.MessageFactReads.Read(y)))) };
			yield return new ReadTrial("Monthly cards on file") { Covers=new[] { "CreditCards.GetMonthlyCardsOnFile" },Operations=new[] { ApiOperations.ListCreditCards },Rights=new[] { EnumPermType.AccountModule },
				Cases=x => x.GetNums("SELECT DISTINCT PatNum FROM creditcard ORDER BY PatNum DESC LIMIT "+COUNT).Select(y => new ReadCase("PatNum "+y,() => CreditCards.GetMonthlyCardsOnFile(y))) };
		}

		private static string FillTemplate(long patNum,MessageFacts? messageFacts) {
			OpenPmsDentalBusiness.Patient patient=Patients.GetPat(patNum);
			Appointment? appointmentNext=messageFacts!=null ? messageFacts.AppointmentNext : Appointments.GetFutureSchedApts(patNum).FirstOrDefault();
			string text=Patients.ReplacePatient("[MonthlyCardsOnFile]|[ReferredFromProvNameFL]|",patient,messageFacts:messageFacts)
				+Patients.ReplaceGuarantor("[GuarantorPatNum]|[GuarantorTitle]|[GuarantorNameF]|[GuarantorNameL]|[GuarantorMiddleInitial]|[GuarantorHmPhone]|[GuarantorWkPhone]|[GuarantorAddress]|[GuarantorAddress2]|[GuarantorCity]"
					+"|[GuarantorState]|[GuarantorZip]|",patient,messageFacts:messageFacts)
				+Family.ReplaceFamily("[FamilyList]|",patient,messageFacts:messageFacts)
				+Appointments.ReplaceAppointment("[ApptDate]|[ApptTime]|[ApptDayOfWeek]|[ProvName]|[ProvAbbr]|[ApptTimeAskedArrive]|[ApptProcsList]|",appointmentNext,messageFacts:messageFacts)
				+Recalls.ReplaceRecall("[DueDate]|",patient,messageFacts:messageFacts);
			foreach(string which in new[] { "Initial","MostRecent" }) {
				text+=Referrals.ReplaceRefProvider(string.Join("|",new[] { "ReferralNum","NameF","NameL","Phone","Address","Address2","City","State","Zip" }.Select(x => "[ReferredFromProv"+which+x+"]"))+"|",patient,messageFacts:messageFacts);
			}
			return text;
		}

		///<summary>columnsOrder: what the program's question sorts by; "" when it asks for no order.</summary>
		private static ReadRules GetRules<T>(string columnsOrder) where T:TableBase {
			ReadRules readRules=new ReadRules { ColumnsLeftOut=ApiRowTables.Get<T>().NotServed.Keys.ToList() };
			if(columnsOrder=="") {
				readRules.TablesWithoutOrder=new[] { ReadResult.NAME,ReadResult.NAME+"."+nameof(Recall.RecallInterval) };//an interval stands beside its row
			}
			else {
				readRules.OrderColumns[ReadResult.NAME]=columnsOrder;
			}
			return readRules;
		}
	}
}
