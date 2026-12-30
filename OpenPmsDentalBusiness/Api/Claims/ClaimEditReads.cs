// READS-RD6 (docs/port-notes/READS-RD6.md, part 2): everything that Edit Claim shows of a claim from getClaimEdit, in one answer. The answer has facts; here it is made into the rows that ClaimEdit.GetLoadData
// and Claims.GetClaim read from the database, so that the window fills itself the same either way.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness.Api.Rows;
using DbClaim=OpenPmsDentalBusiness.Claim;
using DbClaimAttach=OpenPmsDentalBusiness.ClaimAttach;
using DbClaimCondCodeLog=OpenPmsDentalBusiness.ClaimCondCodeLog;
using DbClaimProc=OpenPmsDentalBusiness.ClaimProc;
using DbClaimTracking=OpenPmsDentalBusiness.ClaimTracking;
using DbClaimValCodeLog=OpenPmsDentalBusiness.ClaimValCodeLog;
using DbInsPlan=OpenPmsDentalBusiness.InsPlan;
using DbInsSub=OpenPmsDentalBusiness.InsSub;
using DbPatient=OpenPmsDentalBusiness.Patient;
using DbPatPlan=OpenPmsDentalBusiness.PatPlan;
using DbPayPlan=OpenPmsDentalBusiness.PayPlan;
using DbProcedure=OpenPmsDentalBusiness.Procedure;

namespace OpenPmsDentalBusiness.Api.ClaimsArea {
	///<summary>What an answer says of the claim's newest delivery. The names are the specification's.</summary>
	public enum ClaimEditDeliveryState {
		///<summary>It can't be read at the moment, or the answer does not say.</summary>
		Unknown,
		///<summary>Never sent, or the last sending or printing did not go through the API.</summary>
		NotThroughApi,
		Known,
		///<summary>The last sending went through the API, which has no delivery of it.</summary>
		NotFound,
	}

	///<summary>What an answer has beside the window itself. The names are the specification's.</summary>
	[Flags]
	public enum ClaimEditParts {
		None=0,
		///<summary>For entering a payment: the insurance payment plans it may go to, and the rows whose allowed fee is the blue book's to estimate.</summary>
		PaymentEntry=1,
		///<summary>The claim that an ortho payment goes to.</summary>
		OrthoBanding=2,
		///<summary>The completed procedures that a claim waiting for its seat may be dated on.</summary>
		SeatProcedures=4,
		///<summary>For the question whether a medical claim's EOB is attached to the dental claims.</summary>
		MedicalEob=8,
	}

	///<summary>The question for one claim. Two are equal when they ask the same.</summary>
	public sealed class ClaimEditQuestion:IApiScreenAsked,IEquatable<ClaimEditQuestion> {
		public long ClaimNum { get; }
		public ClaimEditParts Parts { get; }

		public ClaimEditQuestion(long claimNum,ClaimEditParts claimEditParts=ClaimEditParts.None) {
			ClaimNum=claimNum;
			Parts=claimEditParts;
		}

		public bool Has(ClaimEditParts claimEditParts) {
			return (Parts & claimEditParts)==claimEditParts;
		}

		public ApiCall MakeCall() {
			ApiCall apiCall=new ApiCall(ApiOperations.GetClaimEdit) { PathValues=new Dictionary<string,long> { [nameof(ClaimNum)]=ClaimNum } };
			if(Parts!=ClaimEditParts.None) {
				apiCall.Query=new[] { KeyValuePair.Create(nameof(Parts),string.Join(",",Enum.GetValues<ClaimEditParts>().Where(x => x!=ClaimEditParts.None && Has(x)))) };
			}
			return apiCall;
		}

		public ApiNamedScreen? ToNamed() {
			return ApiNamedScreen.Of(MakeCall(),typeof(JsonObject));
		}

		///<summary>Whose claim it is the answer says (Covers).</summary>
		public ApiScreenScope ToScope() {
			return new ApiScreenScope().WithRequest(new[] { nameof(Parts) },funcIsPreferenceOn:x => PrefC.GetBool(Enum.Parse<PrefName>(x)),key:ClaimNum);
		}

		public bool Equals(ClaimEditQuestion? other) {
			return other!=null && ClaimNum==other.ClaimNum && Parts==other.Parts;
		}

