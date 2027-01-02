// READS-DEPOSITS, part 2 (docs/port-notes/READS-DEPOSITS.md, section 6): an ERA that the OpenPMS API has read (getEraEdit), as the X835 that the program's windows, the printed explanation of benefits
// and the tool tips show: they are the same code either way, and nothing is taken apart here. What becomes of a claim (entered, a part missing, supplemental) is the API's word (EraClaimState).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using EraAdjustment=OpenPmsDentalBusiness.Api.EraAdjustment;
using EraAmount=OpenPmsDentalBusiness.Api.EraAmount;
using EraClaim=OpenPmsDentalBusiness.Api.EraClaim;
using EraMessage=OpenPmsDentalBusiness.Api.EraMessage;
using EraName=OpenPmsDentalBusiness.Api.EraName;
using EraProcedure=OpenPmsDentalBusiness.Api.EraProcedure;
using EraUnreadable=OpenPmsDentalBusiness.Api.EraUnreadable;

namespace OpenPmsDentalBusiness {
	///<summary>What the OpenPMS API says of a claim of an ERA and of the claim that it is matched with. Replaced as a whole when it is read again.</summary>
	public sealed class EraClaimState {
		public bool IsEntered { get; set; }
		public bool MayBeEntered { get; set; }
		public bool IsSupplemental { get; set; }
		public EraMissing Missing { get; set; }=new EraMissing();
		///<summary>The API says what stood on the claim before (feature TypedPayments): PaidBefore and EnterRestIn are its words then, and the program does not work them out from the rows.</summary>
		public bool IsPaidBeforeKnown { get; set; }
		///<summary>What was paid on the claim before this ERA is entered, of which Open PMS doesn't know the ERA. 0 for none.</summary>
		public decimal PaidBefore { get; set; }
		///<summary>TypedPayments.InPaymentWindow, or "Claim". "": nothing is left to enter, or the API doesn't say.</summary>
		public string EnterRestIn { get; set; }="";
		///<summary>Null: none is matched, or it is gone. The members that the API answers.</summary>
		public Claim? Claim { get; set; }
		public string CarrierName { get; set; }="";
		///<summary>The patient of the matched claim: number and name.</summary>
		public Patient? Patient { get; set; }
		///<summary>The payer's patient has another name than the matched claim's.</summary>
		public bool DoNamesDiffer { get; set; }
		///<summary>Read for the report only, and with a claim.</summary>
		public EraDataSums? Sums { get; set; }
		///<summary>Read for the report only: the claims for the same procedures that are not sent yet.</summary>
		public bool HasUnsentClaims { get; set; }
	}

	public partial class X835 {
		///<summary>Stands for a text of the message that cannot be read and is not in the answer.</summary>
		private const string TEXT_NOT_READ="?";

		///<summary>What was asked for, when the API read the ERA. Null: from the message.</summary>
		[System.Xml.Serialization.XmlIgnore,Newtonsoft.Json.JsonIgnore]
		public Api.ClaimsArea.EraQuestion? QuestionOfApi { get; internal set; }

		///<summary>Read for a print that the API has entered in the Audit Trail with it (getEraEdit.PrintEntered): the program writes no line of its own.</summary>
		[System.Xml.Serialization.XmlIgnore,Newtonsoft.Json.JsonIgnore]
		public bool IsPrintEntered { get; internal set; }

