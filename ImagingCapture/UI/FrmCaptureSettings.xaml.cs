// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows.Media;
using CodeBase;
using ImagingCapture.Settings;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using WpfControls.UI;

namespace ImagingCapture.UI {
	///<summary>Capture settings (design 9.3), opened from FormImagingDeviceEdit for one saved imaging device: this computer's capture.ini for the
	///device, that is [Session], [Twain], the device's [Device.N], [Keys] and [Sounds], with the gated keys marked. Opening and saving need the
	///Setup permission; every save writes a Setup security-log entry with the old and new values and the new settings hash, which the capture
	///session, Test capture and the 16-bit decision check the file against. DEVSET: the Shared column marks the device's Bits, ByteOrder16 and
	///Polarity (all computers) and each sensor driver setting's "Shared" tick (checkShared, or a click in the column); shared values are saved in
	///the database for every computer. All decisions are in CaptureSettingsModel; this window shows it. No source is open here, so confirmations
	///are message boxes.</summary>
	public partial class FrmCaptureSettings:FrmODBase {
		#region Fields
		private static readonly Color _colorProblem=Color.FromRgb(192,0,0);
		private static readonly Color _colorChangedOutside=Color.FromRgb(255,240,200);
		private readonly CaptureSettingsModel _model;
		private int _idxSelected=-1;
		///<summary>The values behind comboValue's items, in order.</summary>
		private List<string> _listComboValues=new List<string>();
		///<summary>Set while the window fills its controls, so their change events do not edit the model.</summary>
		private bool _isFilling;
		private bool _isSaved;
		///<summary>The grid's Shared column (DEVSET): a click in it toggles a sensor driver setting's tick.</summary>
		private const int COL_SHARED=4;
		#endregion Fields

		public FrmCaptureSettings(CaptureSettingsModel model) {
			InitializeComponent();
			_model=model??throw new ArgumentNullException(nameof(model));
			Load+=FrmCaptureSettings_Load;
			FormClosing+=FrmCaptureSettings_FormClosing;
			gridSettings.SelectionCommitted+=gridSettings_SelectionCommitted;
			gridSettings.CellClick+=gridSettings_CellClick;
			textValue.TextChanged+=textValue_TextChanged;
			comboValue.SelectionChangeCommitted+=comboValue_SelectionChangeCommitted;
		}

		///<summary>Opens the screen for a saved device row, modal. Needs Setup (the refusal is shown). Returns true when settings were saved.</summary>
		public static bool ShowForDevice(ImagingDevice imagingDevice) {
			if(imagingDevice==null || imagingDevice.ImagingDeviceNum<=0) {
				return false;
			}
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return false;
			}
			CaptureSettingsDevice device=new CaptureSettingsDevice {
				ImagingDeviceNum=imagingDevice.ImagingDeviceNum,
				Description=imagingDevice.Description??"",
				TwainName=imagingDevice.TwainName??"",
			};
			FrmCaptureSettings frmCaptureSettings=new FrmCaptureSettings(new CaptureSettingsModel(device,CaptureSettingsServices.CreateDefault()));
			frmCaptureSettings.ShowDialog();
			return frmCaptureSettings._isSaved;
		}

		#region Methods - Event Handlers
		private void FrmCaptureSettings_Load(object sender,EventArgs e) {
			Lang.F(this);
			_model.Load();
			_idxSelected=_model.ListRows.Count>0 ? 0 : -1;
			RefreshView();
		}

		private void FrmCaptureSettings_FormClosing(object sender,CancelEventArgs e) {
			if(_model.HasChanges && !MsgBox.Show(MsgBoxButtons.OKCancel,Lang.g(this,"Discard the changes made in this window?"))) {
				e.Cancel=true;
			}
		}

		private void gridSettings_SelectionCommitted(object sender,EventArgs e) {
			SelectRow(gridSettings.GetSelectedIndex());
		}

