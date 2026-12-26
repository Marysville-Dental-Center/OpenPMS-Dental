using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml;
using System.Xml.Serialization;
using CodeBase;
using Microsoft.Win32;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ImagesArea;
using WpfControls.UI;

namespace OpenPmsDental {
	///<summary></summary>
	public partial class FrmEFormDefs : FrmODBase {
		///<summary>This is the list that shows in the grid.</summary>
		private List<EFormDef> _listEFormDefs;
		///<summary>So we know whether to tell other computers to refresh cache.</summary>
		private bool _isChanged;
		///<summary>API-SET-1 (docs/specs/api-practice-settings.md, section 4): the OpenPMS API's reads and saves; null without an API address, when the
		///window is Open Dental's list of forms alone.</summary>
		private readonly ApiSettingsWindowData _apiSettingsWindowData;
		///<summary>The gallery's fictional forms, shown without the database; null in the program.</summary>
		private readonly List<EFormDef> _listEFormDefsPreloaded;
		private ApiSettingsTab _apiSettingsTabForms;
		private ApiSettingsTab _apiSettingsTabPatientApp;
		///<summary>API-SET-2: the Due Rules tab; null without it.</summary>
		private FormsRulesTab _formsRulesTab;
		///<summary>API-SET-2: the due rules as last read, for the Forms tab's Due when column; null until read, or without the tab.</summary>
		private OpenPmsDentalBusiness.Api.Forms.FormsRulesRead _formsRulesRead;
		///<summary>The window's size with the Settings and Patient App tabs (one grid of settings beside its buttons).</summary>
		private const double WIDTH_WITH_TABS=900;
		private const double HEIGHT_WITH_TABS=520;

		///<summary></summary>
		public FrmEFormDefs():this(WithFormsRules(ApiSettingsWindowData.ForThisComputer()),null) {
		}

		///<summary>API-SET-2: the Due Rules tab's reads and records, for this window only (the other settings windows have no due rules).</summary>
		private static ApiSettingsWindowData WithFormsRules(ApiSettingsWindowData apiSettingsWindowData) {
			if(apiSettingsWindowData!=null) {
				apiSettingsWindowData.FormsRules=FormsRulesWindowData.ForThisComputer(apiSettingsWindowData.Address);
			}
			return apiSettingsWindowData;
		}

		///<summary>API-SET-1: apiSettingsWindowData null shows the list of forms only, as Open Dental's window; listEFormDefsPreloaded: the gallery's
		///forms, shown without the database.</summary>
		public FrmEFormDefs(ApiSettingsWindowData apiSettingsWindowData,List<EFormDef> listEFormDefsPreloaded) {
			_apiSettingsWindowData=apiSettingsWindowData;
			_listEFormDefsPreloaded=listEFormDefsPreloaded;
			InitializeComponent();
			Load+=FrmModFormDefs_Load;
			FormClosing+=FrmEFormDefs_FormClosing;
			FormClosed+=FrmEFormDefs_FormClosed;
			gridMain.CellDoubleClick+=grid_CellDoubleClick;
		}

		///<summary></summary>
		private async void FrmModFormDefs_Load(object sender, EventArgs e) {
			Lang.F(this);
			if(_listEFormDefsPreloaded==null) {
				InsertInternalEFormsIfNeeded();
			}
			FillGrid();
			if(_apiSettingsWindowData==null) {
				return;
			}
			try {
				await ShowApiTabsAsync();
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				OpenPmsDentalBusiness.Api.ApiLog.Write("Setup > Forms and Notes > eForms could not show the OpenPMS API's settings: "+ex.GetType().Name);
			}
		}