		///<summary>The payment as the API read it. listEraClaimStates: one for each claim of the message, in its order.</summary>
		internal static X835 FromApi(Etrans etrans,EraMessage eraMessage,List<EraClaimState> listEraClaimStates) {
			X835 x835=new X835 { EtransSource=etrans,_tranSetId=eraMessage.TransactionSet,_controlId=eraMessage.TransactionSet.Split(' ')[0],
				_transactionHandlingDescript=eraMessage.Handling.Descript??"",_insPaid=eraMessage.AmountIfKnown??0,_isCredit=eraMessage.IsCredit,PaymentMethodCode=eraMessage.Method.Code,
				_payMethodDescript=eraMessage.Method.Descript??"",_accountNumReceiving=eraMessage.AccountDigits,_dateEffective=ToDate(eraMessage.DateEffective),_transRefNum=eraMessage.TraceNumber,
				_payerName=eraMessage.Payer.Name,_payerId=eraMessage.Payer.Number,_payerAddress=eraMessage.Payer.Address,_payerCity=eraMessage.Payer.City,_payerState=eraMessage.Payer.State,
				_payerZip=eraMessage.Payer.Zip,_payeeName=eraMessage.Payee.Name,_payeeIdType=eraMessage.Payee.NumberKind,_payeeId=eraMessage.Payee.Number };
			//The window shows the first that is there, and that is the first of these three.
			x835.PayerContactInfoBL=eraMessage.Payer.Contacts.Select(x => x.Text).FirstOrDefault(x => x!="")??"";
			List<EraNotRead> listEraNotReads=eraMessage.Unreadable.ConvertAll(MakeNotRead);
			x835.ListNotRead=listEraNotReads.FindAll(x => x.ClpSegmentIndex==null);
			x835._listProvAdjustments=eraMessage.ProviderAdjustments.ConvertAll(x => new Hx835_ProvAdj { Npi=x.Npi,DateFiscalPeriod=ToDate(x.DateFiscalPeriod),ReasonCode=x.Reason.Code,
				ReasonCodeDescript=x.Reason.Descript??"",RefIdentification=x.Reference,AdjAmt=x.AmountIfKnown??0,AmountNotRead=x.AmountIfKnown==null ? TEXT_NOT_READ : "" });
			x835._listClaimsPaid=new List<Hx835_Claim>();
			for(int i=0;i<eraMessage.Claims.Count;i++) {
				Hx835_Claim hx835_Claim=x835.MakeClaim(eraMessage.Claims[i],listEraNotReads.FindAll(x => x.ClpSegmentIndex==eraMessage.Claims[i].ClpSegmentIndex));
				hx835_Claim.SetState(eraMessage.Claims[i],listEraClaimStates[i]);
				x835._listClaimsPaid.Add(hx835_Claim);
			}
			for(int i=0;i<eraMessage.Claims.Count;i++) {
				Hx835_Claim hx835_Claim=x835._listClaimsPaid[i];
				hx835_Claim.ListOtherSplitClaims=x835._listClaimsPaid.FindAll(x => x!=hx835_Claim && eraMessage.Claims[i].SplitWith.Contains(x.ClpSegmentIndex));
				hx835_Claim.IsSplitClaim=hx835_Claim.ListOtherSplitClaims.Count>0;
			}
			x835.ClearSegments();
			return x835;
		}

		///<summary>The same payment read again: the claims of this X835 stay, as rows of a window stand for them, and take over their match and state. False: it is another message by now.</summary>
		public bool TryTakeOver(X835 x835New) {
			if(_listClaimsPaid.Count!=x835New._listClaimsPaid.Count || _tranSetId!=x835New._tranSetId || _listClaimsPaid.Where((x,i) => x.ClpSegmentIndex!=x835New._listClaimsPaid[i].ClpSegmentIndex).Any()) {
				return false;
			}
			for(int i=0;i<_listClaimsPaid.Count;i++) {
				Hx835_Claim hx835_ClaimNew=x835New._listClaimsPaid[i];
				_listClaimsPaid[i].StateOfApi=hx835_ClaimNew.StateOfApi;
				_listClaimsPaid[i].ClaimNum=hx835_ClaimNew.ClaimNum;
				_listClaimsPaid[i].IsAttachedToClaim=hx835_ClaimNew.IsAttachedToClaim;
			}
			return true;
		}

		private static DateTime ToDate(DateOnly? dateOnly) {
			return dateOnly?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue;
		}

