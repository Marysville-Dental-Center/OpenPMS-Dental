// API-SET-1 (docs/specs/api-practice-settings.md, sections 3 and 4): what the windows that edit the OpenPMS API's settings share. A section is drawn
// from the API's settings catalog when the window opens (ApiSettingsEditor): a grid of the part's settings with a heading row per group when there
// are several, each value as staff read it and its default; Edit opens the row in Edit Setting (FrmApiSettingEdit) or says where a derived value is
// set; Save sends the changed keys after checking the permissions they need. Setup > CRM, Front Desk Devices' Settings tab and Setup > Forms and Notes > eForms'
// Settings and Patient App tabs use it; the Workflow window draws its section as a form (WorkflowSettingsCatalog). SEAT-DATE-3: a code groups
// setting (ProcedureCodeGroups) is edited in the code groups window (FrmProcedureCodeGroups). SCRIBE-1d: Setup > Chart > Dictation's Practice tab uses
// ApiSettingsTab too, read only without the permission, with a line of its own and a check before the save.
// A setting that is a colour has it in a narrow column before its value; one whose permission the user lacks opens to read only, with the permission's name
// (api-practice-settings.md, sections 3.1 and 3.2).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using WpfControls.UI;

namespace OpenPmsDental {
	///<summary>What a window of the API's settings needs from the program: the API's address (for messages), the practice's records to pick from, the
	///reads and saves of a part (the signed-in user's session in the program; fictional in the gallery and the tests), and the user's permissions.
	///</summary>
	public sealed class ApiSettingsWindowData {
		public string Address { get; set; }="";
		public ApiSettingReferences References { get; set; }=ApiSettingReferences.None;
		///<summary>Reads a part's section (capabilities, catalog, values). Synchronous: run on a background thread. Throws ApiException.</summary>
		public Func<string,ApiSettingsSection> FuncRead { get; set; }=part => ApiSettingsSection.NotServed(part,"There is no OpenPMS API.");
		///<summary>Saves a part's changed keys with the ETag read, the part's entries kept. Synchronous: run on a background thread. Throws ApiException.
		///</summary>
		public Func<string,JsonObject,string,List<SystemSetting>,ApiSettingsSection> FuncSave { get; set; }=(part,changes,eTag,entries)
			=> throw new InvalidOperationException("Nothing to save to.");
		///<summary>Whether the signed-in user holds a permission (without a message).</summary>
		public Func<EnumPermType,bool> FuncIsAuthorized { get; set; }=x => false;
		///<summary>The gallery's fictional sections by part, shown when the window opens without reading (null in the program).</summary>
		public Dictionary<string,ApiSettingsSection>? SectionsPreloaded { get; set; }
		///<summary>API-SET-2: Setup > Forms and Notes > eForms' Due Rules tab (the forms due rules; set by Setup > Forms and Notes > eForms, which alone shows them); null shows no such tab.</summary>
		public FormsRulesWindowData? FormsRules { get; set; }

		///<summary>The OpenPMS API of this computer and the signed-in user's session.</summary>
		public static ApiSettingsWindowData ForThisComputer() {
			string address=ApiConnection.GetAddressText();
			ApiSettingsWindowData apiSettingsWindowData=new ApiSettingsWindowData();
			apiSettingsWindowData.Address=address;
			apiSettingsWindowData.References=ApiSettingReferences.ForThisDatabase();
			apiSettingsWindowData.FuncRead=part => ApiSettingsClient.Read(ApiConnection.GetSession,ApiConnection.ETags,part,address);
			apiSettingsWindowData.FuncSave=(part,changes,eTag,entries) => new ApiSettingsClient(ApiConnection.GetSession,ApiConnection.ETags)
				.SaveValues(part,changes,eTag,entries);
			apiSettingsWindowData.FuncIsAuthorized=x => Security.IsAuthorized(x,true);
			return apiSettingsWindowData;
		}
	}

	///<summary>The settings grid of a section: its columns, its rows, Edit on the selected row.</summary>
	public static class ApiSettingsGridView {
		///<summary>Setting, Value (the rest of the width) and Default.</summary>
		public static void SetColumns(Grid grid,int widthSetting,int widthDefault) {
			grid.BeginUpdate();
			grid.Columns.Clear();
			grid.Columns.Add(new GridColumn("Setting",widthSetting));
			grid.Columns.Add(new GridColumn("Value",300) { IsWidthDynamic=true });
			grid.Columns.Add(new GridColumn("Default",widthDefault));
			grid.EndUpdate();
		}

		private const int WidthSwatch=24;

