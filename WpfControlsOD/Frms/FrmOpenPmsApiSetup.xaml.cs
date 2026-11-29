// API-0: Setup > OpenPMS API (docs/specs/openpms-api-mode.md, section 3.9): this computer's OpenPMS API address, its certificate (the database's),
// Test, and Save through the connection settings tool. Security Admin. The logic is in OpenPmsDentalBusiness.Api; this window only shows it.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Text;
using System.Windows.Input;
using CodeBase;
using DataConnectionBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using WpfControls.UI;

namespace OpenPmsDental {
	///<summary>What the window shows when it opens, and how it tests and saves. ForThisComputer fills it from this computer; the gallery and the layout
	///audit pass fictional values and no-op actions.</summary>
	public sealed class ApiSetupWindowData {
		public string Address { get; set; }="";
		///<summary>The certificate's SHA-256 fingerprint (lower-case hex), or "".</summary>
		public string CertificateSha256 { get; set; }="";
		///<summary>Why there is no fingerprint, when there is none.</summary>
		public string CertificateProblem { get; set; }="";
		///<summary>Runs Test for the address as typed (on a background thread).</summary>
		public Func<string,ApiSetupTestResult> FuncTest { get; set; }=x => new ApiSetupTestResult();
		///<summary>Saves the address (on a background thread): the message, and whether it was saved.</summary>
		public Func<string,Tuple<string,bool>> FuncSave { get; set; }=x => Tuple.Create("",false);

		public static ApiSetupWindowData ForThisComputer() {
			ApiSetupWindowData apiSetupWindowData=new ApiSetupWindowData();
			apiSetupWindowData.Address=ApiConnection.GetAddress()?.ToString()??"";
			apiSetupWindowData.CertificateSha256=ApiCertificateInfo.GetSha256(DataConnection.ClientCertificateThumbprint,out string problem);
			apiSetupWindowData.CertificateProblem=problem;
			Userod userod=Security.CurUser;
			long userNum=userod.UserNum;
			ApiAuthMethod apiAuthMethod=ApiConnection.GetAuthMethod(userod);
			long? clinicNum=ApiConnection.GetClinicNum();
			string sessionName=ODEnvironment.MachineName;
			apiSetupWindowData.FuncTest=address => ApiSetupTester.Test(address,userNum,apiAuthMethod,sessionName,clinicNum,
				apiAddress => ApiHttp.CreateTransportForThisComputer(apiAddress,TimeProvider.System),TimeProvider.System);
			apiSetupWindowData.FuncSave=address => {
				string message=ApiAddressSaver.Save(address,System.Windows.Forms.Application.StartupPath,null,out bool isSaved);
				return Tuple.Create(message,isSaved);
			};
			return apiSetupWindowData;
		}
	}

	///<summary>Setup > OpenPMS API (3.9): the address, this computer's certificate by its SHA-256 fingerprint (the API registers it), the areas this build
	///sends to the API (none yet), Test and Save. Test and Save run on a background thread; the window stays responsive.</summary>
	public partial class FrmOpenPmsApiSetup:FrmODBase {
		private readonly ApiSetupWindowData _apiSetupWindowData;
		private bool _isBusy;

		public FrmOpenPmsApiSetup():this(ApiSetupWindowData.ForThisComputer()) {
		}

		public FrmOpenPmsApiSetup(ApiSetupWindowData apiSetupWindowData) {
			_apiSetupWindowData=apiSetupWindowData;
			InitializeComponent();
			Load+=FrmOpenPmsApiSetup_Load;
			PreviewKeyDown+=FrmOpenPmsApiSetup_PreviewKeyDown;
		}

