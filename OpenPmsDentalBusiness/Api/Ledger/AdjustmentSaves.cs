// MA-ROUTE-LEDGER (docs/specs/api-ledger.md, 4.10 to 4.13): adjustments through the OpenPMS API: one added, changed or deleted, several at once, and the sales tax of procedures. The API
// checks, writes the adjustment, the splits' provider, the line that keeps one from the collection agency and the security log, and works out the family's aging.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.Ledger {
	public static class AdjustmentSaves {
		///<summary>What a refusal calls what someone else changed.</summary>
		public const string What="adjustment";
		//The questions the program's windows ask before they save; the answer goes with the request, so nobody is asked twice.
		public const string CodeOverpaidProcedure="overpaid_procedure";
		public const string CodeOverpaidProcedures="overpaid_procedures";
		public const string CodeCollectionsExcluded="collections_excluded";
		public const string CodeCollectionsSynched="collections_synched";
		public const string CodeSplitProviderChanged="split_provider_changed";

		///<summary>Add Adjustment's Save. percentOfFee: the percentage staff typed, for the log line, null for an amount. isFromCollections: from a payment received through the collection agency.
		///listAnswered: the questions the window has asked and that were answered with Yes. The adjustment gets its number and what is stored.</summary>
		public static void Create(Adjustment adjustment,decimal? percentOfFee,bool isFromCollections,IEnumerable<string> listAnswered,Func<ApiQuestion,string?>? funcAsk) {
			JsonObject body=ToCreate(adjustment);
			SetPercent(body,percentOfFee);
			if(isFromCollections) {
				body["IsFromCollections"]=true;
			}
			SetAnswered(body,listAnswered);
			ApiOperation apiOperation=ApiOperations.CreateAdjustment;
			JsonObject jsonObject=LedgerCalls.Save<JsonObject>(adjustment,apiOperation,body,funcAsk,isCreating:true,what:What,
				entry:EnteredAgain.ForAdjustments(adjustment.PatNum,new[] { adjustment },apiOperation),funcIsThere:x => AreThere(apiOperation,x)).Value!;
			LedgerCalls.TakeStored(adjustment,LedgerCalls.ToRow<Adjustment>(jsonObject,apiOperation));
		}

		///<summary>Edit Adjustment's Save: what differs from the adjustment as the window read it. False when nothing does: the API takes no save without a change, so nothing is sent, and the
		///window writes the log line that the program writes for every Save. eTagShown: the version that the window read through the API, "" when it read the database.</summary>
		public static bool Update(Adjustment adjustment,Adjustment adjustmentOld,decimal? percentOfFee,IEnumerable<string> listAnswered,Func<ApiQuestion,string?>? funcAsk,string eTagShown="") {
			ApiOperation apiOperation=ApiOperations.UpdateAdjustment;
			JsonObject body=LedgerCalls.ToBody(adjustment,LedgerCalls.GetChanged(adjustment,adjustmentOld));
			if(body.Count==0) {
				return false;
			}
			SetPercent(body,percentOfFee);
			SetAnswered(body,listAnswered);
			Dictionary<string,long> pathValues=LedgerCalls.Path("AdjNum",adjustmentOld.AdjNum);
			JsonObject jsonObject=LedgerCalls.Save<JsonObject>(adjustment,apiOperation,body,funcAsk,pathValues,
				() => LedgerCalls.CheckUnchanged(apiOperation,ApiOperations.GetAdjustment,pathValues,adjustment,adjustmentOld,What),what:What,eTagShown:eTagShown).Value!;
			LedgerCalls.TakeStored(adjustment,LedgerCalls.ToRow<Adjustment>(jsonObject,apiOperation));
			return true;
		}

		///<summary>Adjustments.Update for a caller without the row as it was read: what differs from what is stored now.</summary>
		public static void Update(Adjustment adjustment) {
			Update(adjustment,GetStored(adjustment.AdjNum),null,Array.Empty<string>(),null);
		}

		///<summary>Only what the caller changed since adjustmentOld (Procedure Info puts an existing adjustment on its procedure); its amount, type and note stay as they are stored. Refused when somebody else
		///changed the same since. adjustment is then as it is stored.</summary>
		public static void UpdateChanged(Adjustment adjustment,Adjustment adjustmentOld) {
			ApiOperation apiOperation=ApiOperations.UpdateAdjustment;
			List<ApiRowField> listChanged=LedgerCalls.GetChanged(adjustment,adjustmentOld);
			if(listChanged.Count==0) {
				return;
			}
			Dictionary<string,long> pathValues=LedgerCalls.Path("AdjNum",adjustmentOld.AdjNum);
			JsonObject jsonObject=LedgerCalls.Save<JsonObject>(adjustment,apiOperation,LedgerCalls.ToBody(adjustment,listChanged),null,pathValues,
				() => LedgerCalls.CheckUnchanged(apiOperation,ApiOperations.GetAdjustment,pathValues,adjustment,adjustmentOld,What,listChanged.ConvertAll(x => x.Column.Name)),what:What).Value!;
			LedgerCalls.TakeStored(adjustment,LedgerCalls.ToRow<Adjustment>(jsonObject,apiOperation));
		}

		///<summary>Throws ApiException, also when it does not exist (404).</summary>
		public static Adjustment GetStored(long adjNum) {
			return LedgerCalls.ToRow<Adjustment>(LedgerCalls.Read<JsonObject>(ApiOperations.GetAdjustment,LedgerCalls.Path("AdjNum",adjNum)).Value,ApiOperations.GetAdjustment);
		}

		///<summary>Edit Adjustment's Delete. eTagShown: as for Update.</summary>
		public static void Delete(Adjustment adjustment,Adjustment adjustmentOld,string eTagShown="") {
			Dictionary<string,long> pathValues=LedgerCalls.Path("AdjNum",adjustmentOld.AdjNum);
			LedgerCalls.Delete(adjustment,ApiOperations.DeleteAdjustment,pathValues,
				() => LedgerCalls.CheckUnchanged(ApiOperations.DeleteAdjustment,ApiOperations.GetAdjustment,pathValues,adjustmentOld,adjustmentOld,What),What,eTagShown:eTagShown);
		}

		///<summary>Add Multiple Adjustments' Save: all of them or none. isAllCredits: which credits count for what is left of a procedure, as the window's choice says. They get their numbers and
		///what is stored.</summary>
		public static void CreateMany(object saved,long patNum,List<Adjustment> listAdjustments,bool isAllCredits,IEnumerable<string> listAnswered,Func<ApiQuestion,string?>? funcAsk) {
			JsonObject body=new JsonObject { ["PatNum"]=patNum,["Items"]=new JsonArray(listAdjustments.Select(x => (JsonNode?)ToCreate(x)).ToArray()),
				["CountCredits"]=isAllCredits ? "All" : "Allocated" };
			SetAnswered(body,listAnswered);
			ApiOperation apiOperation=ApiOperations.CreateAdjustments;
			JsonObject jsonObject=LedgerCalls.Save<JsonObject>(saved,apiOperation,body,funcAsk,isCreating:true,what:What,
				entry:EnteredAgain.ForAdjustments(patNum,listAdjustments,apiOperation),funcIsThere:x => AreThere(apiOperation,x,listAdjustments.Count)).Value!;
			List<Adjustment> listAdjustmentsStored=LedgerCalls.ToRows<Adjustment>(jsonObject["Items"],apiOperation);
			if(listAdjustmentsStored.Count!=listAdjustments.Count) {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"Items");
			}
			for(int i=0;i<listAdjustments.Count;i++) {
				LedgerCalls.TakeStored(listAdjustments[i],listAdjustmentsStored[i]);
			}
		}

		///<summary>The Account module's Apply Sales Tax. Returns the procedures that have a sales tax adjustment already, which get none; the practice's own sales tax procedure gets none
		///either, without a word, as in the program. saved: the account as it is shown. After a try that got no answer, the same procedures are the same save, and other ones are another.</summary>
		public static List<long> CreateSalesTax(object saved,List<long> listProcNums) {
			AdjustmentsMade adjustmentsMade=LedgerCalls.Save<AdjustmentsMade>(saved,ApiOperations.CreateSalesTaxAdjustments,
				new JsonObject { ["ProcNums"]=ProcedureSaves.ToArray(listProcNums.OrderBy(x => x).ToList()) },isCreating:true,what:What,isByContent:true,
				funcIsThere:x => x.Items.Count==0 || x.Items.Any(y => y.AdjNum==null || Find(y.AdjNum.Value)!=null)).Value!;
			return adjustmentsMade.Skipped.Where(x => x.Reason=="AlreadyTaxed").Select(x => x.ProcNum).ToList();
		}

		///<summary>The adjustment, or the Items, of an answer: whether they are there as they were entered. False when none is. Throws changed_since when some are gone, or one was changed: a new save would make the others
		///twice. countSent: the API answers an old key with those of its adjustments that are left, so fewer than were sent.</summary>
		internal static bool AreThere(ApiOperation apiOperation,JsonObject jsonObject,int countSent=1) {
			List<Adjustment> listAnswered=ToAnswered(apiOperation,jsonObject);
			List<Adjustment> listStored=listAnswered.Select(x => Find(x.AdjNum)).Where(x => x!=null).Select(x => x!).ToList();
			if(listStored.Count==0) {
				return false;
			}
			if(listStored.Count==countSent && listStored.Count==listAnswered.Count && listAnswered.All(x => IsSame(x,listStored.Find(y => y.AdjNum==x.AdjNum)!))) {
				return true;
			}
			const int COUNT_TOLD_MAX=10;
			throw MoneySaves.MakeChangedSince(apiOperation,string.Join("; ",listStored.Take(COUNT_TOLD_MAX).Select(EnteredSinceQuestion.Describe))+(listStored.Count>COUNT_TOLD_MAX ? "; ..." : ""));
		}

		///<summary>The adjustment, or the Items, of an answer.</summary>
		internal static List<Adjustment> ToAnswered(ApiOperation apiOperation,JsonObject jsonObject) {
			return jsonObject["Items"] is JsonArray jsonArray ? LedgerCalls.ToRows<Adjustment>(jsonArray,apiOperation) : new List<Adjustment> { LedgerCalls.ToRow<Adjustment>(jsonObject,apiOperation) };
		}

		private static bool IsSame(Adjustment adjustment1,Adjustment adjustment2) {
			return adjustment1.PatNum==adjustment2.PatNum && CompareDouble.IsEqual(adjustment1.AdjAmt,adjustment2.AdjAmt) && adjustment1.AdjDate.Date==adjustment2.AdjDate.Date && adjustment1.AdjType==adjustment2.AdjType;
		}

		private static Adjustment? Find(long adjNum) {
			try {
				return GetStored(adjNum);
			}
			catch(ApiException ex) when(ex.Status==404) {
				return null;
			}
		}

		///<summary>What a new adjustment takes. The invoice and the tax transaction are not a window's.</summary>
		public static JsonObject ToCreate(Adjustment adjustment) {
			JsonObject jsonObject=LedgerCalls.ToCreate(adjustment);
			jsonObject.Remove(nameof(Adjustment.StatementNum));
			jsonObject.Remove(nameof(Adjustment.TaxTransID));
			return jsonObject;
		}

		private static void SetPercent(JsonObject body,decimal? percentOfFee) {
			if(percentOfFee!=null) {
				body["PercentOfFee"]=percentOfFee.Value;
			}
		}

		private static void SetAnswered(JsonObject body,IEnumerable<string> listAnswered) {
			foreach(string code in listAnswered) {
				LedgerCalls.SetAnswer(body,code,LedgerCalls.Yes);
			}
		}
	}
}