		public override bool Equals(object? obj) {
			return Equals(obj as ClaimEditQuestion);
		}

		public override int GetHashCode() {
			return HashCode.Combine(ClaimNum,Parts);
		}
	}

	///<summary>What the question about a medical claim's EOB is about. Both lists are empty when there is nothing to ask.</summary>
	public sealed class ClaimMedicalEob {
		///<summary>Primary dental claims of the same procedures that are not sent yet: number, date of service, carrier ("": gone).</summary>
		public IReadOnlyList<(long claimNum,DateTime dateService,string carrierName)> ListDentalClaims { get; }
		///<summary>Of the medical claim's payments. They have a number and a file name, nothing else.</summary>
		public IReadOnlyList<OpenPmsDentalBusiness.EobAttach> ListEobAttaches { get; }

		public ClaimMedicalEob(IReadOnlyList<(long claimNum,DateTime dateService,string carrierName)> listDentalClaims,IReadOnlyList<OpenPmsDentalBusiness.EobAttach> listEobAttaches) {
			ListDentalClaims=listDentalClaims;
			ListEobAttaches=listEobAttaches;
		}
	}

	///<summary>An answer, made into the window's rows off its thread.</summary>
	public sealed class ClaimEditData:ClaimAnswer {
		public ClaimEditQuestion Question { get; }
		public long PatNum { get; }
		///<summary>The claim with its attachments, as Claims.GetClaim reads it. A copy of it is the window's to change.</summary>
		public DbClaim Claim { get; }
		///<summary>What the claim's row does not have: SeatHold and LegacySend.</summary>
		public Claim Facts { get; }
		///<summary>The claim's own, which saveClaimEdit takes; not the answer's.</summary>
		public string ETag { get; }
		///<summary>The claim's rows and those of the same procedures that are not on it. DoShowPatResp is the preference's. ListProcs: without the deleted ones, as Procedures.Refresh.</summary>
		public ClaimEdit.LoadData LoadData { get; }
		///<summary>Deleted procedures that a row of the claim still names. Edit Claim shows such a row without a tooth and with a procedure fee of 0.</summary>
		public IReadOnlyList<DbProcedure> ListProcsDeleted { get; private set; }=Array.Empty<DbProcedure>();
		///<summary>The kinds of the attached images that are known, by file name.</summary>
		public IReadOnlyDictionary<string,ImageType> DictImageTypes { get; }
		///<summary>The patient first, then the subscribers. They have a number and a name, nothing else.</summary>
		public IReadOnlyList<DbPatient> ListPeople { get; }
		///<summary>The claim's plan or subscription does not exist any more: that is said, and the window closes.</summary>
		public bool IsPlanGone { get; }
		public ClaimEditSending Sending { get; }
		public ClaimEditDeliveryState DeliveryState { get; }
		///<summary>Null: none, or the last sending did not go through the API.</summary>
		public ClearinghouseDelivery? Delivery { get; }
		public IReadOnlyList<long> ListEraEtransNums { get; }
		///<summary>Of the claim's payments, those with a scanned EOB.</summary>
		public IReadOnlyList<long> ListClaimPaymentNumsWithEob { get; private set; }=Array.Empty<long>();
		public bool HasPreAuthEob { get; }
		///<summary>The identifier that the practice's prefix gives this claim, also when the claim has one of its own; "" when the prefix names a value that this user may not see.</summary>
		public string ClaimIdentifierPrepared { get; }
		///<summary>With ClaimEditParts.PaymentEntry, else null.</summary>
		public IReadOnlyList<DbPayPlan>? ListPayPlans { get; }
		///<summary>With ClaimEditParts.PaymentEntry, else null.</summary>
		public IReadOnlyList<long>? ListClaimProcNumsBlueBook { get; }
		///<summary>With ClaimEditParts.OrthoBanding; 0: there is none.</summary>
		public long ClaimNumOrthoBanding { get; }
		///<summary>With ClaimEditParts.SeatProcedures, else null. They have what the choice shows, nothing else.</summary>
		public IReadOnlyList<DbProcedure>? ListSeatProcedures { get; }
		///<summary>With ClaimEditParts.MedicalEob, else null.</summary>
		public ClaimMedicalEob? MedicalEob { get; }

