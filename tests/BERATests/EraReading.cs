#nullable enable
// What X835 reads of an ERA, written down as JSON, field by field, so that the OpenPMS API's reader can be compared with it (docs/port-notes/READS-DEPOSITS.md, R1).
// X835 does not say what it steps over, so this goes through the segments once more, by the rules of X835.ProcessMessage and the places and counts of what it read; where the two
// do not agree, it throws.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness;

namespace BERATests {
	public sealed class EraReading {
		public const int FORM=1;

		private readonly List<X12Segment> _listSegments;
		private readonly X835 _x835;
		///<summary>The segments of which something was read, and of these the elements (part 0) and parts that were read.</summary>
		private readonly HashSet<X12Segment> _hashSetSegments=new HashSet<X12Segment>();
		private readonly HashSet<(X12Segment,int element,int part)> _hashSetRead=new HashSet<(X12Segment,int element,int part)>();
		private int _idx;

		private EraReading(X835 x835,X12Transaction transaction) {
			_x835=x835;
			_listSegments=transaction.Segments;
		}

		///<summary>The form as text: UTF-8, one blank for each level, lines ended by a line feed.</summary>
		public static string ToText(JsonNode jsonNode) {
			return jsonNode.ToJsonString(new JsonSerializerOptions { WriteIndented=true,IndentSize=1,NewLine="\n",Encoder=JavaScriptEncoder.UnsafeRelaxedJsonEscaping })+"\n";
		}

		public static JsonObject Read(string messageText) {
			JsonArray arrayTransactions=new JsonArray();
			JsonArray arrayNotRead=new JsonArray();
			JsonObject jsonFile=new JsonObject { ["Form"]=FORM,["IsRefused"]=false,["Transactions"]=arrayTransactions,["NotRead"]=arrayNotRead };
			X12object x12object;
			try {
				x12object=new X12object(messageText);
			}
			catch(Exception ex) when(IsRefusal(ex)) {
				jsonFile["IsRefused"]=true;
				return jsonFile;
			}
			List<X12Transaction> listTransactions=EraTransactions.GetAll(x12object);
			List<string> listTranSetIds=x12object.GetTranSetIds();
			for(int i=0;i<listTransactions.Count;i++) {
				arrayTransactions.Add(ReadTransaction(messageText,listTranSetIds[i],listTransactions[i]));
			}
			//what else is in the file
			foreach(X12Transaction transaction in x12object.FunctGroups.SelectMany(x => x.Transactions??new List<X12Transaction>()).Where(x => !listTransactions.Contains(x))) {
				foreach(X12Segment segment in transaction.Segments??new List<X12Segment>()) {
					arrayNotRead.Add(Whole(segment));
				}
			}
			return jsonFile;
		}

		private static JsonObject ReadTransaction(string messageText,string tranSetId,X12Transaction transaction) {
			JsonObject jsonTransaction=new JsonObject { ["TransactionSet"]=Text(tranSetId),["IsRefused"]=false };
			//Attached to a claim each, so that X835 asks no database.
			List<Etrans835Attach> listAttaches=transaction.Segments.Where(x => x.SegmentID=="CLP").Select(x => new Etrans835Attach { EtransNum=1,ClaimNum=1,ClpSegmentIndex=x.SegmentIndex }).ToList();
			X835 x835;
			try {
				x835=new X835(new Etrans { EtransNum=1 },messageText,tranSetId,listAttaches);
			}
			catch(Exception ex) when(IsRefusal(ex)) {
				jsonTransaction["IsRefused"]=true;
				return jsonTransaction;
			}
			new EraReading(x835,transaction).Fill(jsonTransaction);
			return jsonTransaction;
		}

		///<summary>What a message that is not as expected makes the reader throw. An error of a test's own shows.</summary>
		private static bool IsRefusal(Exception ex) {
			return ex is ApplicationException || ex is ArgumentException || ex is IndexOutOfRangeException || ex is FormatException || ex is NullReferenceException || ex is OverflowException;
		}

