// CH-MAIL (docs/specs/clearinghouse-followups.md, section 4): the mailings to print in Claims to Send's To mail: their rows, the print (selected
// mailings, or every waiting one), Mark Mailed with the claim recorded as printed in the program's history (an etrans ClaimPrinted, as Insurance
// Claims' Print), and Cancel Mailing. Kept out of the window so it is testable without one. The API sends numbers only; names come from the
// practice database through the functions the window passes. The PDFs stay in memory; the log gets mailing numbers only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;

namespace OpenPmsDentalBusiness.Eclaims {
	///<summary>A row of Claims to Send's To mail: one mailing.</summary>
	public sealed class MailingRow {
		public long MailingNum;
		public long DeliveryNum;
		public long ClaimNum;
		public long PatNum;
		public DateTime DateCreated;
		public string PatientName="";
		public string CarrierName="";
		public string ClaimIdentifier="";
		///<summary>What the packet holds, in words, and its pages ("Claim form, images; 3 pages").</summary>
		public string Packet="";
		///<summary>Waiting or Printed, as the API wrote it.</summary>
		public string State="";
	}

	public static partial class OpenPmsApiClaimsToSend {
		public const string StateMailingWaiting="Waiting";
		public const string StateMailingPrinted="Printed";
		public const string ActionPrinted="Printed";
		public const string ActionMailed="Mailed";
		public const string ActionCancel="Cancel";
		///<summary>The most characters of a tracking number and of a cancel reason (the specification's).</summary>
		public const int MaxTrackingLength=100;
		public const int MaxCancelReasonLength=255;
		public const string MessageMailInfo="Each packet here is printed and mailed by staff. Print prints the selected packets (every waiting one when none "
			+"is selected); Mark Mailed records them as mailed; View shows one packet again; Cancel Mailing drops one that will not be mailed.";
		public const string MessageNoneToPrint="No mailing is waiting to be printed.";
		public const string MessageAskPrinted="Did every packet print?";
		public const string MessageSelectMailing="Please select a mailing first.";
		public const string MessageSelectOneMailing="Please select one mailing.";
		public const string MessageReasonRequired="Please enter why the mailing will not be sent.";
		public const string MessageTrackingInvalid="The tracking number is at most 100 characters.";

		///<summary>The key of an action on a mailing (opms-mail{MailingNum}-Printed, -Mailed, -Cancel): a mailing is printed, mailed or cancelled once,
		///so a retry after a dropped connection replays the first answer.</summary>
		public static string MakeMailingKey(long mailingNum,string action) {
			return "opms-mail"+mailingNum.ToString(CultureInfo.InvariantCulture)+"-"+action;
		}

		///<summary>The packet's contents in words, then its pages ("Claim form, images; 3 pages"). Contents this build does not know are left out.
		///</summary>
		public static string GetPacketText(IEnumerable<string> listContents,int? pages) {
			List<string> listWords=new List<string>();
			foreach(string content in listContents) {
				string word=content switch {
					"ClaimForm" => "claim form",
					"Images" => "images",
					"Narrative" => "narrative",
					"CoverLetter" => "cover letter",
					"Eob" => "EOB",
					"Label" => "label",
					_ => "",
				};
				if(word!="" && !listWords.Contains(word)) {
					listWords.Add(word);
				}
			}
			string text=string.Join(", ",listWords);
			if(text!="") {
				text=char.ToUpperInvariant(text[0])+text.Substring(1);
			}
			if(pages!=null && pages>0) {
				string textPages=pages.Value.ToString(CultureInfo.InvariantCulture)+(pages==1 ? " page" : " pages");
				text=text=="" ? textPages : text+"; "+textPages;
			}
			return text;
		}

		///<summary>The rows of the mailings, in the API's order (oldest first). funcPatientNames: PatNums to names; funcCarrierNames: ClaimNums to the
		///claim's carrier name (the practice database in the program).</summary>
		public static List<MailingRow> GetMailingRows(List<ClearinghouseMailing> listMailings,Func<List<long>,Dictionary<long,string>> funcPatientNames,
			Func<List<long>,Dictionary<long,string>> funcCarrierNames)
		{
			List<long> listPatNums=listMailings.Where(x => x.PatNum>0).Select(x => x.PatNum!.Value).Distinct().ToList();
			List<long> listClaimNums=listMailings.Where(x => x.ClaimNum>0).Select(x => x.ClaimNum!.Value).Distinct().ToList();
			Dictionary<long,string> dictPatientNames=listPatNums.Count==0 ? new Dictionary<long,string>() : funcPatientNames(listPatNums);
			Dictionary<long,string> dictCarrierNames=listClaimNums.Count==0 ? new Dictionary<long,string>() : funcCarrierNames(listClaimNums);
			List<MailingRow> listRows=new List<MailingRow>();
			foreach(ClearinghouseMailing clearinghouseMailing in listMailings) {
				MailingRow mailingRow=new MailingRow();
				mailingRow.MailingNum=clearinghouseMailing.MailingNum;
				mailingRow.DeliveryNum=clearinghouseMailing.DeliveryNum;
				mailingRow.ClaimNum=clearinghouseMailing.ClaimNum??0;
				mailingRow.PatNum=clearinghouseMailing.PatNum??0;
				mailingRow.DateCreated=Api.PracticeClock.FromApi(clearinghouseMailing.DateTimeCreated);
				mailingRow.PatientName=dictPatientNames.TryGetValue(mailingRow.PatNum,out string? patientName) ? patientName : "";
				mailingRow.CarrierName=dictCarrierNames.TryGetValue(mailingRow.ClaimNum,out string? carrierName) ? carrierName : "";
				mailingRow.ClaimIdentifier=clearinghouseMailing.ClaimIdentifier??"";
				mailingRow.Packet=GetPacketText(clearinghouseMailing.Contents,clearinghouseMailing.Pages);
				mailingRow.State=clearinghouseMailing.State;
				listRows.Add(mailingRow);
			}
			return listRows;
		}

