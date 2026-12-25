using CodeBase;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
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
			bool isClaimsAreaServed;
			try {
				isClaimsAreaServed=Api.ApiClaims.IsClaimsAreaServed();
			}
			catch(Api.ApiException ex) {//The API owns the claims area and does not answer: nothing is sent.
				actionShow(ex.Message);
				return false;
			}
			if(isClaimsAreaServed) {
				//CLAIMS-MOVE-5: every batch (Send Claims, Edit Claim's Send, the predeterminations the program sends) goes through sendClaims.
				return ClaimsSendRouted.SendBatch(queueItems,actionShow,claimLaunchReport:claimLaunchReport);
			}
			string messageText="";
			claimLaunchReport=claimLaunchReport??new ClaimLaunchReport();//LEGACY-SEND: on which side of the hand-over a failed send failed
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
			//X12-SENDER: an X12 batch is refused before its batch number is taken when the practice is the sender and its TIN, name or telephone
			//is missing. Open Dental Inc is never the sender.
			if(clearinghouseClin.Eformat.In(ElectronicClaimFormat.x837D_4010,ElectronicClaimFormat.x837D_5010_dental,ElectronicClaimFormat.x837_5010_med_inst)
				&& !x837Controller.CanMakeSender(clearinghouseClin,queueItems,isAutomatic))
			{
				return false;
			}
			//get next batch number for this clearinghouse
			int batchNum=Clearinghouses.GetNextBatchNumber(clearinghouseClin);
			//---------------------------------------------------------------------------------------
			//Create the claim file for this clearinghouse
			if(clearinghouseClin.Eformat==ElectronicClaimFormat.x837D_4010
				|| clearinghouseClin.Eformat==ElectronicClaimFormat.x837D_5010_dental
				|| clearinghouseClin.Eformat==ElectronicClaimFormat.x837_5010_med_inst) 
			{
				messageText=x837Controller.SendBatch(clearinghouseClin,queueItems,batchNum,medType,isAutomatic);
			}
			else if(clearinghouseClin.Eformat==ElectronicClaimFormat.Renaissance){
				messageText=Renaissance.SendBatch(clearinghouseClin,queueItems,batchNum,formClaimFormItemEdit,fillRenaissance,claimLaunchReport);
				if(messageText=="") {//LEGACY-SEND: a file that could not be saved used to count as sent
					return EndNotSent(clearinghouseClin,queueItems,EtransType.Claim_Ren,batchNum,messageText,Renaissance.ErrorMessage,claimLaunchReport,actionShow);
				}
			}
			else if(clearinghouseClin.Eformat==ElectronicClaimFormat.Dutch) {
				messageText=Dutch.SendBatch(clearinghouseClin,queueItems,batchNum);
			}
			else if(clearinghouseClin.Eformat==ElectronicClaimFormat.Ramq) {
				//LEGACY-SEND: the file is made; nothing uploads it, so the claims are not marked sent.
				actionShow(Ramq.MakeBatchFile(clearinghouseClin,queueItems,batchNum));
				return false;
			}
			else{
				//(ElectronicClaimFormat.None does not get sent)
				actionShow(Lans.g("Eclaims","The claims were not sent.")+"\r\n"+clearinghouseClin.Description+" "+Lans.g("Eclaims","has no claim format. Go to Setup, "
					+"Family/Insurance, Clearinghouses, and double-click it to choose one."));
				return false;
			}
			if(messageText==""){//if failed to create claim file properly,
				return false;//don't launch program or change claim status
			}
			//Bug 36 (docs/specs/legacy-claims-sending.md): the claims were marked sent only after the hand-over. When the program, the computer or the database stopped in between, the
			//clearinghouse had them and they waited to be sent as if they had never gone. Now nobody knows about them until it is known. The OpenPMS API knows its batches itself.
			List<Etrans> listEtransInDoubt=clearinghouseClin.CommBridge==EclaimsCommBridge.OpenPmsApi ? new List<Etrans>()
				: UnconfirmedSends.Record(clearinghouseClin.HqClearinghouseNum,queueItems,clearinghouseClin.Eformat==ElectronicClaimFormat.Renaissance ? EtransType.Claim_Ren : EtransType.ClaimSent,
					batchNum,messageText,GetWhereToLook(batchNum),Security.CurUser.UserNum);
			//----------------------------------------------------------------------------------------
			//Launch Client Program for this clearinghouse if applicable
			string textDone="";//LEGACY-SEND: shown once the claims are marked sent; a message box in between left them unsent for as long as it stood open.
			string ackOpenPmsApi="";//CH-API: the batch's acknowledgement, imported once the claims are marked sent.
			if(clearinghouseClin.CommBridge==EclaimsCommBridge.None){
				AttemptLaunch(clearinghouseClin,batchNum,actionShow);
			}
			else if(clearinghouseClin.CommBridge==EclaimsCommBridge.WebMD){
				if(!WebMD.Launch(clearinghouseClin,batchNum,claimLaunchReport:claimLaunchReport)){
					return EndNotSent(clearinghouseClin,queueItems,EtransType.ClaimSent,batchNum,messageText,WebMD.ErrorMessage,claimLaunchReport,actionShow,listEtransInDoubt);
				}
			}
			else if(clearinghouseClin.CommBridge==EclaimsCommBridge.Renaissance){
				AttemptLaunch(clearinghouseClin,batchNum,actionShow);
			}
			else if(clearinghouseClin.CommBridge==EclaimsCommBridge.ClaimConnect){
				if(ClaimConnect.Launch(clearinghouseClin,batchNum,claimLaunchReport:claimLaunchReport)){
					textDone="Upload successful.";
				}
				else {
					return EndNotSent(clearinghouseClin,queueItems,EtransType.ClaimSent,batchNum,messageText,ClaimConnect.ErrorMessage,claimLaunchReport,actionShow,listEtransInDoubt);
				}
			}
			else if(clearinghouseClin.CommBridge==EclaimsCommBridge.RECS){
				if(!RECS.Launch(clearinghouseClin,batchNum)){
					actionShow(Lans.g("Eclaims","Claim file created, but could not launch RECS client.")+"\r\n"+RECS.ErrorMessage);
					//continue;
				}
			}
			else if(clearinghouseClin.CommBridge==EclaimsCommBridge.Inmediata){
				if(!Inmediata.Launch(clearinghouseClin,batchNum)){
					actionShow(Lans.g("Eclaims","Claim file created, but could not launch Inmediata client.")+"\r\n"+Inmediata.ErrorMessage);
					//continue;
				}
			}
			else if(clearinghouseClin.CommBridge==EclaimsCommBridge.AOS){ // added by SPK 7/13/05
				if(!AOS.Launch(clearinghouseClin,batchNum)){
					actionShow(Lans.g("Eclaims","Claim file created, but could not launch AOS Communicator.")+"\r\n"+AOS.ErrorMessage);
					//continue;
				}
			}
			else if(clearinghouseClin.CommBridge==EclaimsCommBridge.PostnTrack){
				AttemptLaunch(clearinghouseClin,batchNum,actionShow);
			}
			else if(clearinghouseClin.CommBridge==EclaimsCommBridge.MercuryDE){
				if(!MercuryDE.Launch(clearinghouseClin,batchNum,claimLaunchReport:claimLaunchReport)){
					return EndNotSent(clearinghouseClin,queueItems,EtransType.ClaimSent,batchNum,messageText,MercuryDE.ErrorMessage,claimLaunchReport,actionShow,listEtransInDoubt);
				}
			}
			else if(clearinghouseClin.CommBridge==EclaimsCommBridge.ClaimX) {
				if(!ClaimX.Launch(clearinghouseClin,batchNum)) {
					actionShow(Lans.g("Eclaims","Claim file created, but encountered an error while launching ClaimX Client.")+":\r\n"+ClaimX.ErrorMessage);
				}
			}
			else if(clearinghouseClin.CommBridge==EclaimsCommBridge.EmdeonMedical) {
				if(!EmdeonMedical.Launch(clearinghouseClin,batchNum,medType,claimLaunchReport:claimLaunchReport)) {
					return EndNotSent(clearinghouseClin,queueItems,EtransType.ClaimSent,batchNum,messageText,EmdeonMedical.ErrorMessage,claimLaunchReport,actionShow,listEtransInDoubt);
				}
			}
			else if(clearinghouseClin.CommBridge==EclaimsCommBridge.DentiCal) {
				if(!DentiCal.Launch(clearinghouseClin,batchNum,claimLaunchReport:claimLaunchReport)) {
					return EndNotSent(clearinghouseClin,queueItems,EtransType.ClaimSent,batchNum,messageText,DentiCal.ErrorMessage,claimLaunchReport,actionShow,listEtransInDoubt);
				}
			}
			else if(clearinghouseClin.CommBridge==EclaimsCommBridge.NHS) {
				if(!NHS.Launch(clearinghouseClin,batchNum)) {
					UnconfirmedSends.Remove(listEtransInDoubt);
					actionShow(Lans.g("Eclaims","Error sending.")+"\r\n"+NHS.ErrorMessage);
					return false;
				}
			}
			else if(clearinghouseClin.CommBridge==EclaimsCommBridge.EDS) {
				if(!EDS.Launch(clearinghouseClin,messageText,claimLaunchReport:claimLaunchReport)) {
					return EndNotSent(clearinghouseClin,queueItems,EtransType.ClaimSent,batchNum,messageText,EDS.ErrorMessage,claimLaunchReport,actionShow,listEtransInDoubt);
				}
			}
			else if(clearinghouseClin.CommBridge==EclaimsCommBridge.EdsMedical) {
				if(!EdsMedical.Launch(clearinghouseClin,messageText,claimLaunchReport:claimLaunchReport)) {
					return EndNotSent(clearinghouseClin,queueItems,EtransType.ClaimSent,batchNum,messageText,EdsMedical.ErrorMessage,claimLaunchReport,actionShow,listEtransInDoubt);
				}
			}
			else if(clearinghouseClin.CommBridge==EclaimsCommBridge.Lantek) {
				if(!Lantek.Launch(clearinghouseClin,batchNum,claimLaunchReport:claimLaunchReport)) {
					return EndNotSent(clearinghouseClin,queueItems,EtransType.ClaimSent,batchNum,messageText,Lantek.ErrorMessage,claimLaunchReport,actionShow,listEtransInDoubt);
				}
			}
			else if(clearinghouseClin.CommBridge==EclaimsCommBridge.VyneDental){
				if(!VyneDental.Launch(clearinghouseClin,batchNum,claimLaunchReport:claimLaunchReport)){
					return EndNotSent(clearinghouseClin,queueItems,EtransType.ClaimSent,batchNum,messageText,VyneDental.ErrorMessage,claimLaunchReport,actionShow,listEtransInDoubt);
				}
			}
			else if(clearinghouseClin.CommBridge==EclaimsCommBridge.OpenPmsApi) {
				//CH-API (docs/specs/clearinghouse-openpms-api.md, 3): the 837 to the OpenPMS API; its 999 or TA1 comes back at once.
				if(!OpenPmsApiClearinghouse.SendBatch(OpenPmsApiClearinghouse.CreateClient(),clearinghouseClin,batchNum,messageText,out ackOpenPmsApi,
					out string errorOpenPmsApi,funcSendAnyway:x => OpenPmsApiClearinghouse.IsSentAnyway(x,queueItems,claimLaunchReport,y => Lans.g("Eclaims",y))))
				{
					if(errorOpenPmsApi!="") {//"": staff did not send it
						actionShow(Lans.g("Eclaims","Error sending.")+"\r\n"+errorOpenPmsApi);
					}
					return false;
				}
			}
			StringBuilder errorMessage=new StringBuilder();
			if(Plugins.HookMethod(null,"Eclaims.SendBatch_afterClientProgramLaunch",clearinghouseClin,messageText,errorMessage)
				&& errorMessage.Length > 0)
			{
				//LEGACY-SEND: this came after the hand-over above, and nothing was said.
				claimLaunchReport.IsUnconfirmed=true;
				return EndNotSent(clearinghouseClin,queueItems,EtransType.ClaimSent,batchNum,messageText,errorMessage.ToString(),claimLaunchReport,actionShow,listEtransInDoubt);
			}
			//----------------------------------------------------------------------------------------
			//finally, mark the claims sent. (only if not Canadian)
			EtransType etype=EtransType.ClaimSent;
			if(clearinghouseClin.Eformat==ElectronicClaimFormat.Renaissance){
				etype=EtransType.Claim_Ren;
			}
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
			if(ackOpenPmsApi!="") {
				//CH-API: the acknowledgement matches the batch's claims by batch number, so it is imported after they are marked sent.
				OpenPmsApiClearinghouse.ImportAck(clearinghouseClin,ackOpenPmsApi,Security.CurUser.UserNum);
			}
			if(textDone!="" || claimLaunchReport.Notice!="") {
				actionShow(textDone+(textDone!="" && claimLaunchReport.Notice!="" ? "\r\n\r\n" : "")+claimLaunchReport.Notice);
			}
			return true;
		}

		///<summary>LEGACY-SEND: a batch that failed. When the receiver cannot have it, staff read why, and the claims are as they were. When nobody knows,
		///the claims are not marked sent either: UnconfirmedSends records them, so they carry a warning and are not sent again without asking. False.
		///</summary>
		private static bool EndNotSent(Clearinghouse clearinghouseClin,List<ClaimSendQueueItem> queueItems,EtransType etransType,int batchNum,string messageText,
			string error,ClaimLaunchReport claimLaunchReport,Action<string> actionShow,List<Etrans> listEtransInDoubt=null)
		{
			string notice=(claimLaunchReport.Notice=="" ? "" : "\r\n\r\n"+claimLaunchReport.Notice);
			if(!claimLaunchReport.IsUnconfirmed) {
				UnconfirmedSends.Remove(listEtransInDoubt??new List<Etrans>());
				actionShow(Lans.g("Eclaims","Error sending.")+"\r\n"+error+notice);
				return false;
			}
			string batchText=Lans.g("Eclaims","batch")+" "+batchNum.ToString(System.Globalization.CultureInfo.InvariantCulture)+", "+clearinghouseClin.Description;
			if(listEtransInDoubt==null) {//else recorded before the hand-over
				UnconfirmedSends.Record(clearinghouseClin.HqClearinghouseNum,queueItems,etransType,batchNum,messageText,GetWhereToLook(batchNum),Security.CurUser.UserNum);
			}
			actionShow(UnconfirmedSends.GetMessage(queueItems.Count,error,batchText)+notice);
			return false;
		}

		private static string GetWhereToLook(int batchNum) {
			return "Look with the clearinghouse for batch "+batchNum.ToString(System.Globalization.CultureInfo.InvariantCulture)+" before sending again.";
		}

		///<summary>If no comm bridge is selected for a clearinghouse, this launches any client program the user has entered.  We do not want to cause a rollback, so no return value.</summary>
		private static void AttemptLaunch(Clearinghouse clearinghouseClin,int batchNum,Action<string> actionShow){ //called from Eclaims.cs. clinic-level clearinghouse passed in.
			if(clearinghouseClin.ClientProgram==""){
				return;
			}
			if(!File.Exists(clearinghouseClin.ClientProgram)){
				actionShow(clearinghouseClin.ClientProgram+" "+Lans.g("Eclaims","does not exist."));
				return;
			}
			try{
				ODFileUtils.ProcessStart(clearinghouseClin.ClientProgram);
			}
			catch(ODException odEx) {
				actionShow(odEx.Message);
			}
			catch(Exception ex) {
				actionShow(Lans.g("Eclaims","Client program could not be started.  It may already be running. You must open your client program to finish sending claims."));
				ex.DoNothing();
			}
		}

		///<summary>Fills the missing data field on the queueItem that was passed in.  This contains all missing data on this claim.  Claim will not be allowed to be sent electronically unless this string comes back empty.  Set skipUB04 true to skip validating fields within the UB04 group box in the Claim Edit window.</summary>
		public static ClaimSendQueueItem GetMissingData(Clearinghouse clearinghouseClin,ClaimSendQueueItem queueItem,bool skipUB04=false,bool isNewClaim=false) {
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
				if(clearinghouseClin.Eformat==ElectronicClaimFormat.x837D_4010) {
					X837_4010.Validate(clearinghouseClin,queueItem);//,out warnings);
					//return;
				}
				else if(clearinghouseClin.Eformat==ElectronicClaimFormat.x837D_5010_dental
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



























