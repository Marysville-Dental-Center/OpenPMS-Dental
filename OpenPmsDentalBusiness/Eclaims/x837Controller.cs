using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using CodeBase;
using System.Linq;

namespace OpenPmsDentalBusiness.Eclaims
{
	/// <summary></summary>
	public partial class x837Controller {

		private static string RECSFileExistsMsg => Lans.g("FormClaimsSend","You must send your existing claims from the RECS program before you can "
			+"create another batch.");

		static x837Controller() {
			//Need to initialize this here because the shared half of this class (Shared\ODCloudClient\x837Controller.cs) does not use OpenPmsDentalBusiness.Lans.
			_lans_g=Lans.g;
		}

		///<summary></summary>
		public x837Controller()
		{
			
		}

		///<summary>Gets the filename for this batch. Used when saving.</summary>
		private static string GetFileName(Clearinghouse clearinghouseClin,int batchNum,bool isAutomatic) { //called from this.SendBatch. Clinic-level clearinghouse passed in.
			if(clearinghouseClin.CommBridge==EclaimsCommBridge.WebMD) { //If attempting to use WebMD, exit if client program does not exist.
				if(!File.Exists(clearinghouseClin.ClientProgram)) {
					MessageBox.Show(Lans.g("Eclaims","The ChangeHealthcare program (WebMD) is not installed at the expected path. Go to Setup, Family / Insurance, Clearinghouses, and double-click ") + clearinghouseClin.Description + Lans.g("Eclaims"," to confirm the Launch Client Program path."));
							return "";
				}
			}
			string saveFolder=clearinghouseClin.ExportPath;
			if(!Directory.Exists(saveFolder)) {
				if(!isAutomatic) {
					string message=saveFolder+Lans.g("Eclaims"," not found. Attempt to create?");
					MessageBoxButtons messsageBoxButtons=MessageBoxButtons.YesNo;
					string title=""; 
					DialogResult dialogResult=MessageBox.Show(message,title,messsageBoxButtons);
					if (dialogResult==DialogResult.Yes) {
						try{
							Directory.CreateDirectory(saveFolder);
							MessageBox.Show(Lans.g("Eclaims","Folder created."));
						}
						catch {
							MessageBox.Show(Lans.g("Eclaims","Could not create directory ")+saveFolder+Lans.g("Eclaims","\r\nGo to Setup, Family / Insurance, Clearinghouses, and double-click the desired clearinghouse to update the path."));
							return "";
						}
					}
					else {
						MessageBox.Show(saveFolder+Lans.g("Eclaims"," not created. \r\nGo to Setup, Family / Insurance, Clearinghouses, and double-click the desired clearinghouse to update the path."));
							return "";
					}
				}
			}
			if(clearinghouseClin.CommBridge==EclaimsCommBridge.RECS){
				if(File.Exists(ODFileUtils.CombinePaths(saveFolder,"ecs.txt"))){
					if(!isAutomatic) {
						MessageBox.Show(RECSFileExistsMsg);
					}
					return "";//prevents overwriting an existing ecs.txt.
				}
				return ODFileUtils.CombinePaths(saveFolder,"ecs.txt");
			}
			else if(clearinghouseClin.CommBridge==EclaimsCommBridge.ClaimConnect) {
				//creating workstation specific claim upload folders for claimconnect
				string filePath = ODFileUtils.CombinePaths(saveFolder, ODEnvironment.MachineName.TrimEnd(' '));
				if(!Directory.Exists(filePath)) {
					try {
						Directory.CreateDirectory(filePath);
					}
					catch (Exception e) {
						MessageBox.Show(e.Message);
					}
				}
				saveFolder = filePath;
				return ODFileUtils.CombinePaths(saveFolder,"claims"+batchNum.ToString()+".txt");
			}
			else{
				return ODFileUtils.CombinePaths(saveFolder,"claims"+batchNum.ToString()+".txt");
			}
		}

		///<summary>If file creation was successful but communications failed, then this deletes the X12 file.  This is not used in the Tesia bridge because of the unique filenaming.</summary>
		public static void Rollback(Clearinghouse clearinghouseClin,int batchNum) {//called from various eclaims classes. Clinic-level clearinghouse passed in.
			if(clearinghouseClin.CommBridge==EclaimsCommBridge.RECS) {
				//A RECS rollback never deletes the file, because there is only one
			}
			else {
				//This is a Windows extension, so we do not need to worry about Unix path separator characters.
				try {
					File.Delete(ODFileUtils.CombinePaths(clearinghouseClin.ExportPath,"claims"+batchNum.ToString()+".txt"));
				}
				catch(Exception ex) {
					ex.DoNothing();
				}
			}
		}

