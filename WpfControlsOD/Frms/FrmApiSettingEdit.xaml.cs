// API-1: one setting kept by the OpenPMS API (docs/specs/openpms-api-mode.md, sections 3.8 and 3.10), edited as its type says.
// API-SET-1 (docs/specs/api-practice-settings.md, section 3): the row comes from the API's settings catalog: a time (h:mm:ss), a whole number within its
// limits, on or off, a text, a list of texts one per line, one of the entry's choices, one of the practice's records (the visible ones, and the one it
// names), or several (the weekdays, or records, each checked). The entry's description is shown under the hint. The value is checked by
// ApiSettingsEditor; this window only collects it.
// SEAT-DATE-3 (docs/specs/seat-date-claims.md, section 6): a list of records has a filter box above it (a carrier list can be long); what is checked
// stays checked while the filter hides it (ApiSettingOptionFilter). Workflow Setup opens this window for its ReferenceList settings too.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using CodeBase;
using OpenPmsDentalBusiness.Api;
using WpfControls.UI;

namespace OpenPmsDental {
	///<summary>Edit Setting: the row's input by its kind, a hint line (format, limits, default) and the entry's description. On OK the editor takes the
	///value or says why not.</summary>
	public partial class FrmApiSettingEdit:FrmODBase {
		private const double GAP=6;
		private readonly ApiSettingsEditor _apiSettingsEditor;
		private readonly ApiSettingRow _apiSettingRow;
		private ApiSettingOptionFilter? _apiSettingOptionFilter;
		private List<ApiSettingOption> _listOptionsShown=new List<ApiSettingOption>();

		public FrmApiSettingEdit(ApiSettingsEditor apiSettingsEditor,ApiSettingRow apiSettingRow) {
			_apiSettingsEditor=apiSettingsEditor;
			_apiSettingRow=apiSettingRow;
			InitializeComponent();
			Load+=FrmApiSettingEdit_Load;
			PreviewKeyDown+=FrmApiSettingEdit_PreviewKeyDown;
		}

		private void FrmApiSettingEdit_Load(object? sender,EventArgs e) {
			Lang.F(this);
			labelSetting.Text=_apiSettingRow.Label;
			labelHint.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			labelDescription.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			ApiSettingKind apiSettingKind=_apiSettingRow.Kind;
			textValue.Visible=apiSettingKind==ApiSettingKind.Duration || apiSettingKind==ApiSettingKind.Integer
				|| (apiSettingKind==ApiSettingKind.Text && !_apiSettingRow.IsLongText);
			checkValue.Visible=apiSettingKind==ApiSettingKind.Boolean;
			comboValue.Visible=apiSettingKind==ApiSettingKind.Choice || apiSettingKind==ApiSettingKind.Reference;
			listValues.Visible=apiSettingKind==ApiSettingKind.Weekdays || apiSettingKind==ApiSettingKind.ReferenceList;
			//CRM-1b: a list (the practice's lead sources, the users left out of the CRM), one item per line.
			textList.Visible=apiSettingKind==ApiSettingKind.TextList || _apiSettingRow.IsLongText;
			labelFilter.Visible=apiSettingKind==ApiSettingKind.ReferenceList;
			textFilter.Visible=apiSettingKind==ApiSettingKind.ReferenceList;
			if(textValue.Visible) {
				textValue.Text=_apiSettingsEditor.GetEditText(_apiSettingRow);
				if(apiSettingKind==ApiSettingKind.Text) {
					textValue.Width=textList.Width;
				}
			}
			checkValue.Checked=_apiSettingsEditor.GetEditText(_apiSettingRow)=="true";
			if(textList.Visible) {
				textList.Text=_apiSettingRow.IsLongText ? _apiSettingsEditor.GetEditText(_apiSettingRow).Replace("\r\n","\n").Replace("\n","\r\n")
					: string.Join("\r\n",_apiSettingsEditor.GetItems(_apiSettingRow.Key));
			}
			List<ApiSettingOption> listOptions=_apiSettingsEditor.GetOptions(_apiSettingRow);
			if(comboValue.Visible) {
				foreach(ApiSettingOption apiSettingOption in listOptions) {
					int index=comboValue.Items.Add(apiSettingOption.Text,apiSettingOption);
					if(apiSettingOption.IsSelected) {
						comboValue.SelectedIndex=index;
					}
				}
			}
			if(listValues.Visible) {
				_apiSettingOptionFilter=new ApiSettingOptionFilter(listOptions);
				FillList();
			}
			if(textFilter.Visible) {
				textFilter.TextChanged+=textFilter_TextChanged;
			}
			labelHint.Text=_apiSettingsEditor.GetHint(_apiSettingRow);
			labelDescription.Text=_apiSettingRow.Description;
			LayOut();
		}

