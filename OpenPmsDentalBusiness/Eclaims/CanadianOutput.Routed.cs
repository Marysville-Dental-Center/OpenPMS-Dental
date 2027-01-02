// LEGACY-SEND, slice LS-7 (docs/specs/canada-claims-program.md, C6): CanadianOutput's messages at a practice whose claims the OpenPMS API keeps: what each window asks for, through CanadianRequester. The
// windows call the same methods as before, which come here.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDentalBusiness.Eclaims {
	public partial class CanadianOutput {
		///<summary>The answer as its form needs it: the answer's own transaction, which has the claim and the patient that it belongs to. Null while the API has not recorded it.</summary>
		private static Etrans? ReadRecorded(CanadianRequestResult canadianRequestResult,ClaimRunWaiting? funcRunWaiting) {
			long etransNum=canadianRequestResult.Request?.AckEtransNum??canadianRequestResult.Request?.EtransNum??0;
			return etransNum==0 ? null : CanadianRequester.Read(funcRunWaiting,() => Etranss.GetMany(etransNum).FirstOrDefault());
		}

		private static void Print(CanadianRequestResult canadianRequestResult,PrintCCD? printCCD,ClaimRunWaiting? funcRunWaiting) {
			if(printCCD==null) {
				return;
			}
			Etrans? etrans=ReadRecorded(canadianRequestResult,funcRunWaiting);
			if(etrans!=null) {
				printCCD(etrans,canadianRequestResult.ResponseText,true);
			}
		}

		///<summary>Throws ApplicationException, in words for staff, for a message without a recorded answer.</summary>
		private static void ThrowUnlessRecorded(CanadianRequestResult canadianRequestResult) {
			if(!canadianRequestResult.IsRecorded) {
				throw new ApplicationException(canadianRequestResult.Error);
			}
		}

		private static void ShowMailbox(CanadianRequestResult canadianRequestResult,bool isAutomatic) {
			if(canadianRequestResult.IsMailboxWaiting && !isAutomatic) {
				MessageBox.Show(Lans.g("Canadian",Canadian.TextMailboxWaiting));
			}
		}

		public const string TextReversed="The carrier reversed the claim.";
		private const string TextNotReversed="Failed to reverse claim";

		///<summary>Returns the answer's transaction. Throws ApplicationException, in words that say what the carrier did, when the claim is not reversed or nobody knows; CanadianReversedException when it is, and
		///the API has it later.</summary>
		private static long ReverseRouted(Clearinghouse clearinghouseClin,Func<CanadianRequestData> funcLoad,bool isAutomatic,PrintCCD? printCCD,ClaimRunWaiting? funcRunWaiting) {
			CanadianRequestData canadianRequestData=CanadianRequester.Read(funcRunWaiting,funcLoad);
			CanadianRequestResult canadianRequestResult=CanadianRequester.Reverse(clearinghouseClin,canadianRequestData,funcRunWaiting);
			if(canadianRequestResult.Outcome==ClaimSendOutcome.NotKnown) {//bug 51: it was told as an error, as if nothing had gone
				throw new ApplicationException(Lans.g("CanadianOutput","It is not known whether the claim was reversed. Ask the carrier. It can be reversed again today.")+"\r\n"+canadianRequestResult.Error);
			}
			if(canadianRequestResult.Outcome==ClaimSendOutcome.NotSent) {
				throw new ApplicationException(Lans.g("CanadianOutput",TextNotReversed)+"\r\n"+canadianRequestResult.Error);
			}
			if(canadianRequestResult.IsRecorded) {
				ShowMailbox(canadianRequestResult,isAutomatic);
				Print(canadianRequestResult,isAutomatic ? null : printCCD,funcRunWaiting);
			}
			//What the carrier said comes first, also while the API does not have it yet (Error).
			string reversalProblem=GetReversalProblem(canadianRequestResult.AckCode,isAnswerRead:canadianRequestResult.Answer!=null);
			string textLater=canadianRequestResult.IsRecorded ? "" : "\r\n\r\n"+canadianRequestResult.Error;
			if(reversalProblem!="") {
				throw new ApplicationException((canadianRequestResult.Answer==null ? "" : Lans.g("CanadianOutput",TextNotReversed)+"\r\n")+reversalProblem+textLater);
			}
			if(!canadianRequestResult.IsRecorded) {
				throw new CanadianReversedException(Lans.g("CanadianOutput",TextReversed)+textLater);
			}
			return canadianRequestResult.Request?.AckEtransNum??0;
		}

		///<summary>Each message with as many files as it holds. hashSetSent: the files (ActualFileName) that went before, which don't go again; those that go now are added. Throws ApplicationException, which names
		///what went and what didn't.</summary>
		private static List<long> SendAttachmentsRouted(Clearinghouse clearinghouseClin,Func<CanadianRequestData> funcLoad,HashSet<string> hashSetSent,ClaimRunWaiting? funcRunWaiting) {
			CanadianRequestData canadianRequestData=CanadianRequester.Read(funcRunWaiting,funcLoad);
			List<long> listEtransNums=new List<long>();
			List<string> listNamesSent=new List<string>();
			List<(List<FileInfo> files,int numberFirst)> listMessages=new List<(List<FileInfo>,int)>();
			int number=1;
			foreach(List<FileInfo> listFileInfos in SplitAttachments(canadianRequestData.ListFiles)) {
				if(!listFileInfos.All(x => hashSetSent.Contains(canadianRequestData.DictAttachments[x.FullName].ActualFileName))) {
					listMessages.Add((listFileInfos,number));
				}
				number+=listFileInfos.Count;
			}
			for(int i=0;i<listMessages.Count;i++) {
				List<ClaimAttach> listClaimAttaches=listMessages[i].files.ConvertAll(x => canadianRequestData.DictAttachments[x.FullName]);
				string error;
				try {
					CanadianRequestResult canadianRequestResult=CanadianRequester.SendAttachments(clearinghouseClin,canadianRequestData,listMessages[i].files,listMessages[i].numberFirst,funcRunWaiting);
					List<string> listErrors=canadianRequestResult.Answer?.Message.ErrorCodes??new List<string>();
					error=canadianRequestResult.Outcome!=ClaimSendOutcome.Sent ? canadianRequestResult.Error : string.Join("\r\n",listErrors.Select(x => CCDerror.message(PIn.Int(x,false),Canadian.IsDentalOfficeFrench())));
					if(error=="") {
						listEtransNums.Add(canadianRequestResult.Request?.AckEtransNum??0);
					}
				}
				catch(ApplicationException ex) {
					error=ex.Message;
				}
				if(error!="") {
					throw new ApplicationException(GetTextAttachmentsNotSent(error,listNamesSent,listMessages.Skip(i).SelectMany(x => x.files).Select(x => canadianRequestData.DictAttachments[x.FullName].DisplayedFileName).ToList()));
				}
				listClaimAttaches.ForEach(x => hashSetSent.Add(x.ActualFileName));
				listNamesSent.AddRange(listClaimAttaches.Select(x => x.DisplayedFileName));
			}
			return listEtransNums;
		}

		///<summary>Bug 52: staff were told of the one that failed, and sent all of them again.</summary>
		public static string GetTextAttachmentsNotSent(string error,List<string> listNamesSent,List<string> listNamesNotSent) {
			string text=error.Trim()+"\r\n\r\n"+Lans.g("CanadianOutput","These attachments were not sent:")+"\r\n- "+string.Join("\r\n- ",listNamesNotSent);
			return listNamesSent.Count==0 ? text : text+"\r\n\r\n"+Lans.g("CanadianOutput","These were sent, and do not go again while the claim stays open:")+"\r\n- "+string.Join("\r\n- ",listNamesSent);
		}

		private static long AskEligibilityRouted(Clearinghouse clearinghouseClin,Func<CanadianRequestData> funcLoad,bool isAutomatic,PrintCCD? printCCD,ClaimRunWaiting? funcRunWaiting) {
			CanadianRequestData canadianRequestData=CanadianRequester.Read(funcRunWaiting,funcLoad);
			CanadianRequestResult canadianRequestResult=CanadianRequester.AskEligibility(clearinghouseClin,canadianRequestData,funcRunWaiting);
			ThrowUnlessRecorded(canadianRequestResult);
			ShowMailbox(canadianRequestResult,isAutomatic);
			Print(canadianRequestResult,printCCD,funcRunWaiting);
			return canadianRequestResult.Request?.AckEtransNum??0;
		}

		///<summary>Every page that the carrier says there is.</summary>
		private static List<Etrans> GetPaymentReconciliationsRouted(Clearinghouse clearinghouseClin,Func<CanadianRequestData> funcLoad,bool isAutomatic,PrintCCD? printCCD,ClaimRunWaiting? funcRunWaiting) {
			CanadianRequestData canadianRequestData=CanadianRequester.Read(funcRunWaiting,funcLoad);
			const int PAGES_MAX=9;//field G62 has one digit
			List<Etrans> listEtransAcks=new List<Etrans>();
			int pagesTotal=1;
			for(int page=1;page<=pagesTotal && page<=PAGES_MAX;page++) {
				CanadianRequestResult canadianRequestResult=CanadianRequester.AskPaymentReconciliation(clearinghouseClin,canadianRequestData,page,funcRunWaiting);
				ThrowUnlessRecorded(canadianRequestResult);
				if(canadianRequestResult.Answer!=null) {
					pagesTotal=PIn.Int(new CCDFieldInputter(canadianRequestResult.ResponseText).GetFieldById("G62")?.valuestr??"",false);
				}
				Etrans? etransAck=ReadRecorded(canadianRequestResult,funcRunWaiting);
				if(etransAck!=null) {
					listEtransAcks.Add(etransAck);
				}
				Print(canadianRequestResult,isAutomatic ? null : printCCD,funcRunWaiting);
			}
			return listEtransAcks;
		}

		private static Etrans? GetSummaryReconciliationRouted(Clearinghouse clearinghouseClin,Func<CanadianRequestData> funcLoad,bool isAutomatic,PrintCCD? printCCD,ClaimRunWaiting? funcRunWaiting) {
			CanadianRequestData canadianRequestData=CanadianRequester.Read(funcRunWaiting,funcLoad);
			CanadianRequestResult canadianRequestResult=CanadianRequester.AskSummaryReconciliation(clearinghouseClin,canadianRequestData,funcRunWaiting);
			ThrowUnlessRecorded(canadianRequestResult);
			Print(canadianRequestResult,isAutomatic ? null : printCCD,funcRunWaiting);
			return ReadRecorded(canadianRequestResult,funcRunWaiting);
		}

		///<summary>The items of one mailbox. Without printForm and printCCD nobody is there: nothing is shown.</summary>
		private static void FetchOutstandingRouted(Clearinghouse clearinghouseClin,CanadianRequestData canadianRequestData,PrintCdaClaimForm? printForm,PrintCCD? printCCD,ClaimRunWaiting? funcRunWaiting) {
			bool isAutomatic=printForm==null && printCCD==null;
			CanadianRequester.FetchOutstanding(clearinghouseClin,canadianRequestData,isAutomatic ? (Action<CanadianRequestResult>?)null : x => {
				CanadianOutcome? canadianOutcome=x.Request?.Canada;
				if(x.AckCode=="M" && canadianOutcome?.ClaimNum!=null) {//the carrier wants the claim on paper
					Claim? claim=CanadianRequester.Read(funcRunWaiting,() => Claims.GetClaim(canadianOutcome.ClaimNum.Value));
					if(claim!=null) {
						printForm?.Invoke(claim);
					}
				}
				Print(x,printCCD,funcRunWaiting);
				if(!string.IsNullOrEmpty(canadianOutcome?.EobReason)) {
					MessageBox.Show(Lans.g("CanadianOutput","A payment of the carrier was not entered.")+"\r\n"+canadianOutcome!.EobReason);
				}
			},funcRunWaiting);
		}
	}
}