		///<summary>Throws ApiException when something is missing or cannot be read: missing is not empty.</summary>
		public ClaimEditData(ClaimEditQuestion claimEditQuestion,JsonObject jsonObject):base(ApiOperations.GetClaimEdit) {
			Question=claimEditQuestion;
			JsonObject jsonObjectClaim=(Need(jsonObject,"Claim") as JsonObject)??throw MakeInvalid("Claim");
			Claim=ReadRow<DbClaim>(jsonObjectClaim);
			ETag=ReadFacts<string>(Need(jsonObjectClaim,"ETag"),"ETag");
			PatNum=ReadFacts<long>(Need(jsonObject,"PatNum"),"PatNum");
			if(Claim.ClaimNum!=claimEditQuestion.ClaimNum || ETag=="") {
				throw MakeInvalid("Claim");
			}
			Facts=ReadFacts<Claim>(jsonObjectClaim,"Claim");
			List<JsonObject> listAttachments=ReadList(jsonObject,"Attachments");
			Claim.Attachments=listAttachments.Select(ReadRow<DbClaimAttach>).ToList();
			DictImageTypes=ReadImageTypes(listAttachments);
			ListPeople=ReadPeople(jsonObject);
			IsPlanGone=ReadFacts<bool>(Need(jsonObject,"IsPlanGone"),"IsPlanGone");
			Sending=ReadFacts<ClaimEditSending>(Need(jsonObject,"Sending"),"Sending");
			//By itself, and never a reason to refuse the claim: the row says that it is not known
			//Whatever is wrong with these two, the claim is shown
			DeliveryState=Enum.TryParse((jsonObject["DeliveryState"] as JsonValue)?.ToString(),out ClaimEditDeliveryState claimEditDeliveryState) && Enum.IsDefined(typeof(ClaimEditDeliveryState),claimEditDeliveryState)
				? claimEditDeliveryState : ClaimEditDeliveryState.Unknown;
			Delivery=jsonObject["Delivery"]==null ? null : ReadFacts<ClearinghouseDelivery>(jsonObject["Delivery"]!,"Delivery");
			ListEraEtransNums=ReadFacts<List<long>>(Need(jsonObject,"EraEtransNums"),"EraEtransNums");
			HasPreAuthEob=ReadFacts<bool>(Need(jsonObject,"HasPreAuthEob"),"HasPreAuthEob");
			JsonNode? jsonNodePrepared=NeedValueOrNull(jsonObject,nameof(Api.ClaimEditData.PreparedClaimIdentifier));
			if(jsonNodePrepared==null && !ReadFacts<bool>(Need(jsonObject,nameof(Api.ClaimEditData.IsPreparedClaimIdentifierWithheld)),nameof(Api.ClaimEditData.IsPreparedClaimIdentifierWithheld))) {
				throw MakeInvalid(nameof(Api.ClaimEditData.PreparedClaimIdentifier));
			}
			ClaimIdentifierPrepared=jsonNodePrepared==null ? "" : ReadFacts<string>(jsonNodePrepared,nameof(Api.ClaimEditData.PreparedClaimIdentifier));

			if(claimEditQuestion.Has(ClaimEditParts.PaymentEntry)) {
				JsonObject jsonObjectEntry=(Need(jsonObject,"PaymentEntry") as JsonObject)??throw MakeInvalid("PaymentEntry");
				ListPayPlans=ReadRows<DbPayPlan>(jsonObjectEntry,"PayPlans");
				ListClaimProcNumsBlueBook=ReadFacts<List<long>>(Need(jsonObjectEntry,"BlueBookClaimProcNums"),"BlueBookClaimProcNums");
			}
			if(claimEditQuestion.Has(ClaimEditParts.OrthoBanding)) {
				ClaimNumOrthoBanding=ReadFacts<ClaimEditDataOrthoBanding>(Need(jsonObject,"OrthoBanding"),"OrthoBanding").ClaimNum??0;
			}
			if(claimEditQuestion.Has(ClaimEditParts.SeatProcedures)) {
				ListSeatProcedures=ReadList(jsonObject,"SeatProcedures").Select(ReadSeatProcedure).ToList();
			}
			if(claimEditQuestion.Has(ClaimEditParts.MedicalEob)) {
				MedicalEob=ReadMedicalEob((Need(jsonObject,"MedicalEob") as JsonObject)??throw MakeInvalid("MedicalEob"));
			}
			LoadData=MakeLoadData(jsonObject);
		}

