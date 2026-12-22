// SCRIBE-8b (docs/specs/scribe-orders-documents-visits.md, section 3; docs/port-notes/SCRIBE-8.md): one section of a recorded visit's note in the review: its
// tick with its heading, its text to correct, Leave Out, and how many of its sentences are still marked. The marks lie over the words (DictationMarkLayer).
// It is as high as its text. What a press means is VisitNoteReview's.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using CodeBase;
using OpenPmsDentalBusiness.Api.Speech;
using WpfControls.UI;
using Button=WpfControls.UI.Button;
using CheckBox=WpfControls.UI.CheckBox;
using Grid=System.Windows.Controls.Grid;
using Label=WpfControls.UI.Label;
using TextBox=WpfControls.UI.TextBox;

namespace OpenPmsDental {
	public sealed class VisitSectionPanel:Grid {
		private const double _heightHead=28;
		private const double _heightTextLeast=42;
		private const double _heightTextMost=220;
		private readonly DictationMarkLayer _dictationMarkLayer;
		private bool _isSettingText;
		public VisitSectionKind Kind { get; }
		public CheckBox Check { get; }=new CheckBox();
		public Button ButtonLeaveOut { get; }=new Button();
		public Label LabelMarks { get; }=new Label();
		public TextBox TextNote { get; }=new TextBox();

		public event Action? Ticked;
		public event Action? LeaveOutPressed;
		///<summary>The user typed.</summary>
		public event Action? Edited;
		///<summary>The cursor went to another place.</summary>
		public event Action? CursorMoved;

		public VisitSectionPanel(VisitNoteSection visitNoteSection) {
			Kind=visitNoteSection.Kind;
			HorizontalAlignment=HorizontalAlignment.Stretch;
			Margin=new Thickness(0,0,0,10);
			Check.Text=visitNoteSection.Heading;
			Check.HorizontalAlignment=HorizontalAlignment.Left;
			Check.VerticalAlignment=VerticalAlignment.Top;
			Check.Width=190;
			Check.Height=20;
			Check.Margin=new Thickness(0,3,0,0);
			Check.FontWeight=FontWeights.SemiBold;
			Check.Click+=(sender,e) => Ticked?.Invoke();
			LabelMarks.HorizontalAlignment=HorizontalAlignment.Stretch;
			LabelMarks.VerticalAlignment=VerticalAlignment.Top;
			LabelMarks.Height=20;
			LabelMarks.VAlign=VerticalAlignment.Center;
			LabelMarks.Margin=new Thickness(196,4,92,0);
			LabelMarks.ColorText=UiTheme.GetColorWpf(EnumUiColor.Warning);
			ButtonLeaveOut.HorizontalAlignment=HorizontalAlignment.Right;
			ButtonLeaveOut.VerticalAlignment=VerticalAlignment.Top;
			ButtonLeaveOut.Width=84;
			ButtonLeaveOut.Height=24;
			ButtonLeaveOut.Click+=(sender,e) => LeaveOutPressed?.Invoke();
			TextNote.IsMultiline=true;
			TextNote.HorizontalAlignment=HorizontalAlignment.Stretch;
			TextNote.VerticalAlignment=VerticalAlignment.Top;
			TextNote.Margin=new Thickness(0,_heightHead,0,0);
			TextNote.TextChanged+=(sender,e) => {
				FitHeight();
				if(!_isSettingText) {
					Edited?.Invoke();
				}
			};
			TextNote.textBox.SelectionChanged+=(sender,e) => {
				if(!_isSettingText && TextNote.SelectionLength==0) {
					CursorMoved?.Invoke();
				}
			};
			TextNote.SizeChanged+=(sender,e) => {
				if(e.WidthChanged) {
					FitHeight();
				}
			};
			_dictationMarkLayer=new DictationMarkLayer(TextNote.textBox) { Margin=TextNote.Margin };
			Children.Add(Check);
			Children.Add(LabelMarks);
			Children.Add(ButtonLeaveOut);
			Children.Add(TextNote);
			Children.Add(_dictationMarkLayer);
		}

		///<summary>The section as it is now. isOn: the review takes changes.</summary>
		public void Draw(VisitNoteSection visitNoteSection,bool isOn) {
			bool isLeftOut=visitNoteSection.State==VisitSectionState.LeftOut;
			int countMarked=isLeftOut ? 0 : visitNoteSection.GetMarked().Count;
			Check.Checked=visitNoteSection.State==VisitSectionState.Confirmed;
			Check.IsEnabled=isOn && !isLeftOut && visitNoteSection.Text.Trim()!="";
			ButtonLeaveOut.Text=isLeftOut ? "Put Back" : "Leave Out";
			ButtonLeaveOut.IsEnabled=isOn;
			LabelMarks.Text=isLeftOut ? "Not in the note" : countMarked==0 ? "" : countMarked==1 ? "1 sentence to check" : countMarked+" sentences to check";
			TextNote.ReadOnly=!isOn || isLeftOut;
			TextNote.Opacity=isLeftOut ? 0.45 : 1;
			if(TextNote.Text!=visitNoteSection.Text) {
				_isSettingText=true;
				try {
					TextNote.textBox.IsUndoEnabled=false;
					TextNote.Text=visitNoteSection.Text;
					TextNote.textBox.IsUndoEnabled=true;
				}
				finally {
					_isSettingText=false;
				}
			}
			_dictationMarkLayer.SetMarks(isLeftOut ? Array.Empty<(int,int)>() : visitNoteSection.GetMarked().Select(x => (x.Start,x.Length)).ToArray());
			FitHeight();
		}

		public void SetNow(DictationDraftSpan? dictationDraftSpan) {
			_dictationMarkLayer.SetNow(dictationDraftSpan?.Start??0,dictationDraftSpan?.Length??0);
		}

		///<summary>Selects a sentence without its being the user's cursor.</summary>
		public void Select(DictationDraftSpan dictationDraftSpan) {
			_isSettingText=true;
			try {
				TextNote.Select(dictationDraftSpan.Start,dictationDraftSpan.Length);
			}
			finally {
				_isSettingText=false;
			}
			BringIntoView();
		}

		///<summary>Whether the whole text is seen without scrolling, or it is as high as it gets; for the tests.</summary>
		public bool IsTextWhole {
			get {
				return TextNote.Height>=_heightTextMost || TextNote.textBox.ExtentHeight<=TextNote.textBox.ViewportHeight+0.5;
			}
		}

		///<summary>As high as its wrapped text; a very long one scrolls in itself.</summary>
		private void FitHeight() {
			double width=TextNote.ActualWidth>0 ? TextNote.ActualWidth : 400;
			TextBlock textBlock=new TextBlock { Text=TextNote.Text+"X",TextWrapping=TextWrapping.Wrap,FontFamily=TextNote.textBox.FontFamily,FontSize=TextNote.textBox.FontSize };
			textBlock.Measure(new Size(Math.Max(20,width-14),double.PositiveInfinity));
			double height=Math.Max(_heightTextLeast,Math.Min(_heightTextMost,Math.Ceiling(textBlock.DesiredSize.Height)+12));
			if(TextNote.Height!=height) {
				TextNote.Height=height;
			}
		}
	}
}
