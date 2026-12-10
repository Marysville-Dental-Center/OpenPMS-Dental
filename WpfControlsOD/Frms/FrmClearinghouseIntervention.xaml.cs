// CH-INTERVENE (docs/specs/clearinghouse-followups.md, section 6): Payer Site Needs a Person, opened by Respond... on a workflow alert of the
// OpenPMS API whose Resource is an intervention. It shows the payer, the API's prompt, the work waiting on it and when it expires; with a code box
// (masked, never logged or kept) and Send when the site asks for something, Done on the site, and Dismiss (asked first). The API's calls run off the
// UI thread; the logic is in OpenPmsApiInterventions.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.ComponentModel;
using CodeBase;
using System.Windows.Input;
using Task=System.Threading.Tasks.Task;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Eclaims;
using WpfControls.UI;

namespace OpenPmsDental {
	///<summary>The window's intervention and actions. FuncLoad (run off the UI thread when the window is shown; null: View is already known) reads it;
	///FuncRespond answers it and returns what to tell staff ("" when the API took it).</summary>
	public sealed class InterventionWindowData {
		public long InterventionNum { get; set; }
		public InterventionView? View { get; set; }
		public Func<(InterventionView? view,string message)>? FuncLoad { get; set; }
		public Func<InterventionAnswer,string,string>? FuncRespond { get; set; }

		///<summary>The window for an intervention, through the signed-in user's OpenPMS API session.</summary>
		public static InterventionWindowData ForIntervention(long interventionNum) {
			InterventionWindowData interventionWindowData=new InterventionWindowData();
			interventionWindowData.InterventionNum=interventionNum;
			interventionWindowData.FuncLoad=() => {
				OpenPmsApiInterventions.Load(OpenPmsApiClaimsToSend.CreateClient(),interventionNum,DateTimeOffset.Now,out InterventionView? interventionView,
					out string message);
				return (interventionView,message);
			};
			interventionWindowData.FuncRespond=(interventionAnswer,response) => {
				OpenPmsApiInterventions.Respond(OpenPmsApiClaimsToSend.CreateClient(),interventionNum,interventionAnswer,response,out string message);
				return message;
			};
			return interventionWindowData;
		}
	}

	///<summary>Payer Site Needs a Person. DialogResult true once the API took an answer.</summary>
	public partial class FrmClearinghouseIntervention:FrmODBase {
		private readonly InterventionWindowData _interventionWindowData;
		private bool _isBusy;

		public FrmClearinghouseIntervention(InterventionWindowData interventionWindowData) {
			_interventionWindowData=interventionWindowData;
			InitializeComponent();
			Load+=FrmClearinghouseIntervention_Load;
			Shown+=FrmClearinghouseIntervention_Shown;
			FormClosing+=FrmClearinghouseIntervention_FormClosing;
			FormClosed+=FrmClearinghouseIntervention_FormClosed;
			PreviewKeyDown+=FrmClearinghouseIntervention_PreviewKeyDown;
		}

		private void FrmClearinghouseIntervention_Load(object? sender,EventArgs e) {
			Lang.F(this);
			//The password box has no length limit of its own: Send refuses a code over MaxResponseLength before any call (IsResponseValid).
			if(_interventionWindowData.View!=null) {
				ShowView(_interventionWindowData.View);
				return;
			}
			labelPayer.Text="Asking the OpenPMS API...";
			labelPayer.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			SetButtons(false);
		}