		#region The transaction
		private void Fill(JsonObject json) {
			//By their names, as X835 takes them.
			X12Segment? segmentBpr=null;
			X12Segment? segmentTrn=null;
			string party="";
			HashSet<string> hashSetOnce=new HashSet<string>();
			Dictionary<string,X12Segment> dictContacts=new Dictionary<string,X12Segment>();
			for(;_idx<_listSegments.Count && !new[] { "LX","TS3","TS2","CLP","PLB" }.Contains(_listSegments[_idx].SegmentID);_idx++) {
				X12Segment segment=_listSegments[_idx];
				if(Is("BPR") && segmentBpr==null) {
					segmentBpr=segment;
					MarkRead(segment,1,2,3,4,15,16);
				}
				else if(Is("TRN") && segmentTrn==null) {
					segmentTrn=segment;
					MarkRead(segment,2);
				}
				else if(Is("N1") && hashSetOnce.Add("N1"+Is("N1","PE"))) {
					party=Is("N1","PE") ? "PE" : "PR";
					MarkRead(segment,party=="PE" ? new[] { 1,2,3,4 } : new[] { 1,2,4 });
				}
				else if((Is("N3") || Is("N4")) && party=="PR" && hashSetOnce.Add(segment.SegmentID)) {
					MarkRead(segment,Is("N3") ? new[] { 1,2 } : new[] { 1,2,3 });
				}
				else if(Is("PER") && party!="PE" && new[] { "BL","CX","IC" }.Contains(segment.Get(1))) {
					dictContacts[segment.Get(1)]=segment;//the last one of a kind counts
				}
			}
			dictContacts.Values.ToList().ForEach(x => MarkRead(x,1,4,6,8));
			json["Handling"]=Code(segmentBpr?.Get(1),_x835.TransactionHandlingDescript);
			json["Amount"]=(segmentBpr?.Get(2)??"").Trim()=="" ? new JsonObject { ["Value"]=null,["Raw"]=null } : Amount(_x835.InsPaid,segmentBpr!.Get(2));
			json["IsCredit"]=_x835.IsCredit;
			json["Method"]=Code(_x835.PaymentMethodCode,_x835.PayMethodDescript);
			json["AccountDigits"]=Text(_x835.AccountNumReceiving);
			json["EffectiveDate"]=Date(_x835.DateEffective,segmentBpr?.Get(16));
			json["TraceNumber"]=Text(_x835.TransRefNum);
			json["Payer"]=new JsonObject { ["Name"]=Text(_x835.PayerName),["Number"]=Text(_x835.PayerId),["Address"]=Text(_x835.PayerAddress),["City"]=Text(_x835.PayerCity),
				["State"]=Text(_x835.PayerState),["Zip"]=Text(_x835.PayerZip),
				["Contacts"]=new JsonObject { ["BL"]=Text(_x835.PayerContactInfoBL),["CX"]=Text(_x835.PayerContactInfoCX),["IC"]=Text(_x835.PayerContactInfoIC) } };
			json["Payee"]=new JsonObject { ["Name"]=Text(_x835.PayeeName),["NumberKind"]=Text(_x835.PayeeIdType),["Number"]=Text(_x835.PayeeId) };
			List<JsonObject> listAdjustments=new List<JsonObject>();
			json["Claims"]=new JsonArray(ReadClaims(listAdjustments).ToArray<JsonNode?>());
			json["ProviderAdjustments"]=new JsonArray(listAdjustments.ToArray<JsonNode?>());
			json["Unreadable"]=new JsonArray(_x835.ListNotRead.Concat(_x835.ListClaimsPaid.SelectMany(x => x.ListNotRead)).OrderBy(x => x.SegmentIndex).Select(x => new JsonObject { ["Kind"]=x.Kind.ToString(),["Place"]=x.Place,
				["SegmentIndex"]=x.SegmentIndex,["ClpSegmentIndex"]=x.ClpSegmentIndex,["SvcSegmentIndex"]=x.SvcSegmentIndex,["Text"]=Text(x.Text),["Leaves"]=x.Leaves.ToString(),["Words"]=x.GetWords() })
				.ToArray<JsonNode?>());
			json["NotRead"]=new JsonArray(_listSegments.SelectMany(GetNotRead).ToArray<JsonNode?>());
		}

