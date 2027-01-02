using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class FormProviderMerge:FormODBase {
		private List<Provider> _listProvidersActive=new List<Provider>();

		public FormProviderMerge() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			_listProvidersActive=Providers.GetWhere(x => x.ProvStatus != ProviderStatus.Deleted,true);
		}

		private void butChangeProvInto_Click(object sender,EventArgs e) {
			FrmProviderPick frmProviderPick=new FrmProviderPick(_listProvidersActive);
			frmProviderPick.ShowDialog();
			if(!frmProviderPick.IsDialogOK){
				return;
			}
			Provider providerSelected=Providers.GetProv(frmProviderPick.ProvNumSelected);
			textAbbrInto.Text=providerSelected.Abbr;
			textProvNumInto.Text=POut.Long(providerSelected.ProvNum);
			textNpiInto.Text=providerSelected.NationalProvID;
			textFullNameInto.Text=providerSelected.FName+" "+providerSelected.LName;
			CheckUIState();
		}

		private void butChangeProvFrom_Click(object sender,EventArgs e) {
			FrmProviderPick frmProviderPick=new FrmProviderPick(checkDeletedProvs.Checked ? Providers.GetDeepCopy() : _listProvidersActive);
			frmProviderPick.ShowDialog();
			if(!frmProviderPick.IsDialogOK){
				return;
			}
			Provider providerSelected=Providers.GetProv(frmProviderPick.ProvNumSelected);
			textAbbrFrom.Text=providerSelected.Abbr;
			textProvNumFrom.Text=POut.Long(providerSelected.ProvNum);
			textNpiFrom.Text=providerSelected.NationalProvID;
			textFullNameFrom.Text=providerSelected.FName+" "+providerSelected.LName;
			CheckUIState();
		}

		private void CheckUIState() {
			butMerge.Enabled=(textProvNumInto.Text!="" && textProvNumFrom.Text!="");
		}

		private void butMerge_Click(object sender,EventArgs e) {
			string differentFields="";
			if(textProvNumFrom.Text==textProvNumInto.Text) { 
				//do not attempt a merge if the same provider was selected twice, or if one of the fields is blank.
				MsgBox.Show(this,"You must select two different providers to merge.");
				return;
			}
			if(textNpiFrom.Text!=textNpiInto.Text) {
				differentFields+="\r\nNPI";
			}
			if(textFullNameFrom.Text!=textFullNameInto.Text) {
				differentFields+="\r\nFull Name";
			}
			long numPats=0;
			long numClaims=0;
			if(!SecurityAreaL.TrySave(() => (numPats,numClaims)=Providers.CountUses(PIn.Long(textProvNumFrom.Text)))) {
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Are you sure?  The results are permanent and cannot be undone.")) {
				return;
			}
			string msgText="";
			if(differentFields!="") {
				msgText=Lan.g(this,"The following provider fields do not match")+": "+differentFields+"\r\n";
			}
			msgText+=Lan.g(this,"This change is irreversible")+".  "+Lan.g(this,"This provider is the primary or secondary provider for")+" "+numPats+" "+Lan.g(this,"active patients")
				+", "+Lan.g(this,"and the billing or treating provider for")+" "+numClaims+" "+Lan.g(this,"claims")+".  "
				+Lan.g(this,"Continue anyways?");
			if(MessageBox.Show(msgText,"",MessageBoxButtons.OKCancel)!=DialogResult.OK)	{
				return;
			}
			long rowsChanged;
			try {
				using IDisposable shown=OpenPmsDentalBusiness.Api.Rows.ShownRecords.Of<Provider>(_listProvidersActive).Begin();
				rowsChanged=Providers.Merge(PIn.Long(textProvNumFrom.Text),PIn.Long(textProvNumInto.Text));
			}
			catch(ClaimsAreaFailedException ex) {//CLAIMS-MOVE-12 (F2): the OpenPMS API's part failed first; nothing was merged.
				MessageBox.Show(ex.GetUserText());//NAMES-API: the records named
				return;
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				MessageBox.Show(this,OpenPmsDentalBusiness.Api.Procs.ProcedureCalls.GetUserText(ex));
				return;
			}
			bool isMergedByApi=OpenPmsDentalBusiness.Api.ProviderMergeApi.IsOn();
			string logText=Lan.g(this,"Providers merged")+": "+textAbbrFrom.Text+" "+Lan.g(this,"merged into")+" "+textAbbrInto.Text+".\r\n"
			+Lan.g(this,"Rows changed")+": "+POut.Long(rowsChanged);
			if(!isMergedByApi) {//else the API logged and signalled it
				SecurityLogs.MakeLogEntry(EnumPermType.ProviderMerge,0,logText);
			}
			textAbbrFrom.Clear();
			textProvNumFrom.Clear();
			textNpiFrom.Clear();
			textFullNameFrom.Clear();
			CheckUIState();
			MsgBox.Show(this,"Done.");
			if(isMergedByApi) {
				DataValid.SetInvalidNoSignal(InvalidType.Providers);
			}
			else {
				DataValid.SetInvalid(InvalidType.Providers);
			}
			_listProvidersActive=Providers.GetWhere(x => x.ProvStatus != ProviderStatus.Deleted,true);
		}

	}
}