		private DbProcedure ReadSeatProcedure(JsonObject jsonObject) {
			return new DbProcedure {
				ProcStatus=ProcStat.C,
				ProcNum=ReadFacts<long>(Need(jsonObject,"ProcNum"),"ProcNum"),
				ProcDate=ReadDate(jsonObject,"ProcDate"),
				CodeNum=ReadKey(jsonObject,"CodeNum"),
				ToothNum=ReadFacts<string>(Need(jsonObject,"ToothNum"),"ToothNum"),
				ToothRange=ReadFacts<string>(Need(jsonObject,"ToothRange"),"ToothRange"),
				ProvNum=ReadKey(jsonObject,"ProvNum"),
			};
		}

		private ClaimMedicalEob ReadMedicalEob(JsonObject jsonObject) {
			return new ClaimMedicalEob(ReadList(jsonObject,"DentalClaims").Select(x => (ReadFacts<long>(Need(x,"ClaimNum"),"ClaimNum"),ReadDate(x,"DateService"),
					ReadFacts<string>(Need(x,"CarrierName"),"CarrierName"))).ToList(),
				ReadList(jsonObject,"EobAttaches").Select(x => new OpenPmsDentalBusiness.EobAttach { EobAttachNum=ReadFacts<long>(Need(x,"EobAttachNum"),"EobAttachNum"),
					FileName=ReadFacts<string>(Need(x,"FileName"),"FileName") }).ToList());
		}

		private ClaimEdit.LoadData MakeLoadData(JsonObject jsonObject) {
			ClaimEdit.LoadData loadData=new ClaimEdit.LoadData();
			loadData.ListPatPlans=ReadRows<DbPatPlan>(jsonObject,"PatPlans");
			loadData.ListInsSubs=ReadRows<DbInsSub>(jsonObject,"InsSubs");
			loadData.ListInsPlans=ReadRows<DbInsPlan>(jsonObject,"InsPlans");
			//The answer has the rows in the window's order. The window makes that order itself, as rows that are typed and not saved have to be in it too; so here they are as the database gives them.
			loadData.ListClaimProcs=ReadRows<DbClaimProc>(jsonObject,"ClaimProcs").OrderBy(x => x.LineNumber).ThenBy(x => x.ClaimProcNum)
				.Concat(ReadRows<DbClaimProc>(jsonObject,"OtherClaimProcs")).ToList();
			List<DbProcedure> listProcedures=ReadRows<DbProcedure>(jsonObject,"Procedures").OrderBy(x => x.ProcDate).ToList();//deleted ones too
			loadData.ListProcs=listProcedures.FindAll(x => x.ProcStatus!=ProcStat.D);
			ListProcsDeleted=listProcedures.FindAll(x => x.ProcStatus==ProcStat.D);
			loadData.ListClaimValCodes=ReadRows<DbClaimValCodeLog>(jsonObject,"ValueCodes");
			JsonObject? jsonObjectCodes=NeedOrNull(jsonObject,"ConditionCodes");
			loadData.ClaimCondCodeLogCur=jsonObjectCodes==null ? null : ReadRow<DbClaimCondCodeLog>(jsonObjectCodes);
			List<ClaimEditDataPaymentsItem> listPayments=ReadFacts<List<ClaimEditDataPaymentsItem>>(Need(jsonObject,"Payments"),"Payments");
			loadData.TablePayments=MakeTablePayments(listPayments);
			ListClaimPaymentNumsWithEob=listPayments.FindAll(x => x.HasEob).ConvertAll(x => x.ClaimPaymentNum);
			loadData.ListCustomStatusEntries=ReadRows<DbClaimTracking>(jsonObject,"Trackings");
			loadData.ListToothInitials=new List<OpenPmsDentalBusiness.ToothInitial>();
			loadData.ListMissingTeeth=ReadFacts<List<string>>(Need(jsonObject,"MissingTeeth"),"MissingTeeth");
			loadData.ListProcsExtracted=ReadFacts<List<ClaimEditDataExtractedTeethItem>>(Need(jsonObject,"ExtractedTeeth"),"ExtractedTeeth")
				.Select(x => new DbProcedure { ToothNum=x.ToothNum,ProcDate=ToDateTime(x.ProcDate) }).ToList();
			loadData.DoShowPatResp=PrefC.GetBool(PrefName.ClaimEditShowPatResponsibility);
			return loadData;
		}