		private List<JsonObject> ReadClaims(List<JsonObject> listAdjustments) {
			List<JsonObject> listClaims=new List<JsonObject>();
			X12Segment? segmentTs3=null;//of the loop, for all of its claims
			while(true) {
				int idxStart=_idx;
				if(Is("LX")) {
					segmentTs3=null;
					_idx++;
				}
				if(Is("TS3")) {
					segmentTs3=_listSegments[_idx++];
				}
				SkipOne("TS2");
				if(Is("CLP")) {
					if(segmentTs3!=null) {
						MarkRead(segmentTs3,1);
					}
					listClaims.Add(ReadClaim(_x835.ListClaimsPaid[listClaims.Count]));
				}
				if(Is("PLB")) {
					ReadProviderAdjustments(listAdjustments);
				}
				if(_idx==idxStart) {
					if(_idx==_listSegments.Count) {
						break;
					}
					_idx++;//stepped over
				}
			}
			Check(listClaims.Count==_x835.ListClaimsPaid.Count,"the number of claims");
			Check(listAdjustments.Count==_x835.ListProvAdjustments.Count,"the number of provider adjustments");
			return listClaims;
		}

		private void ReadProviderAdjustments(List<JsonObject> listAdjustments) {
			X12Segment segment=Take(1,2);
			for(int i=3;i<segment.Elements.Length;i+=2) {
				Hx835_ProvAdj hx835_ProvAdj=_x835.ListProvAdjustments[listAdjustments.Count];
				MarkRead(segment,i+1);
				MarkPart(segment,i,1);
				MarkPart(segment,i,2);
				listAdjustments.Add(new JsonObject { ["Npi"]=Text(hx835_ProvAdj.Npi),["FiscalPeriod"]=Date(hx835_ProvAdj.DateFiscalPeriod,segment.Get(2)),
					["Reason"]=Code(hx835_ProvAdj.ReasonCode,hx835_ProvAdj.ReasonCodeDescript),["Reference"]=Text(hx835_ProvAdj.RefIdentification),
					["Amount"]=Amount(hx835_ProvAdj.AdjAmt,segment.Get(i+1)) });
			}
		}
		#endregion The transaction

