// READS-DEPOSITS, part 2 (docs/port-notes/READS-DEPOSITS.md, sections 6 and 8): one ERA (getEraEdit) and the claims of a patient that one of its claims can be matched with (getEraClaimChoices) through
// the OpenPMS API. The API reads the payer's message; the answer becomes the X835 that the windows show.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using DbClaim=OpenPmsDentalBusiness.Claim;
using DbClaimProc=OpenPmsDentalBusiness.ClaimProc;
using DbEtrans=OpenPmsDentalBusiness.Etrans;
using DbPatient=OpenPmsDentalBusiness.Patient;

namespace OpenPmsDentalBusiness.Api.ClaimsArea {
	///<summary>Two are equal when they ask the same.</summary>
	public sealed class EraQuestion:IApiScreenAsked,IEquatable<EraQuestion> {
		private readonly string _findFor;
		public long EtransNum { get; }
		///<summary>Which payment of a message with several; "" when the record says it.</summary>
		public string TransactionSet { get; }
		///<summary>With the sums and the unsent claims of each claim, for the report.</summary>
		public bool HasSums { get; }
		///<summary>The persons' numbers whole: only for the paper.</summary>
		public bool IsForPrint { get; }

		///<param name="listFindFor">ClpSegmentIndex of detached claims for which one is looked for. Nothing is stored by it.</param>
		public EraQuestion(long etransNum,string transactionSet="",bool hasSums=false,bool isForPrint=false,IEnumerable<int>? listFindFor=null) {
			EtransNum=etransNum;
			TransactionSet=transactionSet;
			HasSums=hasSums;
			IsForPrint=isForPrint;
			_findFor=string.Join(",",(listFindFor??Array.Empty<int>()).Distinct().OrderBy(x => x).Select(x => x.ToString(CultureInfo.InvariantCulture)));
		}

		private KeyValuePair<string,string>[] ToParameters() {
			List<KeyValuePair<string,string>> listParameters=new List<KeyValuePair<string,string>>();
			if(TransactionSet!="") {
				listParameters.Add(KeyValuePair.Create("TransactionSet",TransactionSet));
			}
			if(_findFor!="") {
				listParameters.Add(KeyValuePair.Create("FindFor",_findFor));
			}
			if(HasSums || IsForPrint) {
				listParameters.Add(KeyValuePair.Create("Parts",HasSums && IsForPrint ? "Sums,Print" : HasSums ? "Sums" : "Print"));
			}
			return listParameters.ToArray();
		}

		public ApiCall MakeCall() {
			return new ApiCall(ApiOperations.GetEraEdit) { PathValues=new Dictionary<string,long> { [nameof(EtransNum)]=EtransNum },Query=ToParameters() };
		}

		public ApiNamedScreen? ToNamed() {
			return IsForPrint ? null : ApiNamedScreen.Of(MakeCall(),typeof(JsonObject));//never beside a save: it would enter a print
		}

		///<summary>Whose claims they are the answer says (Covers).</summary>
		public ApiScreenScope ToScope() {
			return InsurancePaymentReads.MakeScope(ToParameters(),EtransNum);
		}

		public bool Equals(EraQuestion? other) {
			return other!=null && EtransNum==other.EtransNum && ToParameters().SequenceEqual(other.ToParameters());
		}

		public override bool Equals(object? obj) {
			return Equals(obj as EraQuestion);
		}

		public override int GetHashCode() {
			return HashCode.Combine(EtransNum,TransactionSet,HasSums,IsForPrint,_findFor);
		}
	}

