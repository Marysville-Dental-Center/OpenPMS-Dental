// The treatment plans area, Database Maintenance (docs/specs/api-treatment-plans.md, 5.1): each check that the area's service runs fixes the old rows of the start that it finds, and one it is given
// here. They come last in the area's list, because they put right what the other actions need wrong.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace ApiTrialTests.Actions {
	public static class TreatmentPlansMaintenanceActions {
		///<summary>A key that no table has.</summary>
		private const string GONE="6999998";

		public static readonly TrialAction[] Actions=new[] {
			Make(nameof(DatabaseMaintenances.TreatPlansInvalid),DatabaseMaintenances.TreatPlansInvalid,
				"INSERT INTO treatplan (PatNum,Heading,Note,Signature,TPStatus) VALUES ({patient},'A second active one','','',1)",
				"INSERT INTO treatplanattach (TreatPlanNum,ProcNum) VALUES ({treatplan},"+GONE+")",
				//The links that only the program left when an inactive plan was deleted (TP 6 and 7): they were judged there. Those of the start stay.
				"DELETE FROM treatplanattach WHERE TreatPlanNum NOT IN (SELECT TreatPlanNum FROM treatplan) "
				+"AND TreatPlanAttachNum NOT IN (SELECT KeyNum FROM openpms_trial_row WHERE TableName='treatplanattach')"),
			Make(nameof(DatabaseMaintenances.TreatPlanAttachDuplicateProc),DatabaseMaintenances.TreatPlanAttachDuplicateProc,
				"INSERT INTO treatplanattach (TreatPlanNum,ProcNum,Priority) SELECT TreatPlanNum,ProcNum,Priority FROM treatplanattach WHERE TreatPlanNum={treatplan}"),
			Make(nameof(DatabaseMaintenances.TreatPlanOrphanedProcTps),DatabaseMaintenances.TreatPlanOrphanedProcTps,
				"INSERT INTO proctp (TreatPlanNum,PatNum,ProcNumOrig,ProcCode,Descript,FeeAmt,PatAmt) VALUES ("+GONE+",{patient},{procedurelog},'D2740','Crown of a plan that is gone',1200,600)"),
			new TrialAction("Database Maintenance makes the missing active plans",x => {
				TreatmentPlansActions.ArrangeActive(x);
				DataCore.NonQ("DELETE FROM treatplanattach WHERE TreatPlanNum="+POut.Long(x.Keys["treatplan"]));
				DataCore.NonQ("DELETE FROM treatplan WHERE TreatPlanNum="+POut.Long(x.Keys["treatplan"]));
			},x => {
				List<Procedure> listProcedures=DatabaseMaintenances.GetProcsNoActiveTp();
				x.Say("Patients without an active plan",listProcedures.Select(y => y.PatNum).Distinct().Count());
				x.Say("The window's text",DatabaseMaintenances.CreateMissingActiveTPs(listProcedures));
			}) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
		};

		///<summary>arrayCommands: what makes the wrong rows; {patient} is the key of that name.</summary>
		private static TrialAction Make(string check,Func<bool,DbmMode,string> func,params string[] arrayCommands) {
			return new TrialAction("Database Maintenance fixes "+check,x => {
				TreatmentPlansActions.ArrangeActive(x);
				foreach(string command in arrayCommands) {
					DataCore.NonQ(x.Keys.Aggregate(command,(y,key) => y.Replace("{"+key.Key+"}",POut.Long(key.Value))));
				}
			},x => {
				x.Say("The window's text",func(true,DbmMode.Fix));
				DatabaseMaintenances.UpdateDateLastRun(check);//as the window does
			}) { User=TrialUser.Administrator,Permission=EnumPermType.Setup };
		}
	}
}
