using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Security.Permissions;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using System.Xml;
using System.Xml.Serialization;
using System.Xml.XPath;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalStorage;

namespace OpenPmsDentalBusiness.Eclaims {
	/// <summary>
	/// aka Denti-Cal.
	/// </summary>
	public class DentiCal {

		///<summary></summary>
		public DentiCal() {
		}

		///<summary>Both sends and retrieves (batchNum 0: Sent when the reports came).</summary>
		///LEGACY-SEND: a send uploads this batch's file only. Files of earlier batches are moved aside: their claims stayed Waiting to Send, so uploading
		///them too sent those claims twice. A failed send's file is removed. claimLaunchReport says when it is not known whether the batch arrived.
		public static ClaimLaunchResult Launch(Clearinghouse clearinghouseClin,int batchNum,IODProgressExtended progress=null,ClaimLaunchReport claimLaunchReport=null) { //called from FormClaimReports and Eclaims.cs. clinic-level clearinghouse passed in.
			claimLaunchReport=claimLaunchReport??new ClaimLaunchReport();
			bool isOk=Launch(clearinghouseClin,batchNum,progress,claimLaunchReport,out string errorMessage);
			return ClaimLaunchResult.Of(isOk,claimLaunchReport.IsUnconfirmed,errorMessage);
		}