		///<summary>The mailings Print prints: the selected ones, or every waiting one when none is selected; at most
		///ClearinghouseApiClient.MaxMailingsPerPrint (the rest at the next Print).</summary>
		public static List<long> GetMailingNumsToPrint(List<MailingRow> listRows,List<MailingRow> listRowsSelected) {
			IEnumerable<MailingRow> rows=listRowsSelected.Count>0 ? listRowsSelected : listRows.Where(x => x.State==StateMailingWaiting);
			return rows.Select(x => x.MailingNum).Distinct().Take(ClearinghouseApiClient.MaxMailingsPerPrint).ToList();
		}

		///<summary>Fetches the PDF of the mailings (printClearinghouseMailings). True with the PDF, in memory; otherwise false with what to tell staff.
		///</summary>
		public static bool FetchPrint(ClearinghouseApiClient clearinghouseApiClient,List<long> listMailingNums,string labels,out byte[] pdf,out string message) {
			pdf=Array.Empty<byte>();
			message="";
			if(listMailingNums.Count==0) {
				message=MessageNoneToPrint;
				return false;
			}
			try {
				pdf=clearinghouseApiClient.PrintMailings(listMailingNums,labels);
				ApiLog.Write("CH-MAIL: "+listMailingNums.Count.ToString(CultureInfo.InvariantCulture)+" mailing(s) fetched to print.");
				return true;
			}
			catch(ApiException ex) {
				message=ex.Message;
			}
			catch(ClearinghouseApiNotServedException ex) {
				message=ex.Message;
			}
			return false;
		}

		///<summary>Fetches one mailing's packet (getClearinghouseMailingDocument), to view or print it again. As FetchPrint.</summary>
		public static bool FetchDocument(ClearinghouseApiClient clearinghouseApiClient,long mailingNum,out byte[] pdf,out string message) {
			pdf=Array.Empty<byte>();
			message="";
			try {
				pdf=clearinghouseApiClient.GetMailingDocument(mailingNum);
				return true;
			}
			catch(ApiException ex) {
				message=ex.Message;
			}
			catch(ClearinghouseApiNotServedException ex) {
				message=ex.Message;
			}
			return false;
		}

		///<summary>Records each mailing as printed (markClearinghouseMailingPrinted), after staff said every packet printed. Returns how many were
		///recorded; message: the first refusal, in the API's words ("" when none).</summary>
		public static int MarkPrinted(ClearinghouseApiClient clearinghouseApiClient,List<long> listMailingNums,out string message) {
			message="";
			int count=0;
			foreach(long mailingNum in listMailingNums) {
				if(TryAct(() => clearinghouseApiClient.MarkMailingPrinted(mailingNum,MakeMailingKey(mailingNum,ActionPrinted)),mailingNum,ActionPrinted,ref message)) {
					count++;
				}
			}
			return count;
		}

		///<summary>The rows of listMailingNums, in their order (the mailings Print printed).</summary>
		public static List<MailingRow> GetMailingRows(List<MailingRow> listRows,List<long> listMailingNums) {
			List<MailingRow> listRowsFound=new List<MailingRow>();
			foreach(long mailingNum in listMailingNums) {
				MailingRow? mailingRow=listRows.FirstOrDefault(x => x.MailingNum==mailingNum);
				if(mailingRow!=null) {
					listRowsFound.Add(mailingRow);
				}
			}
			return listRowsFound;
		}

		///<summary>CH-AUTO C5 (docs/specs/clearinghouse-automation-program.md, part F): after staff said every packet printed, records each mailing as
		///printed, then as mailed on dateMailed (today) with no tracking number, and its claim as printed in the program's history, so no one marks
		///them separately. A mailing whose print was refused is not mailed; Mark Mailed stays for one left Printed. Returns how many were mailed;
		///message: the first refusal, in the API's words.</summary>
		public static int MarkPrintedAndMailed(ClearinghouseApiClient clearinghouseApiClient,List<MailingRow> listRows,DateTime dateMailed,
			Action<long> actionRecordClaimPrinted,out string message)
		{
			message="";
			List<MailingRow> listRowsPrinted=new List<MailingRow>();
			foreach(MailingRow mailingRow in listRows) {
				long mailingNum=mailingRow.MailingNum;
				if(TryAct(() => clearinghouseApiClient.MarkMailingPrinted(mailingNum,MakeMailingKey(mailingNum,ActionPrinted)),mailingNum,ActionPrinted,
					ref message,mailingRow))
				{
					listRowsPrinted.Add(mailingRow);
				}
			}
			int count=MarkMailed(clearinghouseApiClient,listRowsPrinted,dateMailed,"",actionRecordClaimPrinted,out string messageMailed);
			message=message=="" || messageMailed=="" ? message+messageMailed : message+"\r\n"+messageMailed;
			return count;
		}