		///<summary>API-SET-1: with an OpenPMS API address, the list of forms becomes the Forms tab, beside Settings (part Forms) and Patient App (part
		///PatientMe), each drawn from the API's settings catalog; the window grows to hold them. API-SET-2: and Due Rules, the forms due rules, whose
		///summary of each form is the Forms tab's Due when column.</summary>
		private async System.Threading.Tasks.Task ShowApiTabsAsync() {
			gridRoot.Children.Remove(gridForms);
			tabForms.Content=gridForms;
			gridMain.Width=double.NaN;
			gridMain.HorizontalAlignment=HorizontalAlignment.Stretch;
			gridMain.Margin=new Thickness(12,59,12,56);//TOOLBAR-ROWS: the description at the top, Setup beside it
			tabControl.Visibility=Visibility.Visible;
			Width=Math.Max(Width,WIDTH_WITH_TABS);
			Height=Math.Max(Height,HEIGHT_WITH_TABS);
			_apiSettingsTabForms=new ApiSettingsTab(this,OpenPmsDentalBusiness.Api.ApiSettingsParts.Forms,_apiSettingsWindowData,gridSettings,
				labelSettingsMessage,labelSettingsNote,butEditSetting,butSaveSettings,butReloadSettings,"Saving needs Patient Services Setup.");
			_apiSettingsTabPatientApp=new ApiSettingsTab(this,OpenPmsDentalBusiness.Api.ApiSettingsParts.PatientMe,_apiSettingsWindowData,gridPatientApp,
				labelPatientAppMessage,labelPatientAppNote,butEditPatientApp,butSavePatientApp,butReloadPatientApp,"Saving needs Patient Services Setup.");
			System.Threading.Tasks.Task taskDueRules=System.Threading.Tasks.Task.CompletedTask;
			if(_apiSettingsWindowData.FormsRules==null) {
				tabControl.Items.Remove(tabDueRules);
			}
			else {
				_formsRulesTab=new FormsRulesTab(this,_apiSettingsWindowData.FormsRules,_apiSettingsWindowData.FuncIsAuthorized,gridDueRules,labelDueRulesMessage,
					labelDueRulesNote,new[] { butAddRule,butEditRule,butDeleteRule,butUpRule,butDownRule },butReloadRules,FormsRulesRead_Changed,
					GetEFormDefNumSelected);
				taskDueRules=_formsRulesTab.LoadAsync();
			}
			await System.Threading.Tasks.Task.WhenAll(_apiSettingsTabForms.LoadAsync(),_apiSettingsTabPatientApp.LoadAsync(),taskDueRules);
		}

		///<summary>API-SET-2: the due rules were read: the Forms tab's Due when column shows them (or goes when they are not served).</summary>
		private void FormsRulesRead_Changed(OpenPmsDentalBusiness.Api.Forms.FormsRulesRead formsRulesRead) {
			_formsRulesRead=formsRulesRead;
			int indexSelected=gridMain.GetSelectedIndex();
			FillGrid();
			if(indexSelected>=0 && indexSelected<gridMain.ListGridRows.Count) {
				gridMain.SetSelected(indexSelected);
			}
		}

		///<summary>The form selected in the Forms tab (a new due rule's form), or 0.</summary>
		private long GetEFormDefNumSelected() {
			int index=gridMain.GetSelectedIndex();
			if(index<0 || index>=_listEFormDefs.Count) {
				return 0;
			}
			return _listEFormDefs[index].EFormDefNum;
		}

		///<summary>The gallery: shows a tab.</summary>
		public void SelectTab(int index) {
			tabControl.SelectedIndex=index;
		}

		///<summary>The gallery: shows a tab by its page's name ("tabDueRules").</summary>
		public void SelectTab(string name) {
			for(int i=0;i<tabControl.Items.Count;i++) {
				if(tabControl.Items[i] is TabPage tabPage && tabPage.Name==name) {
					tabControl.SelectedIndex=i;
					return;
				}
			}
		}

		private void FrmEFormDefs_FormClosing(object sender,System.ComponentModel.CancelEventArgs e) {
			ApiSettingsTab[] arrayTabs=new[] { _apiSettingsTabForms,_apiSettingsTabPatientApp }.Where(x => x!=null).ToArray();
			if(arrayTabs.Any(x => x.IsBusy) || (_formsRulesTab!=null && _formsRulesTab.IsBusy)) {
				e.Cancel=true;
				return;
			}
			if(arrayTabs.Any(x => x.HasChanges) && !MsgBox.Show(this,MsgBoxButtons.YesNo,"Close without saving the changed settings?")) {
				e.Cancel=true;
			}
		}