		private static bool Launch(Clearinghouse clearinghouseClin,int batchNum,IODProgressExtended progress,ClaimLaunchReport claimLaunchReport,out string errorMessage) {
			//Before this function is called, the X12 file for the current batch has already been generated in
			//the clearinghouse export folder.
			errorMessage="";
			//Step 1: Retrieve reports regarding the existing pending claim statuses.
			//Step 2: Send new claims in a new batch.
			progress=progress??new ODProgressExtendedNull();
			bool success=true;
			//Connect to the Denti-Cal SFTP server.
			ISftpSession sftpSession=null;
			progress.UpdateProgress(Lans.g(progress.LanThis,"Contacting web server"),"reports","17%",17);
			if(progress.IsPauseOrCancel()) {
				progress.UpdateProgress(Lans.g(progress.LanThis,"Canceled by user."));
				ClaimExportFolder.RemoveFailed(clearinghouseClin.ExportPath,batchNum,claimLaunchReport);
				return false;
			}
			try {
				GetRemoteHostAndPort(clearinghouseClin.ClientProgram,out string remoteHost,out int remotePort);
				sftpSession=ClaimHandOver.FuncSftpForTests!=null ? ClaimHandOver.FuncSftpForTests(remoteHost,remotePort)
					: new SftpSession(remoteHost,remotePort,clearinghouseClin.LoginID,clearinghouseClin.Password,SshHostKeys.Store);
				sftpSession.Connect();
			}
			catch(Exception ex) {
				errorMessage=Lans.g("DentiCal","Connection Failed")+": "+ex.Message;
				sftpSession?.Dispose();
				ClaimExportFolder.RemoveFailed(clearinghouseClin.ExportPath,batchNum,claimLaunchReport);
				return false;
			}
			progress.UpdateProgress(Lans.g(progress.LanThis,"Web server contact successful."));
			bool isRenamed=false;
			bool isHandedOver=false;//LEGACY-SEND: this batch's file is where the server takes it from, or may be
			try {
				string homeDir="/";//new production home root dir
				//At this point we are connected to the Denti-Cal SFTP server.
				if(batchNum==0) { //Retrieve reports.
					progress.UpdateProgress(Lans.g(progress.LanThis,"Downloading reports"),"reports","33%",33);
					if(progress.IsPauseOrCancel()) {
						progress.UpdateProgress(Lans.g(progress.LanThis,"Canceled by user."));
						return false;
					}
					if(!Directory.Exists(clearinghouseClin.ResponsePath)) {
						progress.UpdateProgress(Lans.g(progress.LanThis,"Clearinghouse response path is invalid."));
						return false;
						throw new Exception("Clearinghouse response path is invalid. Go to Setup, Family / Insurance, Clearinghouses, and double-click the desired clearinghouse to update the path.");
					}
					//Only retrieving reports so do not send new claims.
					//Although the documentation we received from Denti-Cal says that the folder name should start "OXi", that was not the case for a customer
					//that we connected to and Barbara Castelli from Denti-Cal informed us that the folder name should start with "dcaprod".
					string retrievePath=homeDir+"dcaprod_"+clearinghouseClin.LoginID+"_out/";
					List<SftpEntry> fileList;
					try {
						fileList=sftpSession.ListDirectory(retrievePath);
					}
					catch(Exception ex) {
						ex.DoNothing();
						//Try again with the path as described in the documentation.
						retrievePath=homeDir+"OXi_"+clearinghouseClin.LoginID+"_out/";
						fileList=sftpSession.ListDirectory(retrievePath);
					}
					for(int i=0;i<fileList.Count;i++) {
						int percent=(i/fileList.Count)*100;
						//We re-use the bar again for importing later, hence the tag.
						progress.UpdateProgress(Lans.g(progress.LanThis,"Getting file:")+i+" / "+fileList.Count,"import",percent+"%",percent);
						if(progress.IsPauseOrCancel()) {
							progress.UpdateProgress(Lans.g(progress.LanThis,"Canceled by user."));
							return false;
						}
						if(fileList[i].IsDirectory) {
							continue;//Skip directories (including "." and "..") and focus on files.
						}
						string getFileName=fileList[i].Name;
						string getFilePath=retrievePath+getFileName;
						string exportFilePath=CodeBase.ODFileUtils.CombinePaths(clearinghouseClin.ResponsePath,getFileName);
						bool isDownloaded=false;//LEGACY-SEND: this file. One failed download used to leave every later one on the server, to be imported again.
						try {
							byte[] dataBytes=sftpSession.DownloadFile(getFilePath);
							File.WriteAllBytes(exportFilePath,dataBytes);//Creates or overwrites.
							isDownloaded=true;
							float overallpercent=33+(i/fileList.Count)*17;//33 is starting point. 17 is the amount of bar space we have before our next major spot (50%)
							progress.UpdateProgress(Lans.g(progress.LanThis,"Getting files"),"reports",overallpercent.ToStringNetFx()+"%",(int)overallpercent);
							if(progress.IsPauseOrCancel()) {
								progress.UpdateProgress(Lans.g(progress.LanThis,"Canceled by user."));
								return false;
							}
						}
						catch {
							success=false;
						}
						finally {
							progress.UpdateProgress("","import","");//Clear import bar for now
						}
						if(isDownloaded) {
							//Removed the processed report from the Denti-Cal SFTP so it does not get processed again in the future.
							try {
								sftpSession.DeleteFile(getFilePath);
								progress.UpdateProgress(Lans.g(progress.LanThis,"Reports downloaded successfully."));
							}
							catch {
							}
						}
					}
				}
				else { //Send batch of claims.
					progress.UpdateProgress(Lans.g(progress.LanThis,"Sending batch of claims"),"reports","33%",33);
					if(progress.IsPauseOrCancel()) {
						progress.UpdateProgress(Lans.g(progress.LanThis,"Canceled by user."));
						ClaimExportFolder.RemoveFailed(clearinghouseClin.ExportPath,batchNum,claimLaunchReport);
						return false;
					}
					if(!Directory.Exists(clearinghouseClin.ExportPath)) {
						throw new Exception(Lans.g(progress.LanThis,"Clearinghouse export path is invalid. Go to Setup, Family / Insurance, Clearinghouses, and double-click the desired clearinghouse to update the path."));
					}
					string pathBatch=Path.Combine(clearinghouseClin.ExportPath,ClaimExportFolder.GetFileName(batchNum));
					ClaimExportFolder.SetAsideEarlier(clearinghouseClin.ExportPath,Path.GetFileName(pathBatch),false,claimLaunchReport,DateTime.Now);
					if(!File.Exists(pathBatch)) {
						throw new Exception(Lans.g(progress.LanThis,"The file of this batch is not in the export folder:")+" "+pathBatch);
					}
					//Try to find a folder that starts with "dcaprod" or "OXi".
					string uploadPath=homeDir+"dcaprod_"+clearinghouseClin.LoginID+"_in/";
					try {
						sftpSession.ListDirectory(uploadPath);
					}
					catch(Exception ex) {
						ex.DoNothing();
						//Try again with the path as described in the documentation.
						uploadPath=homeDir+"OXi_"+clearinghouseClin.LoginID+"_in/";
						sftpSession.ListDirectory(uploadPath);
					}
					//We have successfully found the folder where we need to put the files.
					progress.UpdateProgress(Lans.g(progress.LanThis,"Sending claims"),"reports","50%",50);
					//First upload the batch file to a temporary file name. Denti-Cal does not process file names unless they start with the Login ID.
					//Uploading to a temporary file and then renaming the file allows us to avoid partial file uploads if there is connection loss.
					string tempRemoteFilePath=uploadPath+"temp_"+Path.GetFileName(pathBatch);
					sftpSession.UploadFile(pathBatch,tempRemoteFilePath);
					//Denti-Cal requires the file name to start with the Login ID followed by a period and end with a .txt extension.
					//The middle part of the file name can be anything.
					string remoteFilePath=uploadPath+Path.GetFileName(pathBatch);
					isHandedOver=true;//A rename whose answer is lost may have been done.
					sftpSession.RenameFile(tempRemoteFilePath,remoteFilePath);
					isRenamed=true;
					ClaimExportFolder.TryDelete(pathBatch);//Remove the processed file. One that stays is moved aside by a later send.
					progress.UpdateProgress(Lans.g(progress.LanThis,"Claims sent successfully."));
				}
			}
			catch(Exception ex) {
				success=isRenamed;//the server has the batch, whatever failed after it
				errorMessage=ex.Message;
				if(batchNum!=0 && !isRenamed) {
					claimLaunchReport.IsUnconfirmed=isHandedOver;
					ClaimExportFolder.RemoveFailed(clearinghouseClin.ExportPath,batchNum,claimLaunchReport);
				}
			}
			finally {
				progress.UpdateProgress(Lans.g(progress.LanThis,"Closing connection"),"reports","50%",50);
				//Disconnect from the Denti-Cal SFTP server.
				sftpSession.Dispose();
			}
			return success;
		}

		///<summary>The Denti-Cal SFTP server from the clearinghouse's ClientProgram field: "host", "host:port", or blank for Denti-Cal's own server.
		///A missing or invalid port gives 2222.</summary>
		public static void GetRemoteHostAndPort(string clientProgram,out string remoteHost,out int remotePort) {
			remoteHost="sftp.mft.oxisaas.com";
			remotePort=2222;
			if(string.IsNullOrEmpty(clientProgram)) {
				return;
			}
			if(clientProgram.Contains(":")) {//if the user included the port number
				remoteHost=clientProgram.Split(':')[0];
				remotePort=PIn.Int(clientProgram.Split(':')[1],false);
				if(remotePort==0) {
					remotePort=2222;
				}
			}
			else {
				remoteHost=clientProgram;
			}
		}

	}
}
