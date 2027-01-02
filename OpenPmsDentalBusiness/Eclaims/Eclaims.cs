using CodeBase;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

namespace OpenPmsDentalBusiness.Eclaims
{
	/// <summary>
	/// Summary description for Eclaims.
	/// </summary>
	public class Eclaims{
		///<summary>Shown for a clearinghouse whose Comm Bridge is still BCBSGA: the BCBS Georgia dial-up terminal was removed (BCBSGA-CUT, owner
		///2026-11-28). EclaimsCommBridge.BCBSGA keeps its number, because clearinghouse.CommBridge stores it.</summary>
		public const string BCBSGA_NOT_AVAILABLE_MESSAGE="The BCBS Georgia dial-up connection was removed from Open PMS - Dental. "
			+"Choose another Comm Bridge for this clearinghouse.";

		/// <summary></summary>
		public Eclaims()
		{
			
		}

		///<summary>Return error message string for missing procedures when validating claims.</summary>
		public static string GetNoProceduresOnClaimMessage() {
			return "No procedures attached please recreate claim";
		}

		///<summary>Supply a list of ClaimSendQueueItems.  Called from FormClaimSend.  Can only send to one clearinghouse at a time.
		///The queueItems must contain at least one item.  Each item in queueItems must have the same ClinicNum.  Cannot include Canadian.</summary>
		///True when the claims were marked sent.
		public static bool SendBatch(Clearinghouse clearinghouseClin,List<ClaimSendQueueItem> queueItems,EnumClaimMedType medType,
			IFormClaimFormItemEdit formClaimFormItemEdit,Renaissance.FillRenaissanceDelegate fillRenaissance,ClaimLaunchReport claimLaunchReport=null)
		{
			return SendBatch(clearinghouseClin,queueItems,medType,formClaimFormItemEdit,fillRenaissance,x => MessageBox.Show(x),false,claimLaunchReport);
		}

		///<summary>SendBatch with where its messages go: actionShow gets each one (Send Claims shows them in a message box). isAutomatic (PREDET-2, a
		///predetermination the program sends by itself): the 837 file is named without asking and a missing sender is not shown. True when the claims
		///were marked sent; false when the batch stopped, after its message: claimLaunchReport.IsUnconfirmed then says whether nobody knows if it went.
		///</summary>
		public static bool SendBatch(Clearinghouse clearinghouseClin,List<ClaimSendQueueItem> queueItems,EnumClaimMedType medType,
			IFormClaimFormItemEdit formClaimFormItemEdit,Renaissance.FillRenaissanceDelegate fillRenaissance,Action<string> actionShow,bool isAutomatic,
			ClaimLaunchReport claimLaunchReport=null)
		{
			claimLaunchReport=claimLaunchReport??new ClaimLaunchReport();//LEGACY-SEND: on which side of the hand-over a failed send failed
			try {
				return SendBatchHeld(clearinghouseClin,queueItems,medType,formClaimFormItemEdit,fillRenaissance,actionShow,isAutomatic,claimLaunchReport);
			}
			finally {
				claimLaunchReport.ReleaseFolder();//WebMD's export folder, held since before the batch's file was written
			}
		}

		///<summary>Whether the OpenPMS API makes the batch's file, and so refuses one without a sender itself (beginLegacyClaimSend): the clearinghouse in memory does not know its Sender TIN then, nor a
		///provider the TIN. When the API can't be asked, LegacySender says so and sends nothing.</summary>
		private static bool IsSenderCheckedByApi(Api.ClaimsSender claimsSender) {
			if(claimsSender!=Api.ClaimsSender.ProgramAskingApi) {
				return false;
			}
			try {
				return Api.ApiClaims.IsMakingTheFiles();
			}
			catch(Api.ApiException ex) {
				Api.ApiLog.Write("LEGACY-SEND: whether the API makes the files is not known: "+ex.ToLogLine());
				return true;
			}
		}