		#region A claim
		private JsonObject ReadClaim(Hx835_Claim hx835_Claim) {
			int idxStart=_idx;
			X12Segment segmentClp=Take(1,2,3,4,5,7);
			Check(segmentClp.SegmentIndex==hx835_Claim.ClpSegmentIndex,"the place of a claim");
			//In any order, as X835 takes them. Of a kind that can be there once the last one counts.
			int idxEnd=idxStart+hx835_Claim.SegmentCount;
			HashSet<string> hashSetUnknown=new HashSet<string>();
			JsonArray arrayAdjustments=new JsonArray();
			JsonArray arraySupplemental=new JsonArray();
			JsonArray arrayProcedures=new JsonArray();
			X12Segment? segmentPatient=null;
			X12Segment? segmentSubscriber=null;
			X12Segment? segmentFrom=null;
			X12Segment? segmentTo=null;
			X12Segment? segmentReceived=null;
			while(_idx<idxEnd) {
				if(Is("SVC")) {
					arrayProcedures.Add(ReadProcedure(hx835_Claim.ListProcs[arrayProcedures.Count],hashSetUnknown));
					continue;
				}
				X12Segment segment=_listSegments[_idx];
				if(Is("CAS")) {
					bool isEstimateKnown=!hashSetUnknown.Contains("PreauthEstimate");
					ReadAdjustments(segment,hx835_Claim.ListClaimAdjustments,arrayAdjustments,hashSetUnknown);
					if(isEstimateKnown) {//X835 takes the estimate from the lines only
						hashSetUnknown.Remove("PreauthEstimate");
					}
				}
				else if(Is("NM1","QC")) {
					segmentPatient=segmentPatient??segment;//a second one is not expected
				}
				else if(Is("NM1","IL")) {
					segmentSubscriber=segmentSubscriber??segment;
				}
				else if(Is("MIA") && !_hashSetSegments.Overlaps(_listSegments.Skip(idxStart).Take(_idx-idxStart).Where(x => x.SegmentID=="MIA"))) {
					MarkRead(segment,Enumerable.Range(1,24).ToArray());
				}
				else if(Is("MOA") && !_hashSetSegments.Overlaps(_listSegments.Skip(idxStart).Take(_idx-idxStart).Where(x => x.SegmentID=="MOA"))) {
					MarkRead(segment,Enumerable.Range(1,9).ToArray());
				}
				else if(Is("DTM","232")) {
					segmentFrom=GetCounting(segmentFrom,segment);
				}
				else if(Is("DTM","233")) {
					segmentTo=GetCounting(segmentTo,segment);
				}
				else if(Is("DTM","050")) {
					segmentReceived=GetCounting(segmentReceived,segment);
				}
				else if(Is("AMT")) {
					ReadSupplemental(segment,hx835_Claim.ListSupplementalInfo,arraySupplemental);
				}
				_idx++;
			}
			MarkRead(segmentPatient,1,3,4,5,7,8,9);
			MarkRead(segmentSubscriber,1,3,4,5,7,8,9);
			foreach(X12Segment? segment in new[] { segmentFrom,segmentTo,segmentReceived }) {
				MarkRead(segment,1,2);
			}
			Check(arrayAdjustments.Count==hx835_Claim.ListClaimAdjustments.Count,"the number of adjustments");
			Check(arraySupplemental.Count==hx835_Claim.ListSupplementalInfo.Count,"the number of AMT");
			Check(arrayProcedures.Count==hx835_Claim.ListProcs.Count,"the number of lines");
			if(!IsReadable(segmentClp.Get(4)) || !IsReadable(segmentClp.Get(5)) || hashSetUnknown.Contains("PreauthEstimate")) {
				hashSetUnknown.Add("Allowed");
			}
			JsonArray arrayAdjudication=new JsonArray(hx835_Claim.ListAdjudicationInfo
				.Select(x => new JsonObject { ["Name"]=Text(x.FieldName),
					["Value"]=!x.IsRemarkCode && hx835_Claim.ListNotRead.Any(y => y.Kind==EnumEraNotReadKind.Amount && y.Place.StartsWith("M",StringComparison.Ordinal) && x.FieldValueRaw.StartsWith(y.Text,StringComparison.Ordinal))
						? null : Text(x.FieldValue),
					["Raw"]=Text(x.FieldValueRaw),["IsRemark"]=x.IsRemarkCode }).ToArray<JsonNode?>());
			Check(_idx-idxStart==hx835_Claim.SegmentCount,"the segments of a claim");
			return new JsonObject { ["Segment"]=hx835_Claim.ClpSegmentIndex,["SegmentCount"]=hx835_Claim.SegmentCount,["ProviderNpi"]=Text(hx835_Claim.Npi),
				["ControlNumber"]=Text(hx835_Claim.ClaimTrackingNumber),["Status"]=Code(hx835_Claim.CodeClp02,hx835_Claim.StatusCodeDescript),["IsPreauth"]=hx835_Claim.IsPreauth,
				["IsReversal"]=hx835_Claim.IsReversal,["Fee"]=Amount(hx835_Claim.ClaimFee,segmentClp.Get(3)),["Paid"]=Amount(hx835_Claim.InsPaid,segmentClp.Get(4)),
				["PatientResponsibility"]=Amount(hx835_Claim.PatientRespAmt,segmentClp.Get(5)),["PayerControlNumber"]=Text(hx835_Claim.PayerControlNumber),
				["Patient"]=Name(hx835_Claim.PatientName),["Subscriber"]=Name(hx835_Claim.SubscriberName),
				["ServiceFrom"]=Date(hx835_Claim.DateServiceStart,segmentFrom?.Get(2)),["ServiceTo"]=Date(hx835_Claim.DateServiceEnd,segmentTo?.Get(2)),
				["PayerReceived"]=Date(hx835_Claim.DatePayerReceived,segmentReceived?.Get(2)),["Adjustments"]=arrayAdjustments,["Adjudication"]=arrayAdjudication,
				["Supplemental"]=arraySupplemental,["Procedures"]=arrayProcedures,
				["Sums"]=new JsonObject { ["PatientPortion"]=Sum(hx835_Claim.PatientPortionAmt,hashSetUnknown,"PatientPortion"),["Deductible"]=Sum(hx835_Claim.PatientDeductAmt,hashSetUnknown,"Deductible"),["Writeoff"]=Sum(hx835_Claim.WriteoffAmt,hashSetUnknown,"Writeoff"),
					["PreauthEstimate"]=Sum(hx835_Claim.PreAuthInsEst,hashSetUnknown,"PreauthEstimate"),["Allowed"]=Sum(hx835_Claim.AllowedAmt,hashSetUnknown,"Allowed") },
				["SplitWith"]=new JsonArray(hx835_Claim.GetOtherNotDetachedSplitClaims().Select(x => (JsonNode?)x.ClpSegmentIndex).ToArray()) };
		}

