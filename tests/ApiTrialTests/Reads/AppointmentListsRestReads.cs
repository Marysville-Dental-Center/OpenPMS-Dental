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
			yield return new ReadTrial("Appointments to come") { Covers=new[] { "Appointments.GetFutureSchedApts" },Operations=new[] { ApiRowTables.Get<Appointment>().List! },Rights=new[] { EnumPermType.AppointmentsModule },Cases=x => {
				List<long> listPatNums=x.GetNums("SELECT DISTINCT PatNum FROM appointment WHERE AptStatus="+(int)ApptStatus.Scheduled+" ORDER BY PatNum DESC LIMIT "+COUNT);
				return listPatNums.Select(y => new ReadCase("PatNum "+y,() => Appointments.GetFutureSchedApts(y)) { Rules=GetRules<Appointment>(nameof(Appointment.AptDateTime)) })
					.Append(new ReadCase("several patients",() => Appointments.GetFutureSchedApts(listPatNums)) { Rules=GetRules<Appointment>(nameof(Appointment.AptDateTime)) });
			} };
			yield return new ReadTrial("The appointment of a planned one") { Covers=new[] { "Appointments.GetScheduledPlannedApt" },Operations=new[] { ApiRowTables.Get<Appointment>().List! },Rights=new[] { EnumPermType.AppointmentsModule },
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
			yield return new ReadTrial("Monthly cards on file") { Covers=new[] { "CreditCards.GetMonthlyCardsOnFile" },Operations=new[] { ApiOperations.ListCreditCards },Rights=new[] { EnumPermType.AccountModule },
				Cases=x => x.GetNums("SELECT DISTINCT PatNum FROM creditcard ORDER BY PatNum DESC LIMIT "+COUNT).Select(y => new ReadCase("PatNum "+y,() => CreditCards.GetMonthlyCardsOnFile(y))) };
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