		private static bool SendBatchHeld(Clearinghouse clearinghouseClin,List<ClaimSendQueueItem> queueItems,EnumClaimMedType medType,
			IFormClaimFormItemEdit formClaimFormItemEdit,Renaissance.FillRenaissanceDelegate fillRenaissance,Action<string> actionShow,bool isAutomatic,
			ClaimLaunchReport claimLaunchReport)
		{
			using System.IDisposable keptWhole=OpenPmsDentalBusiness.Api.ClaimsArea.ClaimReads.IsOn() ? null : OpenPmsDentalBusiness.Api.PatientsArea.PatientRows.KeepWhole(OpenPmsDentalBusiness.Api.PatientsArea.HiddenValuesFor.Claim);
			Api.ClaimsSender claimsSender;
			try {
				claimsSender=Api.ApiClaims.GetSender();
			}
			catch(Api.ApiException ex) {//The API owns the claims area and does not answer: nothing is sent.
				actionShow(ex.Message);
				return false;
			}
			if(claimsSender!=Api.ClaimsSender.Program && clearinghouseClin.Eformat==ElectronicClaimFormat.Ramq) {//LEGACY-SEND (slice LS-7): the program's, whoever sends the others
				return RamqSender.MakeFile(clearinghouseClin,queueItems,actionShow,claimLaunchReport);
			}
			if(claimsSender==Api.ClaimsSender.Api && clearinghouseClin.Eformat!=ElectronicClaimFormat.Canadian) {
				//CLAIMS-MOVE-5: every batch (Send Claims, Edit Claim's Send, the predeterminations the program sends) goes through sendClaims.
				return ClaimsSendRouted.SendBatch(queueItems,actionShow,claimLaunchReport:claimLaunchReport);
			}
			string messageText="";
			if(clearinghouseClin.Eformat==ElectronicClaimFormat.Canadian){
				actionShow(Lans.g("Eclaims","Cannot send Canadian claims as part of Eclaims.SendBatch."));
				return false;
			}
			if(clearinghouseClin.CommBridge==EclaimsCommBridge.BCBSGA) {
				//The dial-up terminal was removed (BCBSGA-CUT): refused before the sender check, the batch number and the claim file; the claims stay
				//unsent, as when the dial-up failed.
				actionShow(Lans.g("Eclaims","The claims were not sent.")+"\r\n"+Lans.g("Eclaims",BCBSGA_NOT_AVAILABLE_MESSAGE));
				return false;
			}
			if(ClaimFormat4010.IsUsedBy(clearinghouseClin)) {
				actionShow(Lans.g("Eclaims","The claims were not sent.")+"\r\n"+ClaimFormat4010.GetText(clearinghouseClin));
				return false;
			}
			//X12-SENDER: an X12 batch is refused before its batch number is taken when the practice is the sender and its TIN, name or telephone
			//is missing. Open Dental Inc is never the sender.
			if(clearinghouseClin.Eformat.In(ElectronicClaimFormat.x837D_5010_dental,ElectronicClaimFormat.x837_5010_med_inst)
				&& !IsSenderCheckedByApi(claimsSender) && !x837Controller.CanMakeSender(clearinghouseClin,queueItems,isAutomatic))
			{
				return false;
			}
			if(IsFileMissing(clearinghouseClin) && !Plugins.IsAnyWithHooks()) {
				//LEGACY-SEND, bug 43 (owner, 2026-12-25): no file is made, so nothing goes, and "sent" was wrong. A plug-in may do the sending: HandOver looks whether one did.
				actionShow(GetNoFileMessage(clearinghouseClin));
				return false;
			}
			if(claimsSender==Api.ClaimsSender.ProgramAskingApi) {
				//LEGACY-SEND, slice LS-4: the API is asked first, gives the batch its number and writes what the lines below write.
				return LegacySender.SendBatch(clearinghouseClin,queueItems,medType,formClaimFormItemEdit,fillRenaissance,actionShow,isAutomatic,claimLaunchReport);
			}
			//get next batch number for this clearinghouse
			int batchNum=Clearinghouses.GetNextBatchNumber(clearinghouseClin);
			if(clearinghouseClin.Eformat==ElectronicClaimFormat.Ramq) {
				//LEGACY-SEND: the file is made; nothing uploads it, so the claims are not marked sent.
				actionShow(Ramq.MakeBatchFile(clearinghouseClin,queueItems,batchNum));
				return false;
			}
			if(!HasFormat(clearinghouseClin)) {
				actionShow(GetNoFormatMessage(clearinghouseClin));
				return false;
			}
			EtransType etype=GetEtransType(clearinghouseClin);
			messageText=MakeFile(clearinghouseClin,queueItems,batchNum,medType,formClaimFormItemEdit,fillRenaissance,isAutomatic,claimLaunchReport,
				isAutomatic ? actionShow : null,out string errorFile);//a predetermination the program sends by itself runs on another thread, where no message box may stand
			if(messageText==""){//if failed to create claim file properly, don't launch program or change claim status
				if(clearinghouseClin.Eformat==ElectronicClaimFormat.Renaissance || claimLaunchReport.IsUnconfirmed || claimLaunchReport.ReasonNoFile!="") {
					//LEGACY-SEND: a file that could not be saved used to count as sent
					return EndNotSent(clearinghouseClin,queueItems,etype,batchNum,messageText,errorFile,claimLaunchReport,actionShow);
				}
				if(errorFile!="") {
					actionShow(errorFile);
				}
				return false;
			}
			//Bug 36 (docs/specs/legacy-claims-sending.md): the claims were marked sent only after the hand-over. When the program, the computer or the database stopped in between, the
			//clearinghouse had them and they waited to be sent as if they had never gone. Now nobody knows about them until it is known.
			List<Etrans> listEtransInDoubt=UnconfirmedSends.Record(clearinghouseClin.HqClearinghouseNum,queueItems,etype,batchNum,messageText,GetWhereToLook(batchNum),Security.CurUser.UserNum);
			ClaimLaunchResult claimLaunchResult=HandOver(clearinghouseClin,queueItems,batchNum,messageText,medType,claimLaunchReport,actionShow);
			claimLaunchReport.IsUnconfirmed=claimLaunchResult.Outcome==ClaimSendOutcome.NotKnown;
			if(!claimLaunchResult.IsSent) {
				if(claimLaunchResult.IsCancelled) {
					UnconfirmedSends.Remove(listEtransInDoubt);
					return false;
				}
				return EndNotSent(clearinghouseClin,queueItems,etype,batchNum,messageText,claimLaunchResult.Reason,claimLaunchReport,actionShow,listEtransInDoubt);
			}
			//----------------------------------------------------------------------------------------
			//finally, mark the claims sent. (only if not Canadian)
			//Canadians cannot send in batches (see above).  RAMQ is not sent (see above).
			if(clearinghouseClin.Eformat!=ElectronicClaimFormat.Canadian) {
				//Create the etransmessagetext that all claims in the batch will point to.
				EtransMessageText etransMsgText=new EtransMessageText();
				etransMsgText.MessageText=messageText;
				EtransMessageTexts.Insert(etransMsgText);
				for(int j=0;j<queueItems.Count;j++) {
					Etrans etrans=Etranss.SetClaimSentOrPrinted(queueItems[j].ClaimNum,queueItems[j].ClaimStatus,queueItems[j].PatNum,
						clearinghouseClin.HqClearinghouseNum,etype,batchNum,Security.CurUser.UserNum);
					//Attempted fix for problems with Eclaims SendBatch attempts throwing null reference UEs. Job #41284
					//If SetClaimSentOrPrinted() returns null, then we try again.
					if(etrans==null) {
						System.Threading.Thread.Sleep(100);
						etrans=Etranss.SetClaimSentOrPrinted(queueItems[j].ClaimNum,queueItems[j].ClaimStatus,queueItems[j].PatNum,
							clearinghouseClin.HqClearinghouseNum,etype,batchNum,Security.CurUser.UserNum);
					}
					if(etrans==null) {
						//etrans still cannot be retrieved, so we give up at this point and continue onto the next iteration.
						//In the future, we should consider adding a DBM which will retroactively set the etrans.EtransMessageTextNum.
						//etrans.EtransMessageTextNum is allowed to be 0 so it will not crash the program.
						continue;
					}
					etrans.EtransMessageTextNum=etransMsgText.EtransMessageTextNum;
					Etranss.Update(etrans);
					//Now we need to update our cache of claims to reflect the change that took place in the database above in Etranss.SetClaimSentOrPrinted()
					queueItems[j].ClaimStatus="S";
				}
			}
			UnconfirmedSends.Remove(listEtransInDoubt);//each claim has its transaction of the send now
			if(claimLaunchResult.Acknowledgment!="") {
				//CH-API: the acknowledgement matches the batch's claims by batch number, so it is imported after they are marked sent.
				OpenPmsApiClearinghouse.ImportAck(clearinghouseClin,claimLaunchResult.Acknowledgment,Security.CurUser.UserNum);
			}
			//LEGACY-SEND: shown once the claims are marked sent; a message box in between left them unsent for as long as it stood open.
			string textDone=GetTextDone(claimLaunchResult,claimLaunchReport);
			if(textDone!="") {
				actionShow(textDone);
			}
			return true;
		}