		private JsonObject ReadProcedure(Hx835_Proc hx835_Proc,HashSet<string> hashSetUnknownClaim) {
			int idxStart=_idx;
			X12Segment segmentSvc=Take(2,3);
			foreach(int element in new[] { 1,6 }) {//the code; all of it without its type
				MarkPart(segmentSvc,element,segmentSvc.GetSubelements(element).Length>1 ? 2 : 1);
			}
			int idxEnd=idxStart+hx835_Proc.SegmentCount;
			HashSet<string> hashSetUnknown=new HashSet<string>();
			JsonArray arrayAdjustments=new JsonArray();
			JsonArray arraySupplemental=new JsonArray();
			X12Segment? segmentFrom=null;
			X12Segment? segmentTo=null;
			X12Segment? segmentOurNumber=null;
			for(;_idx<idxEnd;_idx++) {
				X12Segment segment=_listSegments[_idx];
				if(Is("DTM","151")) {
					segmentTo=segment;
				}
				else if(Is("DTM")) {//X835 takes any other date for the first one
					segmentFrom=segment;
				}
				else if(Is("CAS")) {
					ReadAdjustments(segment,hx835_Proc.ListProcAdjustments,arrayAdjustments,hashSetUnknown);
				}
				else if(Is("REF","6R")) {
					string number=segment.Get(2).ToLowerInvariant();
					if(number.StartsWith("p",StringComparison.Ordinal)
						|| ((number.StartsWith("x",StringComparison.Ordinal) || number.StartsWith("y",StringComparison.Ordinal)) && number.Split('/').Length==3))
					{
						segmentOurNumber=segment;
					}
				}
				else if(Is("AMT")) {
					ReadSupplemental(segment,hx835_Proc.ListSupplementalInfo,arraySupplemental);
				}
				else if(Is("LQ")) {
					MarkRead(segment,1,2);
				}
			}
			MarkRead(segmentFrom,1,2);
			MarkRead(segmentTo,1,2);
			if(hx835_Proc.ProcNum!=0 || hx835_Proc.PlanOrdinal!=0 || hx835_Proc.PlanNum!=0 || hx835_Proc.PartialPlanNum!=0) {//X835 did not give it up
				MarkRead(segmentOurNumber,1,2);
			}
			Check(arrayAdjustments.Count==hx835_Proc.ListProcAdjustments.Count,"the number of adjustments");
			Check(arraySupplemental.Count==hx835_Proc.ListSupplementalInfo.Count,"the number of AMT");
			hashSetUnknownClaim.UnionWith(hashSetUnknown);
			if(!IsReadable(segmentSvc.Get(3)) || hashSetUnknown.Contains("PreauthEstimate") || hashSetUnknown.Contains("PatientResponsibility")) {
				hashSetUnknown.Add("Allowed");
			}
			Check(_idx-idxStart==hx835_Proc.SegmentCount,"the segments of a procedure");
			return new JsonObject { ["Segment"]=segmentSvc.SegmentIndex,["Code"]=Text(hx835_Proc.ProcCodeAdjudicated),["CodeBilled"]=Text(hx835_Proc.ProcCodeBilled),
				["Fee"]=Amount(hx835_Proc.ProcFee,segmentSvc.Get(2)),["Paid"]=Amount(hx835_Proc.InsPaid,segmentSvc.Get(3)),
				["ServiceFrom"]=Date(hx835_Proc.DateServiceStart,segmentFrom?.Get(2)),["ServiceTo"]=Date(hx835_Proc.DateServiceEnd,segmentTo?.Get(2)),
				["ProcNum"]=hx835_Proc.ProcNum,["PlanOrdinal"]=hx835_Proc.PlanOrdinal,["PlanNum"]=hx835_Proc.PlanNum,["PartialPlanNum"]=hx835_Proc.PartialPlanNum,
				["Adjustments"]=arrayAdjustments,["Supplemental"]=arraySupplemental,
				["Remarks"]=new JsonArray(hx835_Proc.ListRemarks.Select(x => Code(x.Code,x.Value)).ToArray<JsonNode?>()),
				["Sums"]=new JsonObject { ["PatientResponsibility"]=Sum(hx835_Proc.PatRespTotal,hashSetUnknown,"PatientResponsibility"),["PatientPortion"]=Sum(hx835_Proc.PatientPortionAmt,hashSetUnknown,"PatientPortion"),["Deductible"]=Sum(hx835_Proc.DeductibleAmt,hashSetUnknown,"Deductible"),
					["Writeoff"]=Sum(hx835_Proc.WriteoffAmt,hashSetUnknown,"Writeoff"),["PreauthEstimate"]=Sum(hx835_Proc.PreAuthInsEst,hashSetUnknown,"PreauthEstimate"),["Allowed"]=Sum(hx835_Proc.AllowedAmt,hashSetUnknown,"Allowed") } };
		}