		///<summary>Whenever this form loads and there are no EFormDefs in the db, then this will copy all of the internal forms into the db. Users will never see internal forms after that unless they click the Add button. Also used in FormEServicesEClipboard</summary>
		private void InsertInternalEFormsIfNeeded(){
			bool didInsertInternal=false;
			SetupListsL.TrySave(() => didInsertInternal=EForms.InsertInternalToDb());
			if(!didInsertInternal){
				return;//Custom EForms already exist in the db.
			}
			EFormDefs.RefreshCache();
			EFormFieldDefs.RefreshCache();
			_isChanged=true;
		}

		///<summary></summary>
		private void FillGrid() {
			//Note that the EFormDefs do not have any EFormFieldDefs attached. That happens when user double clicks.
			_listEFormDefs=_listEFormDefsPreloaded??EFormDefs.GetDeepCopy();
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			//API-SET-2: with the due rules read, each form's rules in a Due when column (blank for a form no rule makes due).
			bool hasDueWhen=_formsRulesRead!=null && _formsRulesRead.IsServed;
			GridColumn gridColumn=new GridColumn(Lang.g(this,"Description"),hasDueWhen ? 260 : 130);
			gridColumn.IsWidthDynamic=!hasDueWhen;
			gridMain.Columns.Add(gridColumn);
			if(hasDueWhen) {
				gridMain.Columns.Add(new GridColumn("Due when",300) { IsWidthDynamic=true });
			}
			gridMain.ListGridRows.Clear();
			for(int i=0;i<_listEFormDefs.Count;i++){
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(_listEFormDefs[i].Description);
				if(hasDueWhen) {
					gridRow.Cells.Add(OpenPmsDentalBusiness.Api.Forms.FormsRuleLogic.GetDueWhenOfForm(_formsRulesRead.Rules,_listEFormDefs[i].EFormDefNum,
						_apiSettingsWindowData.FormsRules.Choices));
				}
				//gridRow.Tag=;//not needed
				gridMain.ListGridRows.Add(gridRow);
			}
			gridMain.EndUpdate();
		}

		///<summary></summary>
		private void grid_CellDoubleClick(object sender,GridClickEventArgs e) {
			EFormDef eFormDef=_listEFormDefs[e.Row];
			if(ImagesCalls.IsOn()) {
				EditRouted(eFormDef.EFormDefNum);//MA-ROUTE-FORMS, see FrmEFormDefs.Routed.cs
				return;
			}
			eFormDef.ListEFormFieldDefs=EFormFieldDefs.GetDeepCopy().FindAll(x=>x.EFormDefNum==eFormDef.EFormDefNum);
			FrmEFormDefEdit frmEFormDefEdit=new FrmEFormDefEdit();
			frmEFormDefEdit.EFormDefCur=eFormDef;
			frmEFormDefEdit.ShowDialog();
			//frmEFormDefEdit.EFormDefCur.IsNew=true;//this is not needed because all decisions happen here, not inside the edit window.
			if(frmEFormDefEdit.IsDialogCancel){
				//nothing to do if they clicked Cancel
				return;
			}
			if(frmEFormDefEdit.IsDeleted){
				//We must delete the form and the fields from the db
				try{
					EFormDefs.Delete(eFormDef.EFormDefNum);
				}
				catch(ApplicationException ex){//a forms rule named it since the window's own check
					MessageBox.Show(ex.Message);
					return;
				}
				for(int i=0;i<eFormDef.ListEFormFieldDefs.Count;i++) {
					EFormFieldDefs.Delete(eFormDef.ListEFormFieldDefs[i].EFormFieldDefNum);
				}
				frmEFormDefEdit.DeleteAllMarked();
			}
			else{
				//They clicked save
				EFormDefs.Update(eFormDef);
				//Any new fields were already inserted a few lines up or within the form editor.
				//Also, when user clicked save, it converted fields back to fieldDefs, all properly attached to the eFormDef.
				//But all of them still need to be updated to the db
				for(int i=0;i<eFormDef.ListEFormFieldDefs.Count;i++) {
					EFormFieldDefs.Update(eFormDef.ListEFormFieldDefs[i]);
				}
				frmEFormDefEdit.DeleteAllMarked();
			}
			EFormDefs.RefreshCache();
			EFormFieldDefs.RefreshCache();
			_isChanged=true;
			FillGrid();
			for(int i=0;i<_listEFormDefs.Count;i++){
				if(_listEFormDefs[i].EFormDefNum==frmEFormDefEdit.EFormDefCur.EFormDefNum){
					gridMain.SetSelected(i);
				}
			}
		}

