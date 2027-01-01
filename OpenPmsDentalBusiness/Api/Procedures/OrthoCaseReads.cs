// READS-ORTHO, part 2 (docs/port-notes/READS-ORTHO.md): what Edit Ortho Case shows of a stored case, from one answer (getOrthoCaseEdit) in place of up to ten questions to the database: the case, its schedule, its
// procedures by the way they are attached, and the number of its payment plan. By the switch of the area (ApiRouting.AreasReadInThisBuild).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using DbProcedure=OpenPmsDentalBusiness.Procedure;

namespace OpenPmsDentalBusiness.Api.Procs {
	///<summary>A procedure of the case with its attachment.</summary>
	public sealed class OrthoCaseProcedure {
		public OrthoProcLink Link { get; }
		///<summary>Not whole, and never saved by Update: number, code, date, status, appointment, and as ProcFee its fee times its units, with one unit.</summary>
		public DbProcedure Procedure { get; }

		internal OrthoCaseProcedure(OrthoProcLink link,DbProcedure procedure) {
			Link=link;
			Procedure=procedure;
		}
	}

	///<summary>What the window shows of a stored case.</summary>
	public sealed class OrthoCaseEditData {
		public OrthoCase OrthoCase { get; }
		///<summary>For If-Match with the save and the delete, without reading the case again.</summary>
		public string RowETag { get; }
		public OrthoSchedule OrthoSchedule { get; }
		public IReadOnlyList<OrthoCaseProcedure> Procedures { get; }
		///<summary>0: none is linked. The plan itself may be gone.</summary>
		public long PayPlanNum { get; }
		public bool HasSecondaryInsurance { get; }

		internal OrthoCaseEditData(OrthoCase orthoCase,string rowETag,OrthoSchedule orthoSchedule,IReadOnlyList<OrthoCaseProcedure> listProcedures,long payPlanNum,bool hasSecondaryInsurance) {
			OrthoCase=orthoCase;
			RowETag=rowETag;
			OrthoSchedule=orthoSchedule;
			Procedures=listProcedures;
			PayPlanNum=payPlanNum;
			HasSecondaryInsurance=hasSecondaryInsurance;
		}

		///<summary>Null: none is attached this way, or the procedure is gone.</summary>
		public OrthoCaseProcedure? GetFirst(OrthoProcType orthoProcType) {
			return Procedures.FirstOrDefault(x => x.Link.ProcLinkType==orthoProcType);
		}
	}

	public static class OrthoCaseReads {
		///<summary>Whether this build reads the window through the API, answered without the API. It belongs to the procedures, as its saves do.</summary>
		public static bool IsOn() {
			return ApiRouting.IsReadInThisBuild(ApiArea.Procedures);
		}

		///<summary>Null when the case is gone. It waits for the answer. Throws ApiException.</summary>
		public static OrthoCaseEditData? Get(long orthoCaseNum) {
			try {
				return Read(ProcedureCalls.Send<JsonObject>(new ApiCall(ApiOperations.GetOrthoCaseEdit) { PathValues=ProcedureCalls.Path("OrthoCaseNum",orthoCaseNum) }).Value!);
			}
			catch(ApiException ex) when(ex.Status==404) {
				return null;
			}
		}

		///<summary>Throws ApiException (invalid_answer) when it cannot be used.</summary>
		public static OrthoCaseEditData Read(JsonObject jsonObject) {
			OrthoCaseEditWindow orthoCaseEditWindow;
			try {
				orthoCaseEditWindow=jsonObject.Deserialize<OrthoCaseEditWindow>(ApiJson.Options)??throw new JsonException();
			}
			catch(Exception ex) when(ex is JsonException || ex is InvalidOperationException || ex is FormatException) {
				throw MakeInvalid("OrthoCase");//the reason could quote a value
			}
			ApiOrthoCase apiOrthoCase=orthoCaseEditWindow.OrthoCase;
			if((apiOrthoCase.OrthoCaseNum??0)==0 || orthoCaseEditWindow.RowETag=="") {
				throw MakeInvalid("OrthoCase");
			}
			OrthoCase orthoCase=new OrthoCase { OrthoCaseNum=apiOrthoCase.OrthoCaseNum!.Value,PatNum=apiOrthoCase.PatNum??orthoCaseEditWindow.PatNum,ProvNum=apiOrthoCase.ProvNum??0,ClinicNum=apiOrthoCase.ClinicNum??0,
				Fee=(double)(apiOrthoCase.Fee??0),FeeInsPrimary=(double)(apiOrthoCase.FeeInsPrimary??0),FeeInsSecondary=(double)(apiOrthoCase.FeeInsSecondary??0),FeePat=(double)(apiOrthoCase.FeePat??0),
				BandingDate=ToDate(apiOrthoCase.BandingDate),DebondDate=ToDate(apiOrthoCase.DebondDate),DebondDateExpected=ToDate(apiOrthoCase.DebondDateExpected),IsTransfer=apiOrthoCase.IsTransfer??false,
				OrthoType=apiOrthoCase.OrthoType??0,IsActive=apiOrthoCase.IsActive??false,SecUserNumEntry=apiOrthoCase.SecUserNumEntry??0 };
			ApiOrthoSchedule? apiOrthoSchedule=orthoCaseEditWindow.Schedule;
			OrthoSchedule orthoSchedule=apiOrthoSchedule==null ? new OrthoSchedule() : new OrthoSchedule { OrthoScheduleNum=apiOrthoSchedule.OrthoScheduleNum??0,
				BandingAmount=(double)(apiOrthoSchedule.BandingAmount??0),VisitAmount=(double)(apiOrthoSchedule.VisitAmount??0),DebondAmount=(double)(apiOrthoSchedule.DebondAmount??0),
				BandingDateOverride=ToDate(apiOrthoSchedule.BandingDateOverride),DebondDateOverride=ToDate(apiOrthoSchedule.DebondDateOverride),IsActive=apiOrthoSchedule.IsActive??false };
			List<OrthoCaseProcedure> listProcedures=new List<OrthoCaseProcedure>();
			foreach(OrthoCaseEditWindowProceduresItem item in orthoCaseEditWindow.Procedures) {
				if(!Enum.TryParse(item.ProcLinkType,out OrthoProcType orthoProcType) || !Enum.TryParse(item.ProcStatus,out ProcStat procStat)) {
					throw MakeInvalid("Procedures");
				}
				listProcedures.Add(new OrthoCaseProcedure(
					new OrthoProcLink { OrthoProcLinkNum=item.OrthoProcLinkNum,OrthoCaseNum=orthoCase.OrthoCaseNum,ProcNum=item.ProcNum,ProcLinkType=orthoProcType },
					new DbProcedure { ProcNum=item.ProcNum,PatNum=orthoCase.PatNum,CodeNum=item.CodeNum,ProcDate=ToDate(item.ProcDate),ProcStatus=procStat,AptNum=item.AptNum??0,ProcFee=(double)item.Fee,UnitQty=1 }));
			}
			return new OrthoCaseEditData(orthoCase,orthoCaseEditWindow.RowETag,orthoSchedule,listProcedures,orthoCaseEditWindow.PayPlanNum??0,orthoCaseEditWindow.HasSecondaryInsurance);
		}

		private static ApiException MakeInvalid(string what) => ApiRowValues.MakeInvalidAnswer(ApiOperations.GetOrthoCaseEdit.OperationId,what);

		private static DateTime ToDate(DateOnly? date) => date?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue;
	}
}
