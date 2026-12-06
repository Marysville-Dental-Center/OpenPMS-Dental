// CRM-3b: the fake API's who-is-calling and placed calls (docs/specs/crm.md, section 13): matchCommPhoneNumber (a number's contact, the patients
// and businesses the test gives it, the practice's lines), and comm/placedcalls as the specification at the pin describes them: a create by
// ContactNum or Phone (the number's contact, made Unreviewed when there is none) or by a live call's CallNum, replayed for the same
// Idempotency-Key, one open call per user (409 already_on_a_call), 422 for a practice line or an unknown PatNum; DialString with the
// workstation's dial prefix; updates with If-Match (412), only by the call's owner (403), none after the end (409). Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	public sealed partial class FakeCommApi {
		private readonly Dictionary<long,int> _dictPlacedCallVersions=new Dictionary<long,int>();
		private readonly Dictionary<string,long> _dictPlacedCallKeys=new Dictionary<string,long>(StringComparer.Ordinal);
		private long _placedCallNumLast;

		///<summary>The softphone calls recorded, by PlacedCallNum.</summary>
		public Dictionary<long,CommPlacedCall> PlacedCalls { get; }=new Dictionary<long,CommPlacedCall>();
		///<summary>The patients and businesses matchCommPhoneNumber names for a number (E.164).</summary>
		public Dictionary<string,List<CommPhoneMatchPatientsItem>> MatchPatients { get; }=new Dictionary<string,List<CommPhoneMatchPatientsItem>>(StringComparer.Ordinal);
		public Dictionary<string,List<CommPhoneMatchBusinessesItem>> MatchBusinesses { get; }=new Dictionary<string,List<CommPhoneMatchBusinessesItem>>(StringComparer.Ordinal);
		///<summary>Charts the API does not have (a create naming one: 422 no_such_patient).</summary>
		public HashSet<long> MissingPatNums { get; }=new HashSet<long>();
		///<summary>The next create is recorded but its connection is cut before the answer (the transport then tries once more with the same key).</summary>
		public bool IsNextCreateAborted { get; set; }
		///<summary>Nonzero: every update answers this status (503: the API down).</summary>
		public int PlacedCallUpdateStatus { get; set; }
		public int CountPlacedCallCreates { get; private set; }
		public int CountMatches { get; private set; }
		public List<string> ListPlacedCallUpdateBodies { get; }=new List<string>();

		///<summary>The record changed on the server (matched to the phone system's history): its ETag moves on.</summary>
		public void ChangePlacedCallElsewhere(long placedCallNum) {
			lock(_lock) {
				_dictPlacedCallVersions[placedCallNum]++;
			}
		}

		///<summary>The API ended the call itself (TooLong, ClientGone).</summary>
		public void EndPlacedCallElsewhere(long placedCallNum,string endReason) {
			lock(_lock) {
				PlacedCalls[placedCallNum].DateTimeEnded=ServerNow;
				PlacedCalls[placedCallNum].EndReason=endReason;
				_dictPlacedCallVersions[placedCallNum]++;
			}
		}

		private string PlacedCallETag(long placedCallNum) {
			return "\"pc-"+placedCallNum.ToString(CultureInfo.InvariantCulture)+"-v"+_dictPlacedCallVersions[placedCallNum].ToString(CultureInfo.InvariantCulture)+"\"";
		}

		private static string? E164(string? phone) {
			string digits=new string((phone??"").Where(char.IsDigit).ToArray());
			if(digits.Length==11 && digits.StartsWith("1",StringComparison.Ordinal)) {
				digits=digits.Substring(1);
			}
			return digits.Length==10 ? "+1"+digits : null;
		}

		private (int,string,string,string,bool,bool) MatchPhone(Dictionary<string,string> dictQuery) {
			CountMatches++;
			string? phone=E164(dictQuery.TryGetValue("Phone",out string? text) ? text : null);
			CommPhoneMatch commPhoneMatch=new CommPhoneMatch { Phone=phone };
			if(phone!=null) {
				commPhoneMatch.IsPracticeLine=PracticeLineNumbers.Contains(phone);
				commPhoneMatch.Contact=_dictContacts.Values.FirstOrDefault(x => x.Phone==phone);
				commPhoneMatch.Patients=MatchPatients.TryGetValue(phone,out List<CommPhoneMatchPatientsItem>? listPatients) ? listPatients : new List<CommPhoneMatchPatientsItem>();
				commPhoneMatch.Businesses=MatchBusinesses.TryGetValue(phone,out List<CommPhoneMatchBusinessesItem>? listBusinesses) ? listBusinesses
					: new List<CommPhoneMatchBusinessesItem>();
				commPhoneMatch.IsTextable=!commPhoneMatch.IsPracticeLine;
			}
			return Json(200,commPhoneMatch);
		}

		private (int,string,string,string,bool,bool) AnswerPlacedCalls(RecordedRequest recordedRequest,long userNum,string method,string[] arrayParts) {
			if(!Has(userNum,"CommContacts")) {
				return Problem(403,"not_granted","Not permitted.");
			}
			if(arrayParts.Length==2 && method=="POST") {
				return CreatePlacedCall(recordedRequest,userNum);
			}
			if(arrayParts.Length!=3) {
				return Problem(404,"not_found","No such path.");
			}
			long placedCallNum=ParseNum(arrayParts[2]);
			if(!PlacedCalls.TryGetValue(placedCallNum,out CommPlacedCall? commPlacedCall)) {
				return Problem(404,"not_found","No such call.");
			}
			if(method=="GET") {
				return JsonWithETag(200,commPlacedCall,PlacedCallETag(placedCallNum));
			}
			if(method!="PUT") {
				return Problem(405,"method_not_allowed","Not allowed.");
			}
			ListPlacedCallUpdateBodies.Add(recordedRequest.Body);
			if(PlacedCallUpdateStatus!=0) {
				return Problem(PlacedCallUpdateStatus,"unavailable","The API is not answering.");
			}
			if(commPlacedCall.UserNum!=userNum) {
				return Problem(403,"not_owner","Only the call's owner may update it.");
			}
			if(recordedRequest.GetHeader("If-Match")!=PlacedCallETag(placedCallNum)) {
				return Problem(412,"precondition_failed","The call changed since it was read.");
			}
			if(commPlacedCall.DateTimeEnded!=null) {
				return Problem(409,"already_ended","The call has ended.");
			}
			CommPlacedCallUpdate commPlacedCallUpdate=JsonSerializer.Deserialize<CommPlacedCallUpdate>(recordedRequest.Body,ApiJson.Options)!;
			if(commPlacedCallUpdate.DateTimeAnswered!=null) {
				commPlacedCall.DateTimeAnswered=commPlacedCallUpdate.DateTimeAnswered;
			}
			if(commPlacedCallUpdate.DateTimeEnded!=null) {
				commPlacedCall.DateTimeEnded=commPlacedCallUpdate.DateTimeEnded;
				commPlacedCall.EndReason=commPlacedCallUpdate.EndReason;
			}
			if(!string.IsNullOrEmpty(commPlacedCallUpdate.Phone)) {
				string? phone=E164(commPlacedCallUpdate.Phone);
				if(phone==null || PracticeLineNumbers.Contains(phone)) {
					return Problem(422,"not_a_number","Not a number a caller has.");
				}
				commPlacedCall.ContactNum=ContactOfPhone(phone).ContactNum;
			}
			_dictPlacedCallVersions[placedCallNum]++;
			return JsonWithETag(200,commPlacedCall,PlacedCallETag(placedCallNum));
		}

		private (int,string,string,string,bool,bool) CreatePlacedCall(RecordedRequest recordedRequest,long userNum) {
			CountPlacedCallCreates++;
			string idempotencyKey=recordedRequest.GetHeader("Idempotency-Key");
			if(idempotencyKey!="" && _dictPlacedCallKeys.TryGetValue(idempotencyKey,out long placedCallNumReplayed)) {
				(int status,string body,string eTag,string contentType,bool isReplayed,bool isAbort) answerReplayed
					=JsonWithETag(201,PlacedCalls[placedCallNumReplayed],PlacedCallETag(placedCallNumReplayed));
				return (answerReplayed.status,answerReplayed.body,answerReplayed.eTag,answerReplayed.contentType,true,false);
			}
			CommPlacedCallCreate commPlacedCallCreate=JsonSerializer.Deserialize<CommPlacedCallCreate>(recordedRequest.Body,ApiJson.Options)!;
			if(commPlacedCallCreate.ContactNum!=null && !string.IsNullOrEmpty(commPlacedCallCreate.Phone)) {
				return Problem(400,"bad_request","Give ContactNum or Phone, not both.");
			}
			if(commPlacedCallCreate.PatNum!=null && MissingPatNums.Contains(commPlacedCallCreate.PatNum.Value)) {
				return Problem(422,"no_such_patient","No such chart.");
			}
			if(PlacedCalls.Values.Any(x => x.UserNum==userNum && x.DateTimeEnded==null)) {
				return Problem(409,"already_on_a_call","This user is on a softphone call.");
			}
			CommContact commContact;
			string? dialString=null;
			long? callNum=null;
			if(commPlacedCallCreate.Direction=="Outbound") {
				if(commPlacedCallCreate.ContactNum!=null) {
					if(!_dictContacts.TryGetValue(commPlacedCallCreate.ContactNum.Value,out CommContact? commContactGiven)) {
						return Problem(404,"not_found","No such contact.");
					}
					commContact=commContactGiven;
				}
				else {
					string? phone=E164(commPlacedCallCreate.Phone);
					if(phone==null) {
						return string.IsNullOrEmpty(commPlacedCallCreate.Phone) ? Problem(400,"bad_request","Give ContactNum or Phone.")
							: Problem(422,"not_a_number","Not a number valid for calling.");
					}
					if(PracticeLineNumbers.Contains(phone)) {
						return Problem(422,"practice_line","One of the practice's own lines.");
					}
					commContact=ContactOfPhone(phone);
				}
				string prefix=commPlacedCallCreate.ComputerNum!=null && DictSoftphones.TryGetValue(commPlacedCallCreate.ComputerNum.Value,out CommSoftphone? commSoftphone)
					? commSoftphone.DialPrefix??"" : "";
				dialString=prefix+(commContact.Phone??"").Substring(2);
			}
			else {
				CommLiveCall? commLiveCall=ListLiveCalls.FirstOrDefault(x => x.CallNum==commPlacedCallCreate.CallNum);
				if(commLiveCall==null) {
					return Problem(422,"no_such_call","No ringing call with that CallNum.");
				}
				commContact=commLiveCall.ContactNum!=null && _dictContacts.ContainsKey(commLiveCall.ContactNum.Value) ? _dictContacts[commLiveCall.ContactNum.Value]
					: ContactOfPhone(commLiveCall.Phone??"");
				commLiveCall.State="Answered";
				commLiveCall.AnsweredByUserNum=userNum;
				commLiveCall.AnsweredByComputerNum=commPlacedCallCreate.ComputerNum;
				callNum=commLiveCall.CallNum;
			}
			_placedCallNumLast++;
			CommPlacedCall commPlacedCall=new CommPlacedCall { PlacedCallNum=_placedCallNumLast,ContactNum=commContact.ContactNum,UserNum=userNum,
				ComputerNum=commPlacedCallCreate.ComputerNum,PatNum=commPlacedCallCreate.PatNum,Direction=commPlacedCallCreate.Direction,CallNum=callNum,
				DialString=dialString,DateTimeStart=ServerNow };
			PlacedCalls[commPlacedCall.PlacedCallNum]=commPlacedCall;
			_dictPlacedCallVersions[commPlacedCall.PlacedCallNum]=1;
			if(idempotencyKey!="") {
				_dictPlacedCallKeys[idempotencyKey]=commPlacedCall.PlacedCallNum;
			}
			if(IsNextCreateAborted) {
				IsNextCreateAborted=false;
				return (0,"","","",false,true);//recorded, but the answer never arrives
			}
			return JsonWithETag(201,commPlacedCall,PlacedCallETag(commPlacedCall.PlacedCallNum));
		}

		///<summary>The number's contact, made Unreviewed when there is none (a new number: no inbox item).</summary>
		private CommContact ContactOfPhone(string phone) {
			CommContact? commContact=_dictContacts.Values.FirstOrDefault(x => x.Phone==phone && phone!="");
			if(commContact!=null) {
				return commContact;
			}
			_contactNumLast++;
			commContact=new CommContact { ContactNum=_contactNumLast,Phone=phone=="" ? null : phone,IsNoCallerId=phone=="",DisplayName=phone,Category="Unreviewed",
				Stage="New",DateTimeCreated=ServerNow,CreatedFrom="Call" };
			_dictContacts[commContact.ContactNum]=commContact;
			_dictContactVersions[commContact.ContactNum]=1;
			return commContact;
		}
	}
}