		#region The parts of a send, whoever records it (LEGACY-SEND, slice LS-4)
		///<summary>Whether batches of this format can be made. (ElectronicClaimFormat.None does not get sent, Canada's goes by itself, and RAMQ's cannot be uploaded.)</summary>
		internal static bool HasFormat(Clearinghouse clearinghouseClin) {
			return clearinghouseClin.Eformat.In(ElectronicClaimFormat.x837D_5010_dental,ElectronicClaimFormat.x837_5010_med_inst,
				ElectronicClaimFormat.Renaissance,ElectronicClaimFormat.Dutch);
		}

		public const string TextNoFile="Use Claim Export Path is off, and this connection takes the claims from a file in that folder. No claim was sent. Go to Setup, Family / Insurance, Clearinghouses, double-click "
			+"it and turn it on.";

		///<summary>Whether the connection takes an X12 batch from the file and none is made: Use Claim Export Path is off. EDS and the OpenPMS API get the claims themselves.</summary>
		private static bool IsFileMissing(Clearinghouse clearinghouseClin) {
			return !clearinghouseClin.IsClaimExportAllowed
				&& clearinghouseClin.Eformat.In(ElectronicClaimFormat.x837D_5010_dental,ElectronicClaimFormat.x837_5010_med_inst)
				&& !clearinghouseClin.CommBridge.In(EclaimsCommBridge.EDS,EclaimsCommBridge.EdsMedical,EclaimsCommBridge.OpenPmsApi);
		}

