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
using OpenPmsDentalBusiness;
using OpenPmsDentalStorage;
using CodeBase;

namespace OpenPmsDentalBusiness.Eclaims
{
	/// <summary>
	/// aka Mercury Dental Exchange.
	/// </summary>
	public class MercuryDE{

		private static string remoteHost="qaftp.mercurydataexchange.com";//Change to ftp.mercurydataexchange.com when released.
		private static string rootFolderName="Testing";//Change to "Production" when released.
		private static Clearinghouse _clearinghouseClin=null;

		///<summary></summary>
		public MercuryDE(){			
		}

		///<summary>Both sends and retrieves (batchNum 0: Sent when the reports came).</summary>
		///LEGACY-SEND: a send uploads this batch's file only. Files of earlier batches are moved aside: their claims stayed Waiting to Send, so uploading
		///them too sent those claims twice. A failed send's file is removed. claimLaunchReport says when it is not known whether the batch arrived.
		public static ClaimLaunchResult Launch(Clearinghouse clearinghouseClin,int batchNum,IODProgressExtended progress=null,ClaimLaunchReport claimLaunchReport=null) {//called from Eclaims and FormClaimReports.cs. Clinic-level clearinghouse passed in.
			claimLaunchReport=claimLaunchReport??new ClaimLaunchReport();
			bool isOk=Launch(clearinghouseClin,batchNum,progress,claimLaunchReport,out string errorMessage);
			return ClaimLaunchResult.Of(isOk,claimLaunchReport.IsUnconfirmed,errorMessage);
		}