		private void butSetup_Click(object sender,EventArgs e) {
			FrmEFormSetup frmEFormSetup=new FrmEFormSetup();
			frmEFormSetup.ShowDialog();
		}

		///<summary>Opens File Explorer and lets the user select one or more previously exported eFormDefs (Open Dental 25.4: several at once). This should only allow users to import an eFormDef that was exported using Open Dental.</summary>
		private void butImport_Click(object sender,EventArgs e) {
			Cursor=Cursors.Wait;
			OpenFileDialog openFileDialog=new OpenFileDialog();
			string initDir=PrefC.GetString(PrefName.ExportPath);
			if(Directory.Exists(initDir)) {
				openFileDialog.InitialDirectory=initDir;
			}
			openFileDialog.Multiselect=true;
			if(openFileDialog.ShowDialog()==false || openFileDialog.FileNames.Length==0) {
				Cursor=Cursors.Arrow;
				return;
			}
			//One file or several: files in name order, failed files skipped and listed, " (2)" on name clashes, one EFormEdit log per form.
			//Inserts the definitions and their fields and refreshes the caches.
			EFormDefImportResult eFormDefImportResult=EFormDefImport.ImportFiles(openFileDialog.FileNames.ToList());
			if(eFormDefImportResult.ListEFormDefsImported.Count>0) {
				_isChanged=true;
				FillGrid();
			}
			Cursor=Cursors.Arrow;
			MsgBox.Show(eFormDefImportResult.GetSummary());
		}

		///<summary>Allows users to export custom eFormDefs from Open Dental. This would be useful if they want to move an eFormDef to a different Open Dental database.</summary>
		private void butExport_Click(object sender,EventArgs e) {
			int idx=gridMain.GetSelectedIndex();
			if(idx==-1) {
				MsgBox.Show(this,"Please select an eForm from the list first.");
				return;
			}
			EFormDef eFormDef=_listEFormDefs[idx];
			eFormDef.ListEFormFieldDefs=EFormFieldDefs.GetDeepCopy().FindAll(x=>x.EFormDefNum==eFormDef.EFormDefNum);
			eFormDef.EFormDefNum=0;
			for(int i=0;i<eFormDef.ListEFormFieldDefs.Count;i++){
				eFormDef.ListEFormFieldDefs[i].EFormDefNum=0;
			}
			XmlSerializer xmlSerializer=new XmlSerializer(typeof(EFormDef));
			string fileName="eFormDefCustom.xml";
			SaveFileDialog saveFileDialog=new SaveFileDialog();
			saveFileDialog.Filter = "XML files (*.xml)|*.xml|All files (*.*)|*.*";
			if(Directory.Exists(PrefC.GetString(PrefName.ExportPath))) {
				saveFileDialog.InitialDirectory=PrefC.GetString(PrefName.ExportPath);
			}
			saveFileDialog.FileName=fileName;
			if(saveFileDialog.ShowDialog()==false) {
				return;
			}
			using StreamWriter streamWriter=new StreamWriter(saveFileDialog.FileName);
			xmlSerializer.Serialize(streamWriter,eFormDef);
			streamWriter.Close();
			//we changed some things on the selected object, so refresh
			FillGrid();
			gridMain.SetSelected(idx);
			MsgBox.Show(this,"Exported");
		}