		private void FrmOpenPmsApiSetup_Load(object? sender,EventArgs e) {
			Lang.F(this);
			textAddress.Text=_apiSetupWindowData.Address;
			labelAddressHint.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			if(_apiSetupWindowData.CertificateSha256!="") {
				labelCertificateValue.Text="The database's client certificate, SHA-256 "+GroupHex(_apiSetupWindowData.CertificateSha256)+". The API registers it.";
				labelCertificateValue.ColorText=UiTheme.GetColorWpf(EnumUiColor.Text);
			}
			else {
				labelCertificateValue.Text=_apiSetupWindowData.CertificateProblem;
				labelCertificateValue.ColorText=UiTheme.GetColorWpf(EnumUiColor.Danger);
			}
		}

		///<summary>The fingerprint in groups of eight, so it wraps and can be read out.</summary>
		public static string GroupHex(string hex) {
			StringBuilder stringBuilder=new StringBuilder();
			for(int i=0;i<hex.Length;i+=8) {
				if(i>0) {
					stringBuilder.Append(' ');
				}
				stringBuilder.Append(hex.Substring(i,Math.Min(8,hex.Length-i)));
			}
			return stringBuilder.ToString();
		}

		///<summary>Shows a test's result, as the window does after Test (the gallery shows the states this way).</summary>
		public void ShowResult(ApiSetupTestResult apiSetupTestResult) {
			textResult.Text=apiSetupTestResult.GetText();
			textResult.ColorText=UiTheme.GetColorWpf(apiSetupTestResult.IsOk ? EnumUiColor.Text : EnumUiColor.Danger);
		}

		private void SetBusy(bool isBusy) {
			_isBusy=isBusy;
			butTest.IsEnabled=!isBusy;
			butSave.IsEnabled=!isBusy;
		}

		private void FrmOpenPmsApiSetup_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butTest.IsAltKey(Key.T,e)) {
				butTest_Click(this,new EventArgs());
			}
			if(butSave.IsAltKey(Key.S,e)) {
				butSave_Click(this,new EventArgs());
			}
			if(butClose.IsAltKey(Key.C,e)) {
				butClose_Click(this,new EventArgs());
			}
		}

		private async void butTest_Click(object? sender,EventArgs e) {
			if(_isBusy) {
				return;
			}
			try {
				SetBusy(true);
				textResult.Text="Testing...";
				textResult.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
				string address=textAddress.Text;
				//The test's calls are synchronous; they run on a background thread so this window never waits on its own thread.
				ApiSetupTestResult apiSetupTestResult=await System.Threading.Tasks.Task.Run(() => _apiSetupWindowData.FuncTest(address));
				ShowResult(apiSetupTestResult);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("Setup, OpenPMS API, Test failed: "+ex.GetType().Name);
				textResult.Text="The test failed: "+ex.Message;
				textResult.ColorText=UiTheme.GetColorWpf(EnumUiColor.Danger);
			}
			finally {
				SetBusy(false);
			}
		}

		private async void butSave_Click(object? sender,EventArgs e) {
			if(_isBusy) {
				return;
			}
			try {
				SetBusy(true);
				string address=textAddress.Text.Trim();
				if(address!="") {
					string problem=ApiConnectionConfig.GetAddressProblem(address,out _,out _);
					if(problem!="") {
						MsgBox.Show(this,problem);
						return;
					}
				}
				Tuple<string,bool> tupleResult=await System.Threading.Tasks.Task.Run(() => _apiSetupWindowData.FuncSave(address));
				if(tupleResult.Item2) {
					SecurityLogs.MakeLogEntry(EnumPermType.SecurityAdmin,0,"Setup, OpenPMS API: "+(address=="" ? "the address was removed."
						: "the address was set to "+ApiConnectionConfig.Normalize(address)+"."));
				}
				MsgBox.Show(this,tupleResult.Item1);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("Setup, OpenPMS API, Save failed: "+ex.GetType().Name);
				MsgBox.Show(this,"The address could not be saved: "+ex.Message);
			}
			finally {
				SetBusy(false);
			}
		}

		private void butClose_Click(object? sender,EventArgs e) {
			Close();
		}
	}
}