		///<summary>A pair without an amount or of 0 has no adjustment in X835's list.</summary>
		private void ReadAdjustments(X12Segment segment,List<Hx835_Adj> listAdjustments,JsonArray arrayAdjustments,HashSet<string> hashSetUnknown) {
			MarkRead(segment,1);
			for(int i=2;i<=17;i+=3) {
				bool isReadable=EraNotRead.TryReadAmount(segment.Get(i+1),out decimal amount);
				if(isReadable && amount==0) {
					continue;
				}
				Hx835_Adj hx835_Adj=listAdjustments[arrayAdjustments.Count];
				if(!isReadable) {
					AddUnknown(hx835_Adj,hashSetUnknown);
				}
				MarkRead(segment,i,i+1);
				arrayAdjustments.Add(new JsonObject { ["Group"]=new JsonObject { ["Code"]=Text(hx835_Adj.AdjCode),["Descript"]=Text(hx835_Adj.AdjustRemarks),["Raw"]=Text(segment.Get(1)) },
					["Reason"]=Code(hx835_Adj.ReasonCode,hx835_Adj.ReasonDescript),["Amount"]=Amount(hx835_Adj.AdjAmt,segment.Get(i+1)),["IsDeductible"]=hx835_Adj.IsDeductible });
			}
		}

		///<summary>The sums that an adjustment is part of, by the rules of X835.</summary>
		private static void AddUnknown(Hx835_Adj hx835_Adj,HashSet<string> hashSetUnknown) {
			if(hx835_Adj.AdjCode=="PR") {
				hashSetUnknown.UnionWith(new[] { "PatientResponsibility",hx835_Adj.IsDeductible ? "Deductible" : "PatientPortion" });
			}
			else if(hx835_Adj.AdjCode=="CO") {
				hashSetUnknown.Add("Writeoff");
			}
			else if(hx835_Adj.AdjCode=="OA" && hx835_Adj.ReasonCode=="101") {
				hashSetUnknown.Add("PreauthEstimate");
			}
		}

		private void ReadSupplemental(X12Segment segment,List<Hx835_Info> listInfos,JsonArray arraySupplemental) {
			Hx835_Info hx835_Info=listInfos[arraySupplemental.Count];
			MarkRead(segment,1,2);
			arraySupplemental.Add(new JsonObject { ["Name"]=Text(hx835_Info.FieldName),["Value"]=IsReadable(segment.Get(2)) ? Text(hx835_Info.FieldValue) : null,["Raw"]=Text(segment.Get(2)) });
		}

		///<summary>Of two dates of one kind the last one counts; one of zeros is stepped over.</summary>
		private static X12Segment GetCounting(X12Segment? segmentBefore,X12Segment segment) {
			return segmentBefore!=null && segment.Get(2)=="00000000" ? segmentBefore : segment;
		}
		#endregion A claim

		#region The segments
		private bool Is(string segmentId,string? element01=null) {
			return _idx<_listSegments.Count && _listSegments[_idx].SegmentID==segmentId && (element01==null || _listSegments[_idx].Get(1)==element01);
		}