		///<summary>Whether the batch is also a file. CH-API: the OpenPMS API takes the batch itself; no file is written for it (its window has no export folder).</summary>
		public static bool IsFileWritten(Clearinghouse clearinghouseClin) {
			return clearinghouseClin.IsClaimExportAllowed && clearinghouseClin.CommBridge!=EclaimsCommBridge.OpenPmsApi;
		}

		///<summary>LEGACY-SEND: whether a batch's file could be saved now: the folder, made when staff want it, and what else GetFileName looks at. Says what is wrong. Asked
		///before the batch has its number.</summary>
		public static bool CanSaveFile(Clearinghouse clearinghouseClin,bool isAutomatic) {
			return !IsFileWritten(clearinghouseClin) || GetFileName(clearinghouseClin,0,isAutomatic)!="";
		}

		///<summary>Called from Eclaims and includes multiple claims.  Returns the string that was sent.  
		///The string needs to be parsed to determine the transaction numbers used for each claim.</summary>
		///LEGACY-SEND: actionShow gets the messages of a failure instead of a message box; claimLaunchReport is told the file's path before it is written. textMade: the batch as the
		///OpenPMS API made it; null: made here.
		public static string SendBatch(Clearinghouse clearinghouseClin,List<ClaimSendQueueItem> queueItems,int batchNum,EnumClaimMedType medType,
			bool isAutomatic,ClaimLaunchReport claimLaunchReport=null,Action<string> actionShow=null,string textMade=null) 
		{
			void ShowMessage(string text,string title) {
				if(actionShow!=null) {
					actionShow(text);
					return;
				}
				MessageBox.Show(text,title);
			}
			//each batch is already guaranteed to be specific to one clearinghouse, one clinic, and one EnumClaimMedType
			//Clearinghouse clearhouse=ClearinghouseL.GetClearinghouse(queueItems[0].ClearinghouseNum);
			//X12-SENDER: refused before any folder or file is made when the practice is the sender and its TIN, name or telephone is missing. A batch that the API made has its sender.
			if(textMade==null && !CanMakeSender(clearinghouseClin,queueItems,isAutomatic)) {
				return "";
			}
			string saveFile="";
			bool isFileWritten=IsFileWritten(clearinghouseClin);
			if(isFileWritten) {
				saveFile=GetFileName(clearinghouseClin,batchNum,isAutomatic);
				if(saveFile==""){
					return "";
				}
			}
			string messageText;
			try{
				messageText=textMade??GenerateBatch(clearinghouseClin,queueItems,batchNum,medType);
			}
			catch(ODException odex) {
				ShowMessage(odex.Message,"x837");
				return "";
			}
			if(isFileWritten) {
				if(clearinghouseClin.CommBridge==EclaimsCommBridge.PostnTrack) {
					//need to clear out all CRLF from entire file
					messageText=messageText.Replace("\r","");
					messageText=messageText.Replace("\n","");
				}
				//LEGACY-SEND: its program uploads every file of the folder, so nobody else may send from it from before the file is there.
				if(clearinghouseClin.CommBridge==EclaimsCommBridge.WebMD && claimLaunchReport!=null && !WebMD.TakeFolder(clearinghouseClin,claimLaunchReport,out string errorFolder)) {
					claimLaunchReport.ReleaseFolder();
					claimLaunchReport.ReasonNoFile=errorFolder;
					return "";
				}
				byte[] arrayBytes=Encoding.ASCII.GetBytes(messageText);
				if(claimLaunchReport?.FuncBeforeFile!=null && !claimLaunchReport.FuncBeforeFile(saveFile,arrayBytes)) {
					return "";
				}
				try {
					File.WriteAllBytes(saveFile,arrayBytes);
				}
				catch(Exception ex) {
					LegacyFileFound legacyFileFound=LegacySendFile.Of(saveFile,arrayBytes).Find();
					if(legacyFileFound==LegacyFileFound.Own || legacyFileFound==LegacyFileFound.NotKnown) {//LEGACY-SEND, bug 38: cut short, for want of space. It stayed for the vendor's program, and the claims waited to be sent again.
						if(!ClaimExportFolder.TryDelete(saveFile) && LegacyBatchFiles.MayStillGo(clearinghouseClin.CommBridge) && claimLaunchReport!=null) {
							claimLaunchReport.IsUnconfirmed=true;
							claimLaunchReport.AddNotice(Lans.g("Eclaims","This file could not be removed. Delete it, so it is never sent:")+" "+saveFile);
						}
					}
					claimLaunchReport?.ReleaseFolder();//not while a message stands open
					if(ex is UnauthorizedAccessException) {
						ShowMessage(ex.Message+"  Permissions for that folder need to be changed.","File Permissions");
						return "";
					}
					ShowMessage(ex.Message,"");
					return "";
				}
				try {
					CopyToArchive(saveFile,doThrow:actionShow!=null);
				}
				catch(ODException ex) {//the batch goes on without its copy
					ShowMessage(ex.Message,"");
				}
			}
			return messageText;
		}

