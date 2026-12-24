// CRM-2: the fake API's texts, opt-outs and lines (docs/specs/crm.md, 14.15): per-contact texts with their states, the check with each code, quiet
// hours with AllowQuietHours, the daily limit, the send's JSON and multipart bodies, Idempotency-Key replay with Idempotent-Replayed, DateTStamp
// reads, a lost answer, the pictures, opt-outs and the lines with their picture limit. A text sent by PatNum or Phone is filed under the contact with
// that number, or a new Unreviewed one, as the specification says since e6e47bc. Synthetic data only: 555-01xx numbers, fictional people.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	public sealed partial class FakeCommApi {
		private readonly List<CommText> _listTexts=new List<CommText>();
		private readonly Dictionary<string,long> _dictSendKeys=new Dictionary<string,long>(StringComparer.Ordinal);
		private readonly List<CommOptOutRecorded> _listOptOuts=new List<CommOptOutRecorded>();
		private long _textNumLast;

		///<summary>What checkCommTextable answers and sendCommText refuses with: null (allowed), or a code (opted_out, no_text_consent, not_textable,
		///sending_disabled, not_on_test_allowlist, daily_limit, consent_unknown).</summary>
		public string? TextRefuseCode { get; set; }
		///<summary>Inside quiet hours: the check says NeedsQuietHoursConfirmation, a send without AllowQuietHours is refused (409 quiet_hours).</summary>
		public bool IsQuietHours { get; set; }
		public int? RemainingToday { get; set; }
		///<summary>What createCommOptOut says of the text that confirms it; null: nothing, as an older API.</summary>
		public CommOptOutRecordedOptOutText? OptOutTextNext { get; set; }
		///<summary>The provider's verdict of the next sends: Sent, Delivered, Failed (with ErrorCode) or Unknown.</summary>
		public string SendState { get; set; }="Sent";
		public string? SendErrorCode { get; set; }
		///<summary>The next send is recorded, then its connection aborted, as an answer lost on the wire.</summary>
		public bool IsNextSendAnswerLost { get; set; }
		///<summary>The charts' wireless phones, for a text sent by PatNum.</summary>
		public Dictionary<long,string> DictPatientPhones { get; }=new Dictionary<long,string>();
		public List<CommLine> Lines { get; }=new List<CommLine> {
			new CommLine { LineNum=1,Name="Main line",PhoneNumber="+15555550100",CanCall=true,CanText=true,CanFax=false,IsDefaultForTexts=true,
				MaxPictureBytes=900000,State="Ok" },
		};
		public string PictureMediaType { get; set; }="image/png";
		public byte[] PictureBytes { get; set; }=Array.Empty<byte>();
		///<summary>The last sendCommText as received: its content type, its JSON (the Text part of a multipart body) and its picture part.</summary>
		public string LastSendContentType { get; private set; }="";
		public string LastSendJson { get; private set; }="";
		public byte[]? LastSendPicture { get; private set; }
		public string LastSendPictureType { get; private set; }="";
		public int CountSendsReceived { get; private set; }

		#region Data the tests set up
		public CommText AddText(long contactNum,string direction,string body,DateTimeOffset dateTime,string state,string? sentBy=null,long? sentByUserNum=null) {
			lock(_lock) {
				_textNumLast++;
				CommContact? commContact=_dictContacts.TryGetValue(contactNum,out CommContact? commContactFound) ? commContactFound : null;
				CommText commText=new CommText { TextNum=_textNumLast,ContactNum=contactNum,PatNum=commContact?.PatNum,Direction=direction,Channel="Sms",
					Phone=commContact?.Phone??"+15555550101",Body=body,State=state,DateTime=dateTime,DateTStamp=ServerNow,SentBy=sentBy,SentByUserNum=sentByUserNum,
					LineNum=1 };
				_listTexts.Add(commText);
				return commText;
			}
		}

		///<summary>Changes a text's state on the server (a delivery receipt read later): its DateTStamp moves to now.</summary>
		public void SetTextState(long textNum,string state,DateTimeOffset? dateTimeDelivered=null) {
			lock(_lock) {
				CommText commText=_listTexts.Single(x => x.TextNum==textNum);
				commText.State=state;
				commText.DateTimeDelivered=dateTimeDelivered;
				commText.DateTStamp=ServerNow;
			}
		}

		public List<CommText> GetTextsStored() {
			lock(_lock) {
				return _listTexts.ToList();
			}
		}

		public List<CommOptOutRecorded> GetOptOutsStored() {
			lock(_lock) {
				return _listOptOuts.ToList();
			}
		}
		#endregion Data the tests set up

		private (int,string,string,string,bool,bool) AnswerTexts(RecordedRequest recordedRequest,long userNum,string method,string[] arrayParts,
			Dictionary<string,string> dictQuery)
		{
			switch(arrayParts[1]) {
				case "lines":
					return Json(200,new CommLineList { Items=Lines.ToList() });
				case "optouts" when arrayParts.Length==2 && method=="POST":
					return Granted(userNum,"TextMessageSend") ?? RecordOptOut(recordedRequest.Body,userNum);
				case "optouts" when arrayParts.Length==3 && arrayParts[2]=="Status":
					return Granted(userNum,"TextMessageView") ?? OptOutStatus(dictQuery);
			}
			if(arrayParts.Length==2 && method=="GET") {
				return Granted(userNum,"TextMessageView") ?? ListTexts(dictQuery);
			}
			if(arrayParts.Length==2 && method=="POST") {
				return Granted(userNum,"TextMessageSend") ?? SendText(recordedRequest,userNum);
			}
			if(arrayParts.Length==3 && arrayParts[2]=="Check") {
				return Granted(userNum,"TextMessageView") ?? Check(dictQuery);
			}
			if(arrayParts.Length==3) {
				CommText? commText=_listTexts.FirstOrDefault(x => x.TextNum==ParseNum(arrayParts[2]));
				return Granted(userNum,"TextMessageView") ?? (commText==null ? Problem(404,"not_found","No such text.") : Json(200,commText));
			}
			if(arrayParts.Length==5 && arrayParts[3]=="media") {
				(int,string,string,string,bool,bool)? denied=Granted(userNum,"TextMessageView");
				if(denied!=null) {
					return denied.Value;
				}
				CommText? commText=_listTexts.FirstOrDefault(x => x.TextNum==ParseNum(arrayParts[2]));
				if(commText==null || commText.Media==null || !commText.Media.Any(x => x.MediaIndex==(int)ParseNum(arrayParts[4])) || PictureBytes.Length==0) {
					return Problem(404,"not_found","No such picture.");
				}
				return (200,Convert.ToBase64String(PictureBytes),"",PictureMediaType,false,false);
			}
			return Problem(404,"not_found","No such texts path.");
		}

		private (int,string,string,string,bool,bool) ListTexts(Dictionary<string,string> dictQuery) {
			IEnumerable<CommText> enumerableTexts=_listTexts;
			if(dictQuery.TryGetValue("ContactNum",out string? contactNum)) {
				enumerableTexts=enumerableTexts.Where(x => x.ContactNum==ParseNum(contactNum));
			}
			if(dictQuery.TryGetValue("PatNum",out string? patNum)) {
				//A text's PatNum is its contact's linked chart (since e6e47bc): null while the contact is not linked.
				enumerableTexts=enumerableTexts.Where(x => x.PatNum==ParseNum(patNum));
			}
			if(dictQuery.TryGetValue("DateTStamp",out string? dateTStamp)) {
				DateTimeOffset dateTimeOffset=DateTimeOffset.Parse(dateTStamp,CultureInfo.InvariantCulture);
				enumerableTexts=enumerableTexts.Where(x => x.DateTStamp>=dateTimeOffset);
			}
			List<CommText> listTexts=enumerableTexts.OrderByDescending(x => x.DateTime).ThenByDescending(x => x.TextNum).ToList();
			return Json(200,new CommTextList { Items=Page(listTexts,dictQuery),ServerDateTime=ServerNow });
		}

		private (int,string,string,string,bool,bool) Check(Dictionary<string,string> dictQuery) {
			CommSendCheck commSendCheck=new CommSendCheck { Allowed=TextRefuseCode==null,Code=TextRefuseCode,RemainingToday=RemainingToday };
			if(TextRefuseCode==null && IsQuietHours) {
				commSendCheck.NeedsQuietHoursConfirmation=true;
				commSendCheck.Code="quiet_hours";
			}
			if(dictQuery.TryGetValue("ContactNum",out string? contactNum) && _dictContacts.TryGetValue(ParseNum(contactNum),out CommContact? commContact)) {
				commSendCheck.Phone=commContact.Phone;
			}
			return Json(200,commSendCheck);
		}

		private (int,string,string,string,bool,bool) SendText(RecordedRequest recordedRequest,long userNum) {
			string idempotencyKey=recordedRequest.GetHeader("Idempotency-Key");
			if(idempotencyKey=="") {
				return Problem(400,"idempotency_key_required","A text needs an Idempotency-Key.");
			}
			CountSendsReceived++;
			if(_dictSendKeys.TryGetValue(idempotencyKey,out long textNumFirst)) {
				//The same key: the first attempt's answer, never a second text.
				CommText commTextFirst=_listTexts.Single(x => x.TextNum==textNumFirst);
				return (201,JsonSerializer.Serialize(commTextFirst,ApiJson.Options),"","application/json; charset=utf-8",true,false);
			}
			LastSendContentType=recordedRequest.GetHeader("Content-Type");
			LastSendPicture=null;
			LastSendPictureType="";
			string json=recordedRequest.Body;
			if(LastSendContentType.StartsWith("multipart/form-data",StringComparison.OrdinalIgnoreCase)) {
				Dictionary<string,(string contentType,byte[] bytes)> dictParts=ParseMultipart(LastSendContentType,recordedRequest.BodyBytes);
				if(!dictParts.TryGetValue("Text",out (string contentType,byte[] bytes) partText) || !dictParts.TryGetValue("Picture",out (string contentType,byte[] bytes) partPicture)) {
					return Problem(400,"validation_failed","A picture text needs the Text and Picture parts.");
				}
				json=Encoding.UTF8.GetString(partText.bytes);
				LastSendPicture=partPicture.bytes;
				LastSendPictureType=partPicture.contentType;
				int maxPictureBytes=Lines.FirstOrDefault(x => x.IsDefaultForTexts==true)?.MaxPictureBytes??0;
				if(partPicture.bytes.Length>maxPictureBytes) {
					return Problem(400,"validation_failed","The request is invalid.",new List<FieldError> { new FieldError { Field="Picture",Code="too_large",
						Message="The picture is larger than the texting line takes." } });
				}
			}
			LastSendJson=json;
			CommTextSend commTextSend=JsonSerializer.Deserialize<CommTextSend>(json,ApiJson.Options)!;
			if(commTextSend.Body.Length<1 || commTextSend.Body.Length>2048 || commTextSend.Body.Any(x => char.IsControl(x) && x!='\n' && x!='\r')) {
				return Problem(400,"validation_failed","The request is invalid.",new List<FieldError> { new FieldError { Field="Body",Code="invalid",
					Message="The text is 1 to 2048 characters, without control characters." } });
			}
			switch(TextRefuseCode) {
				case "not_textable":
					return Problem(422,"not_textable","The number cannot receive texts.");
				case "daily_limit":
					return Problem(429,"daily_limit","The daily texting limit is reached.");
				case "consent_unknown":
					return Problem(503,"consent_unknown","The opt-out list could not be read.");
				case null:
					break;
				default:
					return Problem(409,TextRefuseCode,"The text is not allowed.");
			}
			if(IsQuietHours && commTextSend.AllowQuietHours!=true) {
				return Problem(409,"quiet_hours","Inside quiet hours.");
			}
			//Whom it is filed under: the contact named; for PatNum or Phone the contact with the number, or a new Unreviewed one (e6e47bc).
			CommContact? commContact=null;
			if(commTextSend.ContactNum!=null) {
				_dictContacts.TryGetValue(commTextSend.ContactNum.Value,out commContact);
				if(commContact==null) {
					return Problem(404,"not_found","No such contact.");
				}
			}
			else {
				string? phone=commTextSend.Phone;
				if(commTextSend.PatNum!=null && !DictPatientPhones.TryGetValue(commTextSend.PatNum.Value,out phone)) {
					return Problem(422,"not_textable","The chart has no mobile number.");
				}
				commContact=_dictContacts.Values.FirstOrDefault(x => x.Phone==phone);
				if(commContact==null) {
					_contactNumLast++;
					commContact=new CommContact { ContactNum=_contactNumLast,Phone=phone,DisplayName=phone,Category="Unreviewed",Stage="New",DateTimeCreated=ServerNow,
						CreatedFrom="Staff",Contacted=new CommContactContacted { State="NotYet" },Booking=new CommContactBooking { State="None" } };
					_dictContacts[commContact.ContactNum]=commContact;
					_dictContactVersions[commContact.ContactNum]=1;
				}
			}
			_textNumLast++;
			bool hasPicture=LastSendPicture!=null;
			CommText commText=new CommText { TextNum=_textNumLast,ContactNum=commContact.ContactNum,PatNum=commContact.PatNum,LineNum=commTextSend.LineNum??1,
				Direction="Outbound",Channel=hasPicture || commTextSend.Body.Length>160 ? "Mms" : "Sms",Phone=commContact.Phone??"",Body=commTextSend.Body,
				HasPicture=hasPicture,State=SendState,ErrorCode=SendState=="Failed" ? SendErrorCode : null,SentBy="Staff",SentByUserNum=userNum,Purpose="Manual",
				DateTime=ServerNow,DateTStamp=ServerNow };
			_listTexts.Add(commText);
			_dictSendKeys[idempotencyKey]=commText.TextNum;
			//Any reply closes the contact's open inbox items (Responded).
			foreach(CommInboxItem commInboxItem in _listItems.Where(x => x.ContactNum==commContact.ContactNum && x.IsOpen)) {
				commInboxItem.IsOpen=false;
				commInboxItem.Resolution="Responded";
				commInboxItem.ClosedByResource="/comm/texts/"+commText.TextNum.ToString(CultureInfo.InvariantCulture);
				commInboxItem.DateTimeResolved=ServerNow;
			}
			if(IsNextSendAnswerLost) {
				IsNextSendAnswerLost=false;
				return (0,"","","",false,true);
			}
			return (201,JsonSerializer.Serialize(commText,ApiJson.Options),"","application/json; charset=utf-8",false,false);
		}

		private (int,string,string,string,bool,bool) RecordOptOut(string body,long userNum) {
			CommOptOutCreate commOptOutCreate=JsonSerializer.Deserialize<CommOptOutCreate>(body,ApiJson.Options)!;
			if(commOptOutCreate.Channel=="Text" && commOptOutCreate.State!="OptedOut") {
				return Problem(422,"staff_cannot_opt_in","Only a START texted from the number turns texts back on.");
			}
			CommOptOutRecorded commOptOut=new CommOptOutRecorded { OptOutNum=_listOptOuts.Count+1,Channel=commOptOutCreate.Channel,Address=commOptOutCreate.Address,
				State=commOptOutCreate.State,Source="Staff",UserNum=userNum,Note=commOptOutCreate.Note,DateTimeChanged=ServerNow,PatNums=new List<long>() };
			commOptOut.OptOutText=OptOutTextNext;
			_listOptOuts.Add(commOptOut);
			foreach(CommContact commContact in _dictContacts.Values.Where(x => x.Phone==commOptOutCreate.Address)) {
				commContact.IsOptedOut=true;
				_dictContactVersions[commContact.ContactNum]++;
			}
			TextRefuseCode="opted_out";
			return Json(201,commOptOut);
		}

		private (int,string,string,string,bool,bool) OptOutStatus(Dictionary<string,string> dictQuery) {
			string address=dictQuery.TryGetValue("Address",out string? addressRead) ? addressRead : "";
			CommOptOutRecorded? commOptOut=_listOptOuts.LastOrDefault(x => x.Address==address);
			return Json(200,new CommOptOutStatus { Address=address,Channel="Text",State=commOptOut?.State??"OptedIn",DateTimeChanged=commOptOut?.DateTimeChanged });
		}

		///<summary>The parts of a multipart/form-data body by name: their content type and bytes.</summary>
		internal static Dictionary<string,(string contentType,byte[] bytes)> ParseMultipart(string contentType,byte[] arrayBody) {
			Dictionary<string,(string,byte[])> dictParts=new Dictionary<string,(string,byte[])>(StringComparer.Ordinal);
			string boundary=contentType.Split(';').Select(x => x.Trim()).First(x => x.StartsWith("boundary=",StringComparison.OrdinalIgnoreCase))
				.Substring("boundary=".Length).Trim('"');
			byte[] arrayDelimiter=Encoding.ASCII.GetBytes("--"+boundary);
			List<int> listStarts=new List<int>();
			for(int i=0;i+arrayDelimiter.Length<=arrayBody.Length;i++) {
				if(arrayBody.AsSpan(i,arrayDelimiter.Length).SequenceEqual(arrayDelimiter)) {
					listStarts.Add(i);
					i+=arrayDelimiter.Length-1;
				}
			}
			for(int k=0;k+1<listStarts.Count;k++) {
				int start=listStarts[k]+arrayDelimiter.Length+2;//past the CRLF
				int end=listStarts[k+1]-2;//before the CRLF
				int indexHeadersEnd=IndexOf(arrayBody,Encoding.ASCII.GetBytes("\r\n\r\n"),start);
				if(indexHeadersEnd<0 || indexHeadersEnd>end) {
					continue;
				}
				string headers=Encoding.UTF8.GetString(arrayBody,start,indexHeadersEnd-start);
				string name="";
				string partType="";
				foreach(string line in headers.Split("\r\n")) {
					if(line.StartsWith("Content-Disposition",StringComparison.OrdinalIgnoreCase)) {
						string? nameField=line.Split(';').Select(x => x.Trim()).FirstOrDefault(x => x.StartsWith("name=",StringComparison.OrdinalIgnoreCase));
						name=nameField==null ? "" : nameField.Substring(5).Trim('"');
					}
					if(line.StartsWith("Content-Type",StringComparison.OrdinalIgnoreCase)) {
						partType=line.Substring(line.IndexOf(':')+1).Trim();
					}
				}
				int contentStart=indexHeadersEnd+4;
				dictParts[name]=(partType,arrayBody.AsSpan(contentStart,end-contentStart).ToArray());
			}
			return dictParts;
		}

		private static int IndexOf(byte[] arrayBytes,byte[] arrayFind,int start) {
			for(int i=start;i+arrayFind.Length<=arrayBytes.Length;i++) {
				if(arrayBytes.AsSpan(i,arrayFind.Length).SequenceEqual(arrayFind)) {
					return i;
				}
			}
			return -1;
		}
	}
}
