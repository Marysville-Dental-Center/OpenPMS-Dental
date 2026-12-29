// READS-CLINICAL (docs/port-notes/READS-CLINICAL.md, section 4): the radiology orders that wait for a provider's approval, for the window Radiology Orders: from the database in three questions, or listRadiologyOrders.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using DbAppointment=OpenPmsDentalBusiness.Appointment;
using DbProcedure=OpenPmsDentalBusiness.Procedure;

namespace OpenPmsDentalBusiness.Api.Clinical {
	///<summary>One order as the window shows it.</summary>
	public sealed class RadiologyOrderRow {
		///<summary>Through the API with its number, patient, code and appointment, and nothing else.</summary>
		public DbProcedure Procedure { get; }
		public System.DateTime AptDateTime { get; }
		public string PatientName { get; }

		public RadiologyOrderRow(DbProcedure procedure,System.DateTime aptDateTime,string patientName) {
			Procedure=procedure;
			AptDateTime=aptDateTime;
			PatientName=patientName;
		}
	}

	public static class RadiologyOrderList {
		///<summary>By the time of the appointment. provNum: the provider of the user who is signed in; the API goes by the user itself. Those whose appointment or patient is gone are left out.</summary>
		public static List<RadiologyOrderRow> Get(long provNum) {
			if(provNum==0) {
				return new List<RadiologyOrderRow>();
			}
			if(ApiRouting.IsReadRouted(ApiArea.Clinical)) {
				return ClinicalCalls.GetSession().Send<RadiologyOrders>(new ApiCall(ApiOperations.ListRadiologyOrders)).Value!.Items
					.Select(x => new RadiologyOrderRow(new DbProcedure { ProcNum=x.ProcNum,PatNum=x.PatNum,CodeNum=x.CodeNum,AptNum=x.AptNum },PracticeClock.FromApi(x.AptDateTime),
						Patients.GetNameLF(x.LName,x.FName,x.Preferred,x.MiddleI))).ToList();
			}
			List<DbProcedure> listProcedures=Procedures.GetProcsNonCpoeAttachedToApptsForProv(provNum);
			List<DbAppointment> listAppointments=Appointments.GetMultApts(listProcedures.Select(x => x.AptNum).Distinct().ToList());
			List<Patient> listPatients=Patients.GetLimForPats(listProcedures.Select(x => x.PatNum).Distinct().ToList());
			List<RadiologyOrderRow> listRadiologyOrderRows=new List<RadiologyOrderRow>();
			foreach(DbProcedure procedure in listProcedures) {
				DbAppointment? appointment=listAppointments.Find(x => x.AptNum==procedure.AptNum);
				Patient? patient=listPatients.Find(x => x.PatNum==procedure.PatNum);
				if(appointment!=null && patient!=null) {
					listRadiologyOrderRows.Add(new RadiologyOrderRow(procedure,appointment.AptDateTime,patient.GetNameLF()));
				}
			}
			return listRadiologyOrderRows;
		}
	}
}
