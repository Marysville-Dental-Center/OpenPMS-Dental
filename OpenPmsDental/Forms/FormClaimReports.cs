using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Collections;
using System.ComponentModel;
using System.Threading;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using CodeBase;
using System.Net;
using System.Collections.Generic;
using System.Globalization;

namespace OpenPmsDental{
	/// <summary></summary>
	public partial class FormClaimReports : FormODBase {
		///<summary>If true, then reports will be automatically retrieved for default clearinghouse.  Then this form will close.</summary>
		public bool IsAutomaticMode;
		private List<Clearinghouse> _listClearinghousesHq;

		///<summary></summary>
		public FormClaimReports()
		{
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormClaimReports_Load(object sender, System.EventArgs e) {
			_listClearinghousesHq=Clearinghouses.GetDeepCopy();
			for(int i=0;i<_listClearinghousesHq.Count;i++){
				comboClearhouse.Items.Add(_listClearinghousesHq[i].Description);
				if(PrefC.GetLong(PrefName.ClearinghouseDefaultDent)==_listClearinghousesHq[i].ClearinghouseNum){
					comboClearhouse.SelectedIndex=i;
				}
			}
			if(comboClearhouse.Items.Count>0 && comboClearhouse.SelectedIndex==-1){
				comboClearhouse.SelectedIndex=0;
			}
		}

		private void FormClaimReports_Shown(object sender,EventArgs e) {
			if(!IsAutomaticMode) {
				return;
			}
			if(OpenPmsDentalBusiness.Eclaims.OpenPmsApiClearinghouse.IsSendingTheApis()) {//CLAIMS-MOVE-10 (E11): the API imports the reports, so nothing of the clearinghouse is asked for
				Close();
				return;
			}
			labelRetrieving.Visible=true;
			Cursor=Cursors.WaitCursor;
			Clearinghouse clearinghouseHq=_listClearinghousesHq[comboClearhouse.SelectedIndex];
			Clearinghouse clearinghouseClin=GetForClinic(clearinghouseHq);
			if(clearinghouseClin==null) {
				Cursor=Cursors.Default;
				Close();
				return;
			}
			string errorMessage="";
			if(OpenPmsDentalBusiness.Eclaims.OpenPmsApiClearinghouse.IsClaimsAreaTheApis() && !OpenPmsDentalBusiness.Eclaims.OpenPmsApiClearinghouse.IsSendingTheApis()) {
				//LEGACY-SEND, slice LS-5: each file goes to the OpenPMS API, so off the UI thread. Stopped, what is left stays in the folder for the next time.
				ClaimL.RunWaiting(Lan.g(this,"Importing the reports..."),true,null,() => errorMessage=Clearinghouses.RetrieveAndImport(clearinghouseClin,IsAutomaticMode));
			}
			else {
				errorMessage=Clearinghouses.RetrieveAndImport(clearinghouseClin,IsAutomaticMode);
			}
			if(errorMessage!="") {
				MessageBox.Show(errorMessage);
			}
			Cursor=Cursors.Default;
			Close();
		}

		///<summary>The clearinghouse with what the clinic of the main window has of its own. Null, with the reason shown, when the OpenPMS API was asked for that and didn't answer (READS-SETUP).</summary>
		private Clearinghouse GetForClinic(Clearinghouse clearinghouseHq) {
			try {
				return Clearinghouses.OverrideFields(clearinghouseHq,Clinics.ClinicNum);
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				MessageBox.Show(ex.Message);
				return null;
			}
		}

		private void butRetrieve_Click(object sender,EventArgs e) {
			if(comboClearhouse.SelectedIndex==-1) {
				MsgBox.Show(this,"Please select a clearinghouse first.");
				return;
			}
			OpenPmsDentalBusiness.Api.ClaimsSender claimsSender;
			try {
				claimsSender=OpenPmsDentalBusiness.Api.ApiClaims.GetSender();
			}
			catch(OpenPmsDentalBusiness.Api.ApiAreaUnavailableException ex) {//LEGACY-SEND: what is fetched now could not be imported
				MessageBox.Show(ex.Message);
				return;
			}
			if(claimsSender==OpenPmsDentalBusiness.Api.ClaimsSender.Api) {
				//CLAIMS-MOVE-10 (E11): the API imports every report of the claims it sends; the program retrieves and imports none.
				MsgBox.Show(this,OpenPmsDentalBusiness.Eclaims.OpenPmsApiClearinghouse.MessageReportsImportedByApi);
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Connect to clearinghouse to retrieve reports?")) {
				return;
			}
			Clearinghouse clearhouseHq=_listClearinghousesHq[comboClearhouse.SelectedIndex];
			Clearinghouse clearinghouseClin=GetForClinic(clearhouseHq);
			if(clearinghouseClin==null) {
				return;
			}
			if(clearhouseHq.CommBridge==EclaimsCommBridge.OpenPmsApi) {
				//CH-AUTO (docs/specs/clearinghouse-automation-program.md, part A): the connection has no report folder (its reports come through the API),
				//so the folder is not checked; when the API imports every report itself there is nothing to pick up.
				if(claimsSender==OpenPmsDentalBusiness.Api.ClaimsSender.ProgramAskingApi || IsEveryReportImportedByApi()) {
					MsgBox.Show(this,OpenPmsDentalBusiness.Eclaims.OpenPmsApiClearinghouse.MessageReportsImportedByApi);
					return;
				}
			}
			else if(!Directory.Exists(clearinghouseClin.ResponsePath)) {
				MsgBox.Show(this,"Clearinghouse report path is invalid. Go to Setup, Family / Insurance, Clearinghouses, and double-click the desired clearinghouse to update the path.");
				return;
			}
			ODProgressExtended progressExtended=new ODProgressExtended(this
				,new ProgressBarHelper((Lans.g(this,"Clearinghouse Progress")),progressBarEventType:ProgBarEventType.Header),lanThis: this.Name);
			//For Tesia, user wouldn't normally manually retrieve.
			if(clearhouseHq.ISA08=="113504607") {
				if((PrefC.RandomKeys && PrefC.HasClinicsEnabled)//See FormClaimsSend_Load
					|| PrefC.GetLong(PrefName.ClearinghouseDefaultDent)!=clearhouseHq.ClearinghouseNum) //default
				{
					//But they might need to in these situations.
					string errorMessage=Clearinghouses.RetrieveAndImport(clearinghouseClin,false,progressExtended);
					progressExtended.UpdateProgressDetailed("",tagString:"reports",percentVal:"100%",barVal:100);
					if(errorMessage=="") {
						progressExtended.UpdateProgress(Lan.g(this,"Retrieval and import successful"));
					}
					else {
						progressExtended.UpdateProgress(errorMessage);
					}
					progressExtended.UpdateProgress(Lan.g(this,"Done"));
				}
				else{
					progressExtended.UpdateProgress(Lan.g(this,"No need to retrieve. Available reports are automatically downloaded every three minutes."));
				}
				progressExtended.OnProgressDone();
				return;
			}
			if(Plugins.HookMethod(this,"FormClaimReports.butRetrieve_Click_isRetrievingReportsSupported",clearhouseHq)) {
				goto HookSkipRetrievingNotSupported;
			}
			if(clearhouseHq.CommBridge==EclaimsCommBridge.None
				|| clearhouseHq.CommBridge==EclaimsCommBridge.Renaissance 
				|| clearhouseHq.CommBridge==EclaimsCommBridge.RECS) 
			{
				progressExtended.UpdateProgress(Lan.g(this,"No built-in functionality for retrieving reports from this clearinghouse."));
				progressExtended.OnProgressDone();
				return;
			}
			HookSkipRetrievingNotSupported: { }
			labelRetrieving.Visible=true;
			string errorMesssage=Clearinghouses.RetrieveAndImport(clearinghouseClin,false,progressExtended);
			progressExtended.UpdateProgressDetailed("",tagString:"reports",percentVal:"100%",barVal:100);
			if(clearhouseHq.CommBridge==EclaimsCommBridge.ClaimConnect && errorMesssage=="" && Directory.Exists(clearinghouseClin.ResponsePath)) {
				//Since the dentalxchange website was successfully launched in this scenario, the user does not need any further notification.
			}
			else if(errorMesssage=="") {
				progressExtended.UpdateProgress(Lan.g(this,"Retrieve and import successful."));
			}
			else {
				progressExtended.UpdateProgress(Lans.g(progressExtended.LanThis,"Error Log:")+"\r\n"+errorMesssage);
			}
			labelRetrieving.Visible=false;
			progressExtended.OnProgressDone();
			if(progressExtended.IsCanceled) {//close
				progressExtended.Close();
			}
		}

		///<summary>CH-AUTO: whether the OpenPMS API imports every report of its clearinghouse itself, read in a progress window. False when the API
		///cannot be asked: Get Reports then goes on, and says what failed.</summary>
		private bool IsEveryReportImportedByApi() {
			bool isEveryReport=false;
			OpenPmsDental.UI.ProgressWin progressWin=new OpenPmsDental.UI.ProgressWin();
			progressWin.StartingMessage=Lan.g(this,"Asking the OpenPMS API...");
			progressWin.ActionMain=() => {
				isEveryReport=OpenPmsDentalBusiness.Eclaims.OpenPmsApiClearinghouse.IsEveryReportImportedByApiOrFalse(
					OpenPmsDentalBusiness.Eclaims.OpenPmsApiClearinghouse.CreateClient());
			};
			progressWin.ShowDialog();
			return isEveryReport;
		}

		/*private void listMain_DoubleClick(object sender, System.EventArgs e) {
			if(listMain.SelectedIndices.Count==0){
				return;
			}
			string messageText=File.ReadAllText((string)listMain.SelectedItem);
			if(X12object.IsX12(messageText)){
				X12object xobj=new X12object(messageText);
				if(X277U.Is277U(xobj)){
					MsgBoxCopyPaste msgbox=new MsgBoxCopyPaste(X277U.MakeHumanReadable(xobj));
					msgbox.ShowDialog();
				}
				else if(X997.Is997(xobj)) {
					//MsgBoxCopyPaste msgbox=new MsgBoxCopyPaste(X997.MakeHumanReadable(xobj));
					//msgbox.ShowDialog();
				}
			}
			else{
				MsgBoxCopyPaste msgbox=new MsgBoxCopyPaste(messageText);
				msgbox.ShowDialog();
			}
			
			//if the file is an X12 file (277 for now), then display it differently
			if(Path.GetExtension((string)listMain.SelectedItem)==".txt"){
				//List<string> messageLines=new List<string>();
				//X12object xObj=new X12object(File.ReadAllText(fileName));
				string firstLine="";
				using(StreamReader sr=new StreamReader((string)listMain.SelectedItem)){
					firstLine=sr.ReadLine();
				}
				if(firstLine!=null && firstLine.Length==106 && firstLine.Substring(0,3)=="ISA"){
					//try{
						string humanText=X277U.MakeHumanReadable((string)listMain.SelectedItem);
						ArchiveFile((string)listMain.SelectedItem);
						//now the file will be gone
						//create a new file from humanText with same name as original file
						StreamWriter sw=File.CreateText((string)listMain.SelectedItem);
						sw.Write(humanText);
						sw.Close();
						//now, it will try to launch the new text file
					//}
					//catch(Exception ex){
					//	MessageBox.Show(ex.Message);
					//	return;
					//}
				}
			}
			try{
				ODFileUtils.ShellOpen((string)listMain.SelectedItem);
			}
			catch{
				MsgBox.Show(this,"Could not open the item. You could try open it directly from the folder where it is located.");
			}
			//FillGrid();
		}*/

	}
}