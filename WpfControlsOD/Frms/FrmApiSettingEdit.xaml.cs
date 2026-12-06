// API-1: one setting kept by the OpenPMS API (docs/specs/openpms-api-mode.md, sections 3.8 and 3.10), edited as its schema says: a time (h:mm:ss), a
// whole number within its limits, on or off, or one of the practice's users. The value is checked by ApiSettingsEditor; this window only collects it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using CodeBase;
using OpenPmsDentalBusiness.Api;
using WpfControls.UI;

namespace OpenPmsDental {
	///<summary>Edit Setting: the row's input by its kind and a hint line (format, limits, the specification's default). On OK the editor takes the value or
	///says why not.</summary>
	public partial class FrmApiSettingEdit:FrmODBase {
		private readonly ApiSettingsEditor _apiSettingsEditor;
		private readonly ApiSettingRow _apiSettingRow;
		private readonly List<FrontDeskChoice> _listUsers;

		///<summary>listUsers: the practice's users (hidden ones marked); the list offers the visible ones, and the user the setting names.</summary>
		public FrmApiSettingEdit(ApiSettingsEditor apiSettingsEditor,ApiSettingRow apiSettingRow,List<FrontDeskChoice> listUsers) {
			_apiSettingsEditor=apiSettingsEditor;
			_apiSettingRow=apiSettingRow;
			_listUsers=listUsers;
			InitializeComponent();
			Load+=FrmApiSettingEdit_Load;
			PreviewKeyDown+=FrmApiSettingEdit_PreviewKeyDown;
		}

		private void FrmApiSettingEdit_Load(object? sender,EventArgs e) {
			Lang.F(this);
			labelSetting.Text=_apiSettingRow.Label;
			labelHint.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			textValue.Visible=_apiSettingRow.Kind==ApiSettingKind.Duration || _apiSettingRow.Kind==ApiSettingKind.Integer || _apiSettingRow.Kind==ApiSettingKind.Text;
			checkValue.Visible=_apiSettingRow.Kind==ApiSettingKind.Boolean;
			comboUser.Visible=_apiSettingRow.Kind==ApiSettingKind.User;
			//CRM-1b: a list (the practice's lead sources, the users left out of the CRM), one item per line; the window grows by the list's height.
			textList.Visible=_apiSettingRow.Kind==ApiSettingKind.TextList;
			if(textList.Visible) {
				textList.Text=string.Join("\r\n",_apiSettingsEditor.GetItems(_apiSettingRow.Name));
				labelHint.Margin=new System.Windows.Thickness(labelHint.Margin.Left,textList.Margin.Top+textList.Height+6,0,0);
				Height+=textList.Height+6-textValue.Height;
			}
			textValue.Text=_apiSettingRow.ValueText;
			checkValue.Checked=_apiSettingRow.ValueText=="true";
			if(comboUser.Visible) {
				if(_apiSettingRow.IsNullable) {
					comboUser.Items.Add("None",null);
					comboUser.SelectedIndex=0;
				}
				foreach(FrontDeskChoice frontDeskChoice in _listUsers.Where(x => !x.IsHidden || x.Num.ToString(CultureInfo.InvariantCulture)==_apiSettingRow.ValueText)) {
					int index=comboUser.Items.Add(frontDeskChoice.IsHidden ? frontDeskChoice.Name+" (hidden)" : frontDeskChoice.Name,frontDeskChoice);
					if(frontDeskChoice.Num.ToString(CultureInfo.InvariantCulture)==_apiSettingRow.ValueText) {
						comboUser.SelectedIndex=index;
					}
				}
			}
			labelHint.Text=GetHint(_apiSettingRow);
		}

		///<summary>The hint under the input: the format, the limits and the specification's default.</summary>
		public static string GetHint(ApiSettingRow apiSettingRow) {
			List<string> listParts=new List<string>();
			if(apiSettingRow.Kind==ApiSettingKind.Duration) {
				listParts.Add("type as h:mm:ss");
			}
			if(apiSettingRow.Kind==ApiSettingKind.TextList) {
				listParts.Add("one per line");
			}
			if(apiSettingRow.Minimum!=null && apiSettingRow.Maximum!=null) {
				listParts.Add(apiSettingRow.Minimum.Value.ToString("0",CultureInfo.CurrentCulture)+" to "+apiSettingRow.Maximum.Value.ToString("0",CultureInfo.CurrentCulture));
			}
			else if(apiSettingRow.Minimum!=null) {
				listParts.Add("at least "+apiSettingRow.Minimum.Value.ToString("0",CultureInfo.CurrentCulture));
			}
			if(apiSettingRow.DefaultText!="") {
				listParts.Add("the specification's default "+apiSettingRow.DefaultText);
			}
			string hint=string.Join("; ",listParts);
			return hint=="" ? "" : hint.Substring(0,1).ToUpperInvariant()+hint.Substring(1)+".";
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
				case ApiSettingKind.User:
					text=comboUser.SelectedItem is FrontDeskChoice frontDeskChoice ? frontDeskChoice.Num.ToString(CultureInfo.InvariantCulture) : "";
					break;
				case ApiSettingKind.TextList:
					text=textList.Text.Replace("\r\n","\n");
					break;
				default:
					text=textValue.Text;
					break;
			}
			string problem=_apiSettingsEditor.SetValue(_apiSettingRow.Name,text);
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
