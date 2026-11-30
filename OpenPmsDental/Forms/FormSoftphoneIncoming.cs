// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
using System;
using System.Drawing;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness.Softphone;

namespace OpenPmsDental {
	///<summary>The incoming-call notice (CRM-3a, docs/specs/crm.md section 4.1.5): each workstation the phone system rings (its ring group rings them together) shows it, with the
	///caller's number and name as the phone system sends them; Answer, or Decline here (the other workstations keep ringing). It closes when the
	///call stops ringing here (answered here or elsewhere, or given up). Who the caller is comes in CRM-3b (ShowCallerMatch). Controls are built
	///in code (no designer file).</summary>
	public class FormSoftphoneIncoming:FormODBase {
		private readonly SoftphoneService _softphoneService;
		private readonly SoftphoneEngine _engine;
		private readonly SoftphoneCall _call;
		private Label labelNumber;
		private Label labelName;
		private Label labelMatch;
		private UI.Button butAnswer;
		private UI.Button butDecline;

		///<summary>Raised after Answer: the host shows the softphone window.</summary>
		public event EventHandler Answered;

		public int CallId => _call.CallId;

		public FormSoftphoneIncoming(SoftphoneService softphoneService,SoftphoneCall call) {
			_softphoneService=softphoneService;
			_engine=softphoneService.Engine;
			_call=call;
			BuildControls();
			InitializeLayoutManager();
			Lan.F(this);
			if(_engine!=null) {
				_engine.CallChanged+=Engine_CallChanged;
			}
			FormClosed+=(sender,e) => {
				if(_engine!=null) {
					_engine.CallChanged-=Engine_CallChanged;
				}
			};
		}

		private void BuildControls() {
			SuspendLayout();
			int x=UiGrid.PAD;
			int width=300;
			int y=UiGrid.PAD;
			Controls.Add(new Label { Name="labelIncoming",Text="Incoming call",Location=new Point(x,y),Size=new Size(width,UiGrid.CHECK_HEIGHT),
				ForeColor=UiTheme.TextSecondary,TextAlign=ContentAlignment.MiddleLeft });
			y+=UiGrid.CHECK_HEIGHT+UiGrid.ROW_GAP;
			labelNumber=new Label { Name="labelNumber",Text=_call.Number=="" ? "Unknown number" : _call.Number,Location=new Point(x,y),Size=new Size(width,24),
				Font=UiTheme.FontTitle,TextAlign=ContentAlignment.MiddleLeft };
			Controls.Add(labelNumber);
			y+=24+UiGrid.ROW_GAP;
			labelName=new Label { Name="labelName",Text=_call.DisplayName,Location=new Point(x,y),Size=new Size(width,UiGrid.CHECK_HEIGHT),TextAlign=ContentAlignment.MiddleLeft,
				UseMnemonic=false };
			Controls.Add(labelName);
			y+=UiGrid.CHECK_HEIGHT+UiGrid.ROW_GAP;
			labelMatch=new Label { Name="labelMatch",Text="",Location=new Point(x,y),Size=new Size(width,UiGrid.CHECK_HEIGHT),ForeColor=UiTheme.TextSecondary,
				TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false };
			Controls.Add(labelMatch);
			y+=UiGrid.CHECK_HEIGHT+UiGrid.SECTION_GAP;
			butDecline=new UI.Button { Name="butDecline",Text="Decline",Location=new Point(x+width-86,y),Size=new Size(86,26),TabIndex=1 };
			butDecline.Click+=ButDecline_Click;
			Controls.Add(butDecline);
			butAnswer=new UI.Button { Name="butAnswer",Text="Answer",Location=new Point(x+width-86-UiGrid.DIALOG_GAP-86,y),Size=new Size(86,26),TabIndex=0 };
			butAnswer.Click+=ButAnswer_Click;
			Controls.Add(butAnswer);
			ClientSize=new Size(x+width+UiGrid.PAD,y+26+UiGrid.PAD);
			Name="FormSoftphoneIncoming";
			Text="Incoming Call";
			StartPosition=FormStartPosition.CenterScreen;
			ResumeLayout(false);
		}

		///<summary>CRM-3b: the caller was found.</summary>
		public void ShowCallerMatch(SoftphoneCallerMatch callerMatch) {
			if(!IsDisposed && callerMatch!=null) {
				labelMatch.Text=callerMatch.Name;
			}
		}

		private void Engine_CallChanged(object sender,SoftphoneCallEventArgs e) {
			if(e.Call.CallId==_call.CallId && !e.Call.IsRingingHere && !IsDisposed) {
				Close();
			}
		}

		private async void ButAnswer_Click(object sender,EventArgs e) {
			if(_engine==null) {
				Close();
				return;
			}
			try {
				butAnswer.Enabled=false;
				await _engine.AnswerAsync(_call.CallId);
				Answered?.Invoke(this,EventArgs.Empty);
			}
			catch(SoftphoneException ex) {
				Logger.WriteLine("Softphone: the call could not be answered: "+ex.Message,"Softphone");
				if(!IsDisposed) {
					labelMatch.Text=ex.Message;
				}
			}
			finally {
				if(!IsDisposed) {
					Close();
				}
			}
		}

		private async void ButDecline_Click(object sender,EventArgs e) {
			if(_engine==null) {
				Close();
				return;
			}
			try {
				await _engine.DeclineAsync(_call.CallId);
			}
			catch(SoftphoneException ex) {
				Logger.WriteLine("Softphone: the call could not be declined: "+ex.Message,"Softphone");
			}
			finally {
				if(!IsDisposed) {
					Close();
				}
			}
		}
	}
}
