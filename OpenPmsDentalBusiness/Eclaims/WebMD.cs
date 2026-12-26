using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using CodeBase;

namespace OpenPmsDentalBusiness.Eclaims {
	public class WebMD {

		///<summary>Used for both sending claims and receiving reports.  Set isSilent to true to hide the cmd window popup.
		///If the communications failed, a rollback will happen automatically by deleting the previously created X12 file.  The batchnum is supplied for the possible rollback.  Also used for mail retrieval.</summary>
		///LEGACY-SEND: its program uploads every file of the export folder, so files of earlier batches are moved aside first, for a retrieval too. Its
		///exit code is read: anything but 0 says that it did not finish as it should, and then it is not known whether the batch arrived
		///(claimLaunchReport). What fails after a good end (cleaning up) no longer makes a sent batch look unsent.
		public static ClaimLaunchResult Launch(Clearinghouse clearinghouseClin,int batchNum,bool isSilent=false,IODProgressExtended progress=null,
			ClaimLaunchReport claimLaunchReport=null)
		{
			//called from Eclaims and FormClaimReports.cs. Clinic-level clearinghouse passed in.
			claimLaunchReport=claimLaunchReport??new ClaimLaunchReport();
			bool isOk;
			string errorMessage;
			try {
				isOk=Launch(clearinghouseClin,batchNum,isSilent,progress,claimLaunchReport,out errorMessage);
			}
			finally {
				claimLaunchReport.ReleaseFolder();
			}
			return ClaimLaunchResult.Of(isOk,claimLaunchReport.IsUnconfirmed,errorMessage);
		}