		///<summary>The colours' column between Setting and Value, only for a section that has a colour (section 3.1).</summary>
		private static bool SetSwatchColumn(Grid grid,ApiSettingsEditor? apiSettingsEditor) {
			bool hasColors=apiSettingsEditor!=null && apiSettingsEditor.Rows.Any(x => x.Kind==ApiSettingKind.Color);
			if(grid.Columns.Count!=(hasColors ? 3 : 4)) {
				return hasColors;
			}
			//The columns themselves, by their index, so that they keep the widths the user gave them.
			GridColumn gridColumnSetting=grid.Columns[0];
			GridColumn gridColumnValue=grid.Columns[grid.Columns.Count-2];
			GridColumn gridColumnDefault=grid.Columns[grid.Columns.Count-1];
			grid.Columns.Clear();
			grid.Columns.Add(gridColumnSetting);
			if(hasColors) {
				grid.Columns.Add(new GridColumn("",WidthSwatch));
			}
			grid.Columns.Add(gridColumnValue);
			grid.Columns.Add(gridColumnDefault);
			return hasColors;
		}

		///<summary>The section's rows: a bold heading per group when there are several, then each setting by its label, value and default; a changed
		///value in bold, a derived or read-only one in the secondary colour. Keeps the selection.</summary>
		public static void Fill(Grid grid,ApiSettingsEditor? apiSettingsEditor) {
			int indexSelected=grid.GetSelectedIndex();
			grid.BeginUpdate();
			grid.ListGridRows.Clear();
			bool hasColors=SetSwatchColumn(grid,apiSettingsEditor);
			if(apiSettingsEditor!=null) {
				bool hasHeadings=apiSettingsEditor.Groups.Count(x => x!="")>1;
				foreach(string group in apiSettingsEditor.Groups) {
					if(hasHeadings && group!="") {
						GridRow gridRowHeading=new GridRow();
						gridRowHeading.Cells.Add(group);
						if(hasColors) {
							gridRowHeading.Cells.Add("");
						}
						gridRowHeading.Cells.Add("");
						gridRowHeading.Cells.Add("");
						gridRowHeading.Bold=true;
						gridRowHeading.ColorBackG=UiTheme.GetColorWpf(EnumUiColor.SurfaceSubtle);
						grid.ListGridRows.Add(gridRowHeading);
					}
					foreach(ApiSettingRow apiSettingRow in apiSettingsEditor.Rows.Where(x => x.Group==group)) {
						GridRow gridRow=new GridRow();
						gridRow.Cells.Add(apiSettingRow.Label);
						if(hasColors) {
							GridCell gridCellSwatch=new GridCell("");
							System.Windows.Media.Color? color=apiSettingRow.Kind==ApiSettingKind.Color
								? SettingColorBox.ToColor(apiSettingsEditor.GetEditText(apiSettingRow)) : null;
							if(color!=null) {
								gridCellSwatch.ColorBackG=color.Value;
							}
							gridRow.Cells.Add(gridCellSwatch);
						}
						gridRow.Cells.Add(apiSettingsEditor.GetValueText(apiSettingRow));
						gridRow.Cells.Add(apiSettingsEditor.GetDefaultText(apiSettingRow));
						gridRow.Bold=apiSettingRow.IsChanged;
						if(apiSettingRow.IsReadOnly) {
							gridRow.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
						}
						gridRow.Tag=apiSettingRow;
						grid.ListGridRows.Add(gridRow);
					}
				}
			}
			grid.EndUpdate();
			if(indexSelected>=0 && indexSelected<grid.ListGridRows.Count) {
				grid.SetSelected(indexSelected);
			}
		}

		///<summary>Edit: the selected setting in Edit Setting, or a message (no row, a heading, a derived or read-only value); one that the user may not
		///change opens to read only, with the permission's name. Returns whether a value changed.
		///SEAT-DATE-3: code groups open the code groups window (funcPickCodes its picker, null for none).</summary>
		public static bool EditSelected(FrmODBase frmODBase,Grid grid,ApiSettingsEditor apiSettingsEditor,Func<List<string>>? funcPickCodes=null) {
			int index=grid.GetSelectedIndex();
			if(index==-1 || !(grid.ListGridRows[index].Tag is ApiSettingRow apiSettingRow)) {
				MsgBox.Show(frmODBase,"Select a setting first.");
				return false;
			}
			if(apiSettingRow.IsReadOnly && !apiSettingRow.IsPermissionMissing) {
				MsgBox.Show(frmODBase,apiSettingsEditor.GetReadOnlyMessage(apiSettingRow));
				return false;
			}
			if(apiSettingRow.Kind==ApiSettingKind.ProcedureCodeGroups) {
				if(apiSettingRow.IsReadOnly) {
					MsgBox.Show(frmODBase,apiSettingsEditor.GetReadOnlyMessage(apiSettingRow));//the window that follows does not say why
				}
				string json=apiSettingsEditor.GetEditText(apiSettingRow);
				FrmProcedureCodeGroups frmProcedureCodeGroups=new FrmProcedureCodeGroups(apiSettingRow.Label,JsonNode.Parse(json=="" ? "[]" : json),!apiSettingRow.IsReadOnly,
					funcPickCodes);
				if(!frmProcedureCodeGroups.ShowDialog() || apiSettingRow.IsReadOnly || frmProcedureCodeGroups.Result==null) {
					return false;
				}
				string problem=apiSettingsEditor.SetValue(apiSettingRow.Key,frmProcedureCodeGroups.Result.ToJsonString());
				if(problem!="") {
					MsgBox.Show(frmODBase,problem);
					return false;
				}
				return true;
			}
			FrmApiSettingEdit frmApiSettingEdit=new FrmApiSettingEdit(apiSettingsEditor,apiSettingRow);
			frmApiSettingEdit.ShowDialog();
			return frmApiSettingEdit.IsDialogOK;
		}
	}