		///<summary>Either blank or from an internal eForm.</summary>
		private void butAdd_Click(object sender,EventArgs e) {
			FrmEFormPicker frmEFormPicker=new FrmEFormPicker();
			frmEFormPicker.IsInternalPicker=true;
			frmEFormPicker.ShowDialog();
			if(frmEFormPicker.IsDialogCancel){
				return;
			}
			//could be blank or internal at this point
			EFormDef eFormDef=frmEFormPicker.EFormDefSelected;
			//The form will have all fields attached, whether it's internal or blank
			//In both cases, we must add the eForm and all fields to the db right now
			//so that we have PKs available to attach languagepats to.
			if(ImagesCalls.IsOn()) {
				AddRouted(eFormDef);
				return;
			}
			eFormDef.DateTCreated=DateTime.Now;
			EFormDefs.Insert(eFormDef);
			for(int i=0;i<eFormDef.ListEFormFieldDefs.Count;i++){//emptly list for blank form
				EFormFieldDefs.Insert(eFormDef.ListEFormFieldDefs[i]);
			}
			FrmEFormDefEdit frmEFormDefEdit=new FrmEFormDefEdit();
			frmEFormDefEdit.EFormDefCur=eFormDef;//fields already attached and everything is already saved to db
			//frmEFormDefEdit.EFormDefCur.IsNew=true;//this is not needed because all decisions happen here, not inside the edit window.
			frmEFormDefEdit.ShowDialog();
			if(frmEFormDefEdit.IsDialogCancel || frmEFormDefEdit.IsDeleted){
				//They either clicked Cancel or Delete. Both have the exact same effect here.
				EFormDefs.Delete(eFormDef.EFormDefNum);
				for(int i=0;i<eFormDef.ListEFormFieldDefs.Count;i++) {
					EFormFieldDefs.Delete(eFormDef.ListEFormFieldDefs[i].EFormFieldDefNum);
				}
				frmEFormDefEdit.DeleteAllMarked();
				return;
			}
			//They clicked Save
			EFormDefs.Update(eFormDef);
			//Any new fields were already inserted a few lines up or within the form editor.
			//Also, when user clicked save, it converted fields back to fieldDefs, all properly attached to the eFormDef.
			//But all of them still need to be updated to the db
			for(int i=0;i<eFormDef.ListEFormFieldDefs.Count;i++) {
				EFormFieldDefs.Update(eFormDef.ListEFormFieldDefs[i]);
			}
			frmEFormDefEdit.DeleteAllMarked();
			EFormDefs.RefreshCache();
			EFormFieldDefs.RefreshCache();
			_isChanged=true;
			FillGrid();
			//Highlight the one they just added
			int idx=_listEFormDefs.FindIndex(x=>x.EFormDefNum==eFormDef.EFormDefNum);
			gridMain.SetSelected(idx);
		}

		///<summary>Duplicates an internal or existing custom eFormDef. Adds " Copy" to the eFormDef description.</summary>
		private void butDuplicate_Click(object sender,EventArgs e) { 
			int idx=gridMain.GetSelectedIndex();
			if(idx==-1){
				MsgBox.Show(this,"Please select a row first.");
				return;
			}
			EFormDef eFormDef=_listEFormDefs[idx];
			if(ImagesCalls.IsOn()) {
				DuplicateRouted(eFormDef.EFormDefNum);
				return;
			}
			eFormDef.ListEFormFieldDefs=EFormFieldDefs.GetDeepCopy().FindAll(x=>x.EFormDefNum==eFormDef.EFormDefNum);
			//List<EFormFieldDef> listEFormFieldDef=EFormFieldDefs.GetWhere(x => x.EFormDefNum==_listEFormDefsCustom[idx].EFormDefNum);
			eFormDef.Description=TextFit.WithEnd(eFormDef.Description," Copy",ColumnWidths.Get<EFormDef>(nameof(EFormDef.Description)));
			eFormDef.DateTCreated=DateTime.Now;
			//_listEFormDefsCustom.Add(eFormDef);
			long eFormDefNum=EFormDefs.Insert(eFormDef);
			for(int i=0;i<eFormDef.ListEFormFieldDefs.Count;i++){
				eFormDef.ListEFormFieldDefs[i].EFormDefNum=eFormDefNum;
				eFormDef.ListEFormFieldDefs[i].ItemOrder=i;
				EFormFieldDefs.Insert(eFormDef.ListEFormFieldDefs[i]);
			}
			EFormDefs.RefreshCache();
			EFormFieldDefs.RefreshCache();
			_isChanged=true;
			FillGrid();
		}

		private void FrmEFormDefs_FormClosed(object sender,EventArgs e) {
			if(_isChanged && !ImagesCalls.IsOn()){//MA-ROUTE-FORMS: else the API told the other computers with each save
				DataValid.SetInvalid(InvalidType.Sheets);
			}
		}
	}
}