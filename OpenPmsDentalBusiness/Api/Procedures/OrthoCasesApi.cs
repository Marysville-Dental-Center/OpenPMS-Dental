// MA-ROUTE-PROC (docs/specs/api-procedures.md, 3.13): orthodontic cases through the OpenPMS API, each window's save one call: a case with its schedule and its links
// (saveOrthoCase), made active (activateOrthoCase), or deleted (deleteOrthoCase). As in the program, no estimate is computed by any of them.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.Procs {
	///<summary>What Edit Ortho Case saves beside the case's own row.</summary>
	public sealed class OrthoCaseSave {
		public double BandingAmount { get; set; }
		public double AllVisitsAmount { get; set; }
		public double VisitAmount { get; set; }
		public double DebondAmount { get; set; }
		///<summary>0 for a transfer.</summary>
		public long BandingProcNum { get; set; }
		public List<long> DetachedProcNums { get; set; }=new List<long>();
		///<summary>The payment plan made for a case that had none, 0 for none.</summary>
		public long PayPlanNum { get; set; }
		public bool IsClosed { get; set; }
	}

	public static class OrthoCasesApi {
		///<summary>Saves the case as the window has it. orthoCaseOld: as the window opened with it, null for a new case, whose number is put into orthoCase.
		///Throws ApiPreconditionFailedException when someone else changed the case since.</summary>
		///<param name="rowETag">Of the case as the window read it through the API (OrthoCaseEditData.RowETag); "" to read it again and compare.</param>
		///<param name="saved">What the save's key is kept with after a lost answer; null for orthoCase.</param>
		public static void Save(OrthoCase orthoCase,OrthoCase? orthoCaseOld,OrthoCaseSave orthoCaseSave,string rowETag="",object? saved=null) {
			SaveOrthoCaseRequest saveOrthoCaseRequest=new SaveOrthoCaseRequest {
				PatNum=orthoCase.PatNum,
				OrthoCaseNum=orthoCaseOld==null ? (long?)null : orthoCase.OrthoCaseNum,
				Fee=ToMoney(orthoCase.Fee),
				FeeInsPrimary=ToMoney(orthoCase.FeeInsPrimary),
				FeeInsSecondary=ToMoney(orthoCase.FeeInsSecondary),
				FeePat=ToMoney(orthoCase.FeePat),
				BandingDate=DateOnly.FromDateTime(orthoCase.BandingDate),
				DebondDateExpected=DateOnly.FromDateTime(orthoCase.DebondDateExpected),
				IsTransfer=orthoCase.IsTransfer,
				BandingAmount=ToMoney(orthoCaseSave.BandingAmount),
				AllVisitsAmount=ToMoney(orthoCaseSave.AllVisitsAmount),
				VisitAmount=ToMoney(orthoCaseSave.VisitAmount),
				DebondAmount=ToMoney(orthoCaseSave.DebondAmount),
				BandingProcNum=orthoCaseSave.BandingProcNum==0 ? (long?)null : orthoCaseSave.BandingProcNum,
				DetachedProcNums=orthoCaseSave.DetachedProcNums.Count==0 ? null : orthoCaseSave.DetachedProcNums,
				PayPlanNum=orthoCaseSave.PayPlanNum==0 ? (long?)null : orthoCaseSave.PayPlanNum,
				IsClosed=orthoCaseSave.IsClosed ? true : (bool?)null,
			};
			ApiOrthoCase apiOrthoCase=ProcedureCalls.Save<ApiOrthoCase>(saved??orthoCase,ApiOperations.SaveOrthoCase,ProcedureCalls.ToBody(saveOrthoCaseRequest),
				funcReadETag:orthoCaseOld==null ? (Func<string>?)null : () => rowETag!="" ? rowETag : ReadETag(orthoCaseOld),isCreating:orthoCaseOld==null).Value!;
			TakeStored(orthoCase,apiOrthoCase);
		}

		///<summary>Makes the case the patient's active one; the others, with their schedules and links, are not any more. Returns what the user is told.</summary>
		public static List<string> Activate(OrthoCase orthoCase) {
			OrthoCaseActivated orthoCaseActivated=ProcedureCalls.Save<OrthoCaseActivated>(orthoCase,ApiOperations.ActivateOrthoCase,null,
				pathValues:ProcedureCalls.Path("OrthoCaseNum",orthoCase.OrthoCaseNum)).Value!;
			TakeStored(orthoCase,orthoCaseActivated.OrthoCase);
			return orthoCaseActivated.Warnings;
		}

		///<summary>Deletes the case with its schedule and its links. rowETag: as with Save; "" to delete it as it is now.</summary>
		public static void Delete(long orthoCaseNum,string rowETag="") {
			ProcedureCalls.Save<ApiEmpty>(new object(),ApiOperations.DeleteOrthoCase,null,null,ProcedureCalls.Path("OrthoCaseNum",orthoCaseNum),
				() => rowETag!="" ? rowETag : Read(orthoCaseNum).ETag);
		}

		private static ApiResponse<ApiOrthoCase> Read(long orthoCaseNum) {
			ApiResponse<ApiOrthoCase> apiResponse=ProcedureCalls.Send<ApiOrthoCase>(new ApiCall(ApiOperations.GetOrthoCase) {
				PathValues=ProcedureCalls.Path("OrthoCaseNum",orthoCaseNum) });
			return apiResponse.ETag!="" ? apiResponse : throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetOrthoCase.OperationId,"its ETag");
		}

		private static string ReadETag(OrthoCase orthoCaseOld) {
			ApiResponse<ApiOrthoCase> apiResponse=Read(orthoCaseOld.OrthoCaseNum);
			ApiOrthoCase apiOrthoCase=apiResponse.Value!;
			//The debond's date is its procedure's, and the case ends with it: the API's, no change of a person's.
			if((apiOrthoCase.Fee??0)!=ToMoney(orthoCaseOld.Fee) || (apiOrthoCase.FeeInsPrimary??0)!=ToMoney(orthoCaseOld.FeeInsPrimary)
				|| (apiOrthoCase.FeeInsSecondary??0)!=ToMoney(orthoCaseOld.FeeInsSecondary) || (apiOrthoCase.FeePat??0)!=ToMoney(orthoCaseOld.FeePat)
				|| ToDate(apiOrthoCase.BandingDate)!=ToDate(orthoCaseOld.BandingDate) || ToDate(apiOrthoCase.DebondDateExpected)!=ToDate(orthoCaseOld.DebondDateExpected)
				|| (apiOrthoCase.IsTransfer??false)!=orthoCaseOld.IsTransfer || (apiOrthoCase.IsActive??false)!=orthoCaseOld.IsActive)
			{
				throw SetupListCalls.MakeChangedElsewhere(ApiOperations.SaveOrthoCase,"ortho case");
			}
			return apiResponse.ETag;
		}

		private static void TakeStored(OrthoCase orthoCase,ApiOrthoCase apiOrthoCase) {
			orthoCase.OrthoCaseNum=apiOrthoCase.OrthoCaseNum??orthoCase.OrthoCaseNum;
			orthoCase.IsActive=apiOrthoCase.IsActive??orthoCase.IsActive;
			orthoCase.BandingDate=ToDate(apiOrthoCase.BandingDate);
			orthoCase.DebondDate=ToDate(apiOrthoCase.DebondDate);
			orthoCase.DebondDateExpected=ToDate(apiOrthoCase.DebondDateExpected);
		}

		///<summary>To cents, as the API rounds.</summary>
		private static decimal ToMoney(double money) {
			return Math.Round((decimal)money,2,MidpointRounding.AwayFromZero);
		}

		private static DateTime ToDate(DateOnly? dateOnly) {
			return dateOnly?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue;
		}

		private static DateTime ToDate(DateTime date) {
			return date.Year<1880 ? DateTime.MinValue : date.Date;
		}
	}
}