		private static string GetNoFileMessage(Clearinghouse clearinghouseClin) {
			return clearinghouseClin.Description+": "+Lans.g("Eclaims",TextNoFile);
		}

		internal static string GetNoFormatMessage(Clearinghouse clearinghouseClin) {
			return Lans.g("Eclaims","The claims were not sent.")+"\r\n"+clearinghouseClin.Description+" "+Lans.g("Eclaims","has no claim format. Go to Setup, "
				+"Family / Insurance, Clearinghouses, and double-click it to choose one.");
		}

		internal static EtransType GetEtransType(Clearinghouse clearinghouseClin) {
			return clearinghouseClin.Eformat==ElectronicClaimFormat.Renaissance ? EtransType.Claim_Ren : EtransType.ClaimSent;
		}

		///<summary>"" when each claim has procedures, all of which are still there. A claim without any made no file for Renaissance, and only a heading for the Dutch, and was marked sent all the same; one whose
		///procedure is gone had an empty line (docs/port-notes/CLAIM-GOLDEN.md).</summary>
		private static string GetReasonNotToMake(List<ClaimSendQueueItem> queueItems) {
			List<long> listClaimNumsEmpty=new List<long>();
			List<long> listClaimNumsGone=new List<long>();
			foreach(ClaimSendQueueItem claimSendQueueItem in queueItems) {
				List<long> listProcNums=ClaimProcs.GetForSendClaim(ClaimProcs.RefreshForClaim(claimSendQueueItem.ClaimNum),claimSendQueueItem.ClaimNum).Select(x => x.ProcNum).ToList();
				if(listProcNums.Count==0) {
					listClaimNumsEmpty.Add(claimSendQueueItem.ClaimNum);
				}
				else if(Procedures.GetManyProc(listProcNums,false).Select(x => x.ProcNum).Intersect(listProcNums).Count()<listProcNums.Count) {
					listClaimNumsGone.Add(claimSendQueueItem.ClaimNum);
				}
			}
			List<string> listTexts=new List<string>();
			if(listClaimNumsEmpty.Count>0) {
				listTexts.Add(Lans.g("Eclaims","Nothing was sent. These claims have no procedures. Delete each and make it again:")+"\r\n"+LegacySender.GetClaimNames(listClaimNumsEmpty));
			}
			if(listClaimNumsGone.Count>0) {
				listTexts.Add(Lans.g("Eclaims","Nothing was sent. A procedure of these claims has been deleted. Delete each claim, run Database Maintenance, and make it again:")+"\r\n"
					+LegacySender.GetClaimNames(listClaimNumsGone));
			}
			return string.Join("\r\n\r\n",listTexts);
		}