		private void gridSettings_CellClick(object sender,GridClickEventArgs e) {
			SelectRow(gridSettings.GetSelectedIndex());
			if(e.Col==COL_SHARED && e.Row>=0 && e.Row<_model.ListRows.Count && _model.ListRows[e.Row].ShareKind==CaptureSettingShareKind.Tick) {
				_model.SetShared(e.Row,!_model.ListRows[e.Row].IsShared);
				RefreshView(isEditorKept:true);
			}
		}

		private void checkShared_Click(object sender,EventArgs e) {
			if(_isFilling || _idxSelected<0 || _idxSelected>=_model.ListRows.Count) {
				return;
			}
			_model.SetShared(_idxSelected,checkShared.Checked==true);
			RefreshView(isEditorKept:true);
		}

		private void textValue_TextChanged(object sender,EventArgs e) {
			if(_isFilling || _idxSelected<0) {
				return;
			}
			string text=textValue.Text;
			CaptureSettingKind kind=_model.ListRows[_idxSelected].Def.Kind;
			if(CaptureCapabilityNames.IsNamedKind(kind)) {
				text=_model.CapabilityNames.ToStored(kind,text);//FB-1, IMG-CAPLABEL: a typed name is stored as its hex number
			}
			_model.SetText(_idxSelected,text);
			RefreshView(isEditorKept:true);
		}

		private void comboValue_SelectionChangeCommitted(object sender,EventArgs e) {
			int idx=comboValue.SelectedIndex;
			if(_isFilling || _idxSelected<0 || idx<0 || idx>=_listComboValues.Count) {
				return;
			}
			_model.SetText(_idxSelected,_listComboValues[idx]);
			RefreshView(isEditorKept:true);
		}