		private async void FrmClearinghouseIntervention_Shown(object? sender,EventArgs e) {
			try {
				if(_interventionWindowData.FuncLoad==null || _interventionWindowData.View!=null) {
					return;
				}
				Func<(InterventionView? view,string message)> funcLoad=_interventionWindowData.FuncLoad;
				_isBusy=true;
				(InterventionView? interventionView,string message)=await Task.Run(funcLoad);
				_isBusy=false;
				if(interventionView==null) {
					MsgBox.Show(this,message=="" ? "The request could not be read." : message);
					IsDialogCancel=true;//closes the window
					return;
				}
				ShowView(interventionView);
				if(!interventionView.IsOpen) {
					MsgBox.Show(this,interventionView.Closed);//answered or expired meanwhile: nothing to do
					IsDialogCancel=true;//closes the window
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				_isBusy=false;
				ApiLog.Write("CH-INTERVENE: the request could not be read: "+ex.GetType().Name);
				MsgBox.Show(this,"The request could not be read: "+ex.Message);
				IsDialogCancel=true;//closes the window
			}
		}

		///<summary>Shows the intervention (the gallery shows its states this way).</summary>
		public void ShowView(InterventionView interventionView) {
			_interventionWindowData.View=interventionView;
			labelPayer.Text=interventionView.PayerName=="" ? "A payer's site" : interventionView.PayerName;
			labelPayer.ColorText=UiTheme.GetColorWpf(EnumUiColor.Text);
			labelPrompt.Text=interventionView.Prompt;
			labelWaiting.Text=interventionView.Waiting;
			labelExpires.Text=interventionView.Expires;
			labelCode.Visible=interventionView.ExpectsResponse;
			textCode.Visible=interventionView.ExpectsResponse;
			butSend.Visible=interventionView.ExpectsResponse;
			SetButtons(interventionView.IsOpen);
		}

		private void SetButtons(bool isEnabled) {
			butSend.IsEnabled=isEnabled;
			butDone.IsEnabled=isEnabled;
			butDismiss.IsEnabled=isEnabled;
			textCode.IsEnabled=isEnabled;
		}

		private async void butSend_Click(object? sender,EventArgs e) {
			if(!OpenPmsApiInterventions.IsResponseValid(textCode.Text)) {
				MsgBox.Show(this,OpenPmsApiInterventions.MessageCodeRequired);
				return;
			}
			await RespondAsync(InterventionAnswer.Response);
		}

		private async void butDone_Click(object? sender,EventArgs e) {
			await RespondAsync(InterventionAnswer.Done);
		}

		private async void butDismiss_Click(object? sender,EventArgs e) {
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,OpenPmsApiInterventions.MessageAskDismiss)) {
				return;
			}
			await RespondAsync(InterventionAnswer.Dismiss);
		}

		///<summary>Sends the answer off the UI thread; the code box is cleared whatever the API answers. Closes once the API took it.</summary>
		private async Task RespondAsync(InterventionAnswer interventionAnswer) {
			if(_isBusy || _interventionWindowData.FuncRespond==null) {
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.ClaimSend)) {
				return;
			}
			string response=interventionAnswer==InterventionAnswer.Response ? textCode.Text : "";
			textCode.Text="";
			Func<InterventionAnswer,string,string> funcRespond=_interventionWindowData.FuncRespond;
			string message;
			try {
				_isBusy=true;
				SetButtons(false);
				message=await Task.Run(() => funcRespond(interventionAnswer,response));
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("CH-INTERVENE: the answer failed: "+ex.GetType().Name);
				message="The answer was not sent: "+ex.Message;
			}
			finally {
				response="";
				_isBusy=false;
			}
			if(message!="") {
				SetButtons(true);
				MsgBox.Show(this,message);//409 and 503 in the API's words
				return;
			}
			MsgBox.Show(this,interventionAnswer==InterventionAnswer.Dismiss ? OpenPmsApiInterventions.MessageDismissed : OpenPmsApiInterventions.MessageAnswered);
			IsDialogOK=true;//closes the window
		}

		private void butClose_Click(object? sender,EventArgs e) {
			Close();
		}

		private void FrmClearinghouseIntervention_FormClosing(object? sender,CancelEventArgs e) {
			if(_isBusy) {
				e.Cancel=true;
			}
		}

		private void FrmClearinghouseIntervention_FormClosed(object? sender,EventArgs e) {
			textCode.Text="";
		}

		private void FrmClearinghouseIntervention_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butSend.Visible && butSend.IsAltKey(Key.S,e)) {
				butSend_Click(this,new EventArgs());
			}
			if(butDone.IsAltKey(Key.D,e)) {
				butDone_Click(this,new EventArgs());
			}
			if(butDismiss.IsAltKey(Key.I,e)) {
				butDismiss_Click(this,new EventArgs());
			}
			if(butClose.IsAltKey(Key.C,e)) {
				butClose_Click(this,new EventArgs());
			}
		}
	}
}