		///<summary>X12-SENDER: true when the batch has a sender: the clearinghouse's Sender TIN, or the practice's TIN, name and telephone. Otherwise
		///shows what to fill in and where (unless isAutomatic) and returns false: Open Dental Inc is never the sender.</summary>
		public static bool CanMakeSender(Clearinghouse clearinghouseClin,List<ClaimSendQueueItem> queueItems,bool isAutomatic) {
			try {
				X12Sender.GetSender(clearinghouseClin,GetClinicNum(queueItems));
			}
			catch(ODException odex) {
				if(!isAutomatic) {
					MessageBox.Show(odex.Message,"x837");
				}
				return false;
			}
			return true;
		}

		///<summary>The clinic of a batch's claims: every claim of a batch has the same clinic. 0 for an empty batch.</summary>
		private static long GetClinicNum(List<ClaimSendQueueItem> queueItems) {
			if(queueItems==null || queueItems.Count==0) {
				return 0;
			}
			return queueItems[0].ClinicNum;
		}

		///<summary>Helper method for SendBatch that generates the X837 messagetext. This method is public as it is used in ClaimConnect.cs
		///Throws an ODException (X12-SENDER) when the clearinghouse has no Sender TIN and the practice's TIN, name or telephone is missing, and for one that is still set to 4010 (ClaimFormat4010).</summary>
		public static string GenerateBatch(Clearinghouse clearinghouseClin,List<ClaimSendQueueItem> queueItems,int batchNum,EnumClaimMedType medType) {
			if(ClaimFormat4010.IsUsedBy(clearinghouseClin)) {
				throw new ODException(ClaimFormat4010.GetText(clearinghouseClin));
			}
			X12Sender.GetSender(clearinghouseClin,GetClinicNum(queueItems));//X12-SENDER: refused before anything is written.
			string messageText="";
			using(MemoryStream ms=new MemoryStream()) {
				using(StreamWriter sw=new StreamWriter(ms)) {
					X837_5010.GenerateMessageText(sw,clearinghouseClin,batchNum,queueItems,medType);//Any of the 3 kinds of 5010
					sw.Flush();//Write contents of sw into ms.
					ms.Position=0;//Reset position to 0, or else the StreamReader below will not read anything.
					using(StreamReader sr=new StreamReader(ms,Encoding.ASCII)) {
						messageText=sr.ReadToEnd();
					}
				}
			}
			return messageText;
		}

		/// <summary>True if all listClaimProcs point to a procNum in listAllProcs, otherwise false.
		/// Called when sending a claim to validate that all claimProcs for a claim exists in the list of procNums.</summary>
		/// <param name="listClaimProcs">List of claimProcs for a specific claim.</param>
		/// <param name="listAllProcs">List of all procs for a patient or all procs for a specific claim.</param>
		/// <param name="claim">The claim associated to given list of claimProcs.</param>
		/// <param name="error">An out param that describes the error when returning false, otherwise blank.</param>
		/// <returns>True if all claimProcs point to a procNum in given list, otherwise false.</returns>
		public static bool HasValidProcNums(List<ClaimProc> listClaimProcs, List<Procedure> listAllProcs,Claim claim,out string error) {
			error="";
			List<long> listProcNums=listAllProcs.Select(y => y.ProcNum).ToList();
			if(listClaimProcs.Any(x => !listProcNums.Contains(x.ProcNum))) {//claimProcs does not contain total payment rows or Canadian lab estimates.
				//Eventually we loop through claimProcs, calling Procedures.GetProcFromList(), which returns a "blank" procedure if no procedure in 
				//procList exists that matches the claimproc.  This results in a Procedure with null properties (ex: Procedure.CodeMod1), which cannot be
				//written to the functional group.  A solution is for the user to delete the claim, then run DBM, which will remove the orphaned claimproc.
				error=Lans.g("x837","The following claim is linked to an invalid estimate:\r\n"+RecordReferenceText.Of(RecordKind.Patient,claim.PatNum)//NAMES-2: named where shown
					+"\r\nDate: "+claim.DateService+"\r\nDelete the claim, run Database Maintenance, and recreate the claim.");
			}
			return error.IsNullOrEmpty();
		}

		

		
	



		

	}
}