		///<summary>Records each mailing as mailed on dateMailed with the tracking number (markClearinghouseMailingMailed), then its claim as printed in
		///the program's history through actionRecordClaimPrinted (the ClaimNum; RecordClaimPrintedInDb in the program). Returns how many were recorded;
		///message: the first refusal, in the API's words (a cancelled mailing: 409).</summary>
		public static int MarkMailed(ClearinghouseApiClient clearinghouseApiClient,List<MailingRow> listRows,DateTime dateMailed,string trackingNumber,
			Action<long> actionRecordClaimPrinted,out string message)
		{
			message="";
			int count=0;
			foreach(MailingRow mailingRow in listRows) {
				long mailingNum=mailingRow.MailingNum;
				if(!TryAct(() => clearinghouseApiClient.MarkMailingMailed(mailingNum,dateMailed,trackingNumber,MakeMailingKey(mailingNum,ActionMailed)),mailingNum,
					ActionMailed,ref message,mailingRow))
				{
					continue;
				}
				count++;
				if(mailingRow.ClaimNum>0) {
					actionRecordClaimPrinted(mailingRow.ClaimNum);
				}
			}
			return count;
		}

		///<summary>Cancels one mailing with its reason (cancelClearinghouseMailing). True when the API took it; otherwise false with what to tell staff
		///(a mailed one: 409, in the API's words).</summary>
		public static bool Cancel(ClearinghouseApiClient clearinghouseApiClient,long mailingNum,string reason,out string message) {
			message="";
			return TryAct(() => clearinghouseApiClient.CancelMailing(mailingNum,reason,MakeMailingKey(mailingNum,ActionCancel)),mailingNum,ActionCancel,
				ref message);
		}

		///<summary>An action on one mailing: true when the API took it; otherwise false, and message set to the API's words when it is still "". mailingRow, for one of several: each that the API
		///does not take has a line of its own in the message, by the patient and the claim.</summary>
		private static bool TryAct(Func<ClearinghouseMailing> funcAct,long mailingNum,string action,ref string message,MailingRow? mailingRow=null) {
			string error;
			try {
				funcAct();
				ApiLog.Write("CH-MAIL: mailing "+mailingNum.ToString(CultureInfo.InvariantCulture)+" "+action+".");
				return true;
			}
			catch(ApiException ex) {
				error=ex.Message;//409 (cancelled, mailed) and the rest: the API's words, never its detail
			}
			catch(ClearinghouseApiNotServedException ex) {
				error=ex.Message;
			}
			ApiLog.Write("CH-MAIL: mailing "+mailingNum.ToString(CultureInfo.InvariantCulture)+" not "+action+".");
			if(mailingRow!=null) {
				string named=string.Join(", ",new[] { mailingRow.PatientName,mailingRow.ClaimIdentifier }.Where(x => x!=""));
				message+=(message=="" ? "" : "\r\n")+(named=="" ? "" : named+": ")+error;
			}
			else if(message=="") {
				message=error;
			}
			return false;
		}

		///<summary>A tracking number staff typed is used when, trimmed, it is at most MaxTrackingLength characters with no control character;
		///otherwise it is refused whole.</summary>
		public static bool IsTrackingValid(string trackingNumber) {
			string text=trackingNumber.Trim();
			return text.Length<=MaxTrackingLength && !text.Any(char.IsControl);
		}

		///<summary>A cancel reason staff typed is used when, trimmed, it is not blank, at most MaxCancelReasonLength characters and has no control
		///character but line breaks.</summary>
		public static bool IsCancelReasonValid(string reason) {
			string text=reason.Trim();
			return text!="" && text.Length<=MaxCancelReasonLength && !text.Any(x => char.IsControl(x) && x!='\r' && x!='\n');
		}

		///<summary>Records a mailed claim as printed in the program's history, as Insurance Claims' Print does (an etrans ClaimPrinted; the claim's
		///status was set Sent when the API took the batch). A claim deleted since does nothing.</summary>
		public static void RecordClaimPrintedInDb(long claimNum) {
			Claim? claim=Claims.GetClaim(claimNum);
			if(claim==null) {
				return;
			}
			Etranss.SetClaimSentOrPrinted(claim.ClaimNum,claim.ClaimStatus,claim.PatNum,0,EtransType.ClaimPrinted,0,Security.CurUser?.UserNum??0);
		}
	}
}
