// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Drawing;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness.Softphone;

namespace OpenPmsDental {
	///<summary>The incoming-call notice (CRM-3a, docs/specs/crm.md section 4.1.5): each workstation the phone system rings (its ring group rings them together) shows it, with the
	///caller's number and name as the phone system sends them; Answer, or Decline here (the other workstations keep ringing). It closes when the
	///call stops ringing here (answered here or elsewhere, or given up). CRM-3b (13.3): who is calling, in a band of four rows reserved from the
	///start under the caller ID name, so nothing slows answering and a result never moves Answer or Decline nor takes the keyboard from them.
	///Controls are built in code (no designer file).</summary>
	public class FormSoftphoneIncoming:FormODBase {
		private readonly SoftphoneService _softphoneService;
		private readonly SoftphoneEngine _engine;
		private readonly SoftphoneCall _call;
		private readonly ToolTip _toolTip=new ToolTip();
		private Label labelNumber;
		private Label labelName;
		private SoftphoneCallerBand _softphoneCallerBand;
		private UI.Button butAnswer;
		private UI.Button butDecline;

		///<summary>Raised after Answer: the host shows the softphone window.</summary>
		public event EventHandler Answered;

		public int CallId => _call.CallId;
		public Guid ClientCallKey => _call.ClientCallKey;

		///<param name="softphoneCallerBandHost">What the band's buttons do (the main window's); null: they do nothing.</param>
		public FormSoftphoneIncoming(SoftphoneService softphoneService,SoftphoneCall call,ISoftphoneCallerBandHost softphoneCallerBandHost=null) {
			_softphoneService=softphoneService;
			_engine=softphoneService.Engine;
			_call=call;
			BuildControls();
			_softphoneCallerBand.Host=softphoneCallerBandHost;
			InitializeLayoutManager();
			Lan.F(this);
			if(_engine!=null) {
				_engine.CallChanged+=Engine_CallChanged;
			}
			_softphoneService.CallerViewChanged+=SoftphoneService_CallerViewChanged;
			_softphoneCallerBand.Show(_softphoneService.GetCallerView(call.ClientCallKey));
			FormClosed+=(sender,e) => {
				if(_engine!=null) {
					_engine.CallChanged-=Engine_CallChanged;
				}
				_softphoneService.CallerViewChanged-=SoftphoneService_CallerViewChanged;
				_toolTip.Dispose();
			};
		}

		private void BuildControls() {
			SuspendLayout();
			int x=UiGrid.PAD;
			//CRM-3b: wider than CRM-3a's 300, once, so the band's lines ("Who is calling can't be looked up: ...") fit whole at 100% and 150%.
			int width=420;
			int y=UiGrid.PAD;
			Controls.Add(new Label { Name="labelIncoming",Text="Incoming call",Location=new Point(x,y),Size=new Size(width,UiGrid.CHECK_HEIGHT),
				ForeColor=UiTheme.TextSecondary,TextAlign=ContentAlignment.MiddleLeft });
			y+=UiGrid.CHECK_HEIGHT+UiGrid.ROW_GAP;
			//The number as the program formats numbers; a hidden one says so (13.3).
			labelNumber=new Label { Name="labelNumber",Text=_call.Number=="" ? CallerView.TextNumberNoCallerId : FormatNumber(_call.Number),Location=new Point(x,y),
				Size=new Size(width,24),Font=UiTheme.FontTitle,TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false };
			Controls.Add(labelNumber);
			y+=24+UiGrid.ROW_GAP;
			labelName=new Label { Name="labelName",Text=_call.DisplayName,Location=new Point(x,y),Size=new Size(width,UiGrid.CHECK_HEIGHT),TextAlign=ContentAlignment.MiddleLeft,
				UseMnemonic=false,AutoEllipsis=true };
			_toolTip.SetToolTip(labelName,_call.DisplayName);
			Controls.Add(labelName);
			y+=UiGrid.CHECK_HEIGHT+UiGrid.ROW_GAP;
			//CRM-3b: the caller band, four rows on the grid's pitch, reserved whatever it shows.
			_softphoneCallerBand=new SoftphoneCallerBand(this,_toolTip,x,y,width,tabIndex:10);
			y=_softphoneCallerBand.YButtons+26+UiGrid.SECTION_GAP;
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
			//The notice stays on top while the call rings, also after Open chart brings the main window forward (13.3).
			TopMost=true;
			ActiveControl=butAnswer;
			ResumeLayout(false);
		}

		///<summary>A North American number as (555) 555-0123; any other as the phone system sent it.</summary>
		public static string FormatNumber(string number) {
			string digits=number??"";
			if(digits.Length==11 && digits.StartsWith("1",StringComparison.Ordinal)) {
				digits=digits.Substring(1);
			}
			else if(digits.Length==12 && digits.StartsWith("+1",StringComparison.Ordinal)) {
				digits=digits.Substring(2);
			}
			if(digits.Length==10 && digits.AsSpan().IndexOfAnyExceptInRange('0','9')<0) {
				return "("+digits.Substring(0,3)+") "+digits.Substring(3,3)+"-"+digits.Substring(6,4);
			}
			return number??"";
		}

		///<summary>The band shown (the tests).</summary>
		public CallerView CallerViewShown => _softphoneCallerBand.CallerView;

		///<summary>Shows a view (the tests and the gallery; the service's results come through CallerViewChanged).</summary>
		public void ShowCallerView(CallerView callerView) {
			if(!IsDisposed) {
				_softphoneCallerBand.Show(callerView);
			}
		}

		private void SoftphoneService_CallerViewChanged(object sender,SoftphoneCallerViewEventArgs e) {
			if(e.ClientCallKey==_call.ClientCallKey && !IsDisposed) {
				_softphoneCallerBand.Show(e.CallerView);//fills the band; the keyboard stays where it is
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
					_softphoneCallerBand.ShowNote(ex.Message);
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
