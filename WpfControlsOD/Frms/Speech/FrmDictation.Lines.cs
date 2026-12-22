// SCRIBE-4b and SCRIBE-6 (docs/port-notes/SCRIBE-4b.md and SCRIBE-6.md): what the Dictation window shows of a dictation that becomes lines in the Chart's list or fills a window
// (a treatment, next steps, a lab case, medical history): a line over the text that says how far the draft is, with Try Again when it can help, and the button that takes the
// lines or, while there are none, the text as dictated. It draws what DictationListDraft says. The host adds the lines by itself where it can and then closes this window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsDental {
	public partial class FrmDictation {
		private DictationListDraft? _listDraft;

		private void InitializeListDraft() {
			_listDraft=_options.ListDraft;
			if(_listDraft==null) {
				return;
			}
			Height+=_heightShow;
			SizeChanged+=(sender,e) => {
				if(e.WidthChanged && _dispatcherTimer.IsEnabled) {
					Draw();//the line over the text wraps anew
				}
			};
		}

		///<summary>Draws the line over the text; gives where the text starts.</summary>
		private double DrawListDraft(bool isReady) {
			const double topText=83;
			string line=isReady && !_isTextKept ? _listDraft!.StatusText : "";
			butTryAgain.Visible=line!="" && _listDraft!.CanTryAgain;
			butTryAgain.IsEnabled=!_flow.IsBusy;
			butTryAgain.Margin=new Thickness(0,topText,8,0);
			labelDraft.Visible=line!="";
			labelDraft.Text=line;
			labelDraft.ColorText=UiTheme.GetColorWpf(_listDraft!.State==DictationDraftState.Failed ? EnumUiColor.Danger : EnumUiColor.Text);
			labelDraft.Margin=new Thickness(8,topText,butTryAgain.Visible ? 100 : 8,0);
			labelDraft.Height=Math.Max(butTryAgain.Visible ? 24 : 18,GetTextHeight(labelDraft));
			return topText+(line=="" ? 0 : labelDraft.Height+4);
		}

		///<summary>The first button of a text to check: the lines once they are there, the text until then.</summary>
		private DictationWindowButton GetListButton(bool isOn) {
			return _listDraft!.State==DictationDraftState.Made ? new DictationWindowButton { Text="Add to List",Action=AddLines,IsEnabled=isOn }
				: new DictationWindowButton { Text="Add as Dictated",Action=AddToNote,IsEnabled=isOn };
		}

		private void AddLines() {
			if(HasCorrectedText) {
				Ask(DictationListKinds.AskWithoutChanges,null,new DictationWindowButton { Text="Add to List",Action=() => {
					EndQuestion();
					AddLinesNow();
				} },new DictationWindowButton { Text="Go Back",Action=EndQuestion });
				return;
			}
			AddLinesNow();
		}

		private void AddLinesNow() {
			string problem=_options.FuncAddLines();
			if(problem!="") {
				Notice(problem);
			}
		}
	}
}