		private static bool Launch(Clearinghouse clearinghouseClin,int batchNum,IODProgressExtended progress,ClaimLaunchReport claimLaunchReport,out string errorMessage) {
			progress=progress??new ODProgressExtendedNull();
			_clearinghouseClin=clearinghouseClin;
			errorMessage="";
			//Before this function is called, the X12 file for the current batch has already been generated in
			//the clearinghouse export folder.
			//Step 1: Retrieve reports regarding the existing pending claim statuses.
			//Step 2: Send new claims in a new batch.
			bool success=true;
			//Connect to the MDE SFTP server.
			ISftpSession sftpSession=null;
			progress.UpdateProgress(Lans.g(progress.LanThis,"Contacting web server"),"reports","17%",17);
			if(progress.IsPauseOrCancel()) {
				progress.UpdateProgress(Lans.g(progress.LanThis,"Canceled by user."));
				ClaimExportFolder.RemoveFailed(clearinghouseClin.ExportPath,batchNum,claimLaunchReport);
				return false;
			}
			try{
				sftpSession=ClaimHandOver.FuncSftpForTests!=null ? ClaimHandOver.FuncSftpForTests(remoteHost,22)
					: new SftpSession(remoteHost,22,_clearinghouseClin.LoginID,_clearinghouseClin.Password,SshHostKeys.Store);
				sftpSession.Connect();
			}
			catch(Exception ex){
				progress.UpdateProgress(Lans.g(progress.LanThis,"Connection Failed"));
				errorMessage=Lans.g("MercuryDE","Connection Failed")+": "+ex.Message;
				sftpSession?.Dispose();
				ClaimExportFolder.RemoveFailed(clearinghouseClin.ExportPath,batchNum,claimLaunchReport);
				return false;
			}
			progress.UpdateProgress(Lans.g(progress.LanThis,"Web server contact successful."));
			bool isRenamed=false;
			bool isHandedOver=false;//LEGACY-SEND: this batch's file is where the server takes it from, or may be
			try{
				//At this point we are connected to the MDE SFTP server.
				if(batchNum==0){
					if(!Directory.Exists(clearinghouseClin.ResponsePath)){
						throw new Exception(Lans.g(progress.LanThis,"Clearinghouse response path is invalid. Go to Setup, Family / Insurance, Clearinghouses, and double-click the desired clearinghouse to update the path."));
					}
					progress.UpdateProgress(Lans.g(progress.LanThis,"Getting files"),"reports","33%",33);
					if(progress.IsPauseOrCancel()) {
						progress.UpdateProgress(Lans.g(progress.LanThis,"Canceled by user."));
						return false;
					}
					//Only retrieving reports so do not send new claims.
					string retrievePath="/"+rootFolderName+"/Out/997/";
					List<SftpEntry> fileList=sftpSession.ListDirectory(retrievePath);
					for(int i=0;i<fileList.Count;i++){
						int percent=(i/fileList.Count)*100;
						//We re-use the bar again for importing later, hence the tag.
						progress.UpdateProgress(Lans.g(progress.LanThis,"Getting file:")+i+" / "+fileList.Count,"import",percent+"%",percent);
						if(progress.IsPauseOrCancel()) {
							progress.UpdateProgress(Lans.g(progress.LanThis,"Canceled by user."));
							return false;
						}
						if(fileList[i].IsDirectory){
							continue;//Skip directories (including "." and "..") and focus on files.
						}
						string getFileName=fileList[i].Name;
						string getFilePath=retrievePath+getFileName;
						string exportFilePath=CodeBase.ODFileUtils.CombinePaths(clearinghouseClin.ResponsePath,getFileName);
						try{
							byte[] dataBytes=sftpSession.DownloadFile(getFilePath);
							File.WriteAllBytes(exportFilePath,dataBytes);//Creates or overwrites.
							float overallpercent=33+(i/fileList.Count)*17;//33 is starting point. 17 is the amount of bar space we have before our next major spot (50%)
							progress.UpdateProgress(Lans.g(progress.LanThis,"Getting files"),"reports",overallpercent.ToStringNetFx()+"%",(int)overallpercent);
							if(progress.IsPauseOrCancel()) {
								progress.UpdateProgress(Lans.g(progress.LanThis,"Canceled by user."));
								return false;
							}
						}
						catch(Exception ex) {
							errorMessage=ex.Message;
							success=false;
							continue;//LEGACY-SEND: not downloaded, so it stays where it is and is fetched next time. It was moved to the archive all the same.
						}
						string archiveFilePath=retrievePath+"Archive/"+getFileName;
						try{
							sftpSession.DeleteFile(archiveFilePath);
						}
						catch {
							//Remove any destination files by the same exact name. The file will most likely not be present.
						}
						sftpSession.RenameFile(getFilePath,archiveFilePath);
					}
				}
				else {
					if(!Directory.Exists(clearinghouseClin.ExportPath)){
							throw new Exception(Lans.g(progress.LanThis,"Clearinghouse export path is invalid. Go to Setup, Family / Insurance, Clearinghouses, and double-click the desired clearinghouse to update the path."));
					}
					string pathBatch=Path.Combine(clearinghouseClin.ExportPath,ClaimExportFolder.GetFileName(batchNum));
					ClaimExportFolder.SetAsideEarlier(clearinghouseClin.ExportPath,Path.GetFileName(pathBatch),false,claimLaunchReport,DateTime.Now);
					if(!File.Exists(pathBatch)) {
						throw new Exception(Lans.g(progress.LanThis,"The file of this batch is not in the export folder:")+" "+pathBatch);
					}
					//First upload the batch to the temporary directory.
					progress.UpdateProgress(Lans.g(progress.LanThis,"Uploading files to temp directory"),"reports","33%",33);
					string accountNumber=_clearinghouseClin.ISA08;
					string dateTimeStr=DateTime.Now.ToString("yyyyMMddhhmmss");
					string remoteFileName=accountNumber+dateTimeStr+"000"+".837D.txt";
					string remoteTempFilePath="/"+rootFolderName+"/In/837D/Temp/"+remoteFileName;
					sftpSession.UploadFile(pathBatch,remoteTempFilePath);
					//Read, Write and Execute permissions for everyone (octal 777). This appears to cause no effect.
					sftpSession.ChangePermissions(remoteTempFilePath,777);
					string remoteFilePath="/"+rootFolderName+"/In/837D/"+remoteFileName;
					isHandedOver=true;//A rename whose answer is lost may have been done.
					sftpSession.RenameFile(remoteTempFilePath,remoteFilePath);
					isRenamed=true;
					ClaimExportFolder.TryDelete(pathBatch);//Remove the processed file. One that stays is moved aside by a later send.
					progress.UpdateProgress(Lans.g(progress.LanThis,"Uploading files"),"reports","50%",50);
				}
			}
			catch (Exception ex){
				errorMessage=ex.Message;
				success=isRenamed;//the server has the batch, whatever failed after it
				if(batchNum!=0 && !isRenamed) {
					claimLaunchReport.IsUnconfirmed=isHandedOver;
					ClaimExportFolder.RemoveFailed(clearinghouseClin.ExportPath,batchNum,claimLaunchReport);
				}
			}
			finally {
				//Disconnect from the MDE SFTP server.
				progress.UpdateProgress("","import","");//Clear import bar for now.
				sftpSession.Dispose();
			}
			return success;
		}

	}
}