		///<summary>The options whose text holds the filter, each checked as the user left it.</summary>
		private void FillList() {
			if(_apiSettingOptionFilter==null) {
				return;
			}
			_listOptionsShown=_apiSettingOptionFilter.GetShown(textFilter.Visible ? textFilter.Text : "");
			listValues.Items.Clear();
			for(int i=0;i<_listOptionsShown.Count;i++) {
				listValues.Items.Add(_listOptionsShown[i].Text,_listOptionsShown[i]);
				listValues.SetSelected(i,_listOptionsShown[i].IsSelected);
			}
		}

		///<summary>Keeps the checks of the options shown before the list is filled again.</summary>
		private void ReadChecks() {
			if(_apiSettingOptionFilter==null) {
				return;
			}
			List<int> listSelected=listValues.SelectedIndices.ToList();//a copy: the list's own is cleared when it is filled again
			for(int i=0;i<_listOptionsShown.Count && i<listValues.Items.Count;i++) {
				_apiSettingOptionFilter.SetSelected(_listOptionsShown[i].Value,listSelected.Contains(i));
			}
		}

		private void textFilter_TextChanged(object? sender,EventArgs e) {
			ReadChecks();
			FillList();
		}

		///<summary>The setting's label beside the input (a long one wraps), the hint under the taller of the two, the description under the hint (each
		///as tall as its wrapped text), the window grown to hold them.</summary>
		private void LayOut() {
			double heightInput=23;
			if(textList.Visible) {
				heightInput=textList.Height;
			}
			else if(listValues.Visible) {
				heightInput=listValues.Height;
				if(textFilter.Visible) {
					//The filter box above the list.
					listValues.Margin=new Thickness(listValues.Margin.Left,8+textFilter.Height+GAP,0,0);
					heightInput+=textFilter.Height+GAP;
				}
			}
			double heightLabel=GetTextHeight(labelSetting,23);
			labelSetting.Height=heightLabel;
			double heightRow=Math.Max(heightInput,heightLabel);
			double top=8+heightRow+GAP;
			double heightHint=GetTextHeight(labelHint,18);
			labelHint.Margin=new Thickness(labelHint.Margin.Left,top,0,0);
			labelHint.Height=heightHint;
			top+=heightHint+GAP;
			double heightDescription=0;
			labelDescription.Visible=labelDescription.Text!="";
			if(labelDescription.Visible) {
				heightDescription=GetTextHeight(labelDescription,18);
				labelDescription.Margin=new Thickness(labelDescription.Margin.Left,top,0,0);
				labelDescription.Height=heightDescription;
			}
			//The window as drawn holds a one-line input and a one-line hint; it grows by what is taller, and by the description.
			Height+=heightRow-23+heightHint-18+(labelDescription.Visible ? heightDescription+GAP : 0);
		}

		///<summary>The height of a label's wrapped text at its width, at least heightMin (a line).</summary>
		private static double GetTextHeight(Label label,double heightMin) {
			if(label.Text=="") {
				return heightMin;
			}
			label.Height=double.NaN;
			//SCRIBE-3: what is measured holds the margin too, which is where the label is in the window, not its height: a described setting had gaps.
			double heightMargin=label.Margin.Top+label.Margin.Bottom;
			label.Measure(new Size(label.Width+label.Margin.Left+label.Margin.Right,double.PositiveInfinity));
			return Math.Max(heightMin,Math.Ceiling(label.DesiredSize.Height-heightMargin));
		}

		private void FrmApiSettingEdit_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butOK.IsAltKey(Key.O,e)) {
				butOK_Click(this,new EventArgs());
			}
			if(butCancel.IsAltKey(Key.C,e)) {
				butCancel_Click(this,new EventArgs());
			}
		}

		private void butOK_Click(object? sender,EventArgs e) {
			string text;
			switch(_apiSettingRow.Kind) {
				case ApiSettingKind.Boolean:
					text=checkValue.Checked==true ? "true" : "false";
					break;
				case ApiSettingKind.Choice:
				case ApiSettingKind.Reference:
					if(!(comboValue.SelectedItem is ApiSettingOption apiSettingOption)) {
						MsgBox.Show(this,_apiSettingRow.Label+": choose one of the list.");
						return;
					}
					text=apiSettingOption.Value;
					break;
				case ApiSettingKind.Weekdays:
				case ApiSettingKind.ReferenceList:
					ReadChecks();
					text=_apiSettingOptionFilter?.GetValueText()??"";
					break;
				case ApiSettingKind.TextList:
					text=textList.Text.Replace("\r\n","\n");
					break;
				default:
					text=_apiSettingRow.IsLongText ? textList.Text : textValue.Text;
					break;
			}
			string problem=_apiSettingsEditor.SetValue(_apiSettingRow.Key,text);
			if(problem!="") {
				MsgBox.Show(this,problem);
				return;
			}
			IsDialogOK=true;
		}

		private void butCancel_Click(object? sender,EventArgs e) {
			IsDialogOK=false;
		}
	}
}
