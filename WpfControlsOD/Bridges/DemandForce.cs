using System;
using System.Collections;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ProgramLinks;
using System.Collections.Generic;
using System.Threading;
using CodeBase;
using OpenPmsDental.UI;

namespace OpenPmsDental.Bridges {
	///<summary></summary>
	public class DemandForce {
		private static string _path;

		///<summary></summary>
		public DemandForce() {
		}

		///<summary></summary>
		public static void SendData(Program ProgramCur,Patient pat) {
			_path=Programs.GetProgramPath(Programs.GetCur(ProgramName.DemandForce));
			if(!File.Exists(_path)) {
				MessageBox.Show(_path+" could not be found.");
				return;
			}
			if(MessageBox.Show(Lang.g("DemandForce","This may take 20 minutes or longer")+".  "+Lang.g("DemandForce","Continue")+"?","",MessageBoxButtons.OKCancel)!=DialogResult.OK) {
				return;
			}
			string error=null;
			ProgressWin progressWin=new ProgressWin();
			progressWin.ActionMain=() => error=InstanceBridgeExport();
			progressWin.ShowDialog();
			if(progressWin.IsCancelled){
				MessageBox.Show(Lang.g("DemandForce","Export cancelled")+". "+Lang.g("DemandForce","Partially created file has been deleted")+".");
				CheckCreatedFile(CodeBase.ODFileUtils.CombinePaths(Path.GetDirectoryName(_path),"extract.xml"));
				return;
			}
			if(error!=null) {//without the file the other program would take over nothing, or an old one
				MessageBox.Show(Lang.g("DemandForce","Export file creation failed")+". "+error);
				return;
			}
			MessageBox.Show(Lang.g("DemandForce","Export complete")+". "+Lang.g("DemandForce","Press OK to launch DemandForce")+".");
			try {
				ODFileUtils.ProcessStart(_path);//We might have to add extract.xml to launch command in the future.
			}
			catch {
				MessageBox.Show(_path+" is not available.");
			}
		}


		///<summary>Null when the file is there, else why not.</summary>
		private static string InstanceBridgeExport() {
			string extract=CodeBase.ODFileUtils.CombinePaths(Path.GetDirectoryName(_path),"extract.xml");
			CheckCreatedFile(extract);
			ODEvent.Fire(ODEventType.ProgressBar,"Executing the bridge to DemandForce");
			string extractPart=extract+".part";//under its own name only when it is whole
			try {
				//The management system version DemandForce reads: the Open Dental compatibility version, not the release version ("0.0").
				string text=DemandForceExport.MakeFile(OpenPmsDentalBusiness.VendorDirect.ProgramLinks.ProgramLinkSecrets.GetDemandForceLicenseKey(),ForkVersions.CompatVersion.ToString(),DateTime.Now,
					count => ODEvent.Fire(ODEventType.ProgressBar,Lang.g("DemandForce","Creating export file, patients:")+" "+count));
				//The user cancelled: SendData deletes the file, so it is not written after that (S3a-1b).
				ODCancellation.ThrowIfCancellationRequested();
				ODFileUtils.WriteAllText(extractPart,text);
				File.Move(extractPart,extract,overwrite:true);
				return null;
			}
			catch(OperationCanceledException) {
				throw;//The user cancelled (a progress event or the check above): no "failed" message from the worker thread, no file.
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				OpenPmsDentalBusiness.Api.ApiLog.Write("READS-LINKS: the DemandForce file was not made: "+ex.ToLogLine());
				return OpenPmsDentalBusiness.Api.SetupLists.ProgramLinkCredentialCalls.GetText(ex);
			}
			catch(Exception ex) {
				Logger.WriteLine("The DemandForce file was not made: "+ex.GetType().Name,"DemandForce");
				return Lang.g("DemandForce","User may not have sufficient permissions")+".";
			}
			finally {
				CheckCreatedFile(extractPart);
			}
		}

		///<summary>Checks to see if the file about to be created/recreated already exists and deletes it if it does exist.</summary>
		private static void CheckCreatedFile(string fileloc) {
			if(File.Exists(fileloc)) {
				try {
					File.Delete(fileloc);
				}
				catch(Exception ex) {
					ex.DoNothing();
				}
			}
		}

	}
}
