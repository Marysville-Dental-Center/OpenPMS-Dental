// MA-ROUTE-APPT (docs/specs/api-appointments.md, 4.1; docs/port-notes/MA-ROUTE-PROC.md): what Edit Appointment does with procedures at once, while it is open: the
// quick procedures and those of the appointment's type are added, the selected ones are deleted. They are attached and detached by the appointment's save.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Procs;

namespace OpenPmsDentalBusiness.Api.AppointmentsArea {
	public static class AppointmentProcedures {
		///<summary>Adds planned procedures, on no appointment yet: the window selects them, and its save attaches them. Their numbers and columns are put into them. No
		///auto code is suggested, as the program suggests none here. dateAppt: the first visit of a patient who has none is on that day; the year 1 for an appointment that
		///dates none. arrayColumnsTyped: ProcedureSaves.GetColumnsTyped, null for every column. funcAskAgain: asked whether it is the same click as one that got no answer; null: nobody is, and it is
		///another one.</summary>
		public static void Add(long patNum,List<Procedure> listProcedures,DateTime dateAppt,string[]? arrayColumnsTyped=null,Func<ApiQuestion,string?>? funcAskAgain=null) {
			ProcedureSaves.Add(patNum,listProcedures,null,null,ProcedureSources.Appointment,null,dateAppt,arrayColumnsTyped:arrayColumnsTyped,funcAskAgain:funcAskAgain);
		}

		///<summary>Edit Appointment's Remove. Planned appointments that would be left empty go too, when the user says so. Those that may not be deleted are skipped, with
		///the reason. aptNum: the appointment being edited, 0 for one of which nothing is stored yet: the procedures are then deleted as the Chart deletes them.
		///answers: the questions the window asked itself. dictETagsShown: the ETags that the window's own answer has (READS-APPT); these procedures are not read once more, unless one is
		///no longer as shown.</summary>
		public static ProceduresDeleted Delete(List<Procedure> listProcedures,long aptNum,IReadOnlyDictionary<string,string> answers,Func<ApiQuestion,string?>? funcAsk,
			IReadOnlyDictionary<long,string>? dictETagsShown=null)
		{
			if(aptNum==0) {
				return ProcedureSaves.DeleteMany(listProcedures,"Chart",dictETagsShown);
			}
			ProceduresDeleted proceduresDeleted=ProcedureSaves.WithETagsShown(listProcedures,dictETagsShown,dictETags => {
				JsonObject body=new JsonObject { ["ProcNums"]=AppointmentCalls.ToArray(listProcedures.Select(x => x.ProcNum)),["Source"]="Appointment",["AptNum"]=aptNum };
				if(answers.Count>0) {
					body["Answers"]=AppointmentCalls.ToAnswers(answers);
				}
				return ProcedureSaves.SaveMany<ProceduresDeleted>(listProcedures,ApiOperations.DeleteProcedures,body,funcAsk,dictETagsShown:dictETags).Value!;
			});
			ProcedureSaves.RefreshMultiVisits();
			return proceduresDeleted;
		}
	}
}