		private static EraNotRead MakeNotRead(EraUnreadable eraUnreadable) {
			return new EraNotRead { Kind=Enum.GetNames<EnumEraNotReadKind>().Contains(eraUnreadable.Kind) ? Enum.Parse<EnumEraNotReadKind>(eraUnreadable.Kind) : EnumEraNotReadKind.Segment,
				Place=eraUnreadable.Place,SegmentIndex=eraUnreadable.SegmentIndex,ClpSegmentIndex=eraUnreadable.ClpSegmentIndex,SvcSegmentIndex=eraUnreadable.SvcSegmentIndex,
				Text=eraUnreadable.Text??"",WordsOfApi=eraUnreadable.Words };
		}

		private static Hx835_Name MakeName(EraName eraName) {
			return new Hx835_Name { Fname=eraName.FName,Mname=eraName.MiddleName,Lname=eraName.LName,Suffix=eraName.Suffix,SubscriberId=eraName.SubscriberId,SubscriberIdTypeDesc=eraName.SubscriberIdKind };
		}

		private static List<Hx835_Adj> MakeAdjustments(List<EraAdjustment> listEraAdjustments) {
			return listEraAdjustments.ConvertAll(x => new Hx835_Adj { AdjCode=x.Group.Code,AdjustRemarks=x.Group.Descript??"",ReasonCode=x.Reason?.Code,ReasonDescript=x.Reason?.Descript??"",
				AdjAmt=x.AmountIfKnown??0,AmountNotRead=x.AmountIfKnown==null ? TEXT_NOT_READ : "",IsDeductible=x.IsDeductible });
		}

		private static List<Hx835_Info> MakeSupplemental(List<EraAmount> listEraAmounts) {
			return listEraAmounts.ConvertAll(x => new Hx835_Info { FieldName=x.Name,FieldValue=x.AmountIfKnown?.ToString("f2")??"",IsNotRead=x.AmountIfKnown==null });
		}

		///<summary>The text of the amount that stands at this place and cannot be read; "" when it can.</summary>
		private static string GetNotRead(List<EraNotRead> listEraNotReads,string place,bool isKnown) {
			if(isKnown) {
				return "";
			}
			string text=listEraNotReads.Find(x => x.Kind==EnumEraNotReadKind.Amount && x.Place==place)?.Text??"";
			return text=="" ? TEXT_NOT_READ : text;
		}

		private Hx835_Claim MakeClaim(EraClaim eraClaim,List<EraNotRead> listEraNotReads) {
			Hx835_Claim hx835_Claim=new Hx835_Claim { Era=this,ClpSegmentIndex=eraClaim.ClpSegmentIndex,Npi=eraClaim.ProviderNpi??"",ClaimTrackingNumber=eraClaim.ControlNumber,
				PayerControlNumber=eraClaim.PayerControlNumber,CodeClp02=eraClaim.Status.Code,StatusCodeDescript=eraClaim.Status.Descript??"",IsPreauth=eraClaim.IsPreauth,IsReversal=eraClaim.IsReversal,
				ClaimFee=eraClaim.FeeIfKnown??0,InsPaid=eraClaim.PaidIfKnown??0,PreAuthInsEst=eraClaim.PreauthEstimateIfKnown??0,PatientRespAmt=eraClaim.PatientResponsibilityIfKnown??0,
				PatientPortionAmt=eraClaim.PatientPortionIfKnown??0,PatientDeductAmt=eraClaim.DeductibleIfKnown??0,WriteoffAmt=eraClaim.WriteoffIfKnown??0,AllowedAmt=eraClaim.AllowedIfKnown??0,
				PatientName=MakeName(eraClaim.Patient),SubscriberName=MakeName(eraClaim.Subscriber),DateServiceStart=ToDate(eraClaim.DateServiceFrom),DateServiceEnd=ToDate(eraClaim.DateServiceTo),
				DatePayerReceived=ToDate(eraClaim.DatePayerReceived),ListClaimAdjustments=MakeAdjustments(eraClaim.Adjustments),ListSupplementalInfo=MakeSupplemental(eraClaim.Supplemental),
				ListAdjudicationInfo=eraClaim.Adjudication.ConvertAll(x => new Hx835_Info { FieldName=x.Name,FieldValue=x.ValueIfKnown??"",IsNotRead=x.ValueIfKnown==null,IsRemarkCode=x.IsRemark }),
				DateReceived=DateReceived,ListNotRead=listEraNotReads,InsPaidNotRead=GetNotRead(listEraNotReads,"CLP04",eraClaim.PaidIfKnown!=null) };
			hx835_Claim.ListProcs=eraClaim.Procedures.ConvertAll(x => MakeProc(hx835_Claim,x,listEraNotReads.FindAll(y => y.SvcSegmentIndex==x.SegmentIndex)));
			//A date that cannot be read is null in the answer. The claim's own or, when it has none, those of its lines.
			hx835_Claim.IsDateServiceNotRead=(eraClaim.DateServiceFrom==null || eraClaim.DateServiceTo==null) && listEraNotReads.Exists(x => x.Kind==EnumEraNotReadKind.Date);
			foreach(Hx835_Proc hx835_Proc in hx835_Claim.ListProcs.Where(x => x.DateServiceStart==DateTime.MinValue)) {
				hx835_Proc.IsDateServiceNotRead|=hx835_Claim.IsDateServiceNotRead;
			}
			hx835_Claim.ClaimAdjustmentTotal=hx835_Claim.ListClaimAdjustments.Sum(x => x.AdjAmt);
			return hx835_Claim;
		}