		///<summary>LEGACY-SEND: before a batch's file is written: nobody else sends from the folder, and nothing of an earlier batch is left in it. False, with the reason: nothing is written, so
		///nothing can have gone. The folder is held until the vendor's program ended (ClaimLaunchReport.ReleaseFolder).</summary>
		internal static bool TakeFolder(Clearinghouse clearinghouseClin,ClaimLaunchReport claimLaunchReport,out string errorMessage) {
			errorMessage="";
			if(!claimLaunchReport.HoldFolder(clearinghouseClin.ExportPath)) {
				errorMessage=Lans.g("Eclaims","Another computer is sending claims or getting reports from this export folder. Try again when it is done:")+" "+clearinghouseClin.ExportPath;
				return false;
			}
			List<string> listNamesLeft;
			try {
				listNamesLeft=ClaimExportFolder.SetAsideEarlier(clearinghouseClin.ExportPath,"",true,claimLaunchReport,DateTime.Now);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {//the folder is away, or closed to this user
				errorMessage=ex.Message;
				return false;
			}
			if(listNamesLeft.Count>0) {
				errorMessage=GetTextLeft(listNamesLeft);
				return false;
			}
			return true;
		}

		private static string GetTextLeft(List<string> listNamesLeft) {
			return Lans.g("Eclaims","The export folder holds another batch, which would be sent too. If another computer is sending "
				+"claims, try again when it is done; otherwise move the file away:")+" "+string.Join(", ",listNamesLeft);
		}

		private static bool Launch(Clearinghouse clearinghouseClin,int batchNum,bool isSilent,IODProgressExtended progress,ClaimLaunchReport claimLaunchReport,
			out string errorMessage)
		{
			progress=progress??new ODProgressExtendedNull();
			errorMessage="";
			string arguments="";
			bool isSent=false;//this batch, by the program's own account
			try {
				if(!File.Exists(clearinghouseClin.ClientProgram)) {
					throw new Exception(Lans.g(progress.LanThis,"The ChangeHealthcare program (WebMD) is not installed at the expected path. Go to Setup, Family / Insurance, Clearinghouses, and double-click ") + clearinghouseClin.Description + Lans.g("Eclaims"," to confirm the Launch Client Program path."));
				}
				if(!Directory.Exists(clearinghouseClin.ExportPath)) {
					throw new Exception(Lans.g(progress.LanThis,"Clearinghouse export path is invalid. Go to Setup, Family / Insurance, Clearinghouses, and double-click the desired clearinghouse to update the path."));
				}
				if(!Directory.Exists(clearinghouseClin.ResponsePath)) {
					throw new Exception(Lans.g(progress.LanThis,"Clearinghouse response path is invalid. Go to Setup, Family / Insurance, Clearinghouses, and double-click the desired clearinghouse to update the path."));
				}
				arguments="\""+ODFileUtils.RemoveTrailingSeparators(clearinghouseClin.ExportPath)+"\\"+"*.*\" "//upload claims path
					+"\""+ODFileUtils.RemoveTrailingSeparators(clearinghouseClin.ResponsePath)+"\" "//Mail path
					+"316 "//vendor number.  
								 //LoginID is client number.  Assigned by us, and we have to coordinate for all other 'vendors' of Open Dental,
								 //because there is only one vendor number for OD for now.
					+clearinghouseClin.LoginID+" "
					+clearinghouseClin.Password;
				string nameBatch=(batchNum==0 ? "" : ClaimExportFolder.GetFileName(batchNum));
				if(!claimLaunchReport.HoldFolder(clearinghouseClin.ExportPath)) {//a batch's folder is held since before its file was written
					claimLaunchReport.IsUnconfirmed=(batchNum!=0);//the other one's program may take this batch's file
					throw new Exception(Lans.g("Eclaims","Another computer is sending claims or getting reports from this export folder. Try again when it is done:")+" "
						+clearinghouseClin.ExportPath);
				}
				List<string> listNamesLeft=ClaimExportFolder.SetAsideEarlier(clearinghouseClin.ExportPath,nameBatch,true,claimLaunchReport,DateTime.Now);
				if(listNamesLeft.Count>0) {
					claimLaunchReport.IsFolderInUse=true;
					//It came after this batch's file, so from a program that does not hold the folder (an older version's): that one uploads all files too, this batch's among them.
					claimLaunchReport.IsUnconfirmed=(batchNum!=0);
					throw new Exception(GetTextLeft(listNamesLeft));
				}
				if(batchNum!=0 && !File.Exists(Path.Combine(clearinghouseClin.ExportPath,nameBatch))) {
					claimLaunchReport.IsUnconfirmed=clearinghouseClin.IsClaimExportAllowed;//it was written, and somebody took it
					throw new Exception(Lans.g(progress.LanThis,"The file of this batch is not in the export folder:")+" "+Path.Combine(clearinghouseClin.ExportPath,nameBatch));
				}
				//call the WebMD client program
				using Process process=new Process();
				process.EnableRaisingEvents=true;
				if(isSilent) {
					process.StartInfo.UseShellExecute=false;//Required to redirect standard input on the next line.
					process.StartInfo.RedirectStandardInput=true;//Required to send a newline character into the input stream below.
					process.StartInfo.CreateNoWindow=true;
					process.StartInfo.WindowStyle=ProcessWindowStyle.Hidden;
				}
				else {
					process.StartInfo.UseShellExecute=true;//Through the shell, the .NET Framework default (the .NET default is false).
				}
				process.StartInfo.FileName=clearinghouseClin.ClientProgram;
				process.StartInfo.Arguments=arguments;
				progress.UpdateProgress(Lans.g(progress.LanThis,"Contacting web server and downloading reports"),"reports","17%",17);
				if(progress.IsPauseOrCancel()) {
					progress.UpdateProgress(Lans.g(progress.LanThis,"Canceled by user."));
					ClaimExportFolder.RemoveFailed(clearinghouseClin.ExportPath,batchNum,claimLaunchReport);
					return false;
				}
				if(FuncRunForTests==null) {
					process.Start();
				}
				claimLaunchReport.IsUnconfirmed=(batchNum!=0);//From here on it has the file, until it says that it ended well.
				int exitCode=FuncRunForTests!=null ? FuncRunForTests(process.StartInfo) : WaitForEnd(process,isSilent);
				if(batchNum!=0 && exitCode!=0) {
					throw new Exception(Lans.g(progress.LanThis,"The ChangeHealthcare program (WebMD) ended with the code")+" "
						+exitCode.ToString(CultureInfo.InvariantCulture)+" "+Lans.g(progress.LanThis,"instead of 0."));
				}
				claimLaunchReport.IsUnconfirmed=false;
				isSent=(batchNum!=0);
				//delete the uploaded claims
				progress.UpdateProgress(Lans.g(progress.LanThis,"Contacting web server sucessful."));
				progress.UpdateProgress(Lans.g(progress.LanThis,"Deleting uploaded claims"),"reports","33%",33);
				if(progress.IsPauseOrCancel() && !isSent) {
					progress.UpdateProgress(Lans.g(progress.LanThis,"Canceled by user."));
					return false;
				}
				if(isSent && !ClaimExportFolder.TryDelete(Path.Combine(clearinghouseClin.ExportPath,nameBatch))) {
					claimLaunchReport.AddNotice(Lans.g("Eclaims","The claims were sent, but this file could not be removed. Delete it, so it is not sent again:")+" "
						+Path.Combine(clearinghouseClin.ExportPath,nameBatch));
				}
				//rename the downloaded mail files to end with txt
				progress.UpdateProgress(Lans.g(progress.LanThis,"Deleteing uploaded claims successful."));
				progress.UpdateProgress("Renaming downloaded files","reports","44%",44);
				if(progress.IsPauseOrCancel() && !isSent) {
					progress.UpdateProgress(Lans.g(progress.LanThis,"Canceled by user."));
					return false;
				}
				string[] files=Directory.GetFiles(clearinghouseClin.ResponsePath);
				for(int i=0;i<files.Length;i++) {
					float overallpercent=44+(i/files.Length)*11;//44 is starting point. 11 is the amount of bar space we have before our next major spot (55%)
					progress.UpdateProgress(Lans.g(progress.LanThis,"Getting files"),"reports",overallpercent.ToStringNetFx()+"%",(int)overallpercent);
					//string t=files[i];
					if(Path.GetExtension(files[i])!=".txt") {
						File.Move(files[i],files[i]+".txt");
					}
				}
				progress.UpdateProgress(Lans.g(progress.LanThis,"File rename successful."));
			}
			catch(Exception e) {
				errorMessage=e.Message;
				progress.UpdateProgress(Lans.g(progress.LanThis,"Error encountered:")+"\r\n"+errorMessage);
				if(isSent) {//the batch went; a report that could not be renamed is found the next time
					Logger.WriteLine("WebMD: batch "+batchNum.ToString(CultureInfo.InvariantCulture)+" was sent; cleaning up failed: "+e.GetType().Name,"Eclaims");
					return true;
				}
				if(batchNum!=0) {
					progress.UpdateProgress(Lans.g(progress.LanThis,"Rolling back batch."));
					progress.UpdateProgressDetailed(Lans.g(progress.LanThis,"Rolling back batch"),tagString:"reports",marqSpeed:20,progStyle:ProgBarStyle.Marquee);
					ClaimExportFolder.RemoveFailed(clearinghouseClin.ExportPath,batchNum,claimLaunchReport);
					progress.UpdateProgressDetailed(Lans.g(progress.LanThis,"Done rolling back"),tagString:"reports",marqSpeed:20,progStyle:ProgBarStyle.Marquee);
					progress.UpdateProgress(Lans.g(progress.LanThis,"Rolling back batch complete."));		
				}
				return false;
			}
			return true;
		}

		///<summary>Tests only: stands in for ChangeHealthcare's program and returns its exit code. Null in the program.</summary>
		internal static Func<ProcessStartInfo,int> FuncRunForTests;

		///<summary>Waits for ChangeHealthcare's program, started, to end and returns its exit code.</summary>
		private static int WaitForEnd(Process process,bool isSilent) {
			if(isSilent) {
				//If the LoginID or password are incorrect, then the WebMD client program will show an error message and wait for the user to click enter.
				//Above we redirected standard input so that we could send a newline into the input.
				//This way if the LoginID or password are incorrect, then the WebMD client will still exit.
				//Write an excessive amount of newlines in case the WebMD client asks multiple questions.
				//If we send the input before the WebMD client is ready, then the input is queued until it is needed.
				//If no input is needed, then the input will be ignored.
				for(int i = 0;i<10;i++) {
					process.StandardInput.WriteLine();
				}
			}
			process.WaitForExit();
			return process.ExitCode;
		}

		private const string vendorId="";//TODO: Get from Emdeon!
		private const string testMode="true";//TODO: Set to 'false' on release.
		private const string emdeonServerUrl="";//TODO: Get from Emdeon!

		///<summary>If you call this, make sure you pass in a clinic-level clearinghouse if one exists. </summary>
		private static void SubmitBatch(Clearinghouse clearinghouseClin,int batchNum) {//not called from anywhere currently.
			string[] files=Directory.GetFiles(clearinghouseClin.ExportPath);
			for(int i=0;i<files.Length;i++) {
				{
					//The file keeps its folders inside the archive, as DotNetZip's AddFile(path) stored it.
					byte[] arrayZip=ODZip.CreateArchive(new[] { new KeyValuePair<string,byte[]>(ODZip.GetEntryNameWithFolders(files[i]),File.ReadAllBytes(files[i])) });
					string fileTextZippedBase64=Convert.ToBase64String(arrayZip);
					FileInfo fi=new FileInfo(files[i]);
					string claimXML="<?xml version=\"1.0\" ?>"
						+"<claim_submission_api xmlns=\"Emdeon_claim_submission_api\" revision=\"001\">"
							+"<authentication>"
								+"<vendor_id>"+vendorId+"</vendor_id>"
								+"<user_id>"+clearinghouseClin.LoginID+"</user_id>"
								+"<password>"+clearinghouseClin.Password+"</password>"
							+"</authentication>"
							+"<transaction>"
							+"<trace_id>"+batchNum+"</trace_id>"//TODO: Is this the right number to use?
							+"<trx_type>submit_claim_file_request</trx_type>"
							+"<test_mode>"+testMode+"</test_mode>"
							+"<trx_data>"
								+"<claim_file>"
									+"<file_name>"+Path.GetFileName(files[i])+"</file_name>"
									+"<file_format>DCDS2</file_format>"
									+"<file_size>"+fi.Length+"</file_size>"
									+"<file_compression>pkzip</file_compression>"
									+"<file_encoding>base64</file_encoding>"
									+"<file_data>"+fileTextZippedBase64+"</file_data>"
								+"</claim_file>"
							+"</trx_data>"
						+"</transaction>"
					+"</claim_submission_api>";
					byte[] claimXMLbytes=Encoding.UTF8.GetBytes(claimXML);
					WebClient myWebClient=new WebClient();
					myWebClient.Headers.Add("Content-Type","text/xml");
					byte[] responseBytes=myWebClient.UploadData(emdeonServerUrl,claimXMLbytes);




				}
			}
		}

		///<summary>Sends an X12 270 request and returns X12 271 response or an error message.</summary>
		public static string Benefits270(Clearinghouse clearhouse,string x12message) {
			x12message=Regex.Replace(x12message,"\r\n","");//Emdeon specifically requires that each segment ends with ~ and does not include a newline.
			string retVal="";
			string url="https://eligibility.webmddental.com/WebMD_Eligibility_002/Request_002X12.aspx";
			//We used the WebClient class here, because that is what they used in their example Visual Basic code.
			WebClient client=new WebClient();
			try {
				byte[] postData=Encoding.ASCII.GetBytes(x12message);
				byte[] response=client.UploadData(url,postData);
				retVal=Encoding.ASCII.GetString(response);
			}
			catch(Exception ex) {
				retVal=ex.Message;
			}
			return retVal;
		}

	}
}