		///<summary>Creates the claim file of the batch (for Renaissance and Dutch, the claims' files). Returns its text, "Sent" for those two; "" when it could not be made, with the reason
		///in error, or "" there when it was shown. claimLaunchReport.IsUnconfirmed: one of the files was taken all the same. actionShowX12: gets an X12 batch's messages; null: a
		///message box. listLegacyClaimFiles: the files as the OpenPMS API made them (LegacyClaimFiles), saved as they are; null: made here.</summary>
		internal static string MakeFile(Clearinghouse clearinghouseClin,List<ClaimSendQueueItem> queueItems,int batchNum,EnumClaimMedType medType,
			IFormClaimFormItemEdit formClaimFormItemEdit,Renaissance.FillRenaissanceDelegate fillRenaissance,bool isAutomatic,ClaimLaunchReport claimLaunchReport,Action<string> actionShowX12,
			out string error,List<Api.LegacyClaimFile> listLegacyClaimFiles=null)
		{
			error="";
			if(listLegacyClaimFiles==null && clearinghouseClin.Eformat.In(ElectronicClaimFormat.Renaissance,ElectronicClaimFormat.Dutch)) {//X12's writer looks at it itself
				error=GetReasonNotToMake(queueItems);
				if(error!="") {
					return "";
				}
			}
			if(clearinghouseClin.Eformat==ElectronicClaimFormat.Renaissance) {
				return Renaissance.SendBatch(clearinghouseClin,queueItems,batchNum,formClaimFormItemEdit,fillRenaissance,claimLaunchReport,out error,listLegacyClaimFiles);
			}
			if(clearinghouseClin.Eformat==ElectronicClaimFormat.Dutch) {
				return Dutch.SendBatch(clearinghouseClin,queueItems,batchNum,claimLaunchReport,out error,listLegacyClaimFiles);
			}
			string messageText=x837Controller.SendBatch(clearinghouseClin,queueItems,batchNum,medType,isAutomatic,claimLaunchReport,actionShowX12,listLegacyClaimFiles?[0].Text);
			error=claimLaunchReport.ReasonNoFile;
			return messageText;
		}

		///<summary>Hands the batch over: launches the client program of this clearinghouse, or uploads the batch, if applicable. actionShow gets what staff should know at once although the
		///claims went. isWaitShown: away from the window's thread, with its progress window; without it as before, but for the OpenPMS API's connection when an answer is lost.</summary>
		internal static ClaimLaunchResult HandOver(Clearinghouse clearinghouseClin,List<ClaimSendQueueItem> queueItems,int batchNum,string messageText,EnumClaimMedType medType,
			ClaimLaunchReport claimLaunchReport,Action<string> actionShow,bool isWaitShown=false)
		{
			ClaimLaunchResult claimLaunchResult=null;
			if(clearinghouseClin.CommBridge==EclaimsCommBridge.OpenPmsApi) {
				//CH-API (docs/specs/clearinghouse-openpms-api.md, 3): the 837 to the OpenPMS API; its 999 or TA1 comes back at once. It asks staff in between, so it waits by itself.
				claimLaunchResult=OpenPmsApiClearinghouse.Launch(clearinghouseClin,queueItems,batchNum,messageText,claimLaunchReport,isWaitShown);
			}
			else if(isWaitShown) {
				claimLaunchReport.RunWaiting(Lans.g("Eclaims","Handing the claims over. Please wait until it is done..."),false,null,
					() => claimLaunchResult=Launch(clearinghouseClin,batchNum,messageText,medType,claimLaunchReport,actionShow));
			}
			else {
				claimLaunchResult=Launch(clearinghouseClin,batchNum,messageText,medType,claimLaunchReport,actionShow);
			}
			if(!claimLaunchResult.IsSent) {
				return claimLaunchResult;
			}
			StringBuilder errorMessage=new StringBuilder();
			bool isHandledByPlugin=Plugins.HookMethod(null,"Eclaims.SendBatch_afterClientProgramLaunch",clearinghouseClin,messageText,errorMessage);
			if(isHandledByPlugin && errorMessage.Length > 0) {
				//LEGACY-SEND: this came after the hand-over above, and nothing was said.
				return ClaimLaunchResult.NotKnown(errorMessage.ToString());
			}
			if(!isHandledByPlugin && IsFileMissing(clearinghouseClin)) {
				return ClaimLaunchResult.NotSent(GetNoFileMessage(clearinghouseClin));//no file, and no plug-in took the claims
			}
			return claimLaunchResult;
		}

