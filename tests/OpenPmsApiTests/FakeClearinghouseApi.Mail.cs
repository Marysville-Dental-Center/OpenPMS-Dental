// CH-MAIL: the mailings of the fake OpenPMS API (docs/specs/clearinghouse-followups.md, section 4). Mailings waiting to be printed or mailed,
// listed page by page (by clinic when asked); Print and a mailing's document answer a fictional PDF; Mark Printed, Mark Mailed and Cancel replay an
// earlier answer to the same Idempotency-Key and refuse a mailing in the wrong state (409 mailing_state). Numbers only: no patient data.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;

namespace OpenPmsApi.Tests {
	public sealed partial class FakeClearinghouseApi {
		///<summary>A minimal fictional PDF: what Print and a mailing's document answer.</summary>
		public static readonly byte[] PdfExample=Encoding.ASCII.GetBytes("%PDF-1.7\n1 0 obj <<>> endobj\ntrailer <<>>\n%%EOF\n");
		private readonly Dictionary<string,string> _dictMailActionsByKey=new Dictionary<string,string>(StringComparer.Ordinal);

		///<summary>False: the capabilities leave out the mailing operations (an API older than them).</summary>
		public bool IsMailServed { get; set; }=true;
		///<summary>True: every mailing route answers 403 not_granted (a user without Claim Send at the API).</summary>
		public bool IsMailForbidden { get; set; }
		///<summary>True: the mailing routes drop the connection (an API that is not answering).</summary>
		public bool IsMailDropped { get; set; }
		///<summary>True: Print and the document answer bytes that are not a PDF, labelled as one.</summary>
		public bool IsNextPdfNotPdf { get; set; }
		public List<ClearinghouseMailing> ListMailings { get; }=new List<ClearinghouseMailing>();
		///<summary>Each Print: the MailingNums and the Labels asked for.</summary>
		public List<(List<long> listMailingNums,string labels)> ListPrints { get; }=new List<(List<long>,string)>();
		///<summary>Each action the fake carried out (not the replays): the mailing, the action (MarkPrinted, MarkMailed, Cancel), the key and the body.
		///</summary>
		public List<(long mailingNum,string action,string key,string body)> ListMailActions { get; }=new List<(long,string,string,string)>();

		///<summary>A fictional mailing in state, for the claim EX{mailingNum}.</summary>
		public static ClearinghouseMailing MakeMailing(long mailingNum,string state="Waiting",long clinicNum=0) {
			ClearinghouseMailing clearinghouseMailing=new ClearinghouseMailing { MailingNum=mailingNum,DeliveryNum=100+mailingNum,ClaimNum=1000+mailingNum,
				PatNum=2000+mailingNum,PayerNum=3,ClinicNum=clinicNum==0 ? (long?)null : clinicNum,ClaimIdentifier="EX"+mailingNum,State=state,Pages=2,
				DateTimeCreated=DateTimeOffset.UtcNow.AddMinutes(-mailingNum) };
			clearinghouseMailing.Contents.AddRange(new[] { "ClaimForm","Label" });
			clearinghouseMailing.Address.Address="100 Example Way";
			return clearinghouseMailing;
		}