		private static Hx835_Proc MakeProc(Hx835_Claim hx835_Claim,EraProcedure eraProcedure,List<EraNotRead> listEraNotReads) {
			Hx835_Proc hx835_Proc=new Hx835_Proc { ClaimPaid=hx835_Claim,SvcSegmentIndex=eraProcedure.SegmentIndex,ProcCodeAdjudicated=eraProcedure.CodeAdjudicated,ProcCodeBilled=eraProcedure.CodeBilled,
				ProcFee=eraProcedure.FeeIfKnown??0,InsPaid=eraProcedure.PaidIfKnown??0,PreAuthInsEst=eraProcedure.PreauthEstimateIfKnown??0,PatRespTotal=eraProcedure.PatientResponsibilityIfKnown??0,
				PatientPortionAmt=eraProcedure.PatientPortionIfKnown??0,DeductibleAmt=eraProcedure.DeductibleIfKnown??0,WriteoffAmt=eraProcedure.WriteoffIfKnown??0,AllowedAmt=eraProcedure.AllowedIfKnown??0,
				DateServiceStart=ToDate(eraProcedure.DateServiceFrom),DateServiceEnd=ToDate(eraProcedure.DateServiceTo),ProcNum=eraProcedure.ProcNum??0,PlanOrdinal=eraProcedure.Ordinal??0,
				PlanNum=eraProcedure.PlanNum??0,ListProcAdjustments=MakeAdjustments(eraProcedure.Adjustments),ListSupplementalInfo=MakeSupplemental(eraProcedure.Supplemental),
				ListRemarks=eraProcedure.Remarks.ConvertAll(x => new Hx835_Remark(x.Code,x.Descript??"")),ListNotRead=listEraNotReads,
				InsPaidNotRead=GetNotRead(listEraNotReads,"SVC03",eraProcedure.PaidIfKnown!=null) };
			hx835_Proc.HasDateServiceStart=eraProcedure.DateServiceFrom!=null;
			hx835_Proc.HasDateServiceEnd=eraProcedure.DateServiceTo!=null;
			hx835_Proc.IsDateServiceNotRead=listEraNotReads.Exists(x => x.Kind==EnumEraNotReadKind.Date);
			if(eraProcedure.Procedure!=null) {
				hx835_Proc.ProcedureOfApi=new Procedure { ProcNum=hx835_Proc.ProcNum,CodeNum=eraProcedure.Procedure.CodeNum,ProcDate=ToDate(eraProcedure.Procedure.ProcDate),Surf=eraProcedure.Procedure.Surf,
					ToothNum=eraProcedure.Procedure.ToothNum };
			}
			SetDatesOfClaim(hx835_Proc,hx835_Claim.DateServiceStart,hx835_Claim.DateServiceEnd);
			return hx835_Proc;
		}
	}
}