	///<summary>One tab of a part's settings (Setup > Forms and Notes > eForms' Settings and Patient App): its grid, the reason in place of the grid when the part cannot
	///be shown, a note line, and Edit, Save and Reload. Reads when the window opens; Save sends the changed keys with the ETag read.</summary>
	public sealed class ApiSettingsTab {
		private readonly FrmODBase _frmODBase;
		private readonly string _part;
		private readonly ApiSettingsWindowData _apiSettingsWindowData;
		private readonly Grid _grid;
		private readonly Label _labelMessage;
		private readonly Label _labelNote;
		private readonly Button _butEdit;
		private readonly Button _butSave;
		private readonly Button _butReload;
		private readonly string _noteDefault;
		private bool _isBusy;

		public ApiSettingsTab(FrmODBase frmODBase,string part,ApiSettingsWindowData apiSettingsWindowData,Grid grid,Label labelMessage,Label labelNote,
			Button butEdit,Button butSave,Button butReload,string noteDefault)
		{
			_frmODBase=frmODBase;
			_part=part;
			_apiSettingsWindowData=apiSettingsWindowData;
			_grid=grid;
			_labelMessage=labelMessage;
			_labelNote=labelNote;
			_butEdit=butEdit;
			_butSave=butSave;
			_butReload=butReload;
			_noteDefault=noteDefault;
			_labelNote.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			_labelMessage.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			_labelMessage.IsWrap=true;
			_grid.CellDoubleClick+=(sender,e) => Edit();
			_butEdit.Click+=(sender,e) => Edit();
			_butSave.Click+=butSave_Click;
			_butReload.Click+=butReload_Click;
		}

		private async void butSave_Click(object? sender,EventArgs e) {
			try {
				await SaveAsync();
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("The "+_part+" settings could not be saved: "+ex.GetType().Name);
				MsgBox.Show(_frmODBase,"The settings could not be saved: "+ex.Message);
			}
		}

		private async void butReload_Click(object? sender,EventArgs e) {
			try {
				await ReloadAsync();
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("The "+_part+" settings could not be read: "+ex.GetType().Name);
				MsgBox.Show(_frmODBase,"The settings could not be read: "+ex.Message);
			}
		}

		///<summary>SCRIBE-1d: why the user may only look, "" when they may change the settings: Edit and Save are then disabled and the note says it. Set
		///it before LoadAsync.</summary>
		public string ReadOnlyNote { get; set; }="";
		///<summary>SCRIBE-1d: the note line for the settings as they were read or saved, in place of the default one; null for the default.</summary>
		public Func<ApiSettingsEditor,string>? FuncNote { get; set; }
		///<summary>SCRIBE-1d: asked before the changed keys are sent, after the permission check; false keeps them unsaved. It says why itself.</summary>
		public Func<JsonObject,System.Threading.Tasks.Task<bool>>? FuncConfirmSave { get; set; }
		public ApiSettingsSection? Section { get; private set; }
		public ApiSettingsEditor? Editor { get; private set; }

		public bool HasChanges {
			get {
				return Editor!=null && Editor.HasChanges;
			}
		}

		public bool IsBusy {
			get {
				return _isBusy;
			}
		}

		///<summary>SCRIBE-1d: the Alt keys of Edit, Save and Reload, for a window that passes its own on (Alt+E, Alt+S, Alt+L).</summary>
		public void PressAltKey(System.Windows.Input.KeyEventArgs e) {
			if(_butEdit.IsAltKey(System.Windows.Input.Key.E,e)) {
				Edit();
				e.Handled=true;
			}
			else if(_butSave.IsAltKey(System.Windows.Input.Key.S,e)) {
				butSave_Click(this,EventArgs.Empty);
				e.Handled=true;
			}
			else if(_butReload.IsAltKey(System.Windows.Input.Key.L,e)) {
				butReload_Click(this,EventArgs.Empty);
				e.Handled=true;
			}
		}

