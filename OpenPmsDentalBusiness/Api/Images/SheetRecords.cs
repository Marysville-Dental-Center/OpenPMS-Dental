// READS-FORMS (docs/port-notes/READS-FORMS.md, section 8): what somebody can choose from before a sheet is filled: the patient's procedures for its grids, and their appointments, of which its texts name one.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.SetupLists;
using DbProcedure=OpenPmsDentalBusiness.Procedure;
using DbProcedureCode=OpenPmsDentalBusiness.ProcedureCode;

namespace OpenPmsDentalBusiness.Api.ImagesArea {
	///<summary>A procedure as the list to choose from shows it.</summary>
	public sealed class ProcedureForSheet {
		///<summary>Of the API's answer it has only what the list shows, with its number.</summary>
		public DbProcedure Procedure_ { get; }
		public string Description { get; }
		public string ProcCode { get; }
		///<summary>As its status is shown, "In Process" too.</summary>
		public string Status { get; }
		public string Surf { get; }

		public ProcedureForSheet(DbProcedure procedure,string description,string procCode,string status,string surf) {
			Procedure_=procedure;
			Description=description;
			ProcCode=procCode;
			Status=status;
			Surf=surf;
		}
	}

	///<summary>They wait for the answer and throw ApiException. From the database they never do.</summary>
	public static class SheetRecords {
		public static bool IsOn => ImageFiles.IsOn;

		///<summary>All of the patient but the deleted ones, by date.</summary>
		public static List<ProcedureForSheet> GetProcedures(long patNum) {
			if(!IsOn) {
				return Procedures.GetPatientData(patNum).Select(x => {
					DbProcedureCode procedureCode=ProcedureCodes.GetProcCode(x.CodeNum);
					return new ProcedureForSheet(x,procedureCode.LaymanTerm=="" ? procedureCode.Descript : procedureCode.LaymanTerm,procedureCode.ProcCode,
						ProcMultiVisits.IsProcInProcess(x.ProcNum) ? Lans.g("enumProcStat",ProcStatExt.InProcess) : x.ProcStatus.ToString(),
						ProcLingualClassVs.SurfToDisplay(x));//LINGUAL-V: L5 and B5
				}).ToList();
			}
			return (Read(patNum,"Procedures").Procedures??throw Rows.ApiRowValues.MakeInvalidAnswer(ApiOperations.GetRecordsForSheet.OperationId,"Procedures")).Select(x => {
				DbProcedure procedure=new DbProcedure { ProcNum=x.ProcNum,PatNum=patNum,CodeNum=x.CodeNum,ProcDate=x.ProcDate?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue,ToothNum=x.ToothNum,Surf=x.Surf,
					ProcFee=(double)x.ProcFee };
				return new ProcedureForSheet(procedure,x.Description,x.ProcCode,x.IsInProcess ? Lans.g("enumProcStat",ProcStatExt.InProcess) : x.ProcStatus=="None" ? "0" : x.ProcStatus,
					ProcLingualClassVs.SurfToDisplay(procedure,x.IsLingualClassV));
			}).ToList();
		}

		///<summary>The patient's appointments: with one there is nothing to choose.</summary>
		public static List<long> GetAptNums(long patNum) {
			if(!IsOn) {
				return Appointments.GetForPat(patNum).Select(x => x.AptNum).ToList();
			}
			return (Read(patNum,"Appointments").Appointments??throw Rows.ApiRowValues.MakeInvalidAnswer(ApiOperations.GetRecordsForSheet.OperationId,"Appointments")).Select(x => x.AptNum).ToList();
		}

		private static RecordsForSheet Read(long patNum,string part) {
			return SetupListCalls.Send<RecordsForSheet>(new ApiCall(ApiOperations.GetRecordsForSheet) { PathValues=SetupListCalls.Path("PatNum",patNum),
				Query=new[] { new KeyValuePair<string,string>("Parts",part) } }).Value!;
		}
	}
}