	///<summary>An answer, made off the window's thread; afterwards only one thread uses it.</summary>
	public sealed class EraRead:ClaimAnswer {
		private readonly Dictionary<long,DbPatient> _dictPatients;
		public EraQuestion Question { get; }
		///<summary>A copy of it is the window's to change.</summary>
		public DbEtrans Etrans { get; }
		///<summary>Null: the message has several payments and the record does not say which it is. One of ListChoices has to be asked for.</summary>
		public X835? X835 { get; }
		public IReadOnlyList<EraEditDataChoicesItem> ListChoices { get; }
		///<summary>Why it cannot be told which payment the record stands for, when several have the same number: then nothing can be done with the ERA. Else "".</summary>
		public string ChoicesWords { get; }
		///<summary>Null: it can be deleted.</summary>
		public string? DeleteRefusal { get; }
		///<summary>By its status as the API has it. False as well when that is not said.</summary>
		public bool IsFinalized { get; }
		///<summary>The API has the feature TypedPayments: what stood on a claim before, what is on no claim and who called the ERA finished are its words.</summary>
		public bool HasTypedPayments { get; }
		///<summary>Everything of the ERA is entered but money that is on no claim: staff may call it finished.</summary>
		public bool MayBeFinished { get; }
		///<summary>Null: nobody called it finished.</summary>
		public EraFinished? Finished { get; }
		///<summary>Why Batch makes no payment now. "": it makes one.</summary>
		public string BatchRefusal { get; }

		///<summary>Throws ApiException when something is missing or cannot be read.</summary>
		public EraRead(EraQuestion eraQuestion,JsonObject jsonObject):base(ApiOperations.GetEraEdit) {
			Question=eraQuestion;
			Etrans=ReadRow<DbEtrans>((Need(jsonObject,"Etrans") as JsonObject)??throw MakeInvalid("Etrans"));
			if(Etrans.EtransNum!=eraQuestion.EtransNum) {
				throw MakeInvalid("Etrans");
			}
			ListChoices=ReadFacts<List<EraEditDataChoicesItem>>(Need(jsonObject,"Choices"),"Choices");
			ChoicesWords=NeedValueOrNull(jsonObject,"ChoicesWords")?.GetValue<string>()??"";
			DeleteRefusal=NeedValueOrNull(jsonObject,"DeleteRefusal")?.GetValue<string>();
			IsFinalized=jsonObject[nameof(EraEditData.Summary)] is JsonObject jsonObjectSummary && jsonObjectSummary[nameof(EraSummary.Status)] is JsonValue jsonValueStatus && jsonValueStatus.TryGetValue(out string? status)
				&& EraTypedBefore.IsFinalized((X835Status)(EraNames.Status.GetValue(status!)??0));
			HasTypedPayments=jsonObject[nameof(EraEditData.MayBeFinished)] is JsonValue;
			MayBeFinished=HasTypedPayments && jsonObject[nameof(EraEditData.MayBeFinished)]!.GetValueKind()==System.Text.Json.JsonValueKind.True;
			Finished=jsonObject[nameof(EraEditData.Finished)] is JsonObject jsonObjectFinished ? ReadFacts<EraFinished>(jsonObjectFinished,nameof(EraEditData.Finished)) : null;
			BatchRefusal=jsonObject[nameof(EraEditData.BatchRefusal)] is JsonValue jsonValueRefusal && jsonValueRefusal.TryGetValue(out string? batchRefusal) ? batchRefusal! : "";
			_dictPatients=ReadPeople(jsonObject).ToDictionary(x => x.PatNum);
			JsonObject? jsonObjectMessage=NeedOrNull(jsonObject,"Message");
			if(jsonObjectMessage==null) {
				if(ListChoices.Count==0) {
					throw MakeInvalid("Message");
				}
				return;
			}
			EraMessage eraMessage=ReadFacts<EraMessage>(jsonObjectMessage,"Message");
			X835=OpenPmsDentalBusiness.X835.FromApi(Etrans,eraMessage,eraMessage.Claims.ConvertAll(MakeState));
			X835.QuestionOfApi=eraQuestion;
			//Only for a print. When it is not said, the program enters it: one print is never without a line.
			X835.IsPrintEntered=eraQuestion.IsForPrint && jsonObject[nameof(EraEditData.PrintEntered)] is JsonValue jsonValueEntered && jsonValueEntered.TryGetValue(out bool isPrintEntered) && isPrintEntered;
		}