		private void SkipOne(string segmentId,string? element01=null) {
			if(Is(segmentId,element01)) {
				_idx++;
			}
		}

		///<summary>The segment here, of which X835 reads these elements; then the next one.</summary>
		private X12Segment Take(params int[] arrayElements) {
			X12Segment segment=_listSegments[_idx++];
			MarkRead(segment,arrayElements);
			return segment;
		}

		private void MarkRead(X12Segment? segment,params int[] arrayElements) {
			if(segment==null) {
				return;
			}
			_hashSetSegments.Add(segment);
			foreach(int element in arrayElements) {
				_hashSetRead.Add((segment,element,0));
			}
		}

		private void MarkPart(X12Segment segment,int element,int part) {
			_hashSetSegments.Add(segment);
			_hashSetRead.Add((segment,element,part));
		}

		private IEnumerable<JsonObject> GetNotRead(X12Segment segment) {
			if(!_hashSetSegments.Contains(segment)) {
				yield return Whole(segment);
				yield break;
			}
			for(int i=1;i<segment.Elements.Length;i++) {
				if(segment.Elements[i]=="" || _hashSetRead.Contains((segment,i,0))) {
					continue;
				}
				string place=segment.SegmentID+i.ToString("00",CultureInfo.InvariantCulture);
				string[] arrayParts=segment.GetSubelements(i);
				if(!Enumerable.Range(1,arrayParts.Length).Any(x => _hashSetRead.Contains((segment,i,x)))) {
					yield return Entry(place,segment,segment.Elements[i]);
					continue;
				}
				for(int j=1;j<=arrayParts.Length;j++) {
					if(arrayParts[j-1]!="" && !_hashSetRead.Contains((segment,i,j))) {
						yield return Entry(place+"-"+j.ToString(CultureInfo.InvariantCulture),segment,arrayParts[j-1]);
					}
				}
			}
		}

		private static JsonObject Whole(X12Segment segment) {
			return Entry(segment.SegmentID,segment,segment.RawText);
		}

		private static JsonObject Entry(string place,X12Segment segment,string text) {
			return new JsonObject { ["Place"]=place,["Segment"]=segment.SegmentIndex,["Text"]=text };
		}

		private static void Check(bool isRight,string what) {
			if(!isRight) {
				throw new InvalidOperationException("X835 and these rules do not agree about "+what+".");
			}
		}
		#endregion The segments

		#region The values
		private static JsonNode? Text(string? text) {
			return string.IsNullOrEmpty(text) ? null : JsonValue.Create(text);
		}

		private static bool IsReadable(string? raw) {
			return EraNotRead.TryReadAmount(raw??"",out decimal _);
		}

		///<summary>A figure that is worked out. Null when one that it is worked out from can't be read.</summary>
		private static JsonNode? Sum(decimal figure,HashSet<string> hashSetUnknown,string name) {
			return hashSetUnknown.Contains(name) ? null : JsonValue.Create(Figure(figure));
		}

		private static string Figure(decimal figure) {
			return figure==0 ? "0" : figure.ToString("0.############################",CultureInfo.InvariantCulture);
		}

		private static JsonObject Amount(decimal amount,string? raw) {
			return new JsonObject { ["Value"]=IsReadable(raw) ? Figure(amount) : null,["Raw"]=Text(raw) };
		}

		private static JsonObject Date(DateTime date,string? raw) {
			return new JsonObject { ["Value"]=date==DateTime.MinValue ? null : JsonValue.Create(date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)),["Raw"]=Text(raw) };
		}

		private static JsonObject Code(string? code,string? descript) {
			return new JsonObject { ["Code"]=Text(code),["Descript"]=Text(descript) };
		}

		private static JsonObject Name(Hx835_Name hx835_Name) {
			return new JsonObject { ["Last"]=Text(hx835_Name.Lname),["First"]=Text(hx835_Name.Fname),["Middle"]=Text(hx835_Name.Mname),["Suffix"]=Text(hx835_Name.Suffix),
				["Id"]=Text(hx835_Name.SubscriberId),["IdKind"]=Text(hx835_Name.SubscriberIdTypeDesc) };
		}
		#endregion The values
	}
}
