// MA-ROUTE-INS (docs/specs/api-insurance-setup.md, 3.8, S17 and S18): fees through the OpenPMS API: the fees typed in the Procedure Codes list, the order of the
// fee schedules, a fee schedule group with its fees, and the fee tools, which the API runs while the program shows how far they are. The API writes the audit
// trail, and the same fee for the other clinics of a fee schedule group.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Email;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.InsuranceSetup {
	public static class FeeCalls {
		///<summary>The most fees one request takes.</summary>
		public const int FeesMax=5000;

		#region Fees
		///<summary>Fees.SynchList: the fees typed since listFeesDb was read: new, changed and deleted. Saves them all or, refused, none of up to FeesMax; the new keys are
		///put into the rows. listFeesNew stands for the save: tried again after a lost answer, nothing is written twice. Returns whether anything was
		///sent. Throws ApplicationException when it was refused (a fee changed elsewhere, or there twice).</summary>
		public static bool SaveList(List<Fee> listFeesNew,List<Fee> listFeesDb) {
			Dictionary<long,Fee> dictDb=listFeesDb.ToDictionary(x => x.FeeNum);
			HashSet<long> hashSetKept=listFeesNew.Select(x => x.FeeNum).ToHashSet();
			List<(Fee? row,JsonObject item)> listItems=listFeesNew.Where(x => x.FeeNum==0).Select(x => ((Fee?)x,ToNew(x))).ToList();
			listItems.AddRange(listFeesNew.Where(x => x.FeeNum!=0 && dictDb.TryGetValue(x.FeeNum,out Fee? feeDb) && feeDb.Amount!=x.Amount)
				.Select(x => ((Fee?)x,ToChange(dictDb[x.FeeNum],x.Amount))));
			listItems.AddRange(listFeesDb.Where(x => !hashSetKept.Contains(x.FeeNum)).Select(x => ((Fee?)null,ToChange(x,null))));
			if(listItems.Count==0) {
				return false;
			}
			for(int i=0;i<listItems.Count;i+=FeesMax) {
				List<(Fee? row,JsonObject item)> listChunk=listItems.Skip(i).Take(FeesMax).ToList();
				JsonObject jsonObjectBody=new JsonObject { [nameof(SaveFeesRequest.Fees)]=new JsonArray(listChunk.Select(x => (JsonNode?)x.item).ToArray()) };
				FeesSaved feesSaved=InsuranceCalls.Refusing(() => InsuranceCalls.Save<FeesSaved>(listFeesNew,ApiOperations.SaveFees,jsonObjectBody,"",
					timeout:InsuranceCalls.TimeoutMany));
				if(feesSaved.FeeNums.Count!=listChunk.Count) {
					throw Rows.ApiRowValues.MakeInvalidAnswer(ApiOperations.SaveFees.OperationId,nameof(FeesSaved.FeeNums));
				}
				for(int j=0;j<listChunk.Count;j++) {
					if(listChunk[j].row!=null) {
						listChunk[j].row!.FeeNum=feesSaved.FeeNums[j]??listChunk[j].row!.FeeNum;
					}
				}
			}
			return true;
		}

		private static JsonObject ToNew(Fee fee) {
			return new JsonObject { [nameof(Fee.Amount)]=(decimal)fee.Amount,[nameof(Fee.FeeSched)]=fee.FeeSched,[nameof(Fee.CodeNum)]=fee.CodeNum,
				[nameof(Fee.ClinicNum)]=fee.ClinicNum,[nameof(Fee.ProvNum)]=fee.ProvNum,[nameof(Fee.DateEffective)]=InsuranceCalls.ToDayJson(fee.DateEffective) };
		}

		///<summary>feeDb: as it was read; amount: null deletes it.</summary>
		private static JsonObject ToChange(Fee feeDb,double? amount) {
			return new JsonObject { [nameof(Fee.FeeNum)]=feeDb.FeeNum,
				[nameof(Fee.SecDateTEdit)]=ApiEmail.ToDateTimeOffset(feeDb.SecDateTEdit)?.ToString("yyyy-MM-ddTHH:mm:sszzz",CultureInfo.InvariantCulture),
				[nameof(Fee.Amount)]=amount==null ? null : JsonValue.Create((decimal)amount.Value) };
		}
		#endregion Fees

		#region Fee schedules
		///<summary>Gives the schedules their places in this order, in one request that names only those that move.</summary>
		public static void SetOrder(IEnumerable<FeeSched> enumerableFeeScheds) {
			SetupListsApi.Reorder(ApiOperations.ReorderFeeScheds,nameof(FeeSched.FeeSchedNum),nameof(FeeSched.ItemOrder),enumerableFeeScheds.ToList(),x => x.FeeSchedNum,
				x => x.ItemOrder,(x,place) => x.ItemOrder=place);
		}

		///<summary>Two schedules trade their places.</summary>
		public static void Swap(FeeSched feeSched1,FeeSched feeSched2) {
			SetupListsApi.SetPlaces(ApiOperations.ReorderFeeScheds,nameof(FeeSched.FeeSchedNum),nameof(FeeSched.ItemOrder),
				new List<(long,int)> { (feeSched1.FeeSchedNum,feeSched2.ItemOrder),(feeSched2.FeeSchedNum,feeSched1.ItemOrder) });
			(feeSched1.ItemOrder,feeSched2.ItemOrder)=(feeSched2.ItemOrder,feeSched1.ItemOrder);
		}

		public static long CleanUp() {
			return InsuranceCalls.Post<FeeSchedCount>(ApiOperations.CleanUpFeeScheds,timeout:InsuranceCalls.TimeoutMany).Count;
		}

		public static long HideUnused() {
			return InsuranceCalls.Post<FeeSchedCount>(ApiOperations.HideUnusedFeeScheds,timeout:InsuranceCalls.TimeoutMany).Count;
		}

		///<summary>The out of network schedules that are missing, by carrier name. Returns the number of plans that got one.</summary>
		public static long GenerateAllowed() {
			return InsuranceCalls.Post<FeeSchedCount>(ApiOperations.GenerateAllowedFeeScheds,timeout:InsuranceCalls.TimeoutMany).Count;
		}

		///<summary>Saves a fee schedule group; clinics new to it get the group's fees, and a new group's those of clinicNumFrom (0: the schedule's default
		///fees).</summary>
		public static void SaveGroup(FeeSchedGroup feeSchedGroup,string description,long feeSchedNum,List<long> listClinicNums,long clinicNumFrom) {
			long key=feeSchedGroup.FeeSchedGroupNum;
			FeeSchedGroup feeSchedGroupSaved=InsuranceCalls.FromJson<FeeSchedGroup>(InsuranceCalls.Save<JsonObject>(feeSchedGroup,ApiOperations.SaveFeeSchedGroup,
				new SaveFeeSchedGroupRequest { FeeSchedGroupNum=SetupListCalls.ToKey(key),Description=description,FeeSchedNum=feeSchedNum,ClinicNums=listClinicNums,
					CopyFromClinicNum=SetupListCalls.ToKey(clinicNumFrom) },"fee schedule group",funcReadETag:() => key==0 ? "" : InsuranceCalls.ReadETag<FeeSchedGroup>(key),
				isCreating:key==0,timeout:InsuranceCalls.TimeoutMany),ApiOperations.SaveFeeSchedGroup);
			feeSchedGroup.FeeSchedGroupNum=feeSchedGroupSaved.FeeSchedGroupNum;
			feeSchedGroup.Description=feeSchedGroupSaved.Description;
			feeSchedGroup.FeeSchedNum=feeSchedGroupSaved.FeeSchedNum;
			feeSchedGroup.ListClinicNumsAll=listClinicNums;
			feeSchedGroup.IsNew=false;
		}
		#endregion Fee schedules
	}

	///<summary>The Fee Tools window's tools as runs of the API (startFeeToolRun).</summary>
	public static class FeeTools {
		public const string Clear="Clear";
		public const string Copy="Copy";
		public const string Increase="Increase";
		public const string Import="Import";
		public const string CopyCode="CopyCode";
		public const string UpdateFees="UpdateFees";
		public const string UpdateWriteoffs="UpdateWriteoffs";
		public const string CodeOnlyOverrides="only_overrides";
		public const string CodeResume="resume";

		///<summary>Starts a tool. saved: the click, so that a second try after a lost answer starts nothing twice. answers: what the window asked already. funcAsk: any
		///other question; null stops, and nothing is started.</summary>
		public static FeeToolRun Start(FeeToolRunStart feeToolRunStart,Dictionary<string,string>? answers=null,Func<ApiQuestion,string?>? funcAsk=null) {
			JsonObject jsonObjectBody=InsuranceCalls.ToBody(feeToolRunStart);
			if(answers!=null && answers.Count>0) {
				jsonObjectBody[nameof(FeeToolRunStart.Answers)]=new JsonObject(answers.Select(x => new KeyValuePair<string,JsonNode?>(x.Key,x.Value)));
			}
			return InsuranceCalls.Save<FeeToolRun>(feeToolRunStart,ApiOperations.StartFeeToolRun,jsonObjectBody,"",funcAsk);
		}

		///<summary>Follows a run to its end. actionProgress: how far it is; funcIsCancelled: whether the user cancelled, which stops it between two fees; what was
		///written stays.</summary>
		public static FeeToolRun Follow(FeeToolRun feeToolRun,Action<FeeToolRun>? actionProgress=null,Func<bool>? funcIsCancelled=null) {
			bool isCancelSent=false;
			return InsuranceRuns.Follow(feeToolRun,x => x.State,x => {
				if(!isCancelSent && (funcIsCancelled?.Invoke()??false)) {
					isCancelSent=true;
					return InsuranceCalls.Post<FeeToolRun>(ApiOperations.CancelFeeToolRun,null,nameof(FeeToolRun.RunNum),x.RunNum);
				}
				return InsuranceRuns.Read<FeeToolRun>(ApiOperations.GetFeeToolRun,x.RunNum);
			},x => {
				if(!isCancelSent && !(funcIsCancelled?.Invoke()??false)) {
					actionProgress?.Invoke(x);
				}
			});
		}

		///<summary>Runs a tool without a progress window. Throws ApplicationException when it was refused or did not end well.</summary>
		public static FeeToolRun Run(FeeToolRunStart feeToolRunStart) {
			return InsuranceCalls.Refusing(() => {
				FeeToolRun feeToolRun=Follow(Start(feeToolRunStart));
				string text=GetStoppedText(feeToolRun);
				return text=="" ? feeToolRun : throw new ApiException(ApiOperations.GetFeeToolRun.OperationId,200,"run_"+feeToolRun.State.ToLowerInvariant(),"",text);
			});
		}

		///<summary>What to say of a run that did not end well, with how many fees it had written; "" for one that is done.</summary>
		public static string GetStoppedText(FeeToolRun feeToolRun) {
			if(feeToolRun.State==InsuranceRuns.Done) {
				return "";
			}
			string text=feeToolRun.State==InsuranceRuns.Cancelled ? Lans.g("FormFeeSchedTools","The tool was stopped.") : feeToolRun.Message;
			if(text=="") {
				text=Lans.g("FormFeeSchedTools","The tool did not finish.");
			}
			if(feeToolRun.Procedures>0) {
				return text+"\r\n"+Lans.g("FormFeeSchedTools","Procedures changed until then:")+" "+InsuranceCalls.ToText(feeToolRun.Procedures);
			}
			return text+"\r\n"+Lans.g("FormFeeSchedTools","Fees written until then, which stay:")+" "
				+InsuranceCalls.ToText(feeToolRun.Inserted+feeToolRun.Updated+feeToolRun.Deleted);
		}

		///<summary>The lines of a fee file as Fees.ImportFees reads them: a blank amount deletes the fee of that day.</summary>
		public static List<FeeToolRunStartLinesItem> ToLines(IEnumerable<string> enumerableLines) {
			return Fees.ParseImportLines(enumerableLines).Where(x => x.ProcCode!="").Select(x => new FeeToolRunStartLinesItem { ProcCode=x.ProcCode,
				Amount=x.AmountText=="" ? (decimal?)null : (decimal)PIn.Double(x.AmountText),DateEffective=x.HasDate ? InsuranceCalls.ToDay(x.DateEffective) : null }).ToList();
		}
	}
}
