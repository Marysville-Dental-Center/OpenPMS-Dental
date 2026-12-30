// READS-EHR, part 2 (docs/port-notes/READS-EHR.md): the list of a patient's lab orders from listEhrLabs, which says of each how many results it has: one question in place of one for the list and one for each row. Off in this
// build (ApiRouting.AreasReadInThisBuild).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using DbEhrLab=OpenPmsDentalBusiness.EhrLab;
using DbEhrLabNote=OpenPmsDentalBusiness.EhrLabNote;
using DbEhrLabResult=OpenPmsDentalBusiness.EhrLabResult;

namespace OpenPmsDentalBusiness.Api.Clinical {
	///<summary>One row of Lab Orders, whichever way it was read.</summary>
	public sealed class EhrLabShown {
		///<summary>Without its results and other rows: who opens it reads it whole (LabSaves.GetWhole).</summary>
		public DbEhrLab EhrLab { get; }
		public int CountResults { get; }

		public EhrLabShown(DbEhrLab ehrLab,int countResults) {
			EhrLab=ehrLab;
			CountResults=countResults;
		}
	}

	///<summary>The answers throw ApiException (invalid_answer) when they cannot be used.</summary>
	public static class EhrLabReads {
		///<summary>Whether this build reads the lab orders through the API, answered without the API. They belong to the chart's clinical records, as their saves do.</summary>
		public static bool IsOn() {
			return ApiRouting.IsReadInThisBuild(ApiArea.Clinical);
		}

		///<summary>The patient's orders, from whichever this build reads. It waits for the answer: a patient has few, and no list window can follow a list of one table's rows, of which the service doesn't say how new it is.
		///Throws ApiException.</summary>
		public static List<EhrLabShown> Read(long patNum) {
			if(!IsOn()) {
				return EhrLabs.GetAllForPat(patNum).Select(x => new EhrLabShown(x,x.ListEhrLabResults.Count)).ToList();
			}
			const int COUNT_PAGE=1000;
			List<EhrLabShown> listEhrLabsShown=new List<EhrLabShown>();
			JsonObject jsonObject;
			do {
				jsonObject=ClinicalCalls.Read<JsonObject>(ApiOperations.ListEhrLabs,null,("PatNum",patNum.ToString(CultureInfo.InvariantCulture)),("Limit",COUNT_PAGE.ToString(CultureInfo.InvariantCulture)),
					("Offset",listEhrLabsShown.Count.ToString(CultureInfo.InvariantCulture))).Value!;
				listEhrLabsShown.AddRange(ReadOrders(jsonObject));
			} while(jsonObject["Next"]!=null && listEhrLabsShown.Count%COUNT_PAGE==0);
			return listEhrLabsShown.OrderBy(x => x.EhrLab.EhrLabNum).ToList();
		}

		public static List<EhrLabShown> ReadOrders(JsonObject jsonObject) {
			JsonArray jsonArray=jsonObject["Items"] as JsonArray??throw MakeInvalid("Items");
			return jsonArray.Select(x => {
				JsonObject jsonObjectRow=x as JsonObject??throw MakeInvalid("Items");
				int count=jsonObjectRow[nameof(ApiEhrLab.ResultCount)] is JsonValue jsonValue && jsonValue.TryGetValue(out int number) && number>=0 ? number : throw MakeInvalid(nameof(ApiEhrLab.ResultCount));
				return new EhrLabShown(ClinicalCalls.ToRow<DbEhrLab>(jsonObjectRow,ApiOperations.ListEhrLabs),count);
			}).ToList();
		}

		///<summary>What belongs to an order that was read as a row of a list. An order that a window opens is read whole (LabSaves.GetWhole) and never asks for this.</summary>
		internal static List<T> ReadChildren<T>(long ehrLabNum,Func<DbEhrLab,List<T>> funcGet) {
			return ehrLabNum<=0 ? new List<T>() : funcGet(LabSaves.GetWhole(ehrLabNum,out _));
		}

		internal static List<DbEhrLabNote> ReadNotesOfResult(long ehrLabResultNum) {
			DbEhrLabResult? ehrLabResult=ApiRows.Get<DbEhrLabResult>(ehrLabResultNum);
			return ehrLabResult==null ? new List<DbEhrLabNote>()
				: ReadChildren(ehrLabResult.EhrLabNum,x => x.ListEhrLabResults.Find(y => y.EhrLabResultNum==ehrLabResultNum)?.ListEhrLabResultNotes??new List<DbEhrLabNote>());
		}

		internal static ApiException MakeWithoutChildren(string what) => ApiRowValues.MakeInvalidAnswer(ApiOperations.GetEhrLabWhole.OperationId,what+" without its rows");

		private static ApiException MakeInvalid(string what) => ApiRowValues.MakeInvalidAnswer(ApiOperations.ListEhrLabs.OperationId,what);
	}
}
