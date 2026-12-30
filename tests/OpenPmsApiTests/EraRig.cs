// READS-DEPOSITS, part 2 (docs/port-notes/READS-DEPOSITS.md, section 6): getEraEdit from a stand-in, by the specification: what X835 reads of a made-up message on this side, put into the answer's
// members, so that the program's reading of the answer can be held against its own reading of the message. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsApi.Tests {
	internal static class EraRig {
		///<summary>Two payments of one claim that the payer split, one with a line that has no number of ours; a reversal; a predetermination; adjustments of all kinds, remarks and provider adjustments.</summary>
		public const string MESSAGE="ISA*00*          *00*          *ZZ*810624427      *ZZ*113504607      *261120*1450*^*00501*000000001*0*P*:~GS*HP*810624427*113504607*20261120*1450*1*X*005010X221A1~"
			+"ST*835*0001~BPR*I*250.5*C*ACH*CCP*01*888999777*DA*24681012*1935665544**01*111333555*DA*144449876*20261121~TRN*1*TRACE-7*1810624427~DTM*405*20261120~"
			+"N1*PR*SAMPLE DENTAL PLAN*XV*77777~N3*1 EXAMPLE WAY*SUITE 2~N4*SAMPLEVILLE*WA*98000~PER*BL*TECHNICAL*TE*2065550101*EX*12~PER*CX**TE*2065550102~"
			+"N1*PE*SYNTHETIC DENTAL OFFICE*XX*1999999999~LX*1~TS3*1999999999*11*20261231*4*400~"
			+"CLP*55/1*1*300*150*50*12*PCN-1~CAS*OA*23*0~NM1*QC*1*EXAMPLETON*PAT*Q***MI*S-100~NM1*IL*1*EXAMPLETON*ALEX****34*000000001~MOA***MA15~DTM*232*20261101~DTM*233*20261102~DTM*050*20261110~AMT*AU*200~"
			+"SVC*AD:D0120*100*80**1~DTM*472*20261101~CAS*CO*45*10~CAS*PR*1*5**2*5~REF*6R*x901/1/71~AMT*B6*90~LQ*HE*N130~"
			+"SVC*AD:D1110*200*70**1*AD:D1120~DTM*472*20261102~CAS*PR*2*40~CAS*PI*45*90~"
			+"CLP*55/1*1*120*60.5*0*12*PCN-2~NM1*QC*1*EXAMPLETON*PAT*Q***MI*S-100~SVC*AD:D0220*120*60.5~DTM*472*20261102~CAS*CO*45*59.5~"
			+"CLP*56/1*22*-80*-80*0*12*PCN-3~NM1*QC*1*SAMPLETON*BO~SVC*AD:D0230*-80*-80~DTM*472*20261001~"
			+"CLP*57/1*25*500*0*100*12*PCN-4~CAS*CO*45*20~NM1*QC*1*SAMPLETON*CY~SVC*AD:D2740*500*0~CAS*OA*101*380~CAS*PR*2*100~"
			+"PLB*1999999999*20261231*WO:REF-9*30*72:X*-150~SE*60*0001~GE*1*1~IEA*1*000000001~";

		public static B835 Read(string message) {
			Etrans etrans=new Etrans { EtransNum=31,Etype=EtransType.ERA_835,DateTimeTrans=new DateTime(2026,11,20,14,50,0),EtransMessageTextNum=32,Note="Sample note",TranSetId835="0001",AckCode="",CarrierNameRaw="",
				PatientNameRaw="" };
			//Attached to a claim each, so that X835 asks no database.
			List<Etrans835Attach> listAttaches=new X12object(message).FunctGroups[0].Transactions[0].Segments.Where(x => x.SegmentID=="CLP")
				.Select((x,i) => new Etrans835Attach { EtransNum=31,ClaimNum=81+i,ClpSegmentIndex=x.SegmentIndex }).ToList();
			return new B835(etrans,new X835(etrans,message,"0001",listAttaches));
		}

		///<summary>An ERA as the program reads it from the message.</summary>
		public sealed class B835 {
			public Etrans Etrans { get; }
			public X835 X835 { get; }

			public B835(Etrans etrans,X835 x835) {
				Etrans=etrans;
				X835=x835;
			}
		}

		#region The answer
		private static string? ToDate(DateTime dateTime) {
			return dateTime.Year<1880 ? null : dateTime.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
		}

		private static JsonArray ToArray(IEnumerable<JsonNode?> nodes) {
			return new JsonArray(nodes.ToArray());
		}

		private static JsonObject MakeCode(string? code,string? descript) {
			return new JsonObject { ["Code"]=code??"",["Descript"]=descript };
		}

		///<summary>0 and named when it cannot be read.</summary>
		private static JsonObject WithAmounts(JsonObject jsonObject,params (string name,decimal amount,bool isKnown)[] arrayAmounts) {
			foreach((string name,decimal amount,bool isKnown) in arrayAmounts) {
				jsonObject[name]=isKnown ? amount : 0;
			}
			jsonObject["UnknownAmounts"]=ToArray(arrayAmounts.Where(x => !x.isKnown).Select(x => (JsonNode?)x.name));
			return jsonObject;
		}

		private static JsonObject MakeName(Hx835_Name name) {
			return new JsonObject { ["LName"]=name.Lname,["FName"]=name.Fname,["MiddleName"]=name.Mname,["Suffix"]=name.Suffix,["SubscriberId"]=name.SubscriberId,["SubscriberIdKind"]=name.SubscriberIdTypeDesc };
		}

		private static JsonArray MakeAdjustments(IEnumerable<Hx835_Adj> adjustments) {
			return ToArray(adjustments.Select(x => WithAmounts(new JsonObject { ["Group"]=MakeCode(x.AdjCode,x.AdjustRemarks),["IsDeductible"]=x.IsDeductible,
				["Reason"]=x.ReasonCode==null ? null : MakeCode(x.ReasonCode,x.ReasonDescript) },("Amount",x.AdjAmt,x.AmountNotRead==""))));
		}

		private static JsonArray MakeSupplemental(IEnumerable<Hx835_Info> infos) {
			return ToArray(infos.Select(x => WithAmounts(new JsonObject { ["Name"]=x.FieldName },("Amount",x.IsNotRead ? 0 : decimal.Parse(x.FieldValue,CultureInfo.CurrentCulture),!x.IsNotRead))));
		}

		private static (string,decimal,bool) Of(string name,Hx835_Claim claim,EnumEraAmount amount,decimal value) {
			return (name,value,EraShown.IsKnown(claim,amount));
		}

		private static (string,decimal,bool) Of(string name,Hx835_Proc proc,EnumEraAmount amount,decimal value) {
			return (name,value,EraShown.IsKnown(proc,amount));
		}

		private static JsonObject MakeProcedure(Hx835_Proc proc) {
			bool hasDate=!proc.IsDateServiceNotRead;
			return WithAmounts(new JsonObject { ["SegmentIndex"]=proc.SvcSegmentIndex,["CodeAdjudicated"]=proc.ProcCodeAdjudicated,["CodeBilled"]=proc.ProcCodeBilled,
				["DateServiceFrom"]=hasDate ? ToDate(proc.DateServiceStart) : null,["DateServiceTo"]=hasDate ? ToDate(proc.DateServiceEnd) : null,["ProcNum"]=proc.ProcNum==0 ? null : (JsonNode)proc.ProcNum,
				["Ordinal"]=proc.PlanOrdinal==0 ? null : (JsonNode)(int)proc.PlanOrdinal,["PlanNum"]=proc.PlanNum==0 ? null : (JsonNode)proc.PlanNum,
				["Procedure"]=proc.ProcNum==0 ? null : new JsonObject { ["CodeNum"]=5,["ProcDate"]="2026-11-01",["Surf"]="",["ToothNum"]="3" },
				["Adjustments"]=MakeAdjustments(proc.ListProcAdjustments),["Supplemental"]=MakeSupplemental(proc.ListSupplementalInfo),["Remarks"]=ToArray(proc.ListRemarks.Select(x => MakeCode(x.Code,x.Value))) },
				Of("Fee",proc,EnumEraAmount.Fee,proc.ProcFee),Of("Paid",proc,EnumEraAmount.InsPaid,proc.InsPaid),Of("PreauthEstimate",proc,EnumEraAmount.PreAuthInsEst,proc.PreAuthInsEst),
				Of("PatientResponsibility",proc,EnumEraAmount.PatientResp,proc.PatRespTotal),Of("PatientPortion",proc,EnumEraAmount.PatientPortion,proc.PatientPortionAmt),
				Of("Deductible",proc,EnumEraAmount.Deductible,proc.DeductibleAmt),Of("Writeoff",proc,EnumEraAmount.Writeoff,proc.WriteoffAmt),Of("Allowed",proc,EnumEraAmount.Allowed,proc.AllowedAmt));
		}

		private static JsonObject MakeClaim(X835 x835,Hx835_Claim claim) {
			bool hasDate=!claim.IsDateServiceNotRead;
			return WithAmounts(new JsonObject { ["ClpSegmentIndex"]=claim.ClpSegmentIndex,["ProviderNpi"]=claim.Npi=="" ? null : claim.Npi,["ControlNumber"]=claim.ClaimTrackingNumber,
				["PayerControlNumber"]=claim.PayerControlNumber,["Status"]=MakeCode(claim.CodeClp02,claim.StatusCodeDescript),["IsPreauth"]=claim.IsPreauth,["IsReversal"]=claim.IsReversal,
				["Patient"]=MakeName(claim.PatientName),["Subscriber"]=MakeName(claim.SubscriberName),["DateServiceFrom"]=hasDate ? ToDate(claim.DateServiceStart) : null,
				["DateServiceTo"]=hasDate ? ToDate(claim.DateServiceEnd) : null,["DatePayerReceived"]=ToDate(claim.DatePayerReceived),["Adjustments"]=MakeAdjustments(claim.ListClaimAdjustments),
				["Adjudication"]=ToArray(claim.ListAdjudicationInfo.Select(x => new JsonObject { ["Name"]=x.FieldName,["Value"]=x.GetValueShown(),["IsRemark"]=x.IsRemarkCode,
					["UnknownAmounts"]=x.IsNotRead ? new JsonArray("Value") : new JsonArray() })),
				["Supplemental"]=MakeSupplemental(claim.ListSupplementalInfo),["Procedures"]=ToArray(claim.ListProcs.Select(MakeProcedure)),
				["SplitWith"]=ToArray(x835.ListClaimsPaid.Where(x => x!=claim && x.ClaimTrackingNumber==claim.ClaimTrackingNumber).Select(x => (JsonNode)x.ClpSegmentIndex)),
				["MatchKind"]="Attached",["Claim"]=new JsonObject { ["ClaimNum"]=claim.ClaimNum,["PatNum"]=7,["ClinicNum"]=3,["ClaimType"]="P",["ClaimStatus"]="S",["DateService"]="2026-11-01",["ClaimFee"]=300,
					["PlanNum"]=71,["CarrierName"]="Sample Dental Plan" },
				["DoNamesDiffer"]=false,["IsEntered"]=false,["MayBeEntered"]=false,["IsSupplemental"]=false,["CarcHolds"]=new JsonArray() },
				Of("Fee",claim,EnumEraAmount.Fee,claim.ClaimFee),Of("Paid",claim,EnumEraAmount.InsPaid,claim.InsPaid),Of("PreauthEstimate",claim,EnumEraAmount.PreAuthInsEst,claim.PreAuthInsEst),
				Of("PatientResponsibility",claim,EnumEraAmount.PatientResp,claim.PatientRespAmt),Of("PatientPortion",claim,EnumEraAmount.PatientPortion,claim.PatientPortionAmt),
				Of("Deductible",claim,EnumEraAmount.Deductible,claim.PatientDeductAmt),Of("Writeoff",claim,EnumEraAmount.Writeoff,claim.WriteoffAmt),Of("Allowed",claim,EnumEraAmount.Allowed,claim.AllowedAmt),
				("NotEnteredPaid",0,true));
		}

		///<summary>getEraEdit's answer. Each claim is matched with a claim of the patient 7 and not entered; a test changes what it wants.</summary>
		public static JsonObject MakeAnswer(B835 b835) {
			X835 x835=b835.X835;
			JsonObject jsonObjectEtrans=ApiRowValues.ToJson(ApiRowTables.Get<Etrans>(),b835.Etrans);
			jsonObjectEtrans["ETag"]="\"era-1\"";
			List<EraNotRead> listNotRead=x835.ListNotRead.Concat(x835.ListClaimsPaid.SelectMany(x => x.ListNotRead)).OrderBy(x => x.SegmentIndex).ToList();
			JsonObject jsonObjectMessage=WithAmounts(new JsonObject { ["TransactionSet"]="0001",["Handling"]=MakeCode("I",x835.TransactionHandlingDescript),["IsCredit"]=x835.IsCredit,
				["Method"]=MakeCode(x835.PaymentMethodCode,x835.PayMethodDescript),["AccountDigits"]=x835.AccountNumReceiving,["DateEffective"]=ToDate(x835.DateEffective),["TraceNumber"]=x835.TransRefNum,
				["Payer"]=new JsonObject { ["Name"]=x835.PayerName,["Number"]=x835.PayerId,["Address"]=x835.PayerAddress,["City"]=x835.PayerCity,["State"]=x835.PayerState,["Zip"]=x835.PayerZip,
					["Contacts"]=ToArray(new[] { ("Technical",x835.PayerContactInfoBL),("Business",x835.PayerContactInfoCX),("Web",x835.PayerContactInfoIC) }.Where(x => x.Item2!="")
						.Select(x => new JsonObject { ["Kind"]=x.Item1,["Text"]=x.Item2 })) },
				["Payee"]=new JsonObject { ["Name"]=x835.PayeeName,["NumberKind"]=x835.PayeeIdType,["Number"]=x835.PayeeId },
				["Claims"]=ToArray(x835.ListClaimsPaid.Select(x => MakeClaim(x835,x))),
				["ProviderAdjustments"]=ToArray(x835.ListProvAdjustments.Select(x => WithAmounts(new JsonObject { ["Npi"]=x.Npi,["DateFiscalPeriod"]=ToDate(x.DateFiscalPeriod),
					["Reason"]=MakeCode(x.ReasonCode,x.ReasonCodeDescript),["Reference"]=x.RefIdentification },("Amount",x.AdjAmt,x.AmountNotRead=="")))),
				["NotRead"]=new JsonArray(),
				["Unreadable"]=ToArray(listNotRead.Select(x => new JsonObject { ["Kind"]=x.Kind.ToString(),["Place"]=x.Place,["SegmentIndex"]=x.SegmentIndex,["ClpSegmentIndex"]=x.ClpSegmentIndex,
					["SvcSegmentIndex"]=x.SvcSegmentIndex,["Text"]=x.Text=="" ? null : x.Text,["Leaves"]=x.Leaves.ToString(),["Words"]=x.GetWords() })) },
				("Amount",x835.InsPaid,EraShown.Payment(x835)!=""),("ClaimsPaidSum",x835.ListClaimsPaid.Sum(x => x.InsPaid),EraShown.InsPaidSum(x835)!=""),
				("ProviderAdjustmentsSum",x835.ListProvAdjustments.Sum(x => x.AdjAmt),EraShown.ProvAdjustmentSum(x835)!=""),("Difference",0,EraShown.PaymentCalc(x835)!=""));
			return new JsonObject { ["Etrans"]=jsonObjectEtrans,["Summary"]=null,["Choices"]=new JsonArray(),["ChoicesReason"]=null,["ChoicesWords"]=null,["Message"]=jsonObjectMessage,["DeleteRefusal"]=null,
				["AutoProcessRefusal"]=null,["BatchRefusal"]="ClaimsNotReceived",
				["People"]=new JsonArray(new JsonObject { ["PatNum"]=7,["LName"]="Exampleton",["FName"]="Pat",["MiddleI"]="Q",["Preferred"]="" }),["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(7) } };
		}
		#endregion The answer

		#region What is shown
		///<summary>Everything that the ERA's windows show of it, line by line.</summary>
		public static List<string> Show(X835 x835) {
			string Join(params object?[] array) => string.Join(" | ",array);
			string Name(Hx835_Name name) => name.GetShown()+" / "+name.ToString();
			List<string> listLines=new List<string> {
				Join("ERA",x835.PayerName,x835.PayerId,x835.PayerAddress,x835.PayerCity,x835.PayerState,x835.PayerZip,x835.GetPayerContactInfo(),x835.PayeeName,x835.PayeeIdType,x835.PayeeId),
				Join("Payment",x835.TransactionHandlingDescript,x835.PayMethodDescript,x835.PaymentMethodCode,EraShown.Payment(x835),x835.IsCredit,x835.AccountNumReceiving,EraShown.Date(x835.DateEffective),x835.TransRefNum,
					x835.ControlId),
				Join("Sums",EraShown.InsPaidSum(x835),EraShown.ProvAdjustmentSum(x835),EraShown.PaymentCalc(x835)),
				Join("Said",EraNotRead.GetTextEra(x835)),
			};
			listLines.AddRange(x835.ListProvAdjustments.Select(x => Join("Provider adjustment",x.Npi,x.GetFiscalPeriodShown(),x.ReasonCode,x.ReasonCodeDescript,x.RefIdentification,x.GetAmountShown())));
			foreach(Hx835_Claim claim in x835.ListClaimsPaid) {
				listLines.Add(Join("Claim",claim.ClpSegmentIndex,claim.Npi,claim.ClaimTrackingNumber,claim.PayerControlNumber,claim.CodeClp02,claim.StatusCodeDescript,claim.IsPreauth,claim.IsReversal,
					Name(claim.PatientName),Name(claim.SubscriberName),EraShown.DatesService(claim),EraShown.Date(claim.DatePayerReceived),EraShown.InsPaidCalc(claim),EraShown.Sum(claim.ListClaimAdjustments),
					claim.GetRemarks(),EraNotRead.GetTextClaims(new List<Hx835_Claim> { claim }),claim.GetOtherNotDetachedSplitClaims().Count,claim.InsPaidNotRead!="",claim.ClaimNum,claim.ClaimStatus));
				listLines.Add(Join(Enum.GetValues<EnumEraAmount>().Select(x => (object?)(x+" "+EraShown.Amount(claim,x))).ToArray()));
				listLines.AddRange(claim.ListClaimAdjustments.Concat(claim.ListProcs.SelectMany(x => x.ListProcAdjustments))
					.Select(x => Join("Adjustment",x.AdjCode,x.AdjustRemarks,x.ReasonCode,x.ReasonDescript,x.IsDeductible,x.GetAmountShown())));
				listLines.AddRange(claim.ListAdjudicationInfo.Concat(claim.ListSupplementalInfo).Concat(claim.ListProcs.SelectMany(x => x.ListSupplementalInfo)).Select(x => Join("Info",x.FieldName,x.GetValueShown(),
					x.IsRemarkCode)));
				foreach(Hx835_Proc proc in claim.ListProcs) {
					listLines.Add(Join("Line",proc.SvcSegmentIndex,proc.ProcCodeAdjudicated,proc.ProcCodeBilled,EraShown.DatesService(proc),EraShown.InsPaidCalc(proc),proc.GetRemarks(),proc.ProcNum,proc.PlanOrdinal,
						proc.PlanNum,proc.InsPaidNotRead!=""));
					listLines.Add(Join(Enum.GetValues<EnumEraAmount>().Select(x => (object?)(x+" "+EraShown.Amount(proc,x))).ToArray()));
				}
			}
			return listLines;
		}
		#endregion What is shown
	}
}