		private EraClaimState MakeState(EraClaim eraClaim) {
			EraClaimState eraClaimState=new EraClaimState { IsEntered=eraClaim.IsEntered,MayBeEntered=eraClaim.MayBeEntered,IsSupplemental=eraClaim.IsSupplemental,
				Missing=new EraMissing { Amount=eraClaim.NotEnteredPaidIfKnown??0,IsNotRead=eraClaim.NotEnteredPaidIfKnown==null },DoNamesDiffer=eraClaim.DoNamesDiffer==true,
				IsPaidBeforeKnown=HasTypedPayments,PaidBefore=eraClaim.PaymentBefore?.PaidWithoutEra??0,EnterRestIn=eraClaim.EnterRestIn??"" };
			if(eraClaim.Claim==null) {
				return eraClaimState;
			}
			eraClaimState.Claim=new DbClaim { ClaimNum=eraClaim.Claim.ClaimNum,PatNum=eraClaim.Claim.PatNum,ClinicNum=eraClaim.Claim.ClinicNum??0,ClaimType=eraClaim.Claim.ClaimType,
				ClaimStatus=eraClaim.Claim.ClaimStatus,DateService=ToDateTime(eraClaim.Claim.DateService),ClaimFee=(double)eraClaim.Claim.ClaimFee,PlanNum=eraClaim.Claim.PlanNum };
			eraClaimState.CarrierName=eraClaim.Claim.CarrierName;
			eraClaimState.Patient=_dictPatients.TryGetValue(eraClaim.Claim.PatNum,out DbPatient? patient) ? patient : throw MakeInvalid("People");
			if(Question.HasSums) {
				EraSums eraSums=eraClaim.Sums??throw MakeInvalid("Sums");
				eraClaimState.Sums=new EraDataSums { InsPayEst=(double)eraSums.InsPayEst,InsPayAmt=(double)eraSums.InsPayAmt,WriteOffEst=(double)eraSums.WriteOffEst,WriteOff=(double)eraSums.WriteOff };
				eraClaimState.HasUnsentClaims=(eraClaim.UnsentClaims??throw MakeInvalid("UnsentClaims")).Count>0;
			}
			return eraClaimState;
		}
	}

	///<summary>The claims of a patient that a claim of an ERA can be matched with. Made off the window's thread.</summary>
	public sealed class EraClaimChoicesRead:ClaimAnswer {
		private readonly Dictionary<long,EraClaimChoicesClaimsItem> _dictItems;
		///<summary>Null: no patient has the name in the ERA, or several have it.</summary>
		public DbPatient? Patient { get; }
		///<summary>The newest first. They have what the window shows and compares.</summary>
		public IReadOnlyList<DbClaim> ListClaims { get; }

		///<summary>Throws ApiException when something is missing or cannot be read.</summary>
		public EraClaimChoicesRead(JsonObject jsonObject):base(ApiOperations.GetEraClaimChoices) {
			long patNum=ReadKey(jsonObject,"PatNum");
			Patient=patNum==0 ? null : ReadPeople(jsonObject).Find(x => x.PatNum==patNum)??throw MakeInvalid("People");
			List<EraClaimChoicesClaimsItem> listItems=ReadFacts<List<EraClaimChoicesClaimsItem>>(Need(jsonObject,"Claims"),"Claims");
			_dictItems=listItems.ToDictionary(x => x.ClaimNum);
			ListClaims=listItems.ConvertAll(x => new DbClaim { ClaimNum=x.ClaimNum,PatNum=x.PatNum,PlanNum=x.PlanNum,ClaimFee=(double)x.ClaimFee,ClaimStatus=x.ClaimStatus,ClaimType=x.ClaimType,
				ClinicNum=x.ClinicNum??0,DateService=ToDateTime(x.DateService) });
		}

		public string GetCarrierName(long claimNum) {
			return _dictItems[claimNum].CarrierName;
		}