		///<summary>As ClaimPayments.GetForClaim makes it.</summary>
		private static DataTable MakeTablePayments(List<ClaimEditDataPaymentsItem> listPayments) {
			DataTable table=new DataTable("ClaimPayments");
			foreach(string column in new[] { "amount","payType","BankBranch","ClaimPaymentNum","checkDate","CheckNum","Note" }) {
				table.Columns.Add(column);
			}
			foreach(ClaimEditDataPaymentsItem payment in listPayments) {
				table.Rows.Add(((double)payment.InsPayAmt).ToStringNetFx("F"),Defs.GetName(DefCat.InsurancePaymentType,payment.PayType??0),payment.BankBranch,
					payment.ClaimPaymentNum.ToString(CultureInfo.InvariantCulture),ToDateTime(payment.CheckDate).ToShortDateString(),payment.CheckNum,payment.Note);
			}
			return table;
		}

		private Dictionary<string,ImageType> ReadImageTypes(List<JsonObject> listAttachments) {
			Dictionary<string,ImageType> dictImageTypes=new Dictionary<string,ImageType>(StringComparer.Ordinal);
			foreach(JsonObject jsonObjectAttach in listAttachments) {
				if(!jsonObjectAttach.ContainsKey("ImgType")) {
					throw MakeInvalid("ImgType");
				}
				string? imgType=jsonObjectAttach["ImgType"]==null ? null : ReadFacts<string>(jsonObjectAttach["ImgType"]!,"ImgType");
				if(Enum.TryParse(imgType,out ImageType imageType)) {//a kind that this build does not know is as one that is not known
					dictImageTypes[ReadFacts<string>(Need(jsonObjectAttach,"ActualFileName"),"ActualFileName")]=imageType;
				}
			}
			return dictImageTypes;
		}
	}

	///<summary>For callers that wait for the answer: what they read from the database before. Throws ApiException.</summary>
	public static class ClaimReads {
		///<summary>Whether this build reads the claims through the API, answered without the API.</summary>
		public static bool IsOn() {
			return ApiRouting.IsReadInThisBuild(ApiArea.Claims);
		}

		///<summary>Null: the claim does not exist any more. While the claim's window saves, a claim that was just read or came with the save is not asked for again.</summary>
		public static ClaimEditData? Read(long claimNum,ClaimEditParts claimEditParts=ClaimEditParts.None) {
			if(claimNum<=0) {
				return null;
			}
			ClaimEditQuestion claimEditQuestion=new ClaimEditQuestion(claimNum,claimEditParts);
			ClaimEditScreen? claimEditScreen=claimEditParts==ClaimEditParts.None ? ApiSaveScope.GetScreen<ClaimEditScreen>() : null;
			ClaimEditData? claimEditDataKept=claimEditScreen?.GetKept(claimNum);
			if(claimEditDataKept!=null) {
				return claimEditDataKept;
			}
			JsonObject jsonObject;
			try {
				jsonObject=SetupLists.SetupListCalls.Send<JsonObject>(claimEditQuestion.MakeCall()).Value!;
			}
			catch(ApiException ex) when(ex.Status==404) {
				return null;
			}
			ClaimEditData claimEditData=new ClaimEditData(claimEditQuestion,jsonObject);
			claimEditScreen?.Keep(claimEditData);
			return claimEditData;
		}

		///<summary>Whether Read answers without asking: with what is shown, or was read or saved a moment ago.</summary>
		internal static bool IsKept(long claimNum) {
			return ApiSaveScope.GetScreen<ClaimEditScreen>()?.GetKept(claimNum)!=null;
		}

		///<summary>The next Read asks: what was kept is older than what the window has read since.</summary>
		internal static void ForgetKept() {
			ApiSaveScope.GetScreen<ClaimEditScreen>()?.Forget();
		}

		///<summary>The claim with its attachments, a copy of the caller's own. Null: it does not exist any more.</summary>
		public static DbClaim? ReadClaim(long claimNum) {
			return Read(claimNum)?.Claim.Copy();
		}
	}
}