		private static ClaimLaunchResult Launch(Clearinghouse clearinghouseClin,int batchNum,string messageText,EnumClaimMedType medType,ClaimLaunchReport claimLaunchReport,
			Action<string> actionShow)
		{
			ClaimLaunchResult claimLaunchResult=ClaimLaunchResult.Sent(ClaimHandedOver.FileWritten);
			switch(clearinghouseClin.CommBridge) {
				case EclaimsCommBridge.None:
				case EclaimsCommBridge.Renaissance:
				case EclaimsCommBridge.PostnTrack:
					claimLaunchResult=AttemptLaunch(clearinghouseClin,batchNum,actionShow);
					break;
				case EclaimsCommBridge.WebMD:
					claimLaunchResult=WebMD.Launch(clearinghouseClin,batchNum,claimLaunchReport:claimLaunchReport);
					break;
				case EclaimsCommBridge.ClaimConnect:
					claimLaunchResult=ClaimConnect.Launch(clearinghouseClin,batchNum,claimLaunchReport:claimLaunchReport);
					if(claimLaunchResult.IsSent) {
						claimLaunchResult=ClaimLaunchResult.Sent(ClaimHandedOver.Answered,textDone:"Upload successful.");
					}
					break;
				case EclaimsCommBridge.RECS:
					claimLaunchResult=RECS.Launch(clearinghouseClin,batchNum);
					ShowNotStarted("Claim file created, but could not launch RECS client.","\r\n");
					break;
				case EclaimsCommBridge.Inmediata:
					claimLaunchResult=Inmediata.Launch(clearinghouseClin,batchNum);
					ShowNotStarted("Claim file created, but could not launch Inmediata client.","\r\n");
					break;
				case EclaimsCommBridge.AOS:// added by SPK 7/13/05
					claimLaunchResult=AOS.Launch(clearinghouseClin,batchNum);
					ShowNotStarted("Claim file created, but could not launch AOS Communicator.","\r\n");
					break;
				case EclaimsCommBridge.ClaimX:
					claimLaunchResult=ClaimX.Launch(clearinghouseClin,batchNum);
					ShowNotStarted("Claim file created, but encountered an error while launching ClaimX Client.",":\r\n");
					break;
				case EclaimsCommBridge.MercuryDE:
					claimLaunchResult=MercuryDE.Launch(clearinghouseClin,batchNum,claimLaunchReport:claimLaunchReport);
					break;
				case EclaimsCommBridge.EmdeonMedical:
					claimLaunchResult=EmdeonMedical.Launch(clearinghouseClin,batchNum,medType,claimLaunchReport:claimLaunchReport);
					break;
				case EclaimsCommBridge.DentiCal:
					claimLaunchResult=DentiCal.Launch(clearinghouseClin,batchNum,claimLaunchReport:claimLaunchReport);
					break;
				case EclaimsCommBridge.NHS:
					claimLaunchResult=NHS.Launch(clearinghouseClin,batchNum);
					break;
				case EclaimsCommBridge.EDS:
					claimLaunchResult=EDS.Launch(clearinghouseClin,messageText,claimLaunchReport:claimLaunchReport);
					break;
				case EclaimsCommBridge.EdsMedical:
					claimLaunchResult=EdsMedical.Launch(clearinghouseClin,messageText,claimLaunchReport:claimLaunchReport);
					break;
				case EclaimsCommBridge.Lantek:
					claimLaunchResult=Lantek.Launch(clearinghouseClin,batchNum,claimLaunchReport:claimLaunchReport);
					break;
				case EclaimsCommBridge.VyneDental:
					claimLaunchResult=VyneDental.Launch(clearinghouseClin,batchNum,claimLaunchReport:claimLaunchReport);
					break;
			}
			void ShowNotStarted(string text,string separator) {
				if(claimLaunchResult.HandedOver==ClaimHandedOver.FileWritten) {
					actionShow(Lans.g("Eclaims",text)+separator+claimLaunchResult.Reason);
				}
			}
			return claimLaunchResult;
		}

		///<summary>What staff read once a batch that went is recorded. "" for nothing.</summary>
		internal static string GetTextDone(ClaimLaunchResult claimLaunchResult,ClaimLaunchReport claimLaunchReport) {
			return claimLaunchResult.TextDone+(claimLaunchResult.TextDone!="" && claimLaunchReport.Notice!="" ? "\r\n\r\n" : "")+claimLaunchReport.Notice;
		}

		///<summary>What staff read of a batch that certainly did not go.</summary>
		internal static string GetTextNotSent(string error,ClaimLaunchReport claimLaunchReport) {
			return Lans.g("Eclaims","Error sending.")+"\r\n"+error+GetTextNotice(claimLaunchReport);
		}

		internal static string GetTextNotice(ClaimLaunchReport claimLaunchReport) {
			return claimLaunchReport.Notice=="" ? "" : "\r\n\r\n"+claimLaunchReport.Notice;
		}

		///<summary>The batch as the clearinghouse shows it.</summary>
		internal static string GetBatchText(Clearinghouse clearinghouseClin,int batchNum) {
			return Lans.g("Eclaims","batch")+" "+batchNum.ToString(System.Globalization.CultureInfo.InvariantCulture)+", "+clearinghouseClin.Description;
		}
		#endregion The parts of a send, whoever records it (LEGACY-SEND, slice LS-4)