		///<summary>The mailing routes; null when the request is not for one. Called under _lock.</summary>
		private (int,string,string,string,bool,bool)? AnswerMail(RecordedRequest recordedRequest,string method,string path,Dictionary<string,string> dictQuery) {
			if(!path.StartsWith("/clearinghouse/mailings",StringComparison.Ordinal)) {
				return null;
			}
			if(IsMailDropped) {
				return (0,"","","",false,true);
			}
			if(IsMailForbidden) {
				return FakeApiServer.Problem(403,"not_granted","Not permitted.");
			}
			string[] arrayParts=path.Split('/',StringSplitOptions.RemoveEmptyEntries);//clearinghouse, mailings, Print|{num}, document|MarkPrinted|...
			if(method=="GET" && path=="/clearinghouse/mailings") {
				string clinic=dictQuery.GetValueOrDefault("ClinicNum","");
				List<ClearinghouseMailing> listShown=ListMailings.Where(x => x.State=="Waiting" || x.State=="Printed")
					.Where(x => clinic=="" || x.ClinicNum?.ToString(CultureInfo.InvariantCulture)==clinic).ToList();
				return Page(listShown,dictQuery,"/api/v1/clearinghouse/mailings?ClinicNum="+clinic,
					(listItems,next) => new ClearinghouseMailingList { Items=listItems,Next=next,ServerDateTime=DateTimeOffset.UtcNow });
			}
			if(method=="GET" && path=="/clearinghouse/mailings/Print") {
				string nums=Uri.UnescapeDataString(dictQuery.GetValueOrDefault("MailingNums",""));
				List<long> listNums=new List<long>();
				foreach(string num in nums.Split(',',StringSplitOptions.RemoveEmptyEntries)) {
					if(!long.TryParse(num,NumberStyles.None,CultureInfo.InvariantCulture,out long mailingNum) || !ListMailings.Any(x => x.MailingNum==mailingNum)) {
						return FakeApiServer.Problem(422,"invalid","A mailing to print does not exist.");
					}
					listNums.Add(mailingNum);
				}
				ListPrints.Add((listNums,Uri.UnescapeDataString(dictQuery.GetValueOrDefault("Labels",""))));
				return AnswerPdf();
			}
			if(arrayParts.Length<3 || !long.TryParse(arrayParts[2],out long mailingNumOne)) {
				return FakeApiServer.Problem(404,"not_found","No such path.");
			}
			ClearinghouseMailing? clearinghouseMailing=ListMailings.FirstOrDefault(x => x.MailingNum==mailingNumOne);
			if(method=="POST" && arrayParts.Length==4) {
				string key=recordedRequest.GetHeader("Idempotency-Key");
				if(key!="" && _dictMailActionsByKey.TryGetValue(key,out string? bodyReplayed)) {
					return (200,bodyReplayed,"","application/json; charset=utf-8",true,false);
				}
			}
			if(clearinghouseMailing==null) {
				return FakeApiServer.Problem(404,"not_found","No such mailing.");
			}
			if(method=="GET" && arrayParts.Length==3) {
				return FakeApiServer.Json(200,clearinghouseMailing);
			}
			if(method=="GET" && arrayParts.Length==4 && arrayParts[3]=="document") {
				return AnswerPdf();
			}
			if(method!="POST" || arrayParts.Length!=4) {
				return FakeApiServer.Problem(404,"not_found","No such path.");
			}
			string action=arrayParts[3];
			switch(action) {
				case "MarkPrinted":
					if(clearinghouseMailing.State!="Waiting" && clearinghouseMailing.State!="Printed") {
						return FakeApiServer.Problem(409,"mailing_state","This mailing was "+clearinghouseMailing.State.ToLowerInvariant()+".");
					}
					clearinghouseMailing.State="Printed";
					break;
				case "MarkMailed":
					if(clearinghouseMailing.State!="Waiting" && clearinghouseMailing.State!="Printed") {
						return FakeApiServer.Problem(409,"mailing_state","This mailing was "+clearinghouseMailing.State.ToLowerInvariant()+".");
					}
					MarkClearinghouseMailingMailedRequest? mailedRequest=JsonSerializer.Deserialize<MarkClearinghouseMailingMailedRequest>(recordedRequest.Body,
						ApiJson.Options);
					clearinghouseMailing.State="Mailed";
					clearinghouseMailing.DateMailed=mailedRequest?.DateMailed;
					break;
				case "Cancel":
					if(clearinghouseMailing.State=="Mailed" || clearinghouseMailing.State=="Cancelled") {
						return FakeApiServer.Problem(409,"mailing_state","This mailing was "+clearinghouseMailing.State.ToLowerInvariant()+".");
					}
					CancelClearinghouseMailingRequest? cancelRequest=JsonSerializer.Deserialize<CancelClearinghouseMailingRequest>(recordedRequest.Body,
						ApiJson.Options);
					if(string.IsNullOrWhiteSpace(cancelRequest?.Reason)) {
						return FakeApiServer.Problem(422,"invalid","A reason is required.");
					}
					clearinghouseMailing.State="Cancelled";
					clearinghouseMailing.CancelReason=cancelRequest.Reason;
					break;
				default:
					return FakeApiServer.Problem(404,"not_found","No such path.");
			}
			string key2=recordedRequest.GetHeader("Idempotency-Key");
			ListMailActions.Add((mailingNumOne,action,key2,recordedRequest.Body));
			string body=JsonSerializer.Serialize(clearinghouseMailing,ApiJson.Options);
			if(key2!="") {
				_dictMailActionsByKey[key2]=body;
			}
			return (200,body,"","application/json; charset=utf-8",false,false);
		}

		///<summary>The fictional PDF, as Base64 for FakeApiServer to send as bytes (or, once, bytes that are not a PDF).</summary>
		private (int,string,string,string,bool,bool) AnswerPdf() {
			byte[] arrayBytes=PdfExample;
			if(IsNextPdfNotPdf) {
				IsNextPdfNotPdf=false;
				arrayBytes=Encoding.ASCII.GetBytes("<html>not a pdf</html>");
			}
			return (200,Convert.ToBase64String(arrayBytes),"",ClearinghouseApiClient.MediaPdf,false,false);
		}
	}
}
