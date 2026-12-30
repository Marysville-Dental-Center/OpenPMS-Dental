// READS-CHART (docs/port-notes/READS-CHART.md, 1.4): what a row of the Chart's planned appointments is made of, read from the database; ChartModules.MakePlannedApt makes the grid's rows of it, and the
// same rows of an answer of the OpenPMS API. The queries are Open Dental's code, moved here from ChartModules.GetPlannedApt, and keep its license, the GNU General Public License, version 2 or later
// (NOTICE); the rest is licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System.Collections.Generic;
using System.Data;
using System.Linq;
using CodeBase;
using DataConnectionBase;

namespace OpenPmsDentalBusiness {
	public sealed class PlannedAptRaw {
		public long AptNum;
		public string Pattern="";
		public string Note="";
		public string ProcDescript="";
		///<summary>Number, status and time of the appointment made from it; with several, of the one with the lowest status. Null when there is none.</summary>
		public Appointment AppointmentLinked;
		///<summary>With their number and status.</summary>
		public List<Procedure> ListProcedures=new List<Procedure>();

		///<summary>In their order. Places with a gap are repaired in the database, unless appointments are saved through the OpenPMS API.</summary>
		public static List<PlannedAptRaw> FromDatabase(long patNum) {
			Meth.NoCheckMiddleTierRole();
			DataConnection dcon=new DataConnection();
			string command="SELECT AptNum,ItemOrderPlanned,Pattern,Note,ProcDescript FROM appointment "
				+"WHERE AptStatus="+POut.Int((int)ApptStatus.Planned)+" AND PatNum="+POut.Long(patNum)+" "
				+"ORDER BY ItemOrderPlanned,AptNum";
			DataTable tablePlanned=dcon.GetTable(command);
			command="SELECT * FROM appointment WHERE PatNum="+POut.Long(patNum)+" AND NextAptNum!=0 ORDER BY AptStatus,AptNum";
			List<Appointment> listAppointmentsLinked=Crud.AppointmentCrud.TableToList(dcon.GetTable(command));
			List<Procedure> listProcedures=Procedures.GetProcsMultApts(tablePlanned.Select().Select(x => PIn.Long(x["AptNum"].ToString())).ToList());
			List<PlannedAptRaw> listPlannedAptRaws=new List<PlannedAptRaw>();
			foreach(DataRow row in tablePlanned.Rows) {
				PlannedAptRaw plannedAptRaw=new PlannedAptRaw { AptNum=PIn.Long(row["AptNum"].ToString()),Pattern=row["Pattern"].ToString(),Note=row["Note"].ToString(),
					ProcDescript=row["ProcDescript"].ToString() };
				plannedAptRaw.AppointmentLinked=listAppointmentsLinked.Find(x => x.NextAptNum==plannedAptRaw.AptNum);
				plannedAptRaw.ListProcedures=Procedures.GetProcsOneApt(plannedAptRaw.AptNum,listProcedures,true);
				listPlannedAptRaws.Add(plannedAptRaw);
				//repair any item orders here rather than in dbmaint. It's really fast.
				if(listPlannedAptRaws.Count.ToString()!=row["ItemOrderPlanned"].ToString() && !Api.AppointmentsArea.AppointmentCalls.IsOn()) {//MA-ROUTE-APPT: a read writes nothing
					command="UPDATE appointment SET ItemOrderPlanned="+POut.Long(listPlannedAptRaws.Count)+" WHERE AptNum="+POut.Long(plannedAptRaw.AptNum);
					dcon.NonQ(command);
				}
			}
			return listPlannedAptRaws;
		}
	}
}