		///<summary>LEGACY-SEND: a batch that failed. When the receiver cannot have it, staff read why, and the claims are as they were. When nobody knows,
		///the claims are not marked sent either: UnconfirmedSends records them, so they carry a warning and are not sent again without asking. False.
		///</summary>
		private static bool EndNotSent(Clearinghouse clearinghouseClin,List<ClaimSendQueueItem> queueItems,EtransType etransType,int batchNum,string messageText,
			string error,ClaimLaunchReport claimLaunchReport,Action<string> actionShow,List<Etrans> listEtransInDoubt=null)
		{
			if(!claimLaunchReport.IsUnconfirmed) {
				UnconfirmedSends.Remove(listEtransInDoubt??new List<Etrans>());
				actionShow(GetTextNotSent(error,claimLaunchReport));
				return false;
			}
			if(listEtransInDoubt==null) {//else recorded before the hand-over
				UnconfirmedSends.Record(clearinghouseClin.HqClearinghouseNum,queueItems,etransType,batchNum,messageText,GetWhereToLook(batchNum),Security.CurUser.UserNum);
			}
			actionShow(UnconfirmedSends.GetMessage(queueItems.Count,error,GetBatchText(clearinghouseClin,batchNum))+GetTextNotice(claimLaunchReport));
			return false;
		}

		private static string GetWhereToLook(int batchNum) {
			return "Ask the clearinghouse about batch "+batchNum.ToString(System.Globalization.CultureInfo.InvariantCulture)+" before sending again.";
		}

		///<summary>If no comm bridge is selected for a clearinghouse, this launches any client program the user has entered.  We do not want to cause a rollback, so it always counts as sent.</summary>
		private static ClaimLaunchResult AttemptLaunch(Clearinghouse clearinghouseClin,int batchNum,Action<string> actionShow){ //called from Eclaims.cs. clinic-level clearinghouse passed in.
			if(clearinghouseClin.ClientProgram==""){
				return ClaimLaunchResult.Sent(ClaimHandedOver.FileWritten);
			}
			if(!File.Exists(clearinghouseClin.ClientProgram)){
				actionShow(clearinghouseClin.ClientProgram+" "+Lans.g("Eclaims","does not exist."));
				return ClaimLaunchResult.Sent(ClaimHandedOver.FileWritten);
			}
			try{
				ODFileUtils.ProcessStart(clearinghouseClin.ClientProgram);
				return ClaimLaunchResult.Sent(ClaimHandedOver.ProgramStarted);
			}
			catch(ODException odEx) {
				actionShow(odEx.Message);
			}
			catch(Exception ex) {
				actionShow(Lans.g("Eclaims","Client program could not be started.  It may already be running. You must open your client program to finish sending claims."));
				ex.DoNothing();
			}
			return ClaimLaunchResult.Sent(ClaimHandedOver.FileWritten);
		}

		///<summary>What a stored claim is missing, before it is sent: the OpenPMS API checks it where the claims are read through it (READS-RD6, section 18), else the program, as below.</summary>
		public static ClaimSendQueueItem GetMissingData(Clearinghouse clearinghouseClin,ClaimSendQueueItem queueItem) {
			Meth.NoCheckMiddleTierRole();
			if(queueItem==null) {
				return new ClaimSendQueueItem() { MissingData=Lans.g("Eclaims","Unable to fill claim data. Please recreate claim.") };
			}
			queueItem.Warnings="";
			queueItem.MissingData="";
			queueItem.ErrorsPreventingSave="";
			queueItem.ListFindings=null;
			bool isCheckedHere=clearinghouseClin!=null && clearinghouseClin.Eformat.In(ElectronicClaimFormat.Canadian,ElectronicClaimFormat.Ramq);//LEGACY-SEND (LS-7): the program makes their messages, and checks them
			return !isCheckedHere && ClaimsSendRouted.CheckOne(queueItem) ? queueItem : GetMissingData(clearinghouseClin,queueItem,false,false);
		}