		///<summary>IMG-DISP-2: creates the category for 16-bit originals (design 4.1, Q3), named as typed ("X-ray originals" by default), and selects it.</summary>
		private void butNewCategory_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			InputBox inputBox=new InputBox(Lang.g(this,"Name of the new image category for 16-bit originals"),
				Lang.g(this,CaptureSettingsModel.TextNewCategoryDefault));
			inputBox.ShowDialog();
			if(inputBox.IsDialogCancel) {
				return;
			}
			string error;
			try {
				error=_model.CreateRawCategory(inputBox.StringResult);
			}
			catch(Exception ex) {
				error=Lang.g(this,"The category could not be created:")+" "+ex.Message;
			}
			if(error!="") {
				MsgBox.Show(error);
				return;
			}
			RefreshView();
		}

		private void butUndo_Click(object sender,EventArgs e) {
			_model.UndoChanges();
			RefreshView();
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			if(_model.HasProblems) {
				MsgBox.Show(Lang.g(this,"Fix these values first:")+"\r\n"+string.Join("\r\n",_model.GetProblemTexts()));
				return;
			}
			List<CaptureSettingChange> listChanges=_model.GetPendingChanges();
			List<CaptureSettingChange> listChangesOutside=_model.GetChangesOutside();
			List<string> listMoves=_model.GetPendingMoveTexts();
			string question;
			if(listChanges.Count==0 && listMoves.Count==0) {
				question=Lang.g(this,"Save without changes? This accepts the values in the file as reviewed and records them, with the settings hash, "
					+"in the security log.");
			}
			else {
				question=Lang.g(this,"Save these changes?")+"\r\n\r\n"
					+string.Join("\r\n",listChanges.Select(x => x.GetText()+(x.IsGated ? " "+Lang.g(this,"(gated)") : "")))
					+(listMoves.Count==0 ? "" : (listChanges.Count==0 ? "" : "\r\n")+string.Join("\r\n",listMoves))+"\r\n\r\n"
					+Lang.g(this,"The save is recorded in the security log.");
			}
			if(listChangesOutside.Count>0) {
				//Design 9.3, 10.7: a value changed outside Open Dental is accepted only once it was shown, also by a save that edits another key.
				question+="\r\n\r\n"+Lang.g(this,"These gated values were changed outside Open PMS - Dental since the last save. Saving accepts them as they "
					+"are in the file (last saved value -> value in the file):")+"\r\n"+string.Join("\r\n",listChangesOutside.Select(x => x.GetText()));
			}
			if(!MsgBox.Show(MsgBoxButtons.OKCancel,question)) {
				return;
			}
			CaptureSettingsSaveResult result=_model.Save();
			string warnings=result.ListWarnings.Count==0 ? "" : "\r\n\r\n"+string.Join("\r\n",result.ListWarnings);
			if(result.IsFileChangedSinceLoad || result.IsDeviceChangedSinceLoad) {
				if(MsgBox.Show(MsgBoxButtons.OKCancel,result.Error+"\r\n\r\n"+Lang.g(this,"Read the file again now? The changes made in this window are "
					+"discarded.")))
				{
					_model.Load();
				}
				RefreshView();
				return;
			}
			if(result.IsSaved) {
				_isSaved=true;
			}
			RefreshView();
			if(!result.IsSaved || !result.IsLogged) {
				MsgBox.Show(result.Error+warnings);
				return;
			}
			string shared=result.ListEntriesShared.Count==0 ? ""
				: "\r\n\r\n"+Lang.g(this,"The new settings hash was also recorded for the other devices that share the changed [Session] or [Twain] keys:")
					+" "+string.Join(", ",result.ListEntriesShared.Select(x => x.DeviceDescription+" ("+x.ImagingDeviceNum+")"))+".";
			MsgBox.Show(Lang.g(this,"The capture settings were saved and recorded in the security log.")+shared+warnings);
		}

		private void butClose_Click(object sender,EventArgs e) {
			Close();
		}
		#endregion Methods - Event Handlers

		#region Methods - view
		private void SelectRow(int idx) {
			if(idx<0 || idx>=_model.ListRows.Count || idx==_idxSelected) {
				return;
			}
			_idxSelected=idx;
			FillEditor();
		}

		///<summary>Fills the grid and the labels from the model. isEditorKept: the value box is being typed in, so it is not refilled.</summary>
		private void RefreshView(bool isEditorKept=false) {
			_isFilling=true;
			try {
				labelDevice.Text=Lang.g(this,"Device")+": "+_model.Device.Description+" (ImagingDeviceNum "+_model.Device.ImagingDeviceNum+"), "
					+Lang.g(this,"TWAIN source")+" \""+_model.Device.TwainName+"\". "+Lang.g(this,"This computer")+": "+_model.ComputerName+".";
				labelFile.Text=_model.FileText;
				labelCheck.Text=_model.SettingsCheck==null ? "" : _model.SettingsCheck.Text;
				labelDeviceSettings.Text=_model.GetDeviceNoticeText();
				labelDeviceSettings.ColorText=UiTheme.GetColorWpf(_model.DeviceView!=null && !_model.DeviceView.IsUsable ? EnumUiColor.Danger : EnumUiColor.Text);
				labelDisplayImage.Text=Lang.g(this,"Display image")+": "+Lang.g(this,_model.GetDisplayImageText());
				FillGrid();
				if(_idxSelected>=0) {
					gridSettings.SetSelected(_idxSelected);
				}
				if(!isEditorKept) {
					FillEditor();
				}
				else {
					FillEditorLabels();
				}
				List<string> listProblems=_model.GetProblemTexts();
				labelProblems.Text=listProblems.Count==0 ? "" : Lang.g(this,"Not saved until fixed:")+" "+string.Join(" ",listProblems);
				butSave.IsEnabled=!_model.HasProblems;
				butUndo.IsEnabled=_model.HasChanges;
			}
			finally {
				_isFilling=false;
			}
		}

		private void FillGrid() {
			gridSettings.BeginUpdate();
			gridSettings.Columns.Clear();
			gridSettings.Columns.Add(new GridColumn(Lang.g(this,"Setting"),200));
			gridSettings.Columns.Add(new GridColumn(Lang.g(this,"Value"),170));
			gridSettings.Columns.Add(new GridColumn(Lang.g(this,"Default"),100));
			gridSettings.Columns.Add(new GridColumn(Lang.g(this,"Gated"),50,System.Windows.HorizontalAlignment.Center));
			gridSettings.Columns.Add(new GridColumn(Lang.g(this,"Shared"),90,System.Windows.HorizontalAlignment.Center));//COL_SHARED
			gridSettings.Columns.Add(new GridColumn(Lang.g(this,"Last saved"),110));
			GridColumn gridColumnNote=new GridColumn(Lang.g(this,"Note"),210);
			gridColumnNote.IsWidthDynamic=true;
			gridSettings.Columns.Add(gridColumnNote);
			gridSettings.ListGridRows.Clear();
			foreach(CaptureSettingRow row in _model.ListRows) {
				GridRow gridRow=new GridRow();
				//IMG-CAPLABEL: a capability, condition code or image information number shows its name (from the sensor driver, or capture.ini
				//[CapabilityNames]) instead of the hex number; an unnamed one keeps its number.
				bool isNamed=CaptureCapabilityNames.IsNamedKind(row.Def.Kind);
				gridRow.Cells.Add(row.DisplayName);
				gridRow.Cells.Add(isNamed ? _model.CapabilityNames.ToDisplay(row.Def.Kind,row.Text) : GetValueText(row));
				gridRow.Cells.Add(isNamed ? _model.CapabilityNames.ToDisplay(row.Def.Kind,row.Def.DefaultText) : row.Def.DefaultText);
				gridRow.Cells.Add(row.Def.IsGated ? "X" : "");
				gridRow.Cells.Add(GetSharedText(row));
				gridRow.Cells.Add(isNamed ? _model.CapabilityNames.ToDisplay(row.Def.Kind,row.SavedText??"")
					: (row.Def.Kind==CaptureSettingKind.ImageCategory && _model.GetCategoryName(row.SavedText??"")!="" ? _model.GetCategoryName(row.SavedText)
					: row.SavedText??""));
				gridRow.Cells.Add(GetNote(row));
				if(row.Problem!="") {
					gridRow.ColorText=_colorProblem;
				}
				if(row.IsChangedOutside) {
					gridRow.ColorBackG=_colorChangedOutside;
				}
				gridRow.Bold=row.IsChanged;
				gridSettings.ListGridRows.Add(gridRow);
			}
			gridSettings.EndUpdate();
		}

		///<summary>The Value cell: a category for 16-bit originals by its name and number, every other value as written.</summary>
		private string GetValueText(CaptureSettingRow row) {
			if(row.Def.Kind!=CaptureSettingKind.ImageCategory || row.Text=="") {
				return row.Text;
			}
			string name=_model.GetCategoryName(row.Text);
			return name=="" ? row.Text : name+" ("+row.Text+")";
		}

		///<summary>DEVSET: the Shared cell: "all computers" for Bits, ByteOrder16 and Polarity, the tick of a sensor driver setting, nothing for
		///the keys that always stay on this computer.</summary>
		private string GetSharedText(CaptureSettingRow row) {
			switch(row.ShareKind) {
				case CaptureSettingShareKind.Fixed:
					return Lang.g(this,"all computers");
				case CaptureSettingShareKind.Tick:
					return row.IsShared ? "X" : "";
				default:
					return "";
			}
		}

		private string GetNote(CaptureSettingRow row) {
			if(row.Problem!="") {
				return row.Problem;
			}
			List<string> listNotes=new List<string>();
			if(row.IsChangedOutside) {
				listNotes.Add(Lang.g(this,"changed outside Open PMS - Dental"));
			}
			if(row.Text!=row.BaselineText) {
				string baselineText=CaptureCapabilityNames.IsNamedKind(row.Def.Kind) ? _model.CapabilityNames.ToDisplay(row.Def.Kind,row.BaselineText)
					: row.BaselineText;
				listNotes.Add(Lang.g(this,"edited, was")+" "+(baselineText=="" ? Lang.g(this,"(empty)") : baselineText));
			}
			if(row.IsShared!=row.IsSharedBaseline) {
				listNotes.Add(row.IsShared ? Lang.g(this,"Save moves it to the database") : Lang.g(this,"Save moves it to this computer"));
			}
			else if(row.ShareKind==CaptureSettingShareKind.Tick && !row.IsShared && row.SharedReason!="") {
				listNotes.Add(Lang.g(this,"hardware identifier: this computer"));
			}
			else if(row.ShareKind==CaptureSettingShareKind.Tick && !row.IsShared && _model.IsDeviceStored && row.Text=="") {
				listNotes.Add(Lang.g(this,"this computer only; no value here yet"));
			}
			return string.Join("; ",listNotes);
		}

		///<summary>The value editor for the selected row: a list for switches and choices, a text box otherwise.</summary>
		private void FillEditor() {
			bool isFillingBefore=_isFilling;
			_isFilling=true;
			try {
				CaptureSettingRow row=_idxSelected>=0 && _idxSelected<_model.ListRows.Count ? _model.ListRows[_idxSelected] : null;
				bool isCategory=row!=null && row.Def.Kind==CaptureSettingKind.ImageCategory;
				//IMG-CAPLABEL: a capability or display item row is a list of the named ones once the sensor driver (or capture.ini) names them.
				bool isNamedList=row!=null && (row.Def.Kind==CaptureSettingKind.Capability || row.Def.Kind==CaptureSettingKind.DisplayItem)
					&& _model.CapabilityNames.HasNames(row.Def.Kind);
				bool isList=row!=null && (row.Def.Kind==CaptureSettingKind.Switch || row.Def.Kind==CaptureSettingKind.Choice || isCategory || isNamedList);
				comboValue.Visible=isList;
				textValue.Visible=row!=null && !isList;
				butNewCategory.Visible=isCategory && _model.CanCreateCategory;
				if(isCategory) {
					//IMG-DISP-2: the category picker (design 4.1): the categories that are not hidden, plus the current one if it is hidden.
					_listComboValues=new List<string> { "" };
					comboValue.Items.Clear();
					comboValue.Items.Add(Lang.g(this,"(none: off)"));
					foreach(ImageCategoryItem item in _model.GetRawCategoryChoices()) {
						_listComboValues.Add(item.DefNum.ToString(System.Globalization.CultureInfo.InvariantCulture));
						comboValue.Items.Add(item.Name+(item.IsHidden ? " "+Lang.g(this,"(hidden)") : ""));
					}
					if(row.Text!="" && !_listComboValues.Contains(row.Text)) {
						_listComboValues.Add(row.Text);//a category that no longer exists: shown as written, with the row's problem
						comboValue.Items.Add(row.Text);
					}
					comboValue.SelectedIndex=_listComboValues.IndexOf(row.Text);
				}
				else if(isNamedList) {
					_listComboValues=new List<string> { "" };
					comboValue.Items.Clear();
					comboValue.Items.Add(row.Def.Kind==CaptureSettingKind.DisplayItem ? Lang.g(this,"(none: off)") : Lang.g(this,"(not used)"));
					foreach(KeyValuePair<string,string> choice in _model.CapabilityNames.GetChoices(row.Def.Kind)) {
						_listComboValues.Add(choice.Key);
						comboValue.Items.Add(choice.Value);
					}
					int idxCurrent=FindStoredChoice(row.Text);
					if(row.Text!="" && idxCurrent<0) {
						_listComboValues.Add(row.Text);//a number no source named: shown as written
						comboValue.Items.Add(_model.CapabilityNames.ToDisplay(row.Def.Kind,row.Text));
						idxCurrent=_listComboValues.Count-1;
					}
					comboValue.SelectedIndex=row.Text=="" ? 0 : idxCurrent;
				}
				else if(row!=null && isList) {
					_listComboValues=new List<string> { "" };
					_listComboValues.AddRange(row.Def.Kind==CaptureSettingKind.Switch ? new List<string> { "0","1" } : row.Def.ArrayChoices.ToList());
					if(row.Text!="" && !_listComboValues.Contains(row.Text)) {
						_listComboValues.Add(row.Text);//as written, for example "yes"
					}
					comboValue.Items.Clear();
					foreach(string value in _listComboValues) {
						comboValue.Items.Add(value=="" ? Lang.g(this,"(default)") : value);
					}
					comboValue.SelectedIndex=_listComboValues.IndexOf(row.Text);
				}
				else if(row!=null) {
					textValue.Text=CaptureCapabilityNames.IsNamedKind(row.Def.Kind) ? _model.CapabilityNames.ToEditText(row.Def.Kind,row.Text) : row.Text;
				}
				FillEditorLabels();
			}
			finally {
				_isFilling=isFillingBefore;
			}
		}

		///<summary>The index in _listComboValues of the stored number text (0x8001 and 0x8001 written another way are the same), or -1.</summary>
		private int FindStoredChoice(string text) {
			string stored=(text??"").Trim();
			for(int i=1;i<_listComboValues.Count;i++) {
				if(string.Equals(_listComboValues[i],stored,StringComparison.OrdinalIgnoreCase) || NormalizeHex(stored)==_listComboValues[i])
				{
					return i;
				}
			}
			return -1;
		}

		///<summary>"0x8001" for "8001", "0X8001" or "0x8001"; the text otherwise.</summary>
		private static string NormalizeHex(string text) {
			string digits=text.StartsWith("0x",StringComparison.OrdinalIgnoreCase) ? text.Substring(2) : text;
			int value;
			return int.TryParse(digits,System.Globalization.NumberStyles.AllowHexSpecifier,System.Globalization.CultureInfo.InvariantCulture,out value)
				? "0x"+value.ToString("X4",System.Globalization.CultureInfo.InvariantCulture) : text;
		}

		private void FillEditorLabels() {
			CaptureSettingRow row=_idxSelected>=0 && _idxSelected<_model.ListRows.Count ? _model.ListRows[_idxSelected] : null;
			if(row==null) {
				labelSelected.Text="";
				labelHelp.Text="";
				labelDefault.Text="";
				checkShared.Visible=false;
				return;
			}
			labelSelected.Text=row.DisplayName+(row.Def.IsGated ? " "+Lang.g(this,"(gated)") : "");
			labelHelp.Text=row.Def.Help;
			if(CaptureCapabilityNames.IsNamedKind(row.Def.Kind)) {
				labelHelp.Text+=" "+_model.CapabilityNames.GetHelp(row.Def.Kind,row.Text);
			}
			if(row.Def.Kind==CaptureSettingKind.ImageCategory && _model.GetRawCategoryWarning()!="") {
				labelHelp.Text=_model.GetRawCategoryWarning();//the patient picture letter: the warning first, the help after it does not fit
			}
			//DEVSET: the tick of a sensor driver setting; the image keys are always shared, the others always this computer's.
			checkShared.Visible=row.ShareKind==CaptureSettingShareKind.Tick;
			checkShared.Checked=row.IsShared;
			if(row.ShareKind==CaptureSettingShareKind.Fixed) {
				labelHelp.Text+=" "+Lang.g(this,"Shared: saved in the database for every computer.");
			}
			else if(row.ShareKind==CaptureSettingShareKind.Tick && row.SharedReason!="" && !row.IsShared) {
				labelHelp.Text+=" "+Lang.g(this,"Not shared at first: it")+" "+Lang.g(this,row.SharedReason)+".";
			}
			string text=Lang.g(this,"Default")+": "+(row.Def.DefaultText=="" ? Lang.g(this,"(none)") : row.Def.DefaultText);
			if(row.SavedText!=null) {
				string savedText=row.Def.Kind==CaptureSettingKind.ImageCategory && _model.GetCategoryName(row.SavedText)!=""
					? _model.GetCategoryName(row.SavedText)//a category by its name
					: CaptureCapabilityNames.IsNamedKind(row.Def.Kind) ? _model.CapabilityNames.ToDisplay(row.Def.Kind,row.SavedText) : row.SavedText;
				text+="; "+Lang.g(this,"last saved")+": "+(savedText=="" ? Lang.g(this,"(empty)") : savedText);
			}
			labelDefault.Text=text;
		}
		#endregion Methods - view
	}
}