		///<summary>The section when the window opens: the gallery's, or read on a background thread.</summary>
		public async System.Threading.Tasks.Task LoadAsync() {
			ApiSettingsGridView.SetColumns(_grid,300,160);
			if(_apiSettingsWindowData.SectionsPreloaded!=null && _apiSettingsWindowData.SectionsPreloaded.TryGetValue(_part,out ApiSettingsSection? apiSettingsSection)) {
				Show(apiSettingsSection);
				return;
			}
			await ReadAsync();
		}

		private async System.Threading.Tasks.Task ReadAsync() {
			SetBusy(true);
			try {
				ApiSettingsWindowData apiSettingsWindowData=_apiSettingsWindowData;
				string part=_part;
				ApiSettingsSection apiSettingsSection=await System.Threading.Tasks.Task.Run(() => apiSettingsWindowData.FuncRead(part));
				Show(apiSettingsSection);
			}
			catch(ApiException ex) {
				Show(ApiSettingsSection.NotServed(_part,ex.Message));
			}
			finally {
				SetBusy(false);
			}
		}

		///<summary>The part's rows, or why they are not shown (not served, not answering) in place of the grid.</summary>
		public void Show(ApiSettingsSection apiSettingsSection) {
			Section=apiSettingsSection;
			Editor=apiSettingsSection.IsServed ? ApiSettingsEditor.FromSection(apiSettingsSection,_apiSettingsWindowData.References,
				_apiSettingsWindowData.FuncIsAuthorized) : null;
			bool isServed=Editor!=null;
			_grid.Visible=isServed;
			_butEdit.Visible=isServed;
			_butSave.Visible=isServed;
			_labelMessage.Visible=!isServed;
			_labelMessage.Text=isServed ? "" : apiSettingsSection.NotServedMessage;
			SetBusy(_isBusy);//ReadOnlyNote greys Edit and Save
			Fill();
		}

		private void Fill() {
			ApiSettingsGridView.Fill(_grid,Editor);
			_labelNote.Text=Editor==null ? "" : HasChanges ? "Changed settings are in bold; Save sends them to the OpenPMS API."
				: ReadOnlyNote!="" ? ReadOnlyNote : FuncNote==null ? _noteDefault : FuncNote(Editor);
		}

		private void SetBusy(bool isBusy) {
			_isBusy=isBusy;
			foreach(Button button in new[] { _butEdit,_butSave,_butReload }) {
				button.IsEnabled=!isBusy && (ReadOnlyNote=="" || button==_butReload);
			}
		}

		private void Edit() {
			if(_isBusy || Editor==null) {
				return;
			}
			if(ReadOnlyNote!="") {
				MsgBox.Show(_frmODBase,ReadOnlyNote);
				return;
			}
			ApiSettingsGridView.EditSelected(_frmODBase,_grid,Editor);
			Fill();
		}

		private async System.Threading.Tasks.Task ReloadAsync() {
			if(_isBusy) {
				return;
			}
			if(HasChanges && !MsgBox.Show(_frmODBase,MsgBoxButtons.YesNo,"Reload the settings? The changes not saved are lost.")) {
				return;
			}
			await ReadAsync();
		}

		///<summary>Save: the permissions the changes need checked first (the click says which is missing), then the changed keys sent with the ETag
		///read; a refusal is said by the settings' labels, a 412 asks to reload.</summary>
		private async System.Threading.Tasks.Task SaveAsync() {
			ApiSettingsEditor? apiSettingsEditor=Editor;
			ApiSettingsSection? apiSettingsSection=Section;
			if(_isBusy || apiSettingsEditor==null || apiSettingsSection==null || ReadOnlyNote!="") {
				return;
			}
			if(!apiSettingsEditor.HasChanges) {
				MsgBox.Show(_frmODBase,"No setting was changed.");
				return;
			}
			string missing=apiSettingsEditor.GetMissingPermission(_apiSettingsWindowData.FuncIsAuthorized);
			if(missing!="") {
				MsgBox.Show(_frmODBase,missing);
				return;
			}
			JsonObject jsonObjectChanges=apiSettingsEditor.GetChanges();
			ApiSettingsWindowData apiSettingsWindowData=_apiSettingsWindowData;
			string part=_part;
			SetBusy(true);
			try {
				if(FuncConfirmSave!=null && !await FuncConfirmSave(jsonObjectChanges)) {
					Fill();
					return;
				}
				ApiSettingsSection apiSettingsSectionSaved=await System.Threading.Tasks.Task.Run(() => apiSettingsWindowData.FuncSave(part,jsonObjectChanges,
					apiSettingsSection.ETag,apiSettingsSection.Entries));
				Show(apiSettingsSectionSaved);
			}
			catch(ApiException ex) {
				Fill();
				MsgBox.Show(_frmODBase,apiSettingsEditor.GetSaveProblem(ex));
			}
			finally {
				SetBusy(false);
			}
		}
	}
}