		public int GetOrdinal(long claimNum) {
			return _dictItems[claimNum].Ordinal;
		}

		///<summary>Its procedures, without the totals.</summary>
		public List<DbClaimProc> GetClaimProcs(long claimNum) {
			return _dictItems[claimNum].Procedures.ConvertAll(x => new DbClaimProc { ClaimProcNum=x.ClaimProcNum,ClaimNum=claimNum,ProcNum=x.ProcNum,CodeSent=x.CodeSent,FeeBilled=(double)x.FeeBilled,
				Status=(ClaimProcStatus)(Rows.ApiRowTables._enumClaimProcStatus.GetValue(x.Status)??throw MakeInvalid("Status")) });
		}
	}

	///<summary>For callers that wait for the answer. Each throws ApiException.</summary>
	public static class EraReads {
		///<summary>Null: the ERA does not exist any more.</summary>
		public static EraRead? Read(EraQuestion eraQuestion) {
			try {
				return new EraRead(eraQuestion,SetupLists.SetupListCalls.Send<JsonObject>(eraQuestion.MakeCall()).Value!);
			}
			catch(ApiException ex) when(ex.Status==404) {
				return null;
			}
		}

		///<summary>For a caller to whom an ERA that is gone is a failure like any other.</summary>
		public static ApiException MakeGone() {
			return new ApiException(ApiOperations.GetEraEdit.OperationId,404,"not_found","",Lans.g("X835","ERA could not be found, it was most likely deleted."));
		}

		///<summary>patNum: 0 for the one patient with the name in the ERA.</summary>
		public static EraClaimChoicesRead ReadChoices(EraQuestion eraQuestion,int clpSegmentIndex,long patNum) {
			List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>> { KeyValuePair.Create("ClpSegmentIndex",clpSegmentIndex.ToString(CultureInfo.InvariantCulture)) };
			if(eraQuestion.TransactionSet!="") {
				listQuery.Add(KeyValuePair.Create("TransactionSet",eraQuestion.TransactionSet));
			}
			if(patNum>0) {
				listQuery.Add(KeyValuePair.Create("PatNum",patNum.ToString(CultureInfo.InvariantCulture)));
			}
			return new EraClaimChoicesRead(SetupLists.SetupListCalls.Send<JsonObject>(new ApiCall(ApiOperations.GetEraClaimChoices) {
				PathValues=new Dictionary<string,long> { ["EtransNum"]=eraQuestion.EtransNum },Query=listQuery }).Value!);
		}

		///<summary>The message as this user may see it; for a print, or for a message to a payer that repeats it, as it was sent.</summary>
		public static string ReadMessageText(long etransMessageTextNum,bool isForPrint=false,bool isForClaim=false) {
			return EtransMessageTexts.TidyMessageTextX12(SetupLists.SetupListCalls.Send<EtransMessageText>(new ApiCall(ApiOperations.GetEtransMessageText) {
				PathValues=new Dictionary<string,long> { ["EtransMessageTextNum"]=etransMessageTextNum },
				Query=isForPrint || isForClaim ? new[] { KeyValuePair.Create(isForPrint ? "ForPrint" : "ForClaim","true") } : new KeyValuePair<string,string>[0] }).Value!.MessageText);//as EtransEditReads.ReadForPrint
		}

		///<summary>For each claim the ERAs that it is matched with, or else those that name its identifier (IsMatched false), the newest first.</summary>
		public static List<ErasOfClaimsItemsItem> ReadErasOfClaims(IEnumerable<long> enumerableClaimNums) {
			List<long> listClaimNums=enumerableClaimNums.Where(x => x>0).Distinct().ToList();
			return listClaimNums.Count==0 ? new List<ErasOfClaimsItemsItem>()
				: SetupLists.SetupListCalls.Send<ErasOfClaims>(new ApiCall(ApiOperations.GetErasOfClaims) { Body=new GetErasOfClaimsRequest { ClaimNums=listClaimNums } }).Value!.Items;
		}
	}
}
