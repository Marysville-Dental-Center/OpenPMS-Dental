// SCRIBE-8b (docs/specs/scribe-orders-documents-visits.md, section 3; docs/port-notes/SCRIBE-8.md): the patient's answer on recording their visits, asked anew
// from the consent line of Medical, whatever the last one was: the practice's text, Agreed, Declined, Not Now. Nothing is recorded here. A text the practice
// changed meanwhile is shown instead of taking an answer to the old one. No key answers.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using CodeBase;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsDental {
	public sealed class VisitConsentWindowOptions {
		public string PatientName { get; set; }="";
		///<summary>The answer in force, in words.</summary>
		public string LastAnswer { get; set; }="";
		public string ConsentText { get; set; }="";
		public int ConsentVersion { get; set; }
		///<summary>Records Agreed (true) or Declined to the text of the version given, off the UI thread, then calls the last one with "" when it is saved, or
		///why not; and the practice's text and version of now, "" and 0 when they did not change.</summary>
		public Action<bool,int,Action<string,string,int>> ActionRecord { get; set; }=(x,y,z) => { };
	}

	public partial class FrmVisitConsent:FrmODBase {
		private readonly VisitConsentWindowOptions _options;

		public FrmVisitConsent(VisitConsentWindowOptions visitConsentWindowOptions) {
			_options=visitConsentWindowOptions;
			InitializeComponent();
			Load+=FrmVisitConsent_Load;
		}

		private void FrmVisitConsent_Load(object? sender,EventArgs e) {
			Lang.F(this);
			labelPatient.Text=_options.PatientName;
			labelPatient.FontSize=UiTheme.FONT_SIZE_WPF_TITLE;
			labelLast.Text=_options.LastAnswer;
			labelAsk.FontSize=UiTheme.FONT_SIZE_WPF_TITLE;
			textConsent.FontSize=UiTheme.FONT_SIZE_WPF_READ_ALOUD;
			butAgreed.FontSize=UiTheme.FONT_SIZE_WPF_TITLE;
			butDeclined.FontSize=UiTheme.FONT_SIZE_WPF_TITLE;
			Show(_options.ConsentText,"");
		}

		private void Show(string consentText,string problem) {
			textConsent.Text=consentText;
			labelAsk.Text=problem=="" ? VisitTexts.AskConsent : problem;
			labelAsk.ColorText=UiTheme.GetColorWpf(problem=="" ? EnumUiColor.Text : EnumUiColor.Danger);
			SetBusy(false);
		}

		private void SetBusy(bool isBusy) {
			butAgreed.IsEnabled=!isBusy;
			butDeclined.IsEnabled=!isBusy;
		}

		private void butAgreed_Click(object? sender,EventArgs e) {
			Answer(true);
		}

		private void butDeclined_Click(object? sender,EventArgs e) {
			Answer(false);
		}

		public void Answer(bool isAgreed) {
			SetBusy(true);
			_options.ActionRecord(isAgreed,_options.ConsentVersion,(problem,textNow,versionNow) => {
				if(problem=="") {
					IsDialogOK=true;
					return;
				}
				if(textNow!="" && versionNow>0) {
					_options.ConsentText=textNow;
					_options.ConsentVersion=versionNow;
				}
				Show(_options.ConsentText,problem);
			});
		}

		private void butCancel_Click(object? sender,EventArgs e) {
			IsDialogCancel=true;
		}
	}
}