		///<summary>Fills the missing data field on the queueItem that was passed in.  This contains all missing data on this claim.  Claim will not be allowed to be sent electronically unless this string comes back empty.  Set skipUB04 true to skip validating fields within the UB04 group box in the Claim Edit window. The program's own check: a new claim is checked by the API as it makes it.</summary>
		public static ClaimSendQueueItem GetMissingData(Clearinghouse clearinghouseClin,ClaimSendQueueItem queueItem,bool skipUB04,bool isNewClaim) {
			using System.IDisposable keptWhole=OpenPmsDentalBusiness.Api.ClaimsArea.ClaimReads.IsOn() ? null : OpenPmsDentalBusiness.Api.PatientsArea.PatientRows.KeepWhole(OpenPmsDentalBusiness.Api.PatientsArea.HiddenValuesFor.Claim);
			//Middle Tier check is a necessary part of speed enhancements implemented in job E3915. 
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<ClaimSendQueueItem>(MethodBase.GetCurrentMethod(),clearinghouseClin,queueItem,skipUB04,isNewClaim);
			}
			if(queueItem==null) {
				return new ClaimSendQueueItem() { MissingData=Lans.g("Eclaims","Unable to fill claim data. Please recreate claim.") };
			}
			queueItem.Warnings="";
			queueItem.MissingData="";
			queueItem.ErrorsPreventingSave="";
			queueItem.ListFindings=null;
			//this is usually just the default clearinghouse or the clearinghouse for the PayorID.
			if(clearinghouseClin==null) {
				if(queueItem.MedType==EnumClaimMedType.Dental) {
					queueItem.MissingData+="No default dental clearinghouse set.";
				}
				else {
					queueItem.MissingData+="No default medical/institutional clearinghouse set.";
				}
				return queueItem;
			}
			if(ClaimFormat4010.IsUsedBy(clearinghouseClin)) {
				queueItem.MissingData=ClaimFormat4010.GetText(clearinghouseClin);
				return queueItem;
			}
			#region Data Sanity Checking (for Replication)
			//Example: We had one replication customer who was able to delete an insurance plan for which was attached to a claim.
			//Imagine two replication servers, server A and server B.  An insplan is created which is not associated to any claims.
			//Both databases have a copy of the insplan.  The internet connection is lost.  On server A, a user deletes the insurance
			//plan (which is allowed because no claims are attached).  On server B, a user creates a claim with the insurance plan.
			//When the internet connection returns, the delete insplan statement is run on server B, which then creates a claim with
			//an invalid InsPlanNum on server B.  Without the checking below, the send claims window would crash for this one scenario.
			Claim claim=Claims.GetClaim(queueItem.ClaimNum);//This should always exist, because we just did a select to get the queue item.
			InsPlan insPlan=InsPlans.RefreshOne(claim.PlanNum);
			if(insPlan==null) {//Check for missing PlanNums
				queueItem.ErrorsPreventingSave=Lans.g("Eclaims","Claim insurance plan record missing.  Please recreate claim.");
				queueItem.MissingData=Lans.g("Eclaims","Claim insurance plan record missing.  Please recreate claim.");
				return queueItem;
			}
			if(claim.InsSubNum2!=0) {
				InsPlan insPlan2=InsPlans.RefreshOne(claim.PlanNum2);
				if(insPlan2==null) {//Check for missing PlanNums
					queueItem.MissingData=Lans.g("Eclaims","Claim other insurance plan record missing.  Please recreate claim.");
					return queueItem;//This will let the office send other claims that passed validation without throwing an exception.
				}
			}
			#endregion Data Sanity Checking (for Replication)
			if(claim.ProvTreat==0) {//This has only happened in the past due to a conversion.
				queueItem.MissingData=Lans.g("Eclaims","No treating provider set.");
				return queueItem;
			}
			try {
				if(clearinghouseClin.Eformat==ElectronicClaimFormat.x837D_5010_dental
					|| clearinghouseClin.Eformat==ElectronicClaimFormat.x837_5010_med_inst) {
					X837_5010.Validate(clearinghouseClin,queueItem,skipUB04);//,out warnings);
					//return;
				}
				else if(clearinghouseClin.Eformat==ElectronicClaimFormat.Renaissance) {
					queueItem.MissingData=Renaissance.GetMissingData(queueItem);
					//return;
				}
				else if(clearinghouseClin.Eformat==ElectronicClaimFormat.Canadian) {
					queueItem.MissingData=Canadian.GetMissingData(queueItem,isNewClaim);//will also set warnings
					//return;
				}
				else if(clearinghouseClin.Eformat==ElectronicClaimFormat.Dutch) {
					Dutch.GetMissingData(queueItem);//,out warnings);
					//return;
				}
				else if(clearinghouseClin.Eformat==ElectronicClaimFormat.Ramq) {
					Ramq.GetMissingData(clearinghouseClin,queueItem);
				}
			}
			catch(Exception e) {
				queueItem.MissingData=Lans.g("Eclaims","Unable to validate claim data:")+" "+e.Message+Lans.g("Eclaims"," Please recreate claim.");
			}
			//Open Dental 26.1: the EDS-specific local checks for claims that go to EDS (VendorDirect/Eds/EdsClaimValidation). Never calls EDS.
			VendorDirect.Eds.EdsClaimValidation.AddLocalChecksToQueueItem(clearinghouseClin,queueItem);
			return queueItem;
		}

	


	}
}



